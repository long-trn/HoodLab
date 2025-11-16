-- Tạo bảng Notifications
CREATE TABLE IF NOT EXISTS `Notifications` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `UserId` int NOT NULL,
    `Title` varchar(255) NOT NULL,
    `Message` longtext NOT NULL,
    `Type` varchar(50) NOT NULL DEFAULT 'Info',
    `IsRead` tinyint(1) NOT NULL DEFAULT 0,
    `OrderId` int NULL,
    `CreatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`),
    KEY `IX_Notifications_UserId` (`UserId`),
    KEY `IX_Notifications_UserId_IsRead` (`UserId`, `IsRead`),
    CONSTRAINT `FK_Notifications_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_Notifications_Orders_OrderId` FOREIGN KEY (`OrderId`) REFERENCES `Orders` (`Id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

