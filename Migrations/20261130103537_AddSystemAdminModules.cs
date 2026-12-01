using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DevTaskHubBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemAdminModules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Subscriptions",
                columns: table => new
                {
                    SubscriptionId = table.Column<Guid>(type: "char(36)", nullable: false),
                    CompanyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "utf8mb4_unicode_ci"),
                    PlanName = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    EmployeeLimit = table.Column<int>(type: "int", nullable: false),
                    StartsOn = table.Column<DateTime>(type: "date", nullable: false),
                    EndsOn = table.Column<DateTime>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    CreatedByPlatformAdminId = table.Column<Guid>(type: "char(36)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false, defaultValueSql: "(UTC_TIMESTAMP(6))"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Subscriptions", x => x.SubscriptionId);
                    table.CheckConstraint("CK_Subscriptions_Status", "`Status` IN ('Active', 'Expired', 'Cancelled')");
                    table.ForeignKey(
                        name: "FK_Subscriptions_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "CompanyId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Subscriptions_PlatformAdmins_CreatedByPlatformAdminId",
                        column: x => x.CreatedByPlatformAdminId,
                        principalTable: "PlatformAdmins",
                        principalColumn: "PlatformAdminId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SystemAdminProfiles",
                columns: table => new
                {
                    SystemAdminProfileId = table.Column<Guid>(type: "char(36)", nullable: false),
                    PlatformAdminId = table.Column<Guid>(type: "char(36)", nullable: false),
                    PhoneNumber = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true),
                    Designation = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true),
                    Address = table.Column<string>(type: "varchar(250)", maxLength: 250, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false, defaultValueSql: "(UTC_TIMESTAMP(6))"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemAdminProfiles", x => x.SystemAdminProfileId);
                    table.ForeignKey(
                        name: "FK_SystemAdminProfiles_PlatformAdmins_PlatformAdminId",
                        column: x => x.PlatformAdminId,
                        principalTable: "PlatformAdmins",
                        principalColumn: "PlatformAdminId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                columns: table => new
                {
                    SystemSettingId = table.Column<Guid>(type: "char(36)", nullable: false),
                    PlatformName = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                    SupportEmail = table.Column<string>(type: "varchar(254)", maxLength: 254, nullable: false),
                    SupportPhone = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true),
                    Currency = table.Column<string>(type: "varchar(3)", maxLength: 3, nullable: false),
                    TrialDays = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false, defaultValueSql: "(UTC_TIMESTAMP(6))"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    UpdatedByPlatformAdminId = table.Column<Guid>(type: "char(36)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettings", x => x.SystemSettingId);
                    table.ForeignKey(
                        name: "FK_SystemSettings_PlatformAdmins_UpdatedByPlatformAdminId",
                        column: x => x.UpdatedByPlatformAdminId,
                        principalTable: "PlatformAdmins",
                        principalColumn: "PlatformAdminId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.InsertData(
                table: "SystemSettings",
                columns: new[] { "SystemSettingId", "CreatedAt", "Currency", "PlatformName", "SupportEmail", "SupportPhone", "TrialDays", "UpdatedAt", "UpdatedByPlatformAdminId" },
                values: new object[] { new Guid("01a22bde-5e77-7000-8000-000000000001"), new DateTime(2026, 11, 30, 0, 0, 0, 0, DateTimeKind.Utc), "INR", "DevTaskHub", "support@devtaskhub.example", null, 14, null, null });

            migrationBuilder.CreateIndex(
                name: "IX_Subscriptions_Company_Status",
                table: "Subscriptions",
                columns: new[] { "CompanyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Subscriptions_CreatedByPlatformAdminId",
                table: "Subscriptions",
                column: "CreatedByPlatformAdminId");

            migrationBuilder.CreateIndex(
                name: "UX_SystemAdminProfiles_PlatformAdminId",
                table: "SystemAdminProfiles",
                column: "PlatformAdminId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SystemSettings_UpdatedByPlatformAdminId",
                table: "SystemSettings",
                column: "UpdatedByPlatformAdminId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Subscriptions");

            migrationBuilder.DropTable(
                name: "SystemAdminProfiles");

            migrationBuilder.DropTable(
                name: "SystemSettings");
        }
    }
}
