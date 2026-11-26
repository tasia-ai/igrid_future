-- Plugin-owned table for TasiaAddons.DisplayNameService.
-- The service also creates this table with CREATE TABLE IF NOT EXISTS at startup.
-- No upstream OpenSim table is modified.

CREATE TABLE IF NOT EXISTS `TasiaDisplayNames` (
    `UserUUID` CHAR(36) NOT NULL,
    `DisplayName` VARCHAR(255) NOT NULL,
    `UpdatedAt` DATETIME NOT NULL,
    `ExpiresAt` DATETIME NOT NULL,
    PRIMARY KEY (`UserUUID`),
    INDEX `IX_TasiaDisplayNames_ExpiresAt` (`ExpiresAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
