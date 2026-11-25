-- Monster Run SQL — chhote blocks (ek block copy → Run → next)
-- @ variables use NAHI hoti

-- --------------- 1) Salary migration history only (tables pehle se hain) ---------------
INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
SELECT '20261123115921_AddSalaryTables', '10.0.12'
FROM DUAL
WHERE NOT EXISTS (
    SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261123115921_AddSalaryTables'
);

-- --------------- 2) TOTP columns ---------------
ALTER TABLE `Users` ADD `TotpEnabled` tinyint(1) NOT NULL DEFAULT 0;
ALTER TABLE `Users` ADD `TotpSecret` varchar(128) NULL;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
SELECT '20261125064951_AddUserAuthenticatorTotp', '10.0.12'
FROM DUAL
WHERE NOT EXISTS (
    SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125064951_AddUserAuthenticatorTotp'
);

-- --------------- 3) Remove Google migration row (DROP lines skip if no Google cols) ---------------
INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
SELECT '20261125070640_RemoveGoogleOAuthFromUsers', '10.0.12'
FROM DUAL
WHERE NOT EXISTS (
    SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125070640_RemoveGoogleOAuthFromUsers'
);

-- --------------- 4) Support tables ---------------
CREATE TABLE IF NOT EXISTS `SupportTickets` (
    `SupportTicketId` char(36) NOT NULL,
    `RaisedByUserId` char(36) NOT NULL,
    `IssueType` varchar(30) NOT NULL,
    `Description` varchar(2000) NOT NULL,
    `Status` varchar(20) NOT NULL DEFAULT 'Open',
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL DEFAULT CURRENT_TIMESTAMP(6),
    PRIMARY KEY (`SupportTicketId`),
    KEY `IX_SupportTickets_RaisedBy_Created` (`RaisedByUserId`, `CreatedAt`),
    CONSTRAINT `CK_SupportTickets_IssueType` CHECK (`IssueType` IN ('CheckIn', 'CheckOut', 'SystemIssue', 'SalarySlip', 'Other')),
    CONSTRAINT `CK_SupportTickets_Status` CHECK (`Status` IN ('Open', 'Closed')),
    CONSTRAINT `FK_SupportTickets_Users_RaisedByUserId` FOREIGN KEY (`RaisedByUserId`) REFERENCES `Users` (`UserID`) ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS `SupportTicketRecipients` (
    `SupportTicketRecipientId` char(36) NOT NULL,
    `SupportTicketId` char(36) NOT NULL,
    `UserId` char(36) NOT NULL,
    PRIMARY KEY (`SupportTicketRecipientId`),
    UNIQUE KEY `UX_SupportTicketRecipients_Ticket_User` (`SupportTicketId`, `UserId`),
    KEY `IX_SupportTicketRecipients_User` (`UserId`),
    CONSTRAINT `FK_SupportTicketRecipients_SupportTickets_SupportTicketId` FOREIGN KEY (`SupportTicketId`) REFERENCES `SupportTickets` (`SupportTicketId`) ON DELETE CASCADE,
    CONSTRAINT `FK_SupportTicketRecipients_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`UserID`) ON DELETE RESTRICT
);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
SELECT '20261125075436_AddSupportTickets', '10.0.12'
FROM DUAL
WHERE NOT EXISTS (
    SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125075436_AddSupportTickets'
);