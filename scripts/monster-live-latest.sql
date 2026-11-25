-- DEPRECATED: use scripts/monster-update-complete.sql (idempotent, salary + TOTP + support)
-- MonsterASP: Databases -> db80297 -> Run SQL (sirf ek baar)
-- Latest code ke liye: Authenticator (Users) + Support Ticket tables
-- Pehle se chala chuke ho to duplicate error aayega — mat dubara chalao

START TRANSACTION;

-- 1) Google Authenticator columns (agar pehle se nahi hain)
ALTER TABLE `Users` ADD `TotpEnabled` tinyint(1) NOT NULL DEFAULT 0;
ALTER TABLE `Users` ADD `TotpSecret` varchar(128) NULL;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
SELECT '20261125064951_AddUserAuthenticatorTotp', '10.0.12'
WHERE NOT EXISTS (
    SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125064951_AddUserAuthenticatorTotp'
);

-- 2) Support Ticket module
CREATE TABLE `SupportTickets` (
    `SupportTicketId` char(36) NOT NULL,
    `RaisedByUserId` char(36) NOT NULL,
    `IssueType` varchar(30) NOT NULL,
    `Description` varchar(2000) NOT NULL,
    `Status` varchar(20) NOT NULL DEFAULT 'Open',
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL DEFAULT CURRENT_TIMESTAMP(6),
    PRIMARY KEY (`SupportTicketId`),
    CONSTRAINT `CK_SupportTickets_IssueType` CHECK (`IssueType` IN ('CheckIn', 'CheckOut', 'SystemIssue', 'SalarySlip', 'Other')),
    CONSTRAINT `CK_SupportTickets_Status` CHECK (`Status` IN ('Open', 'Closed')),
    CONSTRAINT `FK_SupportTickets_Users_RaisedByUserId` FOREIGN KEY (`RaisedByUserId`) REFERENCES `Users` (`UserID`) ON DELETE RESTRICT
);

CREATE INDEX `IX_SupportTickets_RaisedBy_Created` ON `SupportTickets` (`RaisedByUserId`, `CreatedAt`);

CREATE TABLE `SupportTicketRecipients` (
    `SupportTicketRecipientId` char(36) NOT NULL,
    `SupportTicketId` char(36) NOT NULL,
    `UserId` char(36) NOT NULL,
    PRIMARY KEY (`SupportTicketRecipientId`),
    CONSTRAINT `FK_SupportTicketRecipients_SupportTickets_SupportTicketId` FOREIGN KEY (`SupportTicketId`) REFERENCES `SupportTickets` (`SupportTicketId`) ON DELETE CASCADE,
    CONSTRAINT `FK_SupportTicketRecipients_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`UserID`) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX `UX_SupportTicketRecipients_Ticket_User` ON `SupportTicketRecipients` (`SupportTicketId`, `UserId`);
CREATE INDEX `IX_SupportTicketRecipients_User` ON `SupportTicketRecipients` (`UserId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261125075436_AddSupportTickets', '10.0.12');

COMMIT;