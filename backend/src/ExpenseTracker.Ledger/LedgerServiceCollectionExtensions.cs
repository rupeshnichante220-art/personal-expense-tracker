using ExpenseTracker.Ledger.Categories;
using ExpenseTracker.SharedKernel.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ExpenseTracker.Ledger;

public static class LedgerServiceCollectionExtensions
{
    /// <summary>Registers Ledger services. Replaces Identity's Phase 1 no-op provisioning with the real one, so call it after AddIdentityModule.</summary>
    public static IServiceCollection AddLedgerModule(this IServiceCollection services)
    {
        services.AddScoped<CategoryService>();
        services.Replace(ServiceDescriptor.Scoped<ICategoryProvisioning, CategoryProvisioning>());
        return services;
    }
}
