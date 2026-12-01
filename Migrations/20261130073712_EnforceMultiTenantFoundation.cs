using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DevTaskHubBackend.Migrations
{
    /// <inheritdoc />
    public partial class EnforceMultiTenantFoundation : Migration
    {
        private static readonly string[] CompanyOwnedTables =
        [
            "ActivityLogs",
            "Attendances",
            "EmployeeLeaveBalances",
            "EmployeeSalaryStructures",
            "LeaveRequests",
            "LeaveTypes",
            "ProjectMembers",
            "Projects",
            "SalarySlipItems",
            "SalarySlips",
            "SupportTicketRecipients",
            "SupportTickets",
            "TaskComments",
            "Tasks",
            "Users",
        ];

        // MySQL 9.7's SQL-layer FK checks can skip another relationship when a nullable
        // composite FK is null. Guard tenant references on tables with that combination.
        private static readonly (string Table, (string ForeignKey, string Parent, string ParentKey)[] References)[]
            GuardedReferences =
        [
            ("ActivityLogs",
            [
                ("ProjectId", "Projects", "ProjectId"),
                ("TaskId", "Tasks", "TaskId"),
                ("UserId", "Users", "UserID"),
                ("TargetUserId", "Users", "UserID")
            ]),
            ("LeaveRequests",
            [
                ("UserId", "Users", "UserID"),
                ("LeaveTypeId", "LeaveTypes", "LeaveTypeId"),
                ("ReviewedByUserId", "Users", "UserID")
            ]),
            ("Tasks",
            [
                ("ProjectId", "Projects", "ProjectId"),
                ("AssignedToUserId", "Users", "UserID"),
                ("CreatedByUserId", "Users", "UserID")
            ]),
            ("Users", [("ManagerId", "Users", "UserID")])
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ActivityLogs_Projects_ProjectId",
                table: "ActivityLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_ActivityLogs_Users_TargetUserId",
                table: "ActivityLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_ActivityLogs_Users_UserId",
                table: "ActivityLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_Attendances_Users_UserId",
                table: "Attendances");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeLeaveBalances_LeaveTypes_LeaveTypeId",
                table: "EmployeeLeaveBalances");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeLeaveBalances_Users_UserId",
                table: "EmployeeLeaveBalances");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeSalaryStructures_Users_UserId",
                table: "EmployeeSalaryStructures");

            migrationBuilder.DropForeignKey(
                name: "FK_LeaveRequests_LeaveTypes_LeaveTypeId",
                table: "LeaveRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_LeaveRequests_Users_ReviewedByUserId",
                table: "LeaveRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_LeaveRequests_Users_UserId",
                table: "LeaveRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectMembers_Projects_ProjectId",
                table: "ProjectMembers");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectMembers_Users_UserId",
                table: "ProjectMembers");

            migrationBuilder.DropForeignKey(
                name: "FK_Projects_Users_AssignedToUserId",
                table: "Projects");

            migrationBuilder.DropForeignKey(
                name: "FK_Projects_Users_CreatedByUserId",
                table: "Projects");

            migrationBuilder.DropForeignKey(
                name: "FK_SalarySlipItems_SalarySlips_SalarySlipId",
                table: "SalarySlipItems");

            migrationBuilder.DropForeignKey(
                name: "FK_SalarySlips_EmployeeSalaryStructures_EmployeeSalaryStructure~",
                table: "SalarySlips");

            migrationBuilder.DropForeignKey(
                name: "FK_SalarySlips_Users_UserId",
                table: "SalarySlips");

            migrationBuilder.DropForeignKey(
                name: "FK_SupportTicketRecipients_SupportTickets_SupportTicketId",
                table: "SupportTicketRecipients");

            migrationBuilder.DropForeignKey(
                name: "FK_SupportTicketRecipients_Users_UserId",
                table: "SupportTicketRecipients");

            migrationBuilder.DropForeignKey(
                name: "FK_SupportTickets_Users_RaisedByUserId",
                table: "SupportTickets");

            migrationBuilder.DropForeignKey(
                name: "FK_TaskComments_Tasks_TaskId",
                table: "TaskComments");

            migrationBuilder.DropForeignKey(
                name: "FK_TaskComments_Users_UserId",
                table: "TaskComments");

            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Projects_ProjectId",
                table: "Tasks");

            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Users_AssignedToUserId",
                table: "Tasks");

            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Users_CreatedByUserId",
                table: "Tasks");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Users_ManagerId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "UX_Users_GitHubId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "UX_Users_GitHubUserName",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "UX_Users_PhoneNumber",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_CreatedByUserId",
                table: "Tasks");

            migrationBuilder.DropIndex(
                name: "UX_Tasks_Project_PullRequest",
                table: "Tasks");

            migrationBuilder.DropIndex(
                name: "UX_SupportTicketRecipients_Ticket_User",
                table: "SupportTicketRecipients");

            migrationBuilder.DropIndex(
                name: "IX_SalarySlips_EmployeeSalaryStructureId",
                table: "SalarySlips");

            migrationBuilder.DropIndex(
                name: "UX_SalarySlips_User_Year_Month",
                table: "SalarySlips");

            migrationBuilder.DropIndex(
                name: "IX_SalarySlipItems_SalarySlipId",
                table: "SalarySlipItems");

            migrationBuilder.DropIndex(
                name: "IX_Projects_AssignedToUserId",
                table: "Projects");

            migrationBuilder.DropIndex(
                name: "UX_Projects_GitHubRepo",
                table: "Projects");

            migrationBuilder.DropIndex(
                name: "UX_ProjectMembers_Project_User",
                table: "ProjectMembers");

            migrationBuilder.DropIndex(
                name: "IX_LeaveRequests_LeaveTypeId",
                table: "LeaveRequests");

            migrationBuilder.DropIndex(
                name: "IX_LeaveRequests_ReviewedByUserId",
                table: "LeaveRequests");

            migrationBuilder.DropIndex(
                name: "IX_LeaveRequests_UserId",
                table: "LeaveRequests");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeLeaveBalances_LeaveTypeId",
                table: "EmployeeLeaveBalances");

            migrationBuilder.DropIndex(
                name: "UX_EmployeeLeaveBalances_User_LeaveType_Year",
                table: "EmployeeLeaveBalances");

            migrationBuilder.DropIndex(
                name: "UX_Attendances_User_Date",
                table: "Attendances");

            // Keep the existing columns and foreign keys while removing the legacy insert defaults.
            foreach (var table in CompanyOwnedTables)
            {
                migrationBuilder.Sql($"ALTER TABLE `{table}` ALTER COLUMN `CompanyId` DROP DEFAULT");
            }

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Users_CompanyId_UserID",
                table: "Users",
                columns: new[] { "CompanyId", "UserID" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Tasks_CompanyId_TaskId",
                table: "Tasks",
                columns: new[] { "CompanyId", "TaskId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_SupportTickets_CompanyId_SupportTicketId",
                table: "SupportTickets",
                columns: new[] { "CompanyId", "SupportTicketId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_SalarySlips_CompanyId_SalarySlipId",
                table: "SalarySlips",
                columns: new[] { "CompanyId", "SalarySlipId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Projects_CompanyId_ProjectId",
                table: "Projects",
                columns: new[] { "CompanyId", "ProjectId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_LeaveTypes_CompanyId_LeaveTypeId",
                table: "LeaveTypes",
                columns: new[] { "CompanyId", "LeaveTypeId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_EmployeeSalaryStructures_CompanyId_EmployeeSalaryStructureId",
                table: "EmployeeSalaryStructures",
                columns: new[] { "CompanyId", "EmployeeSalaryStructureId" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_CompanyId_ManagerId",
                table: "Users",
                columns: new[] { "CompanyId", "ManagerId" });

            migrationBuilder.CreateIndex(
                name: "UX_Users_GitHubId",
                table: "Users",
                columns: new[] { "CompanyId", "GitHubId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Users_GitHubUserName",
                table: "Users",
                columns: new[] { "CompanyId", "GitHubUserName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Users_PhoneNumber",
                table: "Users",
                columns: new[] { "CompanyId", "PhoneNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_CompanyId_AssignedToUserId",
                table: "Tasks",
                columns: new[] { "CompanyId", "AssignedToUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_CompanyId_CreatedByUserId",
                table: "Tasks",
                columns: new[] { "CompanyId", "CreatedByUserId" });

            migrationBuilder.CreateIndex(
                name: "UX_Tasks_Project_PullRequest",
                table: "Tasks",
                columns: new[] { "CompanyId", "ProjectId", "GitHubPRNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaskComments_CompanyId_TaskId",
                table: "TaskComments",
                columns: new[] { "CompanyId", "TaskId" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskComments_CompanyId_UserId",
                table: "TaskComments",
                columns: new[] { "CompanyId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupportTickets_CompanyId_RaisedByUserId",
                table: "SupportTickets",
                columns: new[] { "CompanyId", "RaisedByUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupportTicketRecipients_CompanyId_UserId",
                table: "SupportTicketRecipients",
                columns: new[] { "CompanyId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "UX_SupportTicketRecipients_Ticket_User",
                table: "SupportTicketRecipients",
                columns: new[] { "CompanyId", "SupportTicketId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalarySlips_CompanyId_EmployeeSalaryStructureId",
                table: "SalarySlips",
                columns: new[] { "CompanyId", "EmployeeSalaryStructureId" });

            migrationBuilder.CreateIndex(
                name: "UX_SalarySlips_User_Year_Month",
                table: "SalarySlips",
                columns: new[] { "CompanyId", "UserId", "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalarySlipItems_CompanyId_SalarySlipId",
                table: "SalarySlipItems",
                columns: new[] { "CompanyId", "SalarySlipId" });

            migrationBuilder.CreateIndex(
                name: "IX_Projects_CompanyId_AssignedToUserId",
                table: "Projects",
                columns: new[] { "CompanyId", "AssignedToUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_Projects_CompanyId_CreatedByUserId",
                table: "Projects",
                columns: new[] { "CompanyId", "CreatedByUserId" });

            migrationBuilder.CreateIndex(
                name: "UX_Projects_GitHubRepo",
                table: "Projects",
                columns: new[] { "CompanyId", "GitHubOwner", "GitHubRepoName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMembers_CompanyId_UserId",
                table: "ProjectMembers",
                columns: new[] { "CompanyId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "UX_ProjectMembers_Project_User",
                table: "ProjectMembers",
                columns: new[] { "CompanyId", "ProjectId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_CompanyId_LeaveTypeId",
                table: "LeaveRequests",
                columns: new[] { "CompanyId", "LeaveTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_CompanyId_ReviewedByUserId",
                table: "LeaveRequests",
                columns: new[] { "CompanyId", "ReviewedByUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_CompanyId_UserId",
                table: "LeaveRequests",
                columns: new[] { "CompanyId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSalaryStructures_CompanyId_UserId",
                table: "EmployeeSalaryStructures",
                columns: new[] { "CompanyId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeLeaveBalances_CompanyId_LeaveTypeId",
                table: "EmployeeLeaveBalances",
                columns: new[] { "CompanyId", "LeaveTypeId" });

            migrationBuilder.CreateIndex(
                name: "UX_EmployeeLeaveBalances_User_LeaveType_Year",
                table: "EmployeeLeaveBalances",
                columns: new[] { "CompanyId", "UserId", "LeaveTypeId", "Year" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Attendances_User_Date",
                table: "Attendances",
                columns: new[] { "CompanyId", "UserId", "AttendanceDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ActivityLogs_CompanyId_ProjectId",
                table: "ActivityLogs",
                columns: new[] { "CompanyId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_ActivityLogs_CompanyId_TargetUserId",
                table: "ActivityLogs",
                columns: new[] { "CompanyId", "TargetUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_ActivityLogs_CompanyId_TaskId",
                table: "ActivityLogs",
                columns: new[] { "CompanyId", "TaskId" });

            migrationBuilder.CreateIndex(
                name: "IX_ActivityLogs_CompanyId_UserId",
                table: "ActivityLogs",
                columns: new[] { "CompanyId", "UserId" });

            migrationBuilder.AddForeignKey(
                name: "FK_ActivityLogs_Projects_CompanyId_ProjectId",
                table: "ActivityLogs",
                columns: new[] { "CompanyId", "ProjectId" },
                principalTable: "Projects",
                principalColumns: new[] { "CompanyId", "ProjectId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ActivityLogs_Tasks_CompanyId_TaskId",
                table: "ActivityLogs",
                columns: new[] { "CompanyId", "TaskId" },
                principalTable: "Tasks",
                principalColumns: new[] { "CompanyId", "TaskId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ActivityLogs_Users_CompanyId_TargetUserId",
                table: "ActivityLogs",
                columns: new[] { "CompanyId", "TargetUserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ActivityLogs_Users_CompanyId_UserId",
                table: "ActivityLogs",
                columns: new[] { "CompanyId", "UserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Attendances_Users_CompanyId_UserId",
                table: "Attendances",
                columns: new[] { "CompanyId", "UserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeLeaveBalances_LeaveTypes_CompanyId_LeaveTypeId",
                table: "EmployeeLeaveBalances",
                columns: new[] { "CompanyId", "LeaveTypeId" },
                principalTable: "LeaveTypes",
                principalColumns: new[] { "CompanyId", "LeaveTypeId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeLeaveBalances_Users_CompanyId_UserId",
                table: "EmployeeLeaveBalances",
                columns: new[] { "CompanyId", "UserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeSalaryStructures_Users_CompanyId_UserId",
                table: "EmployeeSalaryStructures",
                columns: new[] { "CompanyId", "UserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeaveRequests_LeaveTypes_CompanyId_LeaveTypeId",
                table: "LeaveRequests",
                columns: new[] { "CompanyId", "LeaveTypeId" },
                principalTable: "LeaveTypes",
                principalColumns: new[] { "CompanyId", "LeaveTypeId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeaveRequests_Users_CompanyId_ReviewedByUserId",
                table: "LeaveRequests",
                columns: new[] { "CompanyId", "ReviewedByUserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeaveRequests_Users_CompanyId_UserId",
                table: "LeaveRequests",
                columns: new[] { "CompanyId", "UserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectMembers_Projects_CompanyId_ProjectId",
                table: "ProjectMembers",
                columns: new[] { "CompanyId", "ProjectId" },
                principalTable: "Projects",
                principalColumns: new[] { "CompanyId", "ProjectId" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectMembers_Users_CompanyId_UserId",
                table: "ProjectMembers",
                columns: new[] { "CompanyId", "UserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Projects_Users_CompanyId_AssignedToUserId",
                table: "Projects",
                columns: new[] { "CompanyId", "AssignedToUserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Projects_Users_CompanyId_CreatedByUserId",
                table: "Projects",
                columns: new[] { "CompanyId", "CreatedByUserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalarySlipItems_SalarySlips_CompanyId_SalarySlipId",
                table: "SalarySlipItems",
                columns: new[] { "CompanyId", "SalarySlipId" },
                principalTable: "SalarySlips",
                principalColumns: new[] { "CompanyId", "SalarySlipId" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SalarySlips_EmployeeSalaryStructures_CompanyId_EmployeeSalar~",
                table: "SalarySlips",
                columns: new[] { "CompanyId", "EmployeeSalaryStructureId" },
                principalTable: "EmployeeSalaryStructures",
                principalColumns: new[] { "CompanyId", "EmployeeSalaryStructureId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalarySlips_Users_CompanyId_UserId",
                table: "SalarySlips",
                columns: new[] { "CompanyId", "UserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupportTicketRecipients_SupportTickets_CompanyId_SupportTick~",
                table: "SupportTicketRecipients",
                columns: new[] { "CompanyId", "SupportTicketId" },
                principalTable: "SupportTickets",
                principalColumns: new[] { "CompanyId", "SupportTicketId" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SupportTicketRecipients_Users_CompanyId_UserId",
                table: "SupportTicketRecipients",
                columns: new[] { "CompanyId", "UserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupportTickets_Users_CompanyId_RaisedByUserId",
                table: "SupportTickets",
                columns: new[] { "CompanyId", "RaisedByUserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TaskComments_Tasks_CompanyId_TaskId",
                table: "TaskComments",
                columns: new[] { "CompanyId", "TaskId" },
                principalTable: "Tasks",
                principalColumns: new[] { "CompanyId", "TaskId" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TaskComments_Users_CompanyId_UserId",
                table: "TaskComments",
                columns: new[] { "CompanyId", "UserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Projects_CompanyId_ProjectId",
                table: "Tasks",
                columns: new[] { "CompanyId", "ProjectId" },
                principalTable: "Projects",
                principalColumns: new[] { "CompanyId", "ProjectId" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Users_CompanyId_AssignedToUserId",
                table: "Tasks",
                columns: new[] { "CompanyId", "AssignedToUserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Users_CompanyId_CreatedByUserId",
                table: "Tasks",
                columns: new[] { "CompanyId", "CreatedByUserId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Users_CompanyId_ManagerId",
                table: "Users",
                columns: new[] { "CompanyId", "ManagerId" },
                principalTable: "Users",
                principalColumns: new[] { "CompanyId", "UserID" },
                onDelete: ReferentialAction.Restrict);

            foreach (var (table, references) in GuardedReferences)
            {
                CreateReferenceGuard(migrationBuilder, table, references, "INSERT");
                CreateReferenceGuard(migrationBuilder, table, references, "UPDATE");
            }
        }

        private static void CreateReferenceGuard(MigrationBuilder migrationBuilder, string table,
            (string ForeignKey, string Parent, string ParentKey)[] references, string operation)
        {
            var checks = new System.Text.StringBuilder();
            var companyChanged = operation == "UPDATE" ? "NOT (NEW.`CompanyId` <=> OLD.`CompanyId`) AND " : "";
            checks.AppendLine($"""
                IF {companyChanged}NOT EXISTS (
                    SELECT 1 FROM `Companies` WHERE `CompanyId` = NEW.`CompanyId` FOR SHARE
                ) THEN
                    SIGNAL SQLSTATE '23000' SET MYSQL_ERRNO = 1452, MESSAGE_TEXT = 'Invalid company reference';
                END IF;
                """);

            foreach (var (foreignKey, parent, parentKey) in references)
            {
                var changed = operation == "UPDATE"
                    ? $"(NOT (NEW.`CompanyId` <=> OLD.`CompanyId`) OR NOT (NEW.`{foreignKey}` <=> OLD.`{foreignKey}`)) AND "
                    : "";
                checks.AppendLine($"""
                    IF {changed}NEW.`{foreignKey}` IS NOT NULL AND NOT EXISTS (
                        SELECT 1 FROM `{parent}`
                        WHERE `CompanyId` = NEW.`CompanyId` AND `{parentKey}` = NEW.`{foreignKey}` FOR SHARE
                    ) THEN
                        SIGNAL SQLSTATE '23000' SET MYSQL_ERRNO = 1452, MESSAGE_TEXT = 'Invalid tenant reference: {table}.{foreignKey}';
                    END IF;
                    """);
            }

            migrationBuilder.Sql($"""
                CREATE TRIGGER `TR_{table}_Tenant_{operation}` BEFORE {operation} ON `{table}`
                FOR EACH ROW
                BEGIN
                {checks}END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var (table, _) in GuardedReferences)
            {
                migrationBuilder.Sql($"DROP TRIGGER `TR_{table}_Tenant_INSERT`");
                migrationBuilder.Sql($"DROP TRIGGER `TR_{table}_Tenant_UPDATE`");
            }

            migrationBuilder.DropForeignKey(
                name: "FK_ActivityLogs_Projects_CompanyId_ProjectId",
                table: "ActivityLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_ActivityLogs_Tasks_CompanyId_TaskId",
                table: "ActivityLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_ActivityLogs_Users_CompanyId_TargetUserId",
                table: "ActivityLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_ActivityLogs_Users_CompanyId_UserId",
                table: "ActivityLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_Attendances_Users_CompanyId_UserId",
                table: "Attendances");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeLeaveBalances_LeaveTypes_CompanyId_LeaveTypeId",
                table: "EmployeeLeaveBalances");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeLeaveBalances_Users_CompanyId_UserId",
                table: "EmployeeLeaveBalances");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeSalaryStructures_Users_CompanyId_UserId",
                table: "EmployeeSalaryStructures");

            migrationBuilder.DropForeignKey(
                name: "FK_LeaveRequests_LeaveTypes_CompanyId_LeaveTypeId",
                table: "LeaveRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_LeaveRequests_Users_CompanyId_ReviewedByUserId",
                table: "LeaveRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_LeaveRequests_Users_CompanyId_UserId",
                table: "LeaveRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectMembers_Projects_CompanyId_ProjectId",
                table: "ProjectMembers");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectMembers_Users_CompanyId_UserId",
                table: "ProjectMembers");

            migrationBuilder.DropForeignKey(
                name: "FK_Projects_Users_CompanyId_AssignedToUserId",
                table: "Projects");

            migrationBuilder.DropForeignKey(
                name: "FK_Projects_Users_CompanyId_CreatedByUserId",
                table: "Projects");

            migrationBuilder.DropForeignKey(
                name: "FK_SalarySlipItems_SalarySlips_CompanyId_SalarySlipId",
                table: "SalarySlipItems");

            migrationBuilder.DropForeignKey(
                name: "FK_SalarySlips_EmployeeSalaryStructures_CompanyId_EmployeeSalar~",
                table: "SalarySlips");

            migrationBuilder.DropForeignKey(
                name: "FK_SalarySlips_Users_CompanyId_UserId",
                table: "SalarySlips");

            migrationBuilder.DropForeignKey(
                name: "FK_SupportTicketRecipients_SupportTickets_CompanyId_SupportTick~",
                table: "SupportTicketRecipients");

            migrationBuilder.DropForeignKey(
                name: "FK_SupportTicketRecipients_Users_CompanyId_UserId",
                table: "SupportTicketRecipients");

            migrationBuilder.DropForeignKey(
                name: "FK_SupportTickets_Users_CompanyId_RaisedByUserId",
                table: "SupportTickets");

            migrationBuilder.DropForeignKey(
                name: "FK_TaskComments_Tasks_CompanyId_TaskId",
                table: "TaskComments");

            migrationBuilder.DropForeignKey(
                name: "FK_TaskComments_Users_CompanyId_UserId",
                table: "TaskComments");

            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Projects_CompanyId_ProjectId",
                table: "Tasks");

            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Users_CompanyId_AssignedToUserId",
                table: "Tasks");

            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Users_CompanyId_CreatedByUserId",
                table: "Tasks");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Users_CompanyId_ManagerId",
                table: "Users");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Users_CompanyId_UserID",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_CompanyId_ManagerId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "UX_Users_GitHubId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "UX_Users_GitHubUserName",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "UX_Users_PhoneNumber",
                table: "Users");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Tasks_CompanyId_TaskId",
                table: "Tasks");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_CompanyId_AssignedToUserId",
                table: "Tasks");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_CompanyId_CreatedByUserId",
                table: "Tasks");

            migrationBuilder.DropIndex(
                name: "UX_Tasks_Project_PullRequest",
                table: "Tasks");

            migrationBuilder.DropIndex(
                name: "IX_TaskComments_CompanyId_TaskId",
                table: "TaskComments");

            migrationBuilder.DropIndex(
                name: "IX_TaskComments_CompanyId_UserId",
                table: "TaskComments");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_SupportTickets_CompanyId_SupportTicketId",
                table: "SupportTickets");

            migrationBuilder.DropIndex(
                name: "IX_SupportTickets_CompanyId_RaisedByUserId",
                table: "SupportTickets");

            migrationBuilder.DropIndex(
                name: "IX_SupportTicketRecipients_CompanyId_UserId",
                table: "SupportTicketRecipients");

            migrationBuilder.DropIndex(
                name: "UX_SupportTicketRecipients_Ticket_User",
                table: "SupportTicketRecipients");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_SalarySlips_CompanyId_SalarySlipId",
                table: "SalarySlips");

            migrationBuilder.DropIndex(
                name: "IX_SalarySlips_CompanyId_EmployeeSalaryStructureId",
                table: "SalarySlips");

            migrationBuilder.DropIndex(
                name: "UX_SalarySlips_User_Year_Month",
                table: "SalarySlips");

            migrationBuilder.DropIndex(
                name: "IX_SalarySlipItems_CompanyId_SalarySlipId",
                table: "SalarySlipItems");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Projects_CompanyId_ProjectId",
                table: "Projects");

            migrationBuilder.DropIndex(
                name: "IX_Projects_CompanyId_AssignedToUserId",
                table: "Projects");

            migrationBuilder.DropIndex(
                name: "IX_Projects_CompanyId_CreatedByUserId",
                table: "Projects");

            migrationBuilder.DropIndex(
                name: "UX_Projects_GitHubRepo",
                table: "Projects");

            migrationBuilder.DropIndex(
                name: "IX_ProjectMembers_CompanyId_UserId",
                table: "ProjectMembers");

            migrationBuilder.DropIndex(
                name: "UX_ProjectMembers_Project_User",
                table: "ProjectMembers");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_LeaveTypes_CompanyId_LeaveTypeId",
                table: "LeaveTypes");

            migrationBuilder.DropIndex(
                name: "IX_LeaveRequests_CompanyId_LeaveTypeId",
                table: "LeaveRequests");

            migrationBuilder.DropIndex(
                name: "IX_LeaveRequests_CompanyId_ReviewedByUserId",
                table: "LeaveRequests");

            migrationBuilder.DropIndex(
                name: "IX_LeaveRequests_CompanyId_UserId",
                table: "LeaveRequests");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_EmployeeSalaryStructures_CompanyId_EmployeeSalaryStructureId",
                table: "EmployeeSalaryStructures");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeSalaryStructures_CompanyId_UserId",
                table: "EmployeeSalaryStructures");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeLeaveBalances_CompanyId_LeaveTypeId",
                table: "EmployeeLeaveBalances");

            migrationBuilder.DropIndex(
                name: "UX_EmployeeLeaveBalances_User_LeaveType_Year",
                table: "EmployeeLeaveBalances");

            migrationBuilder.DropIndex(
                name: "UX_Attendances_User_Date",
                table: "Attendances");

            migrationBuilder.DropIndex(
                name: "IX_ActivityLogs_CompanyId_ProjectId",
                table: "ActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_ActivityLogs_CompanyId_TargetUserId",
                table: "ActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_ActivityLogs_CompanyId_TaskId",
                table: "ActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_ActivityLogs_CompanyId_UserId",
                table: "ActivityLogs");

            foreach (var table in CompanyOwnedTables)
            {
                migrationBuilder.Sql($"ALTER TABLE `{table}` ALTER COLUMN `CompanyId` SET DEFAULT '01a22b59-a1ab-79a9-8169-b1dc851fe1a6'");
            }

            migrationBuilder.CreateIndex(
                name: "UX_Users_GitHubId",
                table: "Users",
                column: "GitHubId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Users_GitHubUserName",
                table: "Users",
                column: "GitHubUserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Users_PhoneNumber",
                table: "Users",
                column: "PhoneNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_CreatedByUserId",
                table: "Tasks",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Tasks_Project_PullRequest",
                table: "Tasks",
                columns: new[] { "ProjectId", "GitHubPRNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_SupportTicketRecipients_Ticket_User",
                table: "SupportTicketRecipients",
                columns: new[] { "SupportTicketId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalarySlips_EmployeeSalaryStructureId",
                table: "SalarySlips",
                column: "EmployeeSalaryStructureId");

            migrationBuilder.CreateIndex(
                name: "UX_SalarySlips_User_Year_Month",
                table: "SalarySlips",
                columns: new[] { "UserId", "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalarySlipItems_SalarySlipId",
                table: "SalarySlipItems",
                column: "SalarySlipId");

            migrationBuilder.CreateIndex(
                name: "IX_Projects_AssignedToUserId",
                table: "Projects",
                column: "AssignedToUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Projects_GitHubRepo",
                table: "Projects",
                columns: new[] { "GitHubOwner", "GitHubRepoName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ProjectMembers_Project_User",
                table: "ProjectMembers",
                columns: new[] { "ProjectId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_LeaveTypeId",
                table: "LeaveRequests",
                column: "LeaveTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_ReviewedByUserId",
                table: "LeaveRequests",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_UserId",
                table: "LeaveRequests",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeLeaveBalances_LeaveTypeId",
                table: "EmployeeLeaveBalances",
                column: "LeaveTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_EmployeeLeaveBalances_User_LeaveType_Year",
                table: "EmployeeLeaveBalances",
                columns: new[] { "UserId", "LeaveTypeId", "Year" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Attendances_User_Date",
                table: "Attendances",
                columns: new[] { "UserId", "AttendanceDate" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ActivityLogs_Projects_ProjectId",
                table: "ActivityLogs",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "ProjectId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ActivityLogs_Users_TargetUserId",
                table: "ActivityLogs",
                column: "TargetUserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ActivityLogs_Users_UserId",
                table: "ActivityLogs",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Attendances_Users_UserId",
                table: "Attendances",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeLeaveBalances_LeaveTypes_LeaveTypeId",
                table: "EmployeeLeaveBalances",
                column: "LeaveTypeId",
                principalTable: "LeaveTypes",
                principalColumn: "LeaveTypeId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeLeaveBalances_Users_UserId",
                table: "EmployeeLeaveBalances",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeSalaryStructures_Users_UserId",
                table: "EmployeeSalaryStructures",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeaveRequests_LeaveTypes_LeaveTypeId",
                table: "LeaveRequests",
                column: "LeaveTypeId",
                principalTable: "LeaveTypes",
                principalColumn: "LeaveTypeId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeaveRequests_Users_ReviewedByUserId",
                table: "LeaveRequests",
                column: "ReviewedByUserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeaveRequests_Users_UserId",
                table: "LeaveRequests",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectMembers_Projects_ProjectId",
                table: "ProjectMembers",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "ProjectId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectMembers_Users_UserId",
                table: "ProjectMembers",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Projects_Users_AssignedToUserId",
                table: "Projects",
                column: "AssignedToUserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Projects_Users_CreatedByUserId",
                table: "Projects",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalarySlipItems_SalarySlips_SalarySlipId",
                table: "SalarySlipItems",
                column: "SalarySlipId",
                principalTable: "SalarySlips",
                principalColumn: "SalarySlipId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SalarySlips_EmployeeSalaryStructures_EmployeeSalaryStructure~",
                table: "SalarySlips",
                column: "EmployeeSalaryStructureId",
                principalTable: "EmployeeSalaryStructures",
                principalColumn: "EmployeeSalaryStructureId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalarySlips_Users_UserId",
                table: "SalarySlips",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupportTicketRecipients_SupportTickets_SupportTicketId",
                table: "SupportTicketRecipients",
                column: "SupportTicketId",
                principalTable: "SupportTickets",
                principalColumn: "SupportTicketId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SupportTicketRecipients_Users_UserId",
                table: "SupportTicketRecipients",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupportTickets_Users_RaisedByUserId",
                table: "SupportTickets",
                column: "RaisedByUserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TaskComments_Tasks_TaskId",
                table: "TaskComments",
                column: "TaskId",
                principalTable: "Tasks",
                principalColumn: "TaskId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TaskComments_Users_UserId",
                table: "TaskComments",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Projects_ProjectId",
                table: "Tasks",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "ProjectId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Users_AssignedToUserId",
                table: "Tasks",
                column: "AssignedToUserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Users_CreatedByUserId",
                table: "Tasks",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Users_ManagerId",
                table: "Users",
                column: "ManagerId",
                principalTable: "Users",
                principalColumn: "UserID",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
