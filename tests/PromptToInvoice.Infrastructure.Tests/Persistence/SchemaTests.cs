using Microsoft.EntityFrameworkCore;

namespace PromptToInvoice.Infrastructure.Tests.Persistence;

[Collection(DatabaseCollection.Name)]
public class SchemaTests(DatabaseFixture db)
{
    [Fact]
    public async Task Migrations_create_every_table_from_the_design()
    {
        await using var context = db.CreateContext();
        var tables = await context.Database
            .SqlQueryRaw<string>("SELECT TABLE_NAME AS [Value] FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE'")
            .ToListAsync();

        string[] expected =
        [
            "AspNetUsers", "AspNetRoles", "Currencies", "BusinessProfiles", "Clients", "Invoices",
            "InvoiceLineItems", "InvoiceNumberSequences", "AiSessions", "AiMessages", "AiUsage",
        ];
        Assert.All(expected, t => Assert.Contains(t, tables));
    }

    [Fact]
    public async Task Migrations_create_every_stored_procedure()
    {
        await using var context = db.CreateContext();
        var procedures = await context.Database
            .SqlQueryRaw<string>("SELECT name AS [Value] FROM sys.procedures")
            .ToListAsync();

        string[] expected =
        [
            "usp_InvoiceNumber_Next", "usp_Invoice_MarkOverdue", "usp_Invoice_Search",
            "usp_Dashboard_GetSummary", "usp_Dashboard_GetMonthly",
        ];
        Assert.All(expected, p => Assert.Contains(p, procedures));
    }

    [Theory]
    [InlineData("USD", 2)]
    [InlineData("EUR", 2)]
    [InlineData("GBP", 2)]
    [InlineData("JPY", 0)]
    [InlineData("KRW", 0)]
    [InlineData("BHD", 3)]
    [InlineData("KWD", 3)]
    public async Task Currencies_are_seeded_with_ISO_decimal_places(string code, byte minorUnits)
    {
        await using var context = db.CreateContext();
        var currency = await context.Currencies.SingleAsync(c => c.Code == code);
        Assert.Equal(minorUnits, currency.MinorUnits);
        Assert.True(currency.IsActive);
    }

    [Fact]
    public async Task Currency_seed_has_no_withdrawn_or_duplicate_codes()
    {
        await using var context = db.CreateContext();
        var codes = await context.Currencies.Select(c => c.Code).ToListAsync();

        Assert.True(codes.Count > 150);
        Assert.Equal(codes.Count, codes.Distinct().Count());
        Assert.All(codes, c => Assert.Matches("^[A-Z]{3}$", c));
        Assert.DoesNotContain("HRK", codes);
        Assert.DoesNotContain("BGN", codes);
    }
}
