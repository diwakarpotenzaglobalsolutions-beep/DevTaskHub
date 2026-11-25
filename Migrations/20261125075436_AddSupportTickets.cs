using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DevTaskHubBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddSupportTickets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SupportTickets",
                columns: table => new
                {
                    SupportTicketId = table.Column<Guid>(type: "char(36)", nullable: false),
                    RaisedByUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    IssueType = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "Open"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP(6)")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportTickets", x => x.SupportTicketId);
                    table.CheckConstraint("CK_SupportTickets_IssueType", "`IssueType` IN ('CheckIn', 'CheckOut', 'SystemIssue', 'SalarySlip', 'Other')");
                    table.CheckConstraint("CK_SupportTickets_Status", "`Status` IN ('Open', 'Closed')");
                    table.ForeignKey(
                        name: "FK_SupportTickets_Users_RaisedByUserId",
                        column: x => x.RaisedByUserId,
                        principalTable: "Users",
                        principalColumn: "UserID",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SupportTicketRecipients",
                columns: table => new
                {
                    SupportTicketRecipientId = table.Column<Guid>(type: "char(36)", nullable: false),
                    SupportTicketId = table.Column<Guid>(type: "char(36)", nullable: false),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportTicketRecipients", x => x.SupportTicketRecipientId);
                    table.ForeignKey(
                        name: "FK_SupportTicketRecipients_SupportTickets_SupportTicketId",
                        column: x => x.SupportTicketId,
                        principalTable: "SupportTickets",
                        principalColumn: "SupportTicketId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SupportTicketRecipients_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserID",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SupportTicketRecipients_User",
                table: "SupportTicketRecipients",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_SupportTicketRecipients_Ticket_User",
                table: "SupportTicketRecipients",
                columns: new[] { "SupportTicketId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupportTickets_RaisedBy_Created",
                table: "SupportTickets",
                columns: new[] { "RaisedByUserId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupportTicketRecipients");

            migrationBuilder.DropTable(
                name: "SupportTickets");
        }
    }
}
