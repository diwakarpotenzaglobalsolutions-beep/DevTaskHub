using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DevTaskHubBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyColors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PrimaryColor",
                table: "Companies",
                type: "varchar(7)",
                maxLength: 7,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SecondaryColor",
                table: "Companies",
                type: "varchar(7)",
                maxLength: 7,
                nullable: false,
                defaultValue: "");

            migrationBuilder.UpdateData(
                table: "Companies",
                keyColumn: "CompanyId",
                keyValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"),
                columns: new[] { "PrimaryColor", "SecondaryColor" },
                values: new object[] { "#0F766E", "#FB7185" });

            migrationBuilder.Sql("""
                UPDATE `Companies`
                SET `PrimaryColor` = ELT(MOD(CONV(SUBSTRING(REPLACE(`CompanyId`, '-', ''), 1, 2), 16, 10), 8) + 1,
                        '#1D4ED8', '#0F766E', '#7C3AED', '#BE123C', '#1E3A8A', '#065F46', '#6D28D9', '#9A3412'),
                    `SecondaryColor` = ELT(MOD(CONV(SUBSTRING(REPLACE(`CompanyId`, '-', ''), 1, 2), 16, 10), 8) + 1,
                        '#F59E0B', '#FB7185', '#14B8A6', '#0284C7', '#F97316', '#EAB308', '#22C55E', '#38BDF8');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PrimaryColor",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "SecondaryColor",
                table: "Companies");
        }
    }
}
