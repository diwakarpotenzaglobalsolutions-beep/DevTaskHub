-- MonsterASP: Databases -> db80297 -> Run SQL (ek baar)
-- OAuth "Login With Google" hataane ke liye (Authenticator TOTP alag hai, ye mat hatao)

START TRANSACTION;

DROP INDEX `UX_Users_GoogleId` ON `Users`;
ALTER TABLE `Users` DROP COLUMN `GoogleAvatarUrl`;
ALTER TABLE `Users` DROP COLUMN `GoogleId`;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261125070640_RemoveGoogleOAuthFromUsers', '10.0.12');

COMMIT;