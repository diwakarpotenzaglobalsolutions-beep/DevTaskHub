-- MonsterASP: Databases -> db80297 -> Run SQL (ek baar)

START TRANSACTION;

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