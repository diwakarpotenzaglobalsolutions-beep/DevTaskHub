using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DevTaskHubBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // MySQL requires matching collations on both sides of each foreign key.
            migrationBuilder.AlterColumn<Guid>(
                name: "CompanyId",
                table: "Companies",
                type: "char(36)",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "char(36)");

            migrationBuilder.InsertData(
                table: "Companies",
                columns: new[] { "CompanyId", "CompanyCode", "CompanyName", "CreatedAt", "Email", "IsActive", "PhoneNumber", "UpdatedAt" },
                values: new object[] { new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"), "LEGACY-01A22B59-A1AB-79A9-8169-B1DC851FE1A6", "Legacy Company", new DateTime(2026, 11, 30, 0, 0, 0, 0, DateTimeKind.Utc), "legacy-company@example.invalid", true, null, null });

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Users",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Tasks",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "TaskComments",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SupportTickets",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SupportTicketRecipients",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SalarySlips",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SalarySlipItems",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Projects",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "ProjectMembers",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "LeaveTypes",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "LeaveRequests",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "EmployeeSalaryStructures",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "EmployeeLeaveBalances",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Attendances",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "ActivityLogs",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.CreateIndex(
                name: "IX_Users_CompanyId",
                table: "Users",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_CompanyId",
                table: "Tasks",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskComments_CompanyId",
                table: "TaskComments",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportTickets_CompanyId",
                table: "SupportTickets",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportTicketRecipients_CompanyId",
                table: "SupportTicketRecipients",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_SalarySlips_CompanyId",
                table: "SalarySlips",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_SalarySlipItems_CompanyId",
                table: "SalarySlipItems",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Projects_CompanyId",
                table: "Projects",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMembers_CompanyId",
                table: "ProjectMembers",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveTypes_CompanyId",
                table: "LeaveTypes",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_CompanyId",
                table: "LeaveRequests",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSalaryStructures_CompanyId",
                table: "EmployeeSalaryStructures",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeLeaveBalances_CompanyId",
                table: "EmployeeLeaveBalances",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Attendances_CompanyId",
                table: "Attendances",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_ActivityLogs_CompanyId",
                table: "ActivityLogs",
                column: "CompanyId");

            migrationBuilder.AddForeignKey(
                name: "FK_ActivityLogs_Companies_CompanyId",
                table: "ActivityLogs",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Attendances_Companies_CompanyId",
                table: "Attendances",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeLeaveBalances_Companies_CompanyId",
                table: "EmployeeLeaveBalances",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeSalaryStructures_Companies_CompanyId",
                table: "EmployeeSalaryStructures",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeaveRequests_Companies_CompanyId",
                table: "LeaveRequests",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeaveTypes_Companies_CompanyId",
                table: "LeaveTypes",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectMembers_Companies_CompanyId",
                table: "ProjectMembers",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Projects_Companies_CompanyId",
                table: "Projects",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalarySlipItems_Companies_CompanyId",
                table: "SalarySlipItems",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalarySlips_Companies_CompanyId",
                table: "SalarySlips",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupportTicketRecipients_Companies_CompanyId",
                table: "SupportTicketRecipients",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupportTickets_Companies_CompanyId",
                table: "SupportTickets",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TaskComments_Companies_CompanyId",
                table: "TaskComments",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Companies_CompanyId",
                table: "Tasks",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Companies_CompanyId",
                table: "Users",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "CompanyId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ActivityLogs_Companies_CompanyId",
                table: "ActivityLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_Attendances_Companies_CompanyId",
                table: "Attendances");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeLeaveBalances_Companies_CompanyId",
                table: "EmployeeLeaveBalances");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeSalaryStructures_Companies_CompanyId",
                table: "EmployeeSalaryStructures");

            migrationBuilder.DropForeignKey(
                name: "FK_LeaveRequests_Companies_CompanyId",
                table: "LeaveRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_LeaveTypes_Companies_CompanyId",
                table: "LeaveTypes");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectMembers_Companies_CompanyId",
                table: "ProjectMembers");

            migrationBuilder.DropForeignKey(
                name: "FK_Projects_Companies_CompanyId",
                table: "Projects");

            migrationBuilder.DropForeignKey(
                name: "FK_SalarySlipItems_Companies_CompanyId",
                table: "SalarySlipItems");

            migrationBuilder.DropForeignKey(
                name: "FK_SalarySlips_Companies_CompanyId",
                table: "SalarySlips");

            migrationBuilder.DropForeignKey(
                name: "FK_SupportTicketRecipients_Companies_CompanyId",
                table: "SupportTicketRecipients");

            migrationBuilder.DropForeignKey(
                name: "FK_SupportTickets_Companies_CompanyId",
                table: "SupportTickets");

            migrationBuilder.DropForeignKey(
                name: "FK_TaskComments_Companies_CompanyId",
                table: "TaskComments");

            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Companies_CompanyId",
                table: "Tasks");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Companies_CompanyId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_CompanyId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_CompanyId",
                table: "Tasks");

            migrationBuilder.DropIndex(
                name: "IX_TaskComments_CompanyId",
                table: "TaskComments");

            migrationBuilder.DropIndex(
                name: "IX_SupportTickets_CompanyId",
                table: "SupportTickets");

            migrationBuilder.DropIndex(
                name: "IX_SupportTicketRecipients_CompanyId",
                table: "SupportTicketRecipients");

            migrationBuilder.DropIndex(
                name: "IX_SalarySlips_CompanyId",
                table: "SalarySlips");

            migrationBuilder.DropIndex(
                name: "IX_SalarySlipItems_CompanyId",
                table: "SalarySlipItems");

            migrationBuilder.DropIndex(
                name: "IX_Projects_CompanyId",
                table: "Projects");

            migrationBuilder.DropIndex(
                name: "IX_ProjectMembers_CompanyId",
                table: "ProjectMembers");

            migrationBuilder.DropIndex(
                name: "IX_LeaveTypes_CompanyId",
                table: "LeaveTypes");

            migrationBuilder.DropIndex(
                name: "IX_LeaveRequests_CompanyId",
                table: "LeaveRequests");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeSalaryStructures_CompanyId",
                table: "EmployeeSalaryStructures");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeLeaveBalances_CompanyId",
                table: "EmployeeLeaveBalances");

            migrationBuilder.DropIndex(
                name: "IX_Attendances_CompanyId",
                table: "Attendances");

            migrationBuilder.DropIndex(
                name: "IX_ActivityLogs_CompanyId",
                table: "ActivityLogs");

            migrationBuilder.DeleteData(
                table: "Companies",
                keyColumn: "CompanyId",
                keyValue: new Guid("01a22b59-a1ab-79a9-8169-b1dc851fe1a6"));

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "TaskComments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SupportTickets");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SupportTicketRecipients");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SalarySlips");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SalarySlipItems");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "ProjectMembers");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "LeaveTypes");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "LeaveRequests");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "EmployeeSalaryStructures");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "EmployeeLeaveBalances");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Attendances");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "ActivityLogs");

            migrationBuilder.AlterColumn<Guid>(
                name: "CompanyId",
                table: "Companies",
                type: "char(36)",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "char(36)");
        }
    }
}
