using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GWTP.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Add_State_AuthFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "MustChangePassword",
                table: "States",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "OnboardingToken",
                table: "States",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PasswordHash",
                table: "States",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MustChangePassword",
                table: "States");

            migrationBuilder.DropColumn(
                name: "OnboardingToken",
                table: "States");

            migrationBuilder.DropColumn(
                name: "PasswordHash",
                table: "States");
        }
    }
}
