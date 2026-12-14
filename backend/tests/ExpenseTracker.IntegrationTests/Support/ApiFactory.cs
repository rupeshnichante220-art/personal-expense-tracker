using ExpenseTracker.Api.BackgroundJobs;
using ExpenseTracker.Identity.Passwords;
using ExpenseTracker.SharedKernel.Time;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ExpenseTracker.IntegrationTests.Support;

public sealed class ApiFactory(
    string connectionString,
    IClock clock,
    IDictionary<string, string?>? settings = null,
    Action<IServiceCollection>? configure = null) : WebApplicationFactory<Program>
{
    public const string SigningKey = "integration-test-signing-key-0123456789-abcdefghij";
    public CapturingLoggerProvider Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var all = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Jwt:SigningKey"] = SigningKey,
            ["Hosting:RequireHttps"] = "false",
            ["Cookies:Secure"] = "true",
            ["Auth:Argon2:MemoryKiB"] = "64",
            ["Auth:Argon2:Iterations"] = "1",
            ["RateLimit:RegisterPerIpPerHour"] = "100000",
            ["RateLimit:RefreshPerMinute"] = "100000",
            ["RateLimit:LoginFailuresPerEmailAndIp"] = "100000",
            ["RateLimit:LoginFailuresPerIp"] = "100000",
        };
        if (settings is not null) foreach (var (k, v) in settings) all[k] = v;
        builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(all));

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton(clock);
            var cleanup = services.Where(d => d.ImplementationType == typeof(SessionCleanupService)).ToList();
            foreach (var d in cleanup) services.Remove(d);

            services.RemoveAll<IPasswordHasher>();
            services.AddSingleton<Argon2PasswordHasher>();
            services.AddSingleton<CountingPasswordHasher>();
            services.AddSingleton<IPasswordHasher>(sp => sp.GetRequiredService<CountingPasswordHasher>());

            services.AddControllers().AddApplicationPart(typeof(WhoAmITestController).Assembly);
            services.AddSingleton<IStartupFilter, TestIpStartupFilter>();
            services.AddSingleton<ILoggerProvider>(Logs);
            configure?.Invoke(services);
        });
    }
}
