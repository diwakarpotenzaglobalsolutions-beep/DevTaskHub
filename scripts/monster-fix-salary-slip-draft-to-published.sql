-- MonsterASP: purani slips jo Draft par atki hain (ek baar)
UPDATE `SalarySlips`
SET `Status` = 'Published',
    `PublishedAt` = COALESCE(`PublishedAt`, `GeneratedAt`)
WHERE `Status` = 'Draft';