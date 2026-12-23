using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Application.Clients;
using PromptToInvoice.Infrastructure.Clients;
using PromptToInvoice.Infrastructure.Persistence;
using PromptToInvoice.Infrastructure.Tests.Persistence;

namespace PromptToInvoice.Infrastructure.Tests.Clients;

[Collection(DatabaseCollection.Name)]
public sealed class ClientServiceTests(DatabaseFixture db)
{
    [Fact]
    public async Task Client_deleted_by_another_request_during_an_edit_is_not_found()
    {
        var user = await db.CreateUserAsync();
        await using var context = db.CreateContext(user);
        var service = new ClientService(context, TimeProvider.System);
        var (_, id) = await service.SaveAsync(null, c => c.Name = "Acme");

        var (result, _) = await service.SaveAsync(id, c =>
        {
            using var other = db.CreateContext(user);
            other.Clients.Where(x => x.Id == id).ExecuteDelete();
            c.Name = "Changed";
        });

        Assert.Equal(SaveClientResult.NotFound, result);
    }

    /// <summary>The database error would put the user's id and the client's name in the log file.</summary>
    [Fact]
    public async Task Name_that_is_already_used_is_refused_without_an_error_in_the_log()
    {
        var user = await db.CreateUserAsync();
        var log = new List<string>();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(db.ConnectionString).LogTo(log.Add, LogLevel.Warning).Options;
        await using var context = new AppDbContext(options, new TestUser(user));
        var service = new ClientService(context, TimeProvider.System);
        await service.SaveAsync(null, c => c.Name = "Acme");
        var (_, other) = await service.SaveAsync(null, c => c.Name = "Other");

        Assert.Equal(SaveClientResult.DuplicateName, (await service.SaveAsync(null, c => c.Name = "ACME")).Result);
        Assert.Equal(SaveClientResult.DuplicateName, (await service.SaveAsync(other, c => c.Name = "acme")).Result);

        Assert.Empty(log);
        Assert.Equal(["Acme", "Other"], (await service.ListAsync()).Select(c => c.Name));
    }

    private sealed record TestUser(string? UserId) : ICurrentUser;
}
