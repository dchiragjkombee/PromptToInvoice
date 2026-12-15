using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Infrastructure.Persistence;

namespace PromptToInvoice.Infrastructure.Tests.Persistence;

/// <summary>
/// Creates a fresh LocalDB database from the EF Core migrations, shared by the tests in
/// <see cref="DatabaseCollection"/>, and deletes it afterwards.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    public string ConnectionString { get; } =
        $"Server=(localdb)\\MSSQLLocalDB;Database=PromptToInvoice_Test_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";

    /// <summary>A context with no signed-in user (tenant-filtered queries return nothing).</summary>
    public AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnectionString).Options);

    /// <summary>A context acting as the given signed-in user.</summary>
    public AppDbContext CreateContext(string userId) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnectionString).Options, new TestCurrentUser(userId));

    private sealed record TestCurrentUser(string? UserId) : ICurrentUser;

    public async Task InitializeAsync()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        SqlConnection.ClearAllPools();
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }

    /// <summary>Adds an Identity user (needed for the UserId foreign keys) and returns its id.</summary>
    public async Task<string> CreateUserAsync()
    {
        await using var db = CreateContext();
        var user = new IdentityUser { UserName = $"{Guid.NewGuid():N}@test.local" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    /// <summary>Runs a stored procedure and returns every row as a column-name dictionary.</summary>
    public async Task<List<Dictionary<string, object?>>> ExecAsync(string procedure, params (string Name, object? Value)[] parameters)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(procedure, connection) { CommandType = System.Data.CommandType.StoredProcedure };
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        var rows = new List<Dictionary<string, object?>>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var row = new Dictionary<string, object?>();
            for (var i = 0; i < reader.FieldCount; i++)
            {
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }
            rows.Add(row);
        }
        return rows;
    }
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Database";
}
