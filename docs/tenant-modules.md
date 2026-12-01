# Tenant-scoped business modules

Business APIs use the company from the validated employee JWT. Keep company codes in the login request and use the company access token for employee routes.

## Updated APIs

- `GET /api/Dashboard/Get-Dashboard` includes `totalEmployees`, `totalAttendanceRecords`, `totalLeaveRequests`, and `totalSupportTickets` alongside the existing project and task metrics. Manager and Developer counts use their existing access scopes. HR can see employee metrics, with project and task counts limited to roles that have project access.
- `POST /api/Auth/Register` creates a Developer in the authenticated Admin or HR user's company. HR can assign Manager and Developer roles to employees in those roles.
- `GET /api/SupportTicket/{ticketId}/Comments?page=1` lists comments in pages of 50. `POST /api/SupportTicket/{ticketId}/Comments` accepts `{"text":"Please check this ticket."}`. The requester, assigned recipients and company Admins can access the thread.
- `PUT /api/Auth/Update-Profile-Image` still accepts a multipart `image` field. Fetch the returned `/profile-images/…` path with the employee bearer token. The same image is available under `/api/Auth/Profile-Image/…` for clients that proxy `/api`.
- Salary slip details and PDFs use the tenant's company name. Employees can download their own published slips. Admin and HR use the existing company salary routes.

## Deployment

Apply the `SecureTenantModules` EF migration. It adds support-ticket comments and requires salary slips to reference a salary structure for the same employee and company. A new company registration also creates Casual, Emergency, Vacation, and Unpaid leave types for that company.

Set `ProfileImages__StoragePath` to a persistent private volume outside the web root. It defaults to `App_Data/profile-images`. Existing avatar paths keep working through the authenticated legacy route. Route legacy avatar requests through the API so it can enforce the owner check.

GitHub project and pull-request operations use GitHub's public API. The shared GitHub credential is used for public profile lookups.
