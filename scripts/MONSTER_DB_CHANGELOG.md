# MonsterASP DB update — saare changes (reference)

**Database:** panel → Databases → **db80297** → **Run SQL**

**Latest publish zip ke liye zaroori migrations** (code level):  
`AddSalaryTables` se lekar `AddSupportTickets` tak — neeche detail.

**Leave Calendar API (`Get-Leave-Calendar`):** koi naya column/table **nahi** — sirf `LeaveRequests` par query.

---

## 1. Attendance (migration `20261119062115_AddAttendance`)

**Table: `Attendances`**

| Column | Type |
|--------|------|
| AttendanceId | char(36) PK |
| UserId | char(36) FK → Users |
| AttendanceDate | date |
| CheckInTime | datetime(6) NULL |
| CheckOutTime | datetime(6) NULL |
| WorkingMinutes | int, default 0 |
| Status | varchar(20), default 'Present' |
| Remarks | varchar(500) NULL |
| CreatedAt, UpdatedAt | datetime(6) |

Unique: `UX_Attendances_User_Date` (UserId, AttendanceDate)

---

## 2. HR role (migration `20261119072226_AddHrManagementRole`)

**Table: `Roles`**

- Naya row: RoleId `b6d4e8a2-1f70-4c58-9a3e-5d8c2b7f0e16`, RoleName **HR Management**
- Check constraint `CK_Roles_RoleName` update: Admin, Project Manager, Developer, **HR Management**

---

## 3. Leave module (migration `20261120070341_AddLeaveTables`)

**Table: `LeaveTypes`** — LeaveTypeId, Name, Description, AnnualQuota, IsPaid, AllowHalfDay, IsActive, CreatedAt, UpdatedAt

**Table: `EmployeeLeaveBalances`** — EmployeeLeaveBalanceId, UserId, LeaveTypeId, Year, AllocatedDays, UsedDays, CreatedAt, UpdatedAt  
Unique: `UX_EmployeeLeaveBalances_User_LeaveType_Year`

**Table: `LeaveRequests`** — LeaveRequestId, UserId, LeaveTypeId, StartDate, EndDate, TotalDays, Reason, Status, ReviewedByUserId, ReviewedAt, RejectionReason, CreatedAt, UpdatedAt

---

## 4. Salary (migration `20261123115921_AddSalaryTables`)

**Table: `EmployeeSalaryStructures`** — BasicSalary, HRA, OtherAllowance, ProvidentFund, ProfessionalTax, EffectiveFrom, IsActive, …

**Table: `SalarySlips`** — Month, Year, WorkingDays, PresentDays, PaidLeaveDays, UnpaidLeaveDays, GrossSalary, TotalDeductions, NetSalary, Status, GeneratedAt, PublishedAt, …  
Unique: `UX_SalarySlips_User_Year_Month`

**Table: `SalarySlipItems`** — ItemName, ItemType, Amount, …

---

## 5. Google OAuth — hata diya code se (optional on live)

**Migration `20261124133313_AddGoogleLoginToUsers`** (agar kabhi chalaya tha):

- Users: `GoogleId`, `GoogleAvatarUrl`
- Index: `UX_Users_GoogleId`

**Migration `20261125070640_RemoveGoogleOAuthFromUsers`** — ye columns/index **drop**.  
Live par kabhi Google login SQL nahi chala → ye columns honge hi nahi; sirf `__EFMigrationsHistory` mein row chahiye.

---

## 6. Google Authenticator TOTP (migration `20261125064951_AddUserAuthenticatorTotp`)

**Table: `Users` — naye columns**

| Column | Type |
|--------|------|
| TotpEnabled | tinyint(1) NOT NULL DEFAULT 0 |
| TotpSecret | varchar(128) NULL |

---

## 7. Support tickets (migration `20261125075436_AddSupportTickets`)

**Table: `SupportTickets`**

| Column | Type |
|--------|------|
| SupportTicketId | char(36) PK |
| RaisedByUserId | char(36) FK |
| IssueType | varchar(30) — CheckIn, CheckOut, SystemIssue, SalarySlip, Other |
| Description | varchar(2000) |
| Status | varchar(20) default Open — Open, Closed |
| CreatedAt | datetime(6) |
| UpdatedAt | datetime(6) |

**Table: `SupportTicketRecipients`**

| Column | Type |
|--------|------|
| SupportTicketRecipientId | char(36) PK |
| SupportTicketId | char(36) FK CASCADE |
| UserId | char(36) FK |

---

## Kaunsi file chalao?

| Situation | File |
|-----------|------|
| **Monster Run SQL panel (NO `@` variables)** | `scripts/monster-update-complete.sql` — **BLOCK A → D alag-alag paste** |
| Sirf TOTP + Support (salary pehle se) | `scripts/monster-update-panel-blocks.sql` — blocks 2–4 |
| Sirf salary missing | `scripts/monster-add-salary-tables.sql` |
| Sirf TOTP | `scripts/monster-add-user-authenticator-totp.sql` |
| Sirf Support | `scripts/monster-add-support-tickets.sql` |
| Sirf Google columns hatao | `scripts/monster-remove-google-oauth.sql` |

---

## Verify (Run SQL ke baad)

```sql
SELECT `MigrationId` FROM `__EFMigrationsHistory`
WHERE `MigrationId` IN (
  '20261123115921_AddSalaryTables',
  '20261125064951_AddUserAuthenticatorTotp',
  '20261125070640_RemoveGoogleOAuthFromUsers',
  '20261125075436_AddSupportTickets'
)
ORDER BY `MigrationId`;
```

4 rows aani chahiye (agar pura latest stack lagaya).

```sql
SHOW COLUMNS FROM `Users` LIKE 'Totp%';
SHOW TABLES LIKE 'SupportTicket%';
SHOW TABLES LIKE 'Salary%';
```

---

## `__EFMigrationsHistory` — poori expected list (Attendance ke baad se)

Agar koi row missing ho aur table/column bhi missing ho, pehle `monster-update-complete.sql` chalao; phir bhi gap ho to humein batao.

- `20261119062115_AddAttendance`
- `20261119072226_AddHrManagementRole`
- `20261119074853_ReadAttendanceDateAsDateTime`
- `20261120070341_AddLeaveTables`
- `20261123115921_AddSalaryTables`
- `20261125064951_AddUserAuthenticatorTotp`
- `20261125070640_RemoveGoogleOAuthFromUsers`
- `20261125075436_AddSupportTickets`

*( `20261124133313_AddGoogleLoginToUsers` history mein ho sakti hai agar pehle OAuth try kiya tha; code ab us feature ko use nahi karta. )*