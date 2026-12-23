using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PromptToInvoice.Infrastructure.Persistence;

namespace PromptToInvoice.Infrastructure.Tests.Persistence;

/// <summary>Migrations must also work on a database that already has data. Uses its own LocalDB database.</summary>
public sealed class MigrationTests : IAsyncLifetime
{
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(
        $"Server=(localdb)\\MSSQLLocalDB;Database=PromptToInvoice_Test_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True").Options);

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        SqlConnection.ClearAllPools();
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task TightenTenantIsolation_gives_existing_child_rows_their_parents_user_and_can_be_undone()
    {
        var migrator = _db.GetService<IMigrator>();
        await migrator.MigrateAsync("InitialCreate");
        await _db.Database.ExecuteSqlRawAsync("""
            INSERT INTO AspNetUsers (Id, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
            VALUES ('alice', 1, 0, 0, 1, 0);
            INSERT INTO Clients (UserId, Name, CreatedAt, UpdatedAt) VALUES ('alice', 'Acme', GETUTCDATE(), GETUTCDATE());
            INSERT INTO Invoices (UserId, ClientId, Status, Source, IssueDate, DueDate, Currency, Subtotal, DiscountTotal, TaxTotal, Total, IsDeleted, CreatedAt, UpdatedAt)
            SELECT 'alice', Id, 1, 2, '2026-12-01', '2026-12-31', 'USD', 10, 0, 0, 10, 0, GETUTCDATE(), GETUTCDATE() FROM Clients;
            INSERT INTO InvoiceLineItems (InvoiceId, SortOrder, Description, Quantity, Rate, Amount) SELECT Id, 1, 'Work', 1, 10, 10 FROM Invoices;
            INSERT INTO AiSessions (UserId, Status, Model, StartedAt) VALUES ('alice', 1, 'test', GETUTCDATE());
            INSERT INTO AiMessages (AiSessionId, Role, Content, CreatedAt) SELECT Id, 1, 'Hi', GETUTCDATE() FROM AiSessions;
            """);

        await migrator.MigrateAsync("TightenTenantIsolation");

        Assert.Equal(["alice", "alice"], await _db.Database
            .SqlQueryRaw<string>("SELECT UserId AS [Value] FROM InvoiceLineItems UNION ALL SELECT UserId FROM AiMessages").ToListAsync());

        await migrator.MigrateAsync("InitialCreate");

        Assert.Equal(1, await _db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM InvoiceLineItems").SingleAsync());
    }

    [Fact]
    public async Task ClientNameCollation_keeps_the_clients_and_the_unique_index_and_can_be_undone()
    {
        const string clients = "SELECT Name AS [Value] FROM Clients";
        const string uniqueIndex = "SELECT CAST(is_unique AS int) AS [Value] FROM sys.indexes WHERE name = 'IX_Clients_UserId_Name'";
        var migrator = _db.GetService<IMigrator>();
        await migrator.MigrateAsync("UniqueClientName");
        await _db.Database.ExecuteSqlRawAsync("""
            INSERT INTO AspNetUsers (Id, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
            VALUES ('alice', 1, 0, 0, 1, 0);
            INSERT INTO Clients (UserId, Name, CreatedAt, UpdatedAt) VALUES ('alice', N'રામ 😀', GETUTCDATE(), GETUTCDATE());
            """);

        await migrator.MigrateAsync("ClientNameCollation");

        Assert.Equal(["રામ 😀"], await _db.Database.SqlQueryRaw<string>(clients).ToListAsync());
        Assert.Equal([1], await _db.Database.SqlQueryRaw<int>(uniqueIndex).ToListAsync());

        await migrator.MigrateAsync("UniqueClientName");

        Assert.Equal(["રામ 😀"], await _db.Database.SqlQueryRaw<string>(clients).ToListAsync());
        Assert.Equal([1], await _db.Database.SqlQueryRaw<int>(uniqueIndex).ToListAsync());
    }
}
