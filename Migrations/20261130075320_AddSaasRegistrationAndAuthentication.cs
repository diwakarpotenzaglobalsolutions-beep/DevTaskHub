using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DevTaskHubBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddSaasRegistrationAndAuthentication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "LastTotpStep",
                table: "Users",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LoginChallengeExpiresAt",
                table: "Users",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LoginChallengeHash",
                table: "Users",
                type: "varchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "RefreshCompanyVersion",
                table: "Users",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "LastTotpStep",
                table: "PlatformAdmins",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NextMfaAttemptAt",
                table: "PlatformAdmins",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TotpSecretProtected",
                table: "PlatformAdmins",
                type: "varchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "AuthVersion",
                table: "Companies",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<DateTime>(
                name: "EmailVerifiedAt",
                table: "Companies",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerificationExpiresAt",
                table: "Companies",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerificationSentAt",
                table: "Companies",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerificationTokenHash",
                table: "Companies",
                type: "varchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Companies",
                keyColumn: "CompanyId",
                keyValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"),
                columns: new[] { "AuthVersion", "EmailVerifiedAt", "VerificationExpiresAt", "VerificationSentAt", "VerificationTokenHash" },
                values: new object[] { 0L, new DateTime(2026, 11, 30, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null });
            // Existing clients can still present their original token after deployment.
            migrationBuilder.Sql("UPDATE `Users` SET `RefreshToken` = UPPER(SHA2(`RefreshToken`, 256)) WHERE `RefreshToken` <> ''");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The previous implementation cannot validate hashed refresh tokens.
            migrationBuilder.Sql("UPDATE `Users` SET `RefreshToken` = '' WHERE `RefreshToken` <> ''");

            migrationBuilder.DropColumn(
                name: "LastTotpStep",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "LoginChallengeExpiresAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "LoginChallengeHash",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "RefreshCompanyVersion",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "LastTotpStep",
                table: "PlatformAdmins");

            migrationBuilder.DropColumn(
                name: "NextMfaAttemptAt",
                table: "PlatformAdmins");

            migrationBuilder.DropColumn(
                name: "TotpSecretProtected",
                table: "PlatformAdmins");

            migrationBuilder.DropColumn(
                name: "AuthVersion",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "EmailVerifiedAt",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "VerificationExpiresAt",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "VerificationSentAt",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "VerificationTokenHash",
                table: "Companies");
        }
    }
}
