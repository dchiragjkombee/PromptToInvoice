using System;
using Microsoft.EntityFrameworkCore.Migrations;
using PromptToInvoice.Infrastructure.Persistence.StoredProcedures;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PromptToInvoice.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        // Fixed list: this migration must always apply exactly these scripts.
        private static readonly string[] Procedures =
        [
            "usp_InvoiceNumber_Next",
            "usp_Invoice_MarkOverdue",
            "usp_Invoice_Search",
            "usp_Dashboard_GetSummary",
            "usp_Dashboard_GetMonthly",
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SecurityStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Currencies",
                columns: table => new
                {
                    Code = table.Column<string>(type: "char(3)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MinorUnits = table.Column<byte>(type: "tinyint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Currencies", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AiSessions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    Model = table.Column<string>(type: "varchar(100)", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiSessions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AiUsage",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UsageDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RequestCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiUsage", x => new { x.UserId, x.UsageDate });
                    table.ForeignKey(
                        name: "FK_AiUsage_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ProviderKey = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceNumberSequences",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Year = table.Column<short>(type: "smallint", nullable: false),
                    LastNumber = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceNumberSequences", x => new { x.UserId, x.Year });
                    table.ForeignKey(
                        name: "FK_InvoiceNumberSequences_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BusinessProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TaxNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BankDetails = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DefaultCurrency = table.Column<string>(type: "char(3)", nullable: false),
                    DefaultPaymentTermsDays = table.Column<int>(type: "int", nullable: false),
                    DefaultTermsText = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    TimeZoneId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PageSize = table.Column<byte>(type: "tinyint", nullable: false),
                    DateFormat = table.Column<byte>(type: "tinyint", nullable: false),
                    AccentColor = table.Column<string>(type: "char(7)", nullable: false),
                    Logo = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    LogoContentType = table.Column<string>(type: "varchar(50)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusinessProfiles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BusinessProfiles_Currencies_DefaultCurrency",
                        column: x => x.DefaultCurrency,
                        principalTable: "Currencies",
                        principalColumn: "Code");
                });

            migrationBuilder.CreateTable(
                name: "Clients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TaxId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Currency = table.Column<string>(type: "char(3)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Clients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Clients_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Clients_Currencies_Currency",
                        column: x => x.Currency,
                        principalTable: "Currencies",
                        principalColumn: "Code");
                });

            migrationBuilder.CreateTable(
                name: "AiMessages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AiSessionId = table.Column<int>(type: "int", nullable: false),
                    Role = table.Column<byte>(type: "tinyint", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    InputTokens = table.Column<int>(type: "int", nullable: true),
                    OutputTokens = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiMessages_AiSessions_AiSessionId",
                        column: x => x.AiSessionId,
                        principalTable: "AiSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Invoices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ClientId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    Source = table.Column<byte>(type: "tinyint", nullable: false),
                    AiSessionId = table.Column<int>(type: "int", nullable: true),
                    InvoiceNumber = table.Column<string>(type: "varchar(20)", nullable: true),
                    NumberYear = table.Column<short>(type: "smallint", nullable: true),
                    NumberSequence = table.Column<int>(type: "int", nullable: true),
                    IssueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PoNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Currency = table.Column<string>(type: "char(3)", nullable: false),
                    TaxPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    DiscountType = table.Column<byte>(type: "tinyint", nullable: true),
                    DiscountValue = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    Subtotal = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    DiscountTotal = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TaxTotal = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Terms = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SellerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SellerAddress = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SellerEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    SellerPhone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SellerTaxNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SellerBankDetails = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    BuyerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    BuyerEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    BuyerAddress = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BuyerTaxId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SentAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    PaidAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Invoices_AiSessions_AiSessionId",
                        column: x => x.AiSessionId,
                        principalTable: "AiSessions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Invoices_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Invoices_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Invoices_Currencies_Currency",
                        column: x => x.Currency,
                        principalTable: "Currencies",
                        principalColumn: "Code");
                });

            migrationBuilder.CreateTable(
                name: "InvoiceLineItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InvoiceId = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    DiscountType = table.Column<byte>(type: "tinyint", nullable: true),
                    DiscountValue = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    TaxPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceLineItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvoiceLineItems_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Currencies",
                columns: new[] { "Code", "IsActive", "MinorUnits", "Name" },
                values: new object[,]
                {
                    { "AED", true, (byte)2, "UAE Dirham" },
                    { "AFN", true, (byte)2, "Afghani" },
                    { "ALL", true, (byte)2, "Lek" },
                    { "AMD", true, (byte)2, "Armenian Dram" },
                    { "AOA", true, (byte)2, "Kwanza" },
                    { "ARS", true, (byte)2, "Argentine Peso" },
                    { "AUD", true, (byte)2, "Australian Dollar" },
                    { "AWG", true, (byte)2, "Aruban Florin" },
                    { "AZN", true, (byte)2, "Azerbaijan Manat" },
                    { "BAM", true, (byte)2, "Convertible Mark" },
                    { "BBD", true, (byte)2, "Barbados Dollar" },
                    { "BDT", true, (byte)2, "Taka" },
                    { "BHD", true, (byte)3, "Bahraini Dinar" },
                    { "BIF", true, (byte)0, "Burundi Franc" },
                    { "BMD", true, (byte)2, "Bermudian Dollar" },
                    { "BND", true, (byte)2, "Brunei Dollar" },
                    { "BOB", true, (byte)2, "Boliviano" },
                    { "BRL", true, (byte)2, "Brazilian Real" },
                    { "BSD", true, (byte)2, "Bahamian Dollar" },
                    { "BTN", true, (byte)2, "Ngultrum" },
                    { "BWP", true, (byte)2, "Pula" },
                    { "BYN", true, (byte)2, "Belarusian Ruble" },
                    { "BZD", true, (byte)2, "Belize Dollar" },
                    { "CAD", true, (byte)2, "Canadian Dollar" },
                    { "CDF", true, (byte)2, "Congolese Franc" },
                    { "CHF", true, (byte)2, "Swiss Franc" },
                    { "CLP", true, (byte)0, "Chilean Peso" },
                    { "CNY", true, (byte)2, "Yuan Renminbi" },
                    { "COP", true, (byte)2, "Colombian Peso" },
                    { "CRC", true, (byte)2, "Costa Rican Colon" },
                    { "CUP", true, (byte)2, "Cuban Peso" },
                    { "CVE", true, (byte)2, "Cabo Verde Escudo" },
                    { "CZK", true, (byte)2, "Czech Koruna" },
                    { "DJF", true, (byte)0, "Djibouti Franc" },
                    { "DKK", true, (byte)2, "Danish Krone" },
                    { "DOP", true, (byte)2, "Dominican Peso" },
                    { "DZD", true, (byte)2, "Algerian Dinar" },
                    { "EGP", true, (byte)2, "Egyptian Pound" },
                    { "ERN", true, (byte)2, "Nakfa" },
                    { "ETB", true, (byte)2, "Ethiopian Birr" },
                    { "EUR", true, (byte)2, "Euro" },
                    { "FJD", true, (byte)2, "Fiji Dollar" },
                    { "FKP", true, (byte)2, "Falkland Islands Pound" },
                    { "GBP", true, (byte)2, "Pound Sterling" },
                    { "GEL", true, (byte)2, "Lari" },
                    { "GHS", true, (byte)2, "Ghana Cedi" },
                    { "GIP", true, (byte)2, "Gibraltar Pound" },
                    { "GMD", true, (byte)2, "Dalasi" },
                    { "GNF", true, (byte)0, "Guinean Franc" },
                    { "GTQ", true, (byte)2, "Quetzal" },
                    { "GYD", true, (byte)2, "Guyana Dollar" },
                    { "HKD", true, (byte)2, "Hong Kong Dollar" },
                    { "HNL", true, (byte)2, "Lempira" },
                    { "HTG", true, (byte)2, "Gourde" },
                    { "HUF", true, (byte)2, "Forint" },
                    { "IDR", true, (byte)2, "Rupiah" },
                    { "ILS", true, (byte)2, "New Israeli Sheqel" },
                    { "INR", true, (byte)2, "Indian Rupee" },
                    { "IQD", true, (byte)3, "Iraqi Dinar" },
                    { "IRR", true, (byte)2, "Iranian Rial" },
                    { "ISK", true, (byte)0, "Iceland Krona" },
                    { "JMD", true, (byte)2, "Jamaican Dollar" },
                    { "JOD", true, (byte)3, "Jordanian Dinar" },
                    { "JPY", true, (byte)0, "Yen" },
                    { "KES", true, (byte)2, "Kenyan Shilling" },
                    { "KGS", true, (byte)2, "Som" },
                    { "KHR", true, (byte)2, "Riel" },
                    { "KMF", true, (byte)0, "Comorian Franc" },
                    { "KPW", true, (byte)2, "North Korean Won" },
                    { "KRW", true, (byte)0, "Won" },
                    { "KWD", true, (byte)3, "Kuwaiti Dinar" },
                    { "KYD", true, (byte)2, "Cayman Islands Dollar" },
                    { "KZT", true, (byte)2, "Tenge" },
                    { "LAK", true, (byte)2, "Lao Kip" },
                    { "LBP", true, (byte)2, "Lebanese Pound" },
                    { "LKR", true, (byte)2, "Sri Lanka Rupee" },
                    { "LRD", true, (byte)2, "Liberian Dollar" },
                    { "LSL", true, (byte)2, "Loti" },
                    { "LYD", true, (byte)3, "Libyan Dinar" },
                    { "MAD", true, (byte)2, "Moroccan Dirham" },
                    { "MDL", true, (byte)2, "Moldovan Leu" },
                    { "MGA", true, (byte)2, "Malagasy Ariary" },
                    { "MKD", true, (byte)2, "Denar" },
                    { "MMK", true, (byte)2, "Kyat" },
                    { "MNT", true, (byte)2, "Tugrik" },
                    { "MOP", true, (byte)2, "Pataca" },
                    { "MRU", true, (byte)2, "Ouguiya" },
                    { "MUR", true, (byte)2, "Mauritius Rupee" },
                    { "MVR", true, (byte)2, "Rufiyaa" },
                    { "MWK", true, (byte)2, "Malawi Kwacha" },
                    { "MXN", true, (byte)2, "Mexican Peso" },
                    { "MYR", true, (byte)2, "Malaysian Ringgit" },
                    { "MZN", true, (byte)2, "Mozambique Metical" },
                    { "NAD", true, (byte)2, "Namibia Dollar" },
                    { "NGN", true, (byte)2, "Naira" },
                    { "NIO", true, (byte)2, "Cordoba Oro" },
                    { "NOK", true, (byte)2, "Norwegian Krone" },
                    { "NPR", true, (byte)2, "Nepalese Rupee" },
                    { "NZD", true, (byte)2, "New Zealand Dollar" },
                    { "OMR", true, (byte)3, "Rial Omani" },
                    { "PAB", true, (byte)2, "Balboa" },
                    { "PEN", true, (byte)2, "Sol" },
                    { "PGK", true, (byte)2, "Kina" },
                    { "PHP", true, (byte)2, "Philippine Peso" },
                    { "PKR", true, (byte)2, "Pakistan Rupee" },
                    { "PLN", true, (byte)2, "Zloty" },
                    { "PYG", true, (byte)0, "Guarani" },
                    { "QAR", true, (byte)2, "Qatari Rial" },
                    { "RON", true, (byte)2, "Romanian Leu" },
                    { "RSD", true, (byte)2, "Serbian Dinar" },
                    { "RUB", true, (byte)2, "Russian Ruble" },
                    { "RWF", true, (byte)0, "Rwanda Franc" },
                    { "SAR", true, (byte)2, "Saudi Riyal" },
                    { "SBD", true, (byte)2, "Solomon Islands Dollar" },
                    { "SCR", true, (byte)2, "Seychelles Rupee" },
                    { "SDG", true, (byte)2, "Sudanese Pound" },
                    { "SEK", true, (byte)2, "Swedish Krona" },
                    { "SGD", true, (byte)2, "Singapore Dollar" },
                    { "SHP", true, (byte)2, "Saint Helena Pound" },
                    { "SLE", true, (byte)2, "Leone" },
                    { "SOS", true, (byte)2, "Somali Shilling" },
                    { "SRD", true, (byte)2, "Surinam Dollar" },
                    { "SSP", true, (byte)2, "South Sudanese Pound" },
                    { "STN", true, (byte)2, "Dobra" },
                    { "SVC", true, (byte)2, "El Salvador Colon" },
                    { "SYP", true, (byte)2, "Syrian Pound" },
                    { "SZL", true, (byte)2, "Lilangeni" },
                    { "THB", true, (byte)2, "Baht" },
                    { "TJS", true, (byte)2, "Somoni" },
                    { "TMT", true, (byte)2, "Turkmenistan New Manat" },
                    { "TND", true, (byte)3, "Tunisian Dinar" },
                    { "TOP", true, (byte)2, "Pa'anga" },
                    { "TRY", true, (byte)2, "Turkish Lira" },
                    { "TTD", true, (byte)2, "Trinidad and Tobago Dollar" },
                    { "TWD", true, (byte)2, "New Taiwan Dollar" },
                    { "TZS", true, (byte)2, "Tanzanian Shilling" },
                    { "UAH", true, (byte)2, "Hryvnia" },
                    { "UGX", true, (byte)0, "Uganda Shilling" },
                    { "USD", true, (byte)2, "US Dollar" },
                    { "UYU", true, (byte)2, "Peso Uruguayo" },
                    { "UZS", true, (byte)2, "Uzbekistan Sum" },
                    { "VED", true, (byte)2, "Bolivar Soberano (Digital)" },
                    { "VES", true, (byte)2, "Bolivar Soberano" },
                    { "VND", true, (byte)0, "Dong" },
                    { "VUV", true, (byte)0, "Vatu" },
                    { "WST", true, (byte)2, "Tala" },
                    { "XAF", true, (byte)0, "CFA Franc BEAC" },
                    { "XCD", true, (byte)2, "East Caribbean Dollar" },
                    { "XCG", true, (byte)2, "Caribbean Guilder" },
                    { "XOF", true, (byte)0, "CFA Franc BCEAO" },
                    { "XPF", true, (byte)0, "CFP Franc" },
                    { "YER", true, (byte)2, "Yemeni Rial" },
                    { "ZAR", true, (byte)2, "Rand" },
                    { "ZMW", true, (byte)2, "Zambian Kwacha" },
                    { "ZWG", true, (byte)2, "Zimbabwe Gold" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiMessages_AiSessionId",
                table: "AiMessages",
                column: "AiSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_AiSessions_UserId",
                table: "AiSessions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                table: "AspNetRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true,
                filter: "[NormalizedName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true,
                filter: "[NormalizedUserName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessProfiles_DefaultCurrency",
                table: "BusinessProfiles",
                column: "DefaultCurrency");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessProfiles_UserId",
                table: "BusinessProfiles",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Clients_Currency",
                table: "Clients",
                column: "Currency");

            migrationBuilder.CreateIndex(
                name: "IX_Clients_UserId_Name",
                table: "Clients",
                columns: new[] { "UserId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLineItems_InvoiceId",
                table: "InvoiceLineItems",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_AiSessionId",
                table: "Invoices",
                column: "AiSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_ClientId",
                table: "Invoices",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_Currency",
                table: "Invoices",
                column: "Currency");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_UserId_ClientId",
                table: "Invoices",
                columns: new[] { "UserId", "ClientId" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_UserId_Currency_IssueDate",
                table: "Invoices",
                columns: new[] { "UserId", "Currency", "IssueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_UserId_InvoiceNumber",
                table: "Invoices",
                columns: new[] { "UserId", "InvoiceNumber" },
                unique: true,
                filter: "[InvoiceNumber] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_UserId_Status_DueDate",
                table: "Invoices",
                columns: new[] { "UserId", "Status", "DueDate" });

            // Stored procedures (Database-Design.md §4).
            foreach (var procedure in Procedures)
            {
                migrationBuilder.Sql(StoredProcedureScripts.Read(procedure + ".sql"));
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var procedure in Procedures)
            {
                migrationBuilder.Sql($"DROP PROCEDURE IF EXISTS dbo.{procedure};");
            }

            migrationBuilder.DropTable(
                name: "AiMessages");

            migrationBuilder.DropTable(
                name: "AiUsage");

            migrationBuilder.DropTable(
                name: "AspNetRoleClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins");

            migrationBuilder.DropTable(
                name: "AspNetUserRoles");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens");

            migrationBuilder.DropTable(
                name: "BusinessProfiles");

            migrationBuilder.DropTable(
                name: "InvoiceLineItems");

            migrationBuilder.DropTable(
                name: "InvoiceNumberSequences");

            migrationBuilder.DropTable(
                name: "AspNetRoles");

            migrationBuilder.DropTable(
                name: "Invoices");

            migrationBuilder.DropTable(
                name: "AiSessions");

            migrationBuilder.DropTable(
                name: "Clients");

            migrationBuilder.DropTable(
                name: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "Currencies");
        }
    }
}
