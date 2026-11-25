-- =============================================================================
-- MonsterASP Run SQL — NO @user variables (panel mein Allow User Variables = off)
--
-- Agar error aaye:
--   "Duplicate column name" / "Duplicate key name" / "Table already exists"
--   = pehle se apply ho chuka — IGNORE karke agla block chalao.
--
-- Recommended: ek-ek BLOCK paste karke Run (A, phir B, phir C, phir D).
-- Detail: scripts/MONSTER_DB_CHANGELOG.md
-- =============================================================================

-- ========== BLOCK A — Salary (20261123115921_AddSalaryTables) ==========

CREATE TABLE IF NOT EXISTS `EmployeeSalaryStructures` (
    `EmployeeSalaryStructureId` char(36) NOT NULL,
    `UserId` char(36) NOT NULL,
    `BasicSalary` decimal(18,2) NOT NULL,
    `HRA` decimal(18,2) NOT NULL,
    `OtherAllowance` decimal(18,2) NOT NULL,
    `ProvidentFund` decimal(18,2) NOT NULL,
    `ProfessionalTax` decimal(18,2) NOT NULL,
    `EffectiveFrom` date NOT NULL,
    `IsActive` tinyint(1) NOT NULL DEFAULT TRUE,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    PRIMARY KEY (`EmployeeSalaryStructureId`),
    KEY `IX_EmployeeSalaryStructures_UserId_EffectiveFrom` (`UserId`, `EffectiveFrom`),
    CONSTRAINT `FK_EmployeeSalaryStructures_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`UserID`) ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS `SalarySlips` (
    `SalarySlipId` char(36) NOT NULL,
    `UserId` char(36) NOT NULL,
    `EmployeeSalaryStructureId` char(36) NOT NULL,
    `Month` int NOT NULL,
    `Year` int NOT NULL,
    `WorkingDays` decimal(10,2) NOT NULL,
    `PresentDays` decimal(10,2) NOT NULL,
    `PaidLeaveDays` decimal(10,2) NOT NULL,
    `UnpaidLeaveDays` decimal(10,2) NOT NULL,
    `GrossSalary` decimal(18,2) NOT NULL,
    `TotalDeductions` decimal(18,2) NOT NULL,
    `NetSalary` decimal(18,2) NOT NULL,
    `Status` varchar(20) NOT NULL DEFAULT 'Draft',
    `GeneratedAt` datetime(6) NOT NULL,
    `PublishedAt` datetime(6) NULL,
    PRIMARY KEY (`SalarySlipId`),
    KEY `IX_SalarySlips_EmployeeSalaryStructureId` (`EmployeeSalaryStructureId`),
    UNIQUE KEY `UX_SalarySlips_User_Year_Month` (`UserId`, `Year`, `Month`),
    CONSTRAINT `CK_SalarySlips_Month` CHECK (`Month` BETWEEN 1 AND 12),
    CONSTRAINT `FK_SalarySlips_EmployeeSalaryStructures_EmployeeSalaryStructureId` FOREIGN KEY (`EmployeeSalaryStructureId`) REFERENCES `EmployeeSalaryStructures` (`EmployeeSalaryStructureId`) ON DELETE RESTRICT,
    CONSTRAINT `FK_SalarySlips_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`UserID`) ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS `SalarySlipItems` (
    `SalarySlipItemId` char(36) NOT NULL,
    `SalarySlipId` char(36) NOT NULL,
    `ItemName` varchar(120) NOT NULL,
    `ItemType` varchar(30) NOT NULL,
    `Amount` decimal(18,2) NOT NULL,
    PRIMARY KEY (`SalarySlipItemId`),
    KEY `IX_SalarySlipItems_SalarySlipId` (`SalarySlipId`),
    CONSTRAINT `FK_SalarySlipItems_SalarySlips_SalarySlipId` FOREIGN KEY (`SalarySlipId`) REFERENCES `SalarySlips` (`SalarySlipId`) ON DELETE CASCADE
);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
SELECT '20261123115921_AddSalaryTables', '10.0.12'
FROM DUAL
WHERE NOT EXISTS (
    SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261123115921_AddSalaryTables'
);


-- ========== BLOCK B — TOTP Users columns (20261125064951_AddUserAuthenticatorTotp) ==========

ALTER TABLE `Users` ADD `TotpEnabled` tinyint(1) NOT NULL DEFAULT 0;

ALTER TABLE `Users` ADD `TotpSecret` varchar(128) NULL;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
SELECT '20261125064951_AddUserAuthenticatorTotp', '10.0.12'
FROM DUAL
WHERE NOT EXISTS (
    SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125064951_AddUserAuthenticatorTotp'
);


-- ========== BLOCK C — Google OAuth hatao (OPTIONAL — sirf agar kabhi GoogleId column lagaya tha) ==========
-- Live par Google SQL kabhi nahi chala → BLOCK C skip karo, sirf neeche wala INSERT chalao.

-- DROP INDEX `UX_Users_GoogleId` ON `Users`;
-- ALTER TABLE `Users` DROP COLUMN `GoogleAvatarUrl`;
-- ALTER TABLE `Users` DROP COLUMN `GoogleId`;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
SELECT '20261125070640_RemoveGoogleOAuthFromUsers', '10.0.12'
FROM DUAL
WHERE NOT EXISTS (
    SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125070640_RemoveGoogleOAuthFromUsers'
);


-- ========== BLOCK D — Support tickets (20261125075436_AddSupportTickets) ==========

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


-- ========== VERIFY (alag run) ==========
-- SELECT `MigrationId` FROM `__EFMigrationsHistory`
-- WHERE `MigrationId` IN (
--   '20261123115921_AddSalaryTables',
--   '20261125064951_AddUserAuthenticatorTotp',
--   '20261125070640_RemoveGoogleOAuthFromUsers',
--   '20261125075436_AddSupportTickets'
-- ) ORDER BY `MigrationId`;