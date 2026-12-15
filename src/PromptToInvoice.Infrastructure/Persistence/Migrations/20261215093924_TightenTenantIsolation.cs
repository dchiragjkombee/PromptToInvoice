using Microsoft.EntityFrameworkCore.Migrations;
using PromptToInvoice.Infrastructure.Persistence.StoredProcedures;

#nullable disable

namespace PromptToInvoice.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TightenTenantIsolation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AiMessages_AiSessions_AiSessionId",
                table: "AiMessages");

            migrationBuilder.DropForeignKey(
                name: "FK_InvoiceLineItems_Invoices_InvoiceId",
                table: "InvoiceLineItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_Clients_ClientId",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_ClientId",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_InvoiceLineItems_InvoiceId",
                table: "InvoiceLineItems");

            migrationBuilder.DropIndex(
                name: "IX_AiSessions_UserId",
                table: "AiSessions");

            migrationBuilder.DropIndex(
                name: "IX_AiMessages_AiSessionId",
                table: "AiMessages");

            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "InvoiceLineItems",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "AiMessages",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: false,
                defaultValue: "");

            // Existing rows get the owner of their parent, before the foreign keys below check it.
            migrationBuilder.Sql("EXEC(N'UPDATE l SET UserId = i.UserId FROM dbo.InvoiceLineItems AS l INNER JOIN dbo.Invoices AS i ON i.Id = l.InvoiceId;');");
            migrationBuilder.Sql("EXEC(N'UPDATE m SET UserId = s.UserId FROM dbo.AiMessages AS m INNER JOIN dbo.AiSessions AS s ON s.Id = m.AiSessionId;');");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Invoices_UserId_Id",
                table: "Invoices",
                columns: new[] { "UserId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Clients_UserId_Id",
                table: "Clients",
                columns: new[] { "UserId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_AiSessions_UserId_Id",
                table: "AiSessions",
                columns: new[] { "UserId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLineItems_UserId_InvoiceId",
                table: "InvoiceLineItems",
                columns: new[] { "UserId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_AiMessages_UserId_AiSessionId",
                table: "AiMessages",
                columns: new[] { "UserId", "AiSessionId" });

            migrationBuilder.AddForeignKey(
                name: "FK_AiMessages_AiSessions_UserId_AiSessionId",
                table: "AiMessages",
                columns: new[] { "UserId", "AiSessionId" },
                principalTable: "AiSessions",
                principalColumns: new[] { "UserId", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AiMessages_AspNetUsers_UserId",
                table: "AiMessages",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_InvoiceLineItems_AspNetUsers_UserId",
                table: "InvoiceLineItems",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_InvoiceLineItems_Invoices_UserId_InvoiceId",
                table: "InvoiceLineItems",
                columns: new[] { "UserId", "InvoiceId" },
                principalTable: "Invoices",
                principalColumns: new[] { "UserId", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_Clients_UserId_ClientId",
                table: "Invoices",
                columns: new[] { "UserId", "ClientId" },
                principalTable: "Clients",
                principalColumns: new[] { "UserId", "Id" });

            migrationBuilder.Sql(StoredProcedureScripts.Read("usp_InvoiceNumber_Next.v2.sql"));
            migrationBuilder.Sql(StoredProcedureScripts.Read("usp_Invoice_Search.v2.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(StoredProcedureScripts.Read("usp_InvoiceNumber_Next.sql"));
            migrationBuilder.Sql(StoredProcedureScripts.Read("usp_Invoice_Search.sql"));

            migrationBuilder.DropForeignKey(
                name: "FK_AiMessages_AiSessions_UserId_AiSessionId",
                table: "AiMessages");

            migrationBuilder.DropForeignKey(
                name: "FK_AiMessages_AspNetUsers_UserId",
                table: "AiMessages");

            migrationBuilder.DropForeignKey(
                name: "FK_InvoiceLineItems_AspNetUsers_UserId",
                table: "InvoiceLineItems");

            migrationBuilder.DropForeignKey(
                name: "FK_InvoiceLineItems_Invoices_UserId_InvoiceId",
                table: "InvoiceLineItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_Clients_UserId_ClientId",
                table: "Invoices");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Invoices_UserId_Id",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_InvoiceLineItems_UserId_InvoiceId",
                table: "InvoiceLineItems");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Clients_UserId_Id",
                table: "Clients");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_AiSessions_UserId_Id",
                table: "AiSessions");

            migrationBuilder.DropIndex(
                name: "IX_AiMessages_UserId_AiSessionId",
                table: "AiMessages");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "InvoiceLineItems");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "AiMessages");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_ClientId",
                table: "Invoices",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLineItems_InvoiceId",
                table: "InvoiceLineItems",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_AiSessions_UserId",
                table: "AiSessions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AiMessages_AiSessionId",
                table: "AiMessages",
                column: "AiSessionId");

            migrationBuilder.AddForeignKey(
                name: "FK_AiMessages_AiSessions_AiSessionId",
                table: "AiMessages",
                column: "AiSessionId",
                principalTable: "AiSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_InvoiceLineItems_Invoices_InvoiceId",
                table: "InvoiceLineItems",
                column: "InvoiceId",
                principalTable: "Invoices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_Clients_ClientId",
                table: "Invoices",
                column: "ClientId",
                principalTable: "Clients",
                principalColumn: "Id");
        }
    }
}
