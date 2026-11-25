-- MonsterASP: Databases -> db80297 -> Run SQL
-- Live par Leave / Attendance / HR pehle se hai. Sirf Salary tables ke liye yeh script chalao (ek baar).

START TRANSACTION;

CREATE TABLE `EmployeeSalaryStructures` (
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
    CONSTRAINT `FK_EmployeeSalaryStructures_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`UserID`) ON DELETE RESTRICT
);

CREATE TABLE `SalarySlips` (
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
    CONSTRAINT `CK_SalarySlips_Month` CHECK (`Month` BETWEEN 1 AND 12),
    CONSTRAINT `FK_SalarySlips_EmployeeSalaryStructures_EmployeeSalaryStructure~` FOREIGN KEY (`EmployeeSalaryStructureId`) REFERENCES `EmployeeSalaryStructures` (`EmployeeSalaryStructureId`) ON DELETE RESTRICT,
    CONSTRAINT `FK_SalarySlips_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`UserID`) ON DELETE RESTRICT
);

CREATE TABLE `SalarySlipItems` (
    `SalarySlipItemId` char(36) NOT NULL,
    `SalarySlipId` char(36) NOT NULL,
    `ItemName` varchar(120) NOT NULL,
    `ItemType` varchar(30) NOT NULL,
    `Amount` decimal(18,2) NOT NULL,
    PRIMARY KEY (`SalarySlipItemId`),
    CONSTRAINT `FK_SalarySlipItems_SalarySlips_SalarySlipId` FOREIGN KEY (`SalarySlipId`) REFERENCES `SalarySlips` (`SalarySlipId`) ON DELETE CASCADE
);

CREATE INDEX `IX_EmployeeSalaryStructures_UserId_EffectiveFrom` ON `EmployeeSalaryStructures` (`UserId`, `EffectiveFrom`);

CREATE INDEX `IX_SalarySlipItems_SalarySlipId` ON `SalarySlipItems` (`SalarySlipId`);

CREATE INDEX `IX_SalarySlips_EmployeeSalaryStructureId` ON `SalarySlips` (`EmployeeSalaryStructureId`);

CREATE UNIQUE INDEX `UX_SalarySlips_User_Year_Month` ON `SalarySlips` (`UserId`, `Year`, `Month`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261123115921_AddSalaryTables', '10.0.12');

COMMIT;