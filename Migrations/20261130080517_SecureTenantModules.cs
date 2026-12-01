using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DevTaskHubBackend.Migrations
{
    /// <inheritdoc />
    public partial class SecureTenantModules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SalarySlips_EmployeeSalaryStructures_CompanyId_EmployeeSalar~",
                table: "SalarySlips");

            migrationBuilder.DropIndex(
                name: "IX_SalarySlips_CompanyId_EmployeeSalaryStructureId",
                table: "SalarySlips");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_EmployeeSalaryStructures_CompanyId_EmployeeSalaryStructureId",
                table: "EmployeeSalaryStructures");

            // The replacement index must support the existing employee foreign key before dropping its old index.
            migrationBuilder.AddUniqueConstraint(
                name: "AK_EmployeeSalaryStructures_CompanyId_UserId_EmployeeSalaryStru~",
                table: "EmployeeSalaryStructures",
                columns: new[] { "CompanyId", "UserId", "EmployeeSalaryStructureId" });

            migrationBuilder.DropIndex(
                name: "IX_EmployeeSalaryStructures_CompanyId_UserId",
                table: "EmployeeSalaryStructures");

            migrationBuilder.CreateTable(
                name: "SupportTicketComments",
                columns: table => new
                {
                    SupportTicketCommentId = table.Column<Guid>(type: "char(36)", nullable: false),
                    CompanyId = table.Column<Guid>(type: "char(36)", nullable: false),
                    SupportTicketId = table.Column<Guid>(type: "char(36)", nullable: false),
                    AuthorUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Text = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP(6)")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportTicketComments", x => x.SupportTicketCommentId);
                    table.ForeignKey(
                        name: "FK_SupportTicketComments_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "CompanyId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupportTicketComments_SupportTickets_CompanyId_SupportTicket~",
                        columns: x => new { x.CompanyId, x.SupportTicketId },
                        principalTable: "SupportTickets",
                        principalColumns: new[] { "CompanyId", "SupportTicketId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SupportTicketComments_Users_CompanyId_AuthorUserId",
                        columns: x => new { x.CompanyId, x.AuthorUserId },
                        principalTable: "Users",
                        principalColumns: new[] { "CompanyId", "UserID" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SalarySlips_CompanyId_UserId_EmployeeSalaryStructureId",
                table: "SalarySlips",
                columns: new[] { "CompanyId", "UserId", "EmployeeSalaryStructureId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupportTicketComments_CompanyId",
                table: "SupportTicketComments",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportTicketComments_CompanyId_AuthorUserId",
                table: "SupportTicketComments",
                columns: new[] { "CompanyId", "AuthorUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupportTicketComments_CompanyId_SupportTicketId_CreatedAt",
                table: "SupportTicketComments",
                columns: new[] { "CompanyId", "SupportTicketId", "CreatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_SalarySlips_EmployeeSalaryStructures_CompanyId_UserId_Employ~",
                table: "SalarySlips",
                columns: new[] { "CompanyId", "UserId", "EmployeeSalaryStructureId" },
                principalTable: "EmployeeSalaryStructures",
                principalColumns: new[] { "CompanyId", "UserId", "EmployeeSalaryStructureId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SalarySlips_EmployeeSalaryStructures_CompanyId_UserId_Employ~",
                table: "SalarySlips");

            migrationBuilder.DropTable(
                name: "SupportTicketComments");

            migrationBuilder.DropIndex(
                name: "IX_SalarySlips_CompanyId_UserId_EmployeeSalaryStructureId",
                table: "SalarySlips");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSalaryStructures_CompanyId_UserId",
                table: "EmployeeSalaryStructures",
                columns: new[] { "CompanyId", "UserId" });

            migrationBuilder.DropUniqueConstraint(
                name: "AK_EmployeeSalaryStructures_CompanyId_UserId_EmployeeSalaryStru~",
                table: "EmployeeSalaryStructures");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_EmployeeSalaryStructures_CompanyId_EmployeeSalaryStructureId",
                table: "EmployeeSalaryStructures",
                columns: new[] { "CompanyId", "EmployeeSalaryStructureId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalarySlips_CompanyId_EmployeeSalaryStructureId",
                table: "SalarySlips",
                columns: new[] { "CompanyId", "EmployeeSalaryStructureId" });

            migrationBuilder.AddForeignKey(
                name: "FK_SalarySlips_EmployeeSalaryStructures_CompanyId_EmployeeSalar~",
                table: "SalarySlips",
                columns: new[] { "CompanyId", "EmployeeSalaryStructureId" },
                principalTable: "EmployeeSalaryStructures",
                principalColumns: new[] { "CompanyId", "EmployeeSalaryStructureId" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
