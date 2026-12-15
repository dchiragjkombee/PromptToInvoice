using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Domain.Ai;
using PromptToInvoice.Domain.Clients;
using PromptToInvoice.Domain.Invoices;
using PromptToInvoice.Domain.Profiles;
using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Infrastructure.Persistence;

/// <summary>
/// The application's database (docs/Database-Design.md).
/// Identity tables come from <see cref="IdentityDbContext{TUser}"/>.
/// Every <see cref="IUserOwned"/> entity is filtered to the signed-in user (AUTH-05).
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser? currentUser = null)
    : IdentityDbContext<IdentityUser>(options)
{
    /// <summary>Read by the tenant query filters on every query.</summary>
    private string? CurrentUserId => currentUser?.UserId;

    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<BusinessProfile> BusinessProfiles => Set<BusinessProfile>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLineItem> InvoiceLineItems => Set<InvoiceLineItem>();
    public DbSet<InvoiceNumberSequence> InvoiceNumberSequences => Set<InvoiceNumberSequence>();
    public DbSet<AiSession> AiSessions => Set<AiSession>();
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();
    public DbSet<AiUsage> AiUsage => Set<AiUsage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // AUTH-05: a query only ever sees the signed-in user's rows. With nobody signed in it sees none.
        AddTenantFilter<BusinessProfile>(builder);
        AddTenantFilter<Client>(builder);
        AddTenantFilter<Invoice>(builder);
        AddTenantFilter<InvoiceLineItem>(builder);
        AddTenantFilter<InvoiceNumberSequence>(builder);
        AddTenantFilter<AiSession>(builder);
        AddTenantFilter<AiMessage>(builder);
        AddTenantFilter<AiUsage>(builder);
    }

    private void AddTenantFilter<T>(ModelBuilder builder) where T : class, IUserOwned
    {
        builder.Entity<T>().HasQueryFilter(QueryFilters.Tenant, x => x.UserId == CurrentUserId);

        // Adds "AND UserId = ..." to every UPDATE and DELETE, so an object that was not loaded from the database
        // cannot overwrite another user's row by carrying its id (DbUpdateConcurrencyException).
        builder.Entity<T>().Property(x => x.UserId).IsConcurrencyToken();
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Database-Design.md §1: money is decimal(19,4); timestamps are datetime2(0) in UTC.
        configurationBuilder.Properties<decimal>().HavePrecision(19, 4);
        configurationBuilder.Properties<DateTime>().HaveColumnType("datetime2(0)");
        configurationBuilder.Properties<DateTime?>().HaveColumnType("datetime2(0)");
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyTenantRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyTenantRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// When a user is signed in: new rows get that user's id, and writing another user's row is refused
    /// (a false UserId on a detached object is caught by the concurrency token in AddTenantFilter).
    /// Without a signed-in user (tests, background jobs) the caller must set UserId itself.
    /// </summary>
    private void ApplyTenantRules()
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return;
        }

        foreach (var entry in ChangeTracker.Entries<IUserOwned>())
        {
            if (entry.State == EntityState.Added && string.IsNullOrEmpty(entry.Entity.UserId))
            {
                entry.Entity.UserId = userId;
            }

            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                && entry.Entity.UserId != userId)
            {
                throw new InvalidOperationException(
                    $"A {entry.Entity.GetType().Name} that belongs to another user cannot be saved.");
            }
        }
    }
}

/// <summary>Names of the EF Core query filters, for IgnoreQueryFilters(...).</summary>
public static class QueryFilters
{
    public const string Tenant = "Tenant";
    public const string SoftDelete = "SoftDelete";
}
