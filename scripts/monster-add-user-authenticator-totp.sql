-- MonsterASP: Databases -> db80297 -> Run SQL (ek baar)

START TRANSACTION;

ALTER TABLE `Users` ADD `TotpEnabled` tinyint(1) NOT NULL DEFAULT 0;
ALTER TABLE `Users` ADD `TotpSecret` varchar(128) NULL;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261125064951_AddUserAuthenticatorTotp', '10.0.12');

COMMIT;