using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptToInvoice.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UniqueClientName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Clients_UserId_Name",
                table: "Clients");

            migrationBuilder.CreateIndex(
                name: "IX_Clients_UserId_Name",
                table: "Clients",
                columns: new[] { "UserId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Clients_UserId_Name",
                table: "Clients");

            migrationBuilder.CreateIndex(
                name: "IX_Clients_UserId_Name",
                table: "Clients",
                columns: new[] { "UserId", "Name" });
        }
    }
}
