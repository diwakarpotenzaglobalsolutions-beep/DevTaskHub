# DevTask Hub SaaS authentication

The Swagger UI at `/swagger` includes request and response examples. Use a company JWT for employee routes and a platform JWT for `/api/Platform` routes.

| Method and route | Access | Success |
| --- | --- | --- |
| `POST /api/PlatformAuth/Login` | Email and password. Send the authenticator code only after `202` | `200` with a 15-minute platform JWT, or `202` when that admin has an authenticator |
| `POST /api/Company/Register` | Public. The company code is generated | `201` with company ID and the 6-digit code. The verification token is emailed to `companyEmail`. |
| `POST /api/Company/Verify-Email` | Public with company code and emailed token | `204` |
| `POST /api/Company/Resend-Verification` | Public with company code and company email | `202` |
| `POST /api/Auth/Login` | Company code, employee email, and password | `200` with tokens, colours, optional `logoUrl`, and subscription status. `subscriptionMessage` is present when the company has no active plan |
| `POST /api/Auth/Verify-Authenticator` | Company code, challenge token, and authenticator code | `200` with company tokens |
| `POST /api/Auth/Refresh-Token` | Current refresh token | `200` with rotated tokens |
| `GET /api/Platform/Get-Companies` | Platform JWT | `200` with a company list. Supports `search`, `isActive`, `page`, and `pageSize`. |
| `PUT /api/Platform/Update-Company-Status/{id}` | Platform JWT | `204` |
| `GET /api/Company/Get-My-Company` | Company JWT | `200` with the authenticated company’s details |
| `PUT /api/Company/Update-My-Company` | Company Admin JWT | `200` with the updated name and phone |
| `POST /api/SystemAdmin/Add-System-Admin` | Platform JWT | `201` with the new system admin. Password is at least 12 characters |
| `GET /api/SystemAdmin/Get-System-Admins` | Platform JWT | `200` with the system admin list |
| `GET /api/SystemAdmin/Get-My-Profile` | Platform JWT | `200` with the signed-in admin profile |
| `PUT /api/SystemAdmin/Update-My-Profile` | Platform JWT | `200` with name, phone, designation, and address |
| `GET /api/SystemAdmin/Get-Settings` | Platform JWT | `200` with the single platform settings row |
| `PUT /api/SystemAdmin/Update-Settings` | Platform JWT | `200` with platform name, support contact, currency, and trial days |
| `GET /api/SystemAdmin/Get-Subscription-Plans` | Platform JWT | `200` with the plan list. Company users cannot see this list |
| `POST /api/SystemAdmin/Add-Subscription-Plan` | Platform JWT | `201`. Duration is 6, 12, 24, or 60 months |
| `PUT /api/SystemAdmin/Update-Subscription-Plan/{id}` | Platform JWT | `200` |
| `GET /api/SystemAdmin/Get-Subscriptions` | Platform JWT | `200` with company subscriptions. Supports `companyId`, `status`, `page`, and `pageSize` |
| `POST /api/SystemAdmin/Add-Subscription` | Platform JWT | `201` from an active plan id. The end date is calculated. A new Active plan expires the previous one |
| `GET /api/Company/Get-My-Subscription` | Company JWT | `200` with the current plan, or a call-to-purchase message. No plan list |
| `PUT /api/Company/Update-Logo` | Company Admin JWT, optional file | `200` with `logoUrl`. JPG, PNG, or WebP up to 2 MB |
| `DELETE /api/Company/Remove-Logo` | Company Admin JWT | `204` |
| `GET /api/Company/Logo` | Company JWT | Image when a logo has been added |
| `PUT /api/SystemAdmin/Update-Subscription/{id}` | Platform JWT | `200`. Status is Active, Expired, or Cancelled |
| `GET /api/SystemAdmin/Get-Company-Admins?companyId=` | Platform JWT | `200` with that company's Admin users and `authenticatorEnabled` |
| `POST /api/SystemAdmin/Reset-Company-Admin-Authenticator/{userId}` | Platform JWT | `204`. Clears the company Admin authenticator and current sessions |

A new company code has six digits. The first two come from the first letter of the company name, A = 01 through Z = 26. The middle two are the India registration month, and the last two are the year. `ABC Technologies` registered in November 2026 receives `011126`. The next company in that month whose name also starts with A receives `021126`. Registration does not accept a code. Login, verification, and resend use the code from the registration response.

Employee login supports the existing inline `authenticatorCode` as well as the three-minute challenge. A challenge response contains `requiresAuthenticator`, `challengeToken`, and `expiresInSeconds`. The frontend should exchange it for an access token before opening employee screens. Existing access tokens issued before Phase 2 can be replaced using a valid refresh token or a new sign-in.

## Initial platform owner

Apply the EF migration, then supply the following values through the deployment secret store or a protected process environment. The bootstrap command is intended for an operator with shell and database access.

| Variable | Value |
| --- | --- |
| `PlatformBootstrap__FullName` | Platform owner's display name |
| `PlatformBootstrap__Email` | Platform owner's sign-in email |
| `PlatformBootstrap__Password` | Unique password of at least 16 characters with mixed case, a number, and a symbol |
| `PlatformBootstrap__TotpSecret` | Cryptographically random Base32 secret containing at least 20 bytes, enrolled in Google Authenticator |
| `PlatformBootstrap__AuthenticatorCode` | Current six-digit code from that enrollment |

```bash
dotnet ef database update --context MySqlDbContext
dotnet run --no-launch-profile -- --bootstrap-platform-admin
```

Run bootstrap once against the intended database. The application uses ASP.NET Core Data Protection to encrypt the TOTP secret. Bootstrap and the running API must have access to the same persistent, access-controlled key ring. Set `DataProtection__KeyRingPath` to use a dedicated shared directory. Clear bootstrap secrets from the process environment after provisioning and sign in with the next authenticator code.

## Verification email

Configure `CompanyVerification__Smtp__Host`, `CompanyVerification__Smtp__Port`, and `CompanyVerification__Smtp__From`. Use `CompanyVerification__Smtp__Username` and `CompanyVerification__Smtp__Password` for authenticated SMTP. The default port is 587 with required STARTTLS. Port 465 uses TLS from connection start.

Verification tokens last 24 hours. Resend allows a replacement after two minutes. The frontend can display the email instructions after registration and let the recipient submit the token through the verification API. For multi-instance deployments, use the shared edge rate limiter to apply signup and login limits across replicas.

The seeded legacy company remains verified for existing employee accounts. Other previously created companies can verify using the resend endpoint. Suspension or reactivation invalidates earlier company access and refresh tokens.
