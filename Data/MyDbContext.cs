using System;
using DevTaskHubBackend.Entities;
using Microsoft.EntityFrameworkCore;

namespace DevTaskHubBackend.Data;

public class MyDbContext:DbContext
{
        public MyDbContext(DbContextOptions<MyDbContext> options):base (options){}

        protected MyDbContext(DbContextOptions options):base(options){}

        public DbSet<Role> Roles{set;get;}

        public DbSet<User> Users{set;get;}

        public DbSet<Companies> Companies { get; set; }

        public DbSet<PlatformAdmins> PlatformAdmins { get; set; }

        public DbSet<SystemAdminProfile> SystemAdminProfiles { get; set; }

        public DbSet<SystemSetting> SystemSettings { get; set; }

        public DbSet<Subscription> Subscriptions { get; set; }

        public DbSet<SubscriptionPlan> SubscriptionPlans { get; set; }

        public DbSet<Projects> Projects {set;get;}

        public DbSet<Tasks> Tasks{set;get;}

        public DbSet<ProjectMember> ProjectMembers { get; set; }

        public DbSet<TaskComment> TaskComments { get; set; }

        public DbSet<ActivityLog> ActivityLogs { get; set; }

        public DbSet<Attendance> Attendances { get; set; }

        public DbSet<LeaveTypes> LeaveTypes { get; set; }

        public DbSet<EmployeeLeaveBalances> EmployeeLeaveBalances { get; set; }

        public DbSet<LeaveRequests> LeaveRequests { get; set; }

        public DbSet<EmployeeSalaryStructures> EmployeeSalaryStructures { get; set; }

        public DbSet<SalarySlips> SalarySlips { get; set; }

        public DbSet<SalarySlipItems> SalarySlipItems { get; set; }

        public DbSet<SupportTicket> SupportTickets { get; set; }

        public DbSet<SupportTicketRecipient> SupportTicketRecipients { get; set; }

        public DbSet<SupportTicketComment> SupportTicketComments { get; set; }
}
