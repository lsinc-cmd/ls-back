using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LsBack.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AddAuthConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "status",
                table: "email_verification_codes",
                type: "text",
                nullable: false,
                defaultValue: "active",
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<int>(
                name: "attempts",
                table: "email_verification_codes",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddCheckConstraint(
                name: "ck_evc_status",
                table: "email_verification_codes",
                sql: "status IN ('active','used','superseded')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_evc_status",
                table: "email_verification_codes");

            migrationBuilder.AlterColumn<string>(
                name: "status",
                table: "email_verification_codes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text",
                oldDefaultValue: "active");

            migrationBuilder.AlterColumn<int>(
                name: "attempts",
                table: "email_verification_codes",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldDefaultValue: 0);
        }
    }
}
