using System.Security.Cryptography;
using System.Text.Json.Serialization;
using ExpenseTracker.Api.Authentication;
using ExpenseTracker.Api.BackgroundJobs;
using ExpenseTracker.Api.Configuration;
using ExpenseTracker.Api.Contracts;
using ExpenseTracker.Api.Http;
using ExpenseTracker.Api.Middleware;
using ExpenseTracker.Api.Validation;
using ExpenseTracker.Identity;
using ExpenseTracker.Ledger;
using ExpenseTracker.Identity.Configuration;
using ExpenseTracker.Persistence;
using ExpenseTracker.SharedKernel.Errors;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// --- logging: structured JSON, scopes carry the trace id; request logging never records secrets
builder.Logging.AddJsonConsole(o => { o.IncludeScopes = true; o.UseUtcTimestamp = true; });

builder.WebHost.ConfigureKestrel(k =>
{
    k.AddServerHeader = false;
    k.Limits.MaxRequestBodySize = RequestSizeLimitMiddleware.MaxBodyBytes;
});

// --- configuration (resolved lazily through IOptions so test and environment overrides apply)
builder.Services.AddOptions<HostingOptions>().Bind(builder.Configuration.GetSection(HostingOptions.Section));
builder.Services.AddOptions<CookiesOptions>().Bind(builder.Configuration.GetSection(CookiesOptions.Section));
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddLedgerModule(); // after Identity: replaces the Phase 1 no-op default-category provisioning

// The signing key must come from a secret store / environment. Development gets an ephemeral per-process key
// so no secret is ever committed; production refuses to start without a strong one.
builder.Services.AddOptions<JwtOptions>().PostConfigure<IHostEnvironment>((jwt, env) =>
{
    if (string.IsNullOrWhiteSpace(jwt.SigningKey) && env.IsDevelopment())
        jwt.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    if (System.Text.Encoding.UTF8.GetByteCount(jwt.SigningKey ?? "") < JwtOptions.MinKeyBytes)
        throw new OptionsValidationException(nameof(JwtOptions), typeof(JwtOptions),
            [$"Jwt:SigningKey must be set (from a secret store) and at least {JwtOptions.MinKeyBytes} bytes."]);
});

builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    var connection = sp.GetRequiredService<IConfiguration>().GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connection))
        throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
    options.UseNpgsql(connection);
});

// --- web
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)
    .ConfigureApiBehaviorOptions(o =>
    {
        // Bare 4xx results from MVC (415, ...) stay bare so the status-code middleware writes the standard body.
        o.SuppressMapClientErrors = true;
        // Malformed JSON, wrong types, wrong content type: one standard body, never the framework default.
        o.InvalidModelStateResponseFactory = ctx =>
        {
            var unsupported = ctx.ModelState.Values.SelectMany(v => v.Errors).Any(e => e.Exception is UnsupportedContentTypeException);
            var error = unsupported ? ErrorWriter.FromStatus(415) : AppError.BadRequest();
            return new ObjectResult(ErrorWriter.ToBody(error, ctx.HttpContext.TraceIdentifier)) { StatusCode = error.Status };
        };
    });
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull);

builder.Services.AddScoped<IValidator<RegisterRequest>, RegisterRequestValidator>();
builder.Services.AddScoped<IValidator<LoginRequest>, LoginRequestValidator>();
builder.Services.AddScoped<IValidator<CategoryRequest>, CategoryRequestValidator>();
builder.Services.AddJwtAuthentication();
builder.Services.AddAuthRateLimiting();
builder.Services.AddHostedService<SessionCleanupService>();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

var app = builder.Build();
var hosting = app.Services.GetRequiredService<IOptions<HostingOptions>>().Value;

// --- pipeline (technical-design.md 5.4)
if (hosting.UseForwardedHeaders)
{
    var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
    forwarded.KnownNetworks.Clear();
    forwarded.KnownProxies.Clear();
    app.UseForwardedHeaders(forwarded);
}
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();
if (hosting.RequireHttps)
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseMiddleware<RequestSizeLimitMiddleware>();
// Bare 401/403/404/405/415/429 responses (unknown route, wrong method, ...) get the standard JSON body.
app.UseStatusCodePages(context => ErrorWriter.WriteAsync(context.HttpContext, ErrorWriter.FromStatus(context.HttpContext.Response.StatusCode)));
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
// Unknown paths are a plain 404 for everyone: the deny-by-default policy would otherwise answer 401, which hides that
// e.g. /api/auth/change-password simply does not exist (AC-32). Lowest priority, so real routes always win.
app.MapFallback(context => ErrorWriter.WriteAsync(context, ErrorWriter.FromStatus(StatusCodes.Status404NotFound))).AllowAnonymous();
// Health endpoints reveal no data: plain Healthy / Unhealthy.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();

app.Run();

/// <summary>Entry point type, public so WebApplicationFactory can host the app in integration tests.</summary>
public partial class Program;
