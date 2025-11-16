using Microsoft.EntityFrameworkCore;
using HoodLab.Api.Data;
using HoodLab.Api.Models;
using BCrypt.Net;

namespace HoodLab.Api.Services;

public class DbInitializer
{
    private readonly ApplicationDbContext _context;
    private readonly IConfiguration _configuration;

    public DbInitializer(ApplicationDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task InitializeAsync()
    {
        try
        {
            var canConnect = await _context.Database.CanConnectAsync();
            if (!canConnect)
            {
                throw new Exception("Không thể kết nối database. Vui lòng kiểm tra connection string.");
            }

            var usersTableExists = await TableExistsAsync();

            if (!usersTableExists)
            {
                try
                {
                    await _context.Database.EnsureCreatedAsync();
                    await Task.Delay(500);
                }
                catch (Exception ex)
                {
                    await CreateTablesManuallyAsync();
                }
                
                var verifyTableExists = await TableExistsAsync();
                if (!verifyTableExists)
                {
                    await CreateTablesManuallyAsync();
                }
            }
            else
            {
                // Luôn chạy migration để đảm bảo cấu trúc đúng
                await MigrateExistingDataAsync();
            }

            await SeedAdminAsync();
        }
        catch (Exception ex)
        {
            throw;
        }
    }

    private async Task<bool> TableExistsAsync()
    {
        try
        {
            var sql = "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = 'Users'";
            var result = await _context.Database.ExecuteSqlRawAsync(sql);
            return result > 0;
        }
        catch
        {
            try
            {
                await _context.Users.CountAsync();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    private async Task CreateTablesManuallyAsync()
    {
        try
        {
            var createUsersTable = @"
                CREATE TABLE IF NOT EXISTS `Users` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `Email` varchar(255) NOT NULL,
                    `PasswordHash` longtext NOT NULL,
                    `FullName` varchar(255) NOT NULL,
                    `Phone` varchar(255) NOT NULL,
                    `Address` varchar(255) NOT NULL,
                    `Role` varchar(255) NOT NULL,
                    `IsActive` tinyint(1) NOT NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    `UpdatedAt` datetime(6) NULL,
                    PRIMARY KEY (`Id`),
                    UNIQUE KEY `IX_Users_Email` (`Email`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createCategoriesTable = @"
                CREATE TABLE IF NOT EXISTS `Categories` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `Name` varchar(255) NOT NULL,
                    `Description` longtext NULL,
                    `ImageUrl` varchar(500) NULL,
                    `IsActive` tinyint(1) NOT NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    `UpdatedAt` datetime(6) NULL,
                    PRIMARY KEY (`Id`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createBrandsTable = @"
                CREATE TABLE IF NOT EXISTS `Brands` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `Name` varchar(255) NOT NULL,
                    `Description` longtext NULL,
                    `LogoUrl` varchar(500) NULL,
                    `IsActive` tinyint(1) NOT NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    `UpdatedAt` datetime(6) NULL,
                    PRIMARY KEY (`Id`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createColorsTable = @"
                CREATE TABLE IF NOT EXISTS `Colors` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `Name` varchar(255) NOT NULL,
                    `HexCode` varchar(50) NOT NULL,
                    `IsActive` tinyint(1) NOT NULL,
                    PRIMARY KEY (`Id`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createSizesTable = @"
                CREATE TABLE IF NOT EXISTS `Sizes` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `Name` varchar(255) NOT NULL,
                    `IsActive` tinyint(1) NOT NULL,
                    PRIMARY KEY (`Id`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createProductsTable = @"
                CREATE TABLE IF NOT EXISTS `Products` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `Name` varchar(255) NOT NULL,
                    `Description` longtext NULL,
                    `Price` decimal(18,2) NOT NULL,
                    `SalePrice` decimal(18,2) NULL,
                    `CategoryId` int NOT NULL,
                    `BrandId` int NOT NULL,
                    `Stock` int NOT NULL,
                    `ImageUrl` varchar(500) NULL,
                    `ImageUrls` longtext NULL,
                    `IsActive` tinyint(1) NOT NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    `UpdatedAt` datetime(6) NULL,
                    PRIMARY KEY (`Id`),
                    KEY `IX_Products_CategoryId` (`CategoryId`),
                    KEY `IX_Products_BrandId` (`BrandId`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createProductVariantsTable = @"
                CREATE TABLE IF NOT EXISTS `ProductVariants` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `ProductId` int NOT NULL,
                    `ColorId` int NOT NULL,
                    `ImageUrl` varchar(500) NULL,
                    PRIMARY KEY (`Id`),
                    UNIQUE KEY `IX_ProductVariants_ProductId_ColorId` (`ProductId`, `ColorId`),
                    KEY `IX_ProductVariants_ProductId` (`ProductId`),
                    KEY `IX_ProductVariants_ColorId` (`ColorId`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createProductVariantSizesTable = @"
                CREATE TABLE IF NOT EXISTS `ProductVariantSizes` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `ProductVariantId` int NOT NULL,
                    `SizeId` int NOT NULL,
                    `Stock` int NOT NULL,
                    PRIMARY KEY (`Id`),
                    UNIQUE KEY `IX_ProductVariantSizes_ProductVariantId_SizeId` (`ProductVariantId`, `SizeId`),
                    KEY `IX_ProductVariantSizes_ProductVariantId` (`ProductVariantId`),
                    KEY `IX_ProductVariantSizes_SizeId` (`SizeId`),
                    CONSTRAINT `FK_ProductVariantSizes_ProductVariants_ProductVariantId` 
                        FOREIGN KEY (`ProductVariantId`) REFERENCES `ProductVariants` (`Id`) ON DELETE CASCADE,
                    CONSTRAINT `FK_ProductVariantSizes_Sizes_SizeId` 
                        FOREIGN KEY (`SizeId`) REFERENCES `Sizes` (`Id`) ON DELETE CASCADE
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createCartsTable = @"
                CREATE TABLE IF NOT EXISTS `Carts` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `UserId` int NOT NULL,
                    `ProductVariantId` int NOT NULL,
                    `SizeId` int NOT NULL,
                    `Quantity` int NOT NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    `UpdatedAt` datetime(6) NULL,
                    PRIMARY KEY (`Id`),
                    UNIQUE KEY `IX_Carts_UserId_ProductVariantId_SizeId` (`UserId`, `ProductVariantId`, `SizeId`),
                    KEY `IX_Carts_UserId` (`UserId`),
                    KEY `IX_Carts_ProductVariantId` (`ProductVariantId`),
                    KEY `IX_Carts_SizeId` (`SizeId`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createOrdersTable = @"
                CREATE TABLE IF NOT EXISTS `Orders` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `OrderNumber` varchar(255) NOT NULL,
                    `UserId` int NOT NULL,
                    `TotalAmount` decimal(18,2) NOT NULL,
                    `PaymentMethod` varchar(255) NOT NULL,
                    `PaymentStatus` varchar(255) NOT NULL,
                    `OrderStatus` varchar(255) NOT NULL,
                    `ShippingAddress` varchar(500) NULL,
                    `Phone` varchar(255) NULL,
                    `Notes` longtext NULL,
                    `VNPayTransactionNo` varchar(255) NULL,
                    `VNPayTransactionDate` datetime(6) NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    `UpdatedAt` datetime(6) NULL,
                    PRIMARY KEY (`Id`),
                    KEY `IX_Orders_UserId` (`UserId`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createOrderItemsTable = @"
                CREATE TABLE IF NOT EXISTS `OrderItems` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `OrderId` int NOT NULL,
                    `ProductId` int NOT NULL,
                    `ProductVariantId` int NOT NULL,
                    `SizeId` int NOT NULL,
                    `ProductName` varchar(255) NOT NULL,
                    `ColorName` varchar(255) NOT NULL,
                    `SizeName` varchar(255) NOT NULL,
                    `Price` decimal(18,2) NOT NULL,
                    `Quantity` int NOT NULL,
                    `SubTotal` decimal(18,2) NOT NULL,
                    PRIMARY KEY (`Id`),
                    KEY `IX_OrderItems_OrderId` (`OrderId`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createReviewsTable = @"
                CREATE TABLE IF NOT EXISTS `Reviews` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `ProductId` int NOT NULL,
                    `UserId` int NOT NULL,
                    `OrderId` int NOT NULL,
                    `OrderItemId` int NOT NULL,
                    `Rating` int NOT NULL,
                    `Comment` longtext NULL,
                    `ImageUrls` json NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    `UpdatedAt` datetime(6) NULL,
                    PRIMARY KEY (`Id`),
                    KEY `IX_Reviews_ProductId` (`ProductId`),
                    KEY `IX_Reviews_UserId` (`UserId`),
                    KEY `IX_Reviews_OrderId` (`OrderId`),
                    KEY `IX_Reviews_OrderItemId` (`OrderItemId`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createSlidersTable = @"
                CREATE TABLE IF NOT EXISTS `Sliders` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `ImageUrl` varchar(500) NOT NULL,
                    `DisplayOrder` int NOT NULL DEFAULT 0,
                    `IsActive` tinyint(1) NOT NULL DEFAULT 1,
                    `CreatedAt` datetime(6) NOT NULL,
                    `UpdatedAt` datetime(6) NULL,
                    PRIMARY KEY (`Id`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createNewsTable = @"
                CREATE TABLE IF NOT EXISTS `News` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `Title` varchar(255) NOT NULL,
                    `Excerpt` text NOT NULL,
                    `Content` longtext NULL,
                    `ImageUrl` varchar(500) NULL,
                    `Category` varchar(100) NULL,
                    `PublishedAt` datetime(6) NOT NULL,
                    `IsActive` tinyint(1) NOT NULL DEFAULT 1,
                    `CreatedAt` datetime(6) NOT NULL,
                    `UpdatedAt` datetime(6) NULL,
                    PRIMARY KEY (`Id`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createPasswordResetTokensTable = @"
                CREATE TABLE IF NOT EXISTS `PasswordResetTokens` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `UserId` int NOT NULL,
                    `Token` varchar(255) NOT NULL,
                    `ExpiresAt` datetime(6) NOT NULL,
                    `IsUsed` tinyint(1) NOT NULL DEFAULT 0,
                    `CreatedAt` datetime(6) NOT NULL,
                    PRIMARY KEY (`Id`),
                    UNIQUE KEY `IX_PasswordResetTokens_Token` (`Token`),
                    KEY `IX_PasswordResetTokens_UserId` (`UserId`),
                    CONSTRAINT `FK_PasswordResetTokens_Users_UserId` 
                        FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createNotificationsTable = @"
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
                    CONSTRAINT `FK_Notifications_Users_UserId` 
                        FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE,
                    CONSTRAINT `FK_Notifications_Orders_OrderId` 
                        FOREIGN KEY (`OrderId`) REFERENCES `Orders` (`Id`) ON DELETE SET NULL
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

                        var createReturnRequestsTable = @"
                            CREATE TABLE IF NOT EXISTS `ReturnRequests` (
                                `Id` int NOT NULL AUTO_INCREMENT,
                                `OrderId` int NOT NULL,
                                `UserId` int NOT NULL,
                                `ReturnStatus` varchar(50) NOT NULL DEFAULT 'ReturnRequested',
                                `Reason` varchar(255) NOT NULL,
                                `ReasonDetail` longtext NULL,
                                `RefundAmount` decimal(18,2) NOT NULL DEFAULT 0,
                                `RefundStatus` varchar(50) NULL,
                                `RefundProofImageUrl` varchar(500) NULL,
                                `AdminNotes` longtext NULL,
                                `RejectionReason` longtext NULL,
                                `RequestedAt` datetime(6) NOT NULL,
                                `ReviewedAt` datetime(6) NULL,
                                `RefundedAt` datetime(6) NULL,
                                `CreatedAt` datetime(6) NOT NULL,
                                `UpdatedAt` datetime(6) NULL,
                                PRIMARY KEY (`Id`),
                                KEY `IX_ReturnRequests_OrderId` (`OrderId`),
                                KEY `IX_ReturnRequests_UserId` (`UserId`),
                                KEY `IX_ReturnRequests_ReturnStatus` (`ReturnStatus`),
                                CONSTRAINT `FK_ReturnRequests_Orders_OrderId` 
                                    FOREIGN KEY (`OrderId`) REFERENCES `Orders` (`Id`) ON DELETE CASCADE,
                                CONSTRAINT `FK_ReturnRequests_Users_UserId` 
                                    FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
                            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createReturnRequestItemsTable = @"
                CREATE TABLE IF NOT EXISTS `ReturnRequestItems` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `ReturnRequestId` int NOT NULL,
                    `OrderItemId` int NOT NULL,
                    `Quantity` int NOT NULL,
                    `RefundAmount` decimal(18,2) NOT NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    PRIMARY KEY (`Id`),
                    KEY `IX_ReturnRequestItems_ReturnRequestId` (`ReturnRequestId`),
                    KEY `IX_ReturnRequestItems_OrderItemId` (`OrderItemId`),
                    CONSTRAINT `FK_ReturnRequestItems_ReturnRequests_ReturnRequestId` 
                        FOREIGN KEY (`ReturnRequestId`) REFERENCES `ReturnRequests` (`Id`) ON DELETE CASCADE,
                    CONSTRAINT `FK_ReturnRequestItems_OrderItems_OrderItemId` 
                        FOREIGN KEY (`OrderItemId`) REFERENCES `OrderItems` (`Id`) ON DELETE RESTRICT
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            var createReturnRequestImagesTable = @"
                CREATE TABLE IF NOT EXISTS `ReturnRequestImages` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `ReturnRequestId` int NOT NULL,
                    `ImageUrl` varchar(500) NOT NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    PRIMARY KEY (`Id`),
                    KEY `IX_ReturnRequestImages_ReturnRequestId` (`ReturnRequestId`),
                    CONSTRAINT `FK_ReturnRequestImages_ReturnRequests_ReturnRequestId` 
                        FOREIGN KEY (`ReturnRequestId`) REFERENCES `ReturnRequests` (`Id`) ON DELETE CASCADE
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            await _context.Database.ExecuteSqlRawAsync(createUsersTable);
            await _context.Database.ExecuteSqlRawAsync(createCategoriesTable);
            await _context.Database.ExecuteSqlRawAsync(createBrandsTable);
            await _context.Database.ExecuteSqlRawAsync(createColorsTable);
            await _context.Database.ExecuteSqlRawAsync(createSizesTable);
            await _context.Database.ExecuteSqlRawAsync(createProductsTable);
            await _context.Database.ExecuteSqlRawAsync(createProductVariantsTable);
            await _context.Database.ExecuteSqlRawAsync(createProductVariantSizesTable);
            await _context.Database.ExecuteSqlRawAsync(createCartsTable);
            await _context.Database.ExecuteSqlRawAsync(createOrdersTable);
            await _context.Database.ExecuteSqlRawAsync(createOrderItemsTable);
            await _context.Database.ExecuteSqlRawAsync(createReviewsTable);
            await _context.Database.ExecuteSqlRawAsync(createSlidersTable);
            await _context.Database.ExecuteSqlRawAsync(createNewsTable);
            await _context.Database.ExecuteSqlRawAsync(createPasswordResetTokensTable);
            await _context.Database.ExecuteSqlRawAsync(createNotificationsTable);
            await _context.Database.ExecuteSqlRawAsync(createReturnRequestsTable);
            await _context.Database.ExecuteSqlRawAsync(createReturnRequestItemsTable);
            await _context.Database.ExecuteSqlRawAsync(createReturnRequestImagesTable);
            
            // Migrate existing data if needed
            await MigrateExistingDataAsync();
        }
        catch (Exception ex)
        {
            throw;
        }
    }

    private async Task SeedAdminAsync()
    {
        var adminEmail = _configuration["Admin:Email"] ?? "admin@hoodlab.com";
        var adminPassword = _configuration["Admin:Password"] ?? "Admin@123";
        var adminFullName = _configuration["Admin:FullName"] ?? "Administrator";
        var adminPhone = _configuration["Admin:Phone"] ?? "0123456789";
        var adminAddress = _configuration["Admin:Address"] ?? "HoodLab Office";

        var existingAdmin = await _context.Users
            .FirstOrDefaultAsync(u => u.Email == adminEmail);

        if (existingAdmin == null)
        {
            var admin = new User
            {
                Email = adminEmail,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
                FullName = adminFullName,
                Phone = adminPhone,
                Address = adminAddress,
                Role = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _context.Users.Add(admin);
            await _context.SaveChangesAsync();
        }
    }

    private async Task MigrateExistingDataAsync()
    {
        try
        {
            // Kiểm tra và tạo bảng Reviews nếu chưa có
            try
            {
                var connection = _context.Database.GetDbConnection();
                await connection.OpenAsync();
                using var checkCommand = connection.CreateCommand();
                checkCommand.CommandText = @"
                    SELECT COUNT(*) 
                    FROM information_schema.tables 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'Reviews'";
                var result = await checkCommand.ExecuteScalarAsync();
                var reviewsExists = Convert.ToInt32(result) > 0;
                
                if (!reviewsExists)
                {
                    var createReviewsTable = @"
                        CREATE TABLE IF NOT EXISTS `Reviews` (
                            `Id` int NOT NULL AUTO_INCREMENT,
                            `ProductId` int NOT NULL,
                            `UserId` int NOT NULL,
                            `OrderId` int NOT NULL,
                            `OrderItemId` int NOT NULL,
                            `Rating` int NOT NULL,
                            `Comment` longtext NULL,
                            `CreatedAt` datetime(6) NOT NULL,
                            `UpdatedAt` datetime(6) NULL,
                            PRIMARY KEY (`Id`),
                            KEY `IX_Reviews_ProductId` (`ProductId`),
                            KEY `IX_Reviews_UserId` (`UserId`),
                            KEY `IX_Reviews_OrderId` (`OrderId`),
                            KEY `IX_Reviews_OrderItemId` (`OrderItemId`)
                        ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";
                    await _context.Database.ExecuteSqlRawAsync(createReviewsTable);
                }
                else
                {
                    // Kiểm tra và thêm cột ImageUrls nếu chưa có
                    try
                    {
                        var checkColumnQuery = @"
                            SELECT COUNT(*) 
                            FROM INFORMATION_SCHEMA.COLUMNS 
                            WHERE TABLE_SCHEMA = DATABASE() 
                            AND TABLE_NAME = 'Reviews' 
                            AND COLUMN_NAME = 'ImageUrls'";
                        
                        var columnCheckCommand = connection.CreateCommand();
                        columnCheckCommand.CommandText = checkColumnQuery;
                        var columnResult = await columnCheckCommand.ExecuteScalarAsync();
                        var columnExistsResult = Convert.ToInt32(columnResult) > 0;
                        
                        if (!columnExistsResult)
                        {
                            var addColumnQuery = @"ALTER TABLE `Reviews` ADD COLUMN `ImageUrls` json NULL AFTER `Comment`";
                            await _context.Database.ExecuteSqlRawAsync(addColumnQuery);
                        }
                    }
                    catch (Exception colEx)
                    {
                    }
                }
            }
            catch (Exception ex)
            {
            }
            
            // Kiểm tra xem bảng ProductVariants cũ có cột SizeId không
            var checkOldStructure = @"
                SELECT COUNT(*) 
                FROM information_schema.columns 
                WHERE table_schema = DATABASE() 
                AND table_name = 'ProductVariants' 
                AND column_name = 'SizeId'";
            
            var hasOldStructure = false;
            try
            {
                var connection = _context.Database.GetDbConnection();
                await connection.OpenAsync();
                using var command = connection.CreateCommand();
                command.CommandText = checkOldStructure;
                var result = await command.ExecuteScalarAsync();
                hasOldStructure = Convert.ToInt32(result) > 0;
            }
            catch
            {
                hasOldStructure = false;
            }

            // Luôn kiểm tra và xóa các cột cũ từ ProductVariants (kể cả khi không có dữ liệu cũ)
            if (hasOldStructure)
            {
                // Kiểm tra xem có cột Stock không (để đảm bảo có dữ liệu cũ)
                var hasStockColumn = false;
                try
                {
                    var checkStockColumn = @"
                        SELECT COUNT(*) 
                        FROM information_schema.columns 
                        WHERE table_schema = DATABASE() 
                        AND table_name = 'ProductVariants' 
                        AND column_name = 'Stock'";
                    var connection = _context.Database.GetDbConnection();
                    await connection.OpenAsync();
                    using var command = connection.CreateCommand();
                    command.CommandText = checkStockColumn;
                    var result = await command.ExecuteScalarAsync();
                    hasStockColumn = Convert.ToInt32(result) > 0;
                }
                catch
                {
                    hasStockColumn = false;
                }

                if (hasStockColumn)
                {
                    // Migrate dữ liệu từ ProductVariants cũ sang ProductVariantSizes
                    var migrateData = @"
                        INSERT INTO ProductVariantSizes (ProductVariantId, SizeId, Stock)
                        SELECT Id, SizeId, Stock 
                        FROM ProductVariants 
                        WHERE SizeId IS NOT NULL
                        AND NOT EXISTS (
                            SELECT 1 FROM ProductVariantSizes pvs 
                            WHERE pvs.ProductVariantId = ProductVariants.Id 
                            AND pvs.SizeId = ProductVariants.SizeId
                        )";
                    
                    await _context.Database.ExecuteSqlRawAsync(migrateData);
                }
                
                // Xóa các cột cũ từ ProductVariants
                // MySQL không hỗ trợ DROP COLUMN IF EXISTS, nên cần kiểm tra trước
                try
                {
                    var dropSizeId = @"
                        ALTER TABLE ProductVariants 
                        DROP COLUMN `SizeId`";
                    await _context.Database.ExecuteSqlRawAsync(dropSizeId);
                }
                catch (Exception ex)
                {
                }

                try
                {
                    var dropStock = @"
                        ALTER TABLE ProductVariants 
                        DROP COLUMN `Stock`";
                    await _context.Database.ExecuteSqlRawAsync(dropStock);
                }
                catch (Exception ex)
                {
                }
                
                // Cập nhật bảng Carts nếu chưa có SizeId
                var checkCartsSizeId = @"
                    SELECT COUNT(*) 
                    FROM information_schema.columns 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'Carts' 
                    AND column_name = 'SizeId'";
                
                var hasCartsSizeId = false;
                try
                {
                    var connection = _context.Database.GetDbConnection();
                    await connection.OpenAsync();
                    using var command = connection.CreateCommand();
                    command.CommandText = checkCartsSizeId;
                    var result = await command.ExecuteScalarAsync();
                    hasCartsSizeId = Convert.ToInt32(result) > 0;
                }
                catch
                {
                    hasCartsSizeId = false;
                }

                if (!hasCartsSizeId)
                {
                    var addSizeIdToCarts = @"
                        ALTER TABLE Carts 
                        ADD COLUMN `SizeId` int NOT NULL DEFAULT 0 AFTER `ProductVariantId`";
                    await _context.Database.ExecuteSqlRawAsync(addSizeIdToCarts);
                }

                // Cập nhật bảng OrderItems nếu chưa có SizeId
                var checkOrderItemsSizeId = @"
                    SELECT COUNT(*) 
                    FROM information_schema.columns 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'OrderItems' 
                    AND column_name = 'SizeId'";
                
                var hasOrderItemsSizeId = false;
                try
                {
                    var connection = _context.Database.GetDbConnection();
                    await connection.OpenAsync();
                    using var command = connection.CreateCommand();
                    command.CommandText = checkOrderItemsSizeId;
                    var result = await command.ExecuteScalarAsync();
                    hasOrderItemsSizeId = Convert.ToInt32(result) > 0;
                }
                catch
                {
                    hasOrderItemsSizeId = false;
                }

                if (!hasOrderItemsSizeId)
                {
                    var addSizeIdToOrderItems = @"
                        ALTER TABLE OrderItems 
                        ADD COLUMN `SizeId` int NOT NULL DEFAULT 0 AFTER `ProductVariantId`";
                    await _context.Database.ExecuteSqlRawAsync(addSizeIdToOrderItems);
                }
            }

            // Kiểm tra và tạo bảng Sliders nếu chưa có
            try
            {
                var connection = _context.Database.GetDbConnection();
                await connection.OpenAsync();
                using var checkCommand = connection.CreateCommand();
                checkCommand.CommandText = @"
                    SELECT COUNT(*) 
                    FROM information_schema.tables 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'Sliders'";
                var result = await checkCommand.ExecuteScalarAsync();
                var slidersExists = Convert.ToInt32(result) > 0;

                if (!slidersExists)
                {
                    var createSlidersTable = @"
                        CREATE TABLE IF NOT EXISTS `Sliders` (
                            `Id` int NOT NULL AUTO_INCREMENT,
                            `ImageUrl` varchar(500) NOT NULL,
                            `DisplayOrder` int NOT NULL DEFAULT 0,
                            `IsActive` tinyint(1) NOT NULL DEFAULT 1,
                            `CreatedAt` datetime(6) NOT NULL,
                            `UpdatedAt` datetime(6) NULL,
                            PRIMARY KEY (`Id`)
                        ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";
                    await _context.Database.ExecuteSqlRawAsync(createSlidersTable);
                }
            }
            catch (Exception ex)
            {
            }

            // Kiểm tra và tạo bảng News nếu chưa có
            try
            {
                var connection = _context.Database.GetDbConnection();
                await connection.OpenAsync();
                using var checkCommand = connection.CreateCommand();
                checkCommand.CommandText = @"
                    SELECT COUNT(*) 
                    FROM information_schema.tables 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'News'";
                var result = await checkCommand.ExecuteScalarAsync();
                var newsExists = Convert.ToInt32(result) > 0;

                if (!newsExists)
                {
                    var createNewsTable = @"
                        CREATE TABLE IF NOT EXISTS `News` (
                            `Id` int NOT NULL AUTO_INCREMENT,
                            `Title` varchar(255) NOT NULL,
                            `Excerpt` text NOT NULL,
                            `Content` longtext NULL,
                            `ImageUrl` varchar(500) NULL,
                            `Category` varchar(100) NULL,
                            `PublishedAt` datetime(6) NOT NULL,
                            `IsActive` tinyint(1) NOT NULL DEFAULT 1,
                            `CreatedAt` datetime(6) NOT NULL,
                            `UpdatedAt` datetime(6) NULL,
                            PRIMARY KEY (`Id`)
                        ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";
                    await _context.Database.ExecuteSqlRawAsync(createNewsTable);
                }
            }
            catch (Exception ex)
            {
            }

            // Kiểm tra và tạo bảng Notifications nếu chưa có
            try
            {
                var connection = _context.Database.GetDbConnection();
                await connection.OpenAsync();
                using var checkCommand = connection.CreateCommand();
                checkCommand.CommandText = @"
                    SELECT COUNT(*) 
                    FROM information_schema.tables 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'Notifications'";
                var result = await checkCommand.ExecuteScalarAsync();
                var notificationsExists = Convert.ToInt32(result) > 0;

                if (!notificationsExists)
                {
                    var createNotificationsTable = @"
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
                            CONSTRAINT `FK_Notifications_Users_UserId` 
                                FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE,
                            CONSTRAINT `FK_Notifications_Orders_OrderId` 
                                FOREIGN KEY (`OrderId`) REFERENCES `Orders` (`Id`) ON DELETE SET NULL
                        ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";
                    await _context.Database.ExecuteSqlRawAsync(createNotificationsTable);
                }
            }
            catch (Exception ex)
            {
            }
            
            // Luôn kiểm tra và xóa các cột cũ (kể cả khi không có cấu trúc cũ)
            // Đảm bảo ProductVariants không có SizeId và Stock
            try
            {
                // Xóa tất cả các index cũ có thể có (bao gồm cả typo)
                var indexNames = new[] { 
                    "IX_ProductVariants_ProductId_ColorId_SizeId",
                    "IX_ProducttVariants_ProductId_ColorId_SizeId" // Typo có thể có
                };
                
                foreach (var indexName in indexNames)
                {
                    try
                    {
                        var dropIndex = $@"
                            ALTER TABLE ProductVariants 
                            DROP INDEX `{indexName}`";
                        await _context.Database.ExecuteSqlRawAsync(dropIndex);
                    }
                    catch
                    {
                        // Index có thể không tồn tại
                    }
                }
            }
            catch (Exception ex)
            {
            }

            try
            {
                var checkSizeIdColumn = @"
                    SELECT COUNT(*) 
                    FROM information_schema.columns 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'ProductVariants' 
                    AND column_name = 'SizeId'";
                var connection = _context.Database.GetDbConnection();
                await connection.OpenAsync();
                using var command = connection.CreateCommand();
                command.CommandText = checkSizeIdColumn;
                var result = await command.ExecuteScalarAsync();
                var hasSizeIdColumn = Convert.ToInt32(result) > 0;
                
                if (hasSizeIdColumn)
                {
                    // Xóa lại index cũ một lần nữa để chắc chắn
                    var indexNames = new[] { 
                        "IX_ProductVariants_ProductId_ColorId_SizeId",
                        "IX_ProducttVariants_ProductId_ColorId_SizeId"
                    };
                    
                    foreach (var indexName in indexNames)
                    {
                        try
                        {
                            var dropIndex = $@"
                                ALTER TABLE ProductVariants 
                                DROP INDEX `{indexName}`";
                            await _context.Database.ExecuteSqlRawAsync(dropIndex);
                        }
                        catch
                        {
                            // Index có thể không tồn tại
                        }
                    }

                    var dropSizeId = @"
                        ALTER TABLE ProductVariants 
                        DROP COLUMN `SizeId`";
                    await _context.Database.ExecuteSqlRawAsync(dropSizeId);
                }
            }
            catch (Exception ex)
            {
            }

            try
            {
                var checkStockColumn = @"
                    SELECT COUNT(*) 
                    FROM information_schema.columns 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'ProductVariants' 
                    AND column_name = 'Stock'";
                var connection = _context.Database.GetDbConnection();
                await connection.OpenAsync();
                using var command = connection.CreateCommand();
                command.CommandText = checkStockColumn;
                var result = await command.ExecuteScalarAsync();
                var hasStockColumn = Convert.ToInt32(result) > 0;
                
                if (hasStockColumn)
                {
                    var dropStock = @"
                        ALTER TABLE ProductVariants 
                        DROP COLUMN `Stock`";
                    await _context.Database.ExecuteSqlRawAsync(dropStock);
                }
            }
            catch (Exception ex)
            {
            }

            if (!hasOldStructure)
            {
                // Nếu không có cấu trúc cũ, vẫn cần đảm bảo các bảng khác có SizeId
                // Đảm bảo bảng Carts có SizeId
                var checkCartsSizeId = @"
                    SELECT COUNT(*) 
                    FROM information_schema.columns 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'Carts' 
                    AND column_name = 'SizeId'";
                
                var hasCartsSizeId = false;
                try
                {
                    var connection = _context.Database.GetDbConnection();
                    await connection.OpenAsync();
                    using var command = connection.CreateCommand();
                    command.CommandText = checkCartsSizeId;
                    var result = await command.ExecuteScalarAsync();
                    hasCartsSizeId = Convert.ToInt32(result) > 0;
                }
                catch
                {
                    hasCartsSizeId = false;
                }

                if (!hasCartsSizeId)
                {
                    try
                    {
                        // Xóa index cũ trước (nếu có)
                        try
                        {
                            var dropOldCartIndex = @"
                                ALTER TABLE Carts 
                                DROP INDEX IF EXISTS `IX_Carts_UserId_ProductVariantId`";
                            await _context.Database.ExecuteSqlRawAsync(dropOldCartIndex);
                        }
                        catch
                        {
                            // Index có thể không tồn tại
                        }

                        var addSizeIdToCarts = @"
                            ALTER TABLE Carts 
                            ADD COLUMN `SizeId` int NOT NULL DEFAULT 0 AFTER `ProductVariantId`";
                        await _context.Database.ExecuteSqlRawAsync(addSizeIdToCarts);
                    }
                    catch (Exception ex)
                    {
                    }
                }

                // Đảm bảo bảng OrderItems có SizeId
                var checkOrderItemsSizeId = @"
                    SELECT COUNT(*) 
                    FROM information_schema.columns 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'OrderItems' 
                    AND column_name = 'SizeId'";
                
                var hasOrderItemsSizeId = false;
                try
                {
                    var connection = _context.Database.GetDbConnection();
                    await connection.OpenAsync();
                    using var command = connection.CreateCommand();
                    command.CommandText = checkOrderItemsSizeId;
                    var result = await command.ExecuteScalarAsync();
                    hasOrderItemsSizeId = Convert.ToInt32(result) > 0;
                }
                catch
                {
                    hasOrderItemsSizeId = false;
                }

                if (!hasOrderItemsSizeId)
                {
                    try
                    {
                        var addSizeIdToOrderItems = @"
                            ALTER TABLE OrderItems 
                            ADD COLUMN `SizeId` int NOT NULL DEFAULT 0 AFTER `ProductVariantId`";
                        await _context.Database.ExecuteSqlRawAsync(addSizeIdToOrderItems);
                    }
                    catch (Exception ex)
                    {
                    }
                }

                // Đảm bảo bảng Orders có các cột VNPay
                var checkOrdersVNPayTransactionNo = @"
                    SELECT COUNT(*) 
                    FROM information_schema.columns 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'Orders' 
                    AND column_name = 'VNPayTransactionNo'";
                
                var hasVNPayTransactionNo = false;
                try
                {
                    var connection = _context.Database.GetDbConnection();
                    await connection.OpenAsync();
                    using var command = connection.CreateCommand();
                    command.CommandText = checkOrdersVNPayTransactionNo;
                    var result = await command.ExecuteScalarAsync();
                    hasVNPayTransactionNo = Convert.ToInt32(result) > 0;
                }
                catch
                {
                    hasVNPayTransactionNo = false;
                }

                if (!hasVNPayTransactionNo)
                {
                    try
                    {
                        var addVNPayTransactionNo = @"
                            ALTER TABLE Orders 
                            ADD COLUMN `VNPayTransactionNo` varchar(255) NULL AFTER `Notes`";
                        await _context.Database.ExecuteSqlRawAsync(addVNPayTransactionNo);
                    }
                    catch (Exception ex)
                    {
                    }
                }

                var checkOrdersVNPayTransactionDate = @"
                    SELECT COUNT(*) 
                    FROM information_schema.columns 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'Orders' 
                    AND column_name = 'VNPayTransactionDate'";
                
                var hasVNPayTransactionDate = false;
                try
                {
                    var connection = _context.Database.GetDbConnection();
                    await connection.OpenAsync();
                    using var command = connection.CreateCommand();
                    command.CommandText = checkOrdersVNPayTransactionDate;
                    var result = await command.ExecuteScalarAsync();
                    hasVNPayTransactionDate = Convert.ToInt32(result) > 0;
                }
                catch
                {
                    hasVNPayTransactionDate = false;
                }

                if (!hasVNPayTransactionDate)
                {
                    try
                    {
                        var addVNPayTransactionDate = @"
                            ALTER TABLE Orders 
                            ADD COLUMN `VNPayTransactionDate` datetime(6) NULL AFTER `VNPayTransactionNo`";
                        await _context.Database.ExecuteSqlRawAsync(addVNPayTransactionDate);
                    }
                    catch (Exception ex)
                    {
                    }
                }

                // Đảm bảo bảng ReturnRequests tồn tại
                var checkReturnRequestsExists = @"
                    SELECT COUNT(*) 
                    FROM information_schema.tables 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'ReturnRequests'";
                
                var returnRequestsExists = false;
                try
                {
                    var connection = _context.Database.GetDbConnection();
                    await connection.OpenAsync();
                    using var command = connection.CreateCommand();
                    command.CommandText = checkReturnRequestsExists;
                    var result = await command.ExecuteScalarAsync();
                    returnRequestsExists = Convert.ToInt32(result) > 0;
                }
                catch
                {
                    returnRequestsExists = false;
                }

                if (!returnRequestsExists)
                {
                    try
                    {
                        var createReturnRequestsTable = @"
                            CREATE TABLE IF NOT EXISTS `ReturnRequests` (
                                `Id` int NOT NULL AUTO_INCREMENT,
                                `OrderId` int NOT NULL,
                                `UserId` int NOT NULL,
                                `ReturnStatus` varchar(50) NOT NULL DEFAULT 'ReturnRequested',
                                `Reason` varchar(255) NOT NULL,
                                `ReasonDetail` longtext NULL,
                                `RefundAmount` decimal(18,2) NOT NULL DEFAULT 0,
                                `RefundStatus` varchar(50) NULL,
                                `RefundProofImageUrl` varchar(500) NULL,
                                `AdminNotes` longtext NULL,
                                `RejectionReason` longtext NULL,
                                `RequestedAt` datetime(6) NOT NULL,
                                `ReviewedAt` datetime(6) NULL,
                                `RefundedAt` datetime(6) NULL,
                                `CreatedAt` datetime(6) NOT NULL,
                                `UpdatedAt` datetime(6) NULL,
                                PRIMARY KEY (`Id`),
                                KEY `IX_ReturnRequests_OrderId` (`OrderId`),
                                KEY `IX_ReturnRequests_UserId` (`UserId`),
                                KEY `IX_ReturnRequests_ReturnStatus` (`ReturnStatus`),
                                CONSTRAINT `FK_ReturnRequests_Orders_OrderId` 
                                    FOREIGN KEY (`OrderId`) REFERENCES `Orders` (`Id`) ON DELETE CASCADE,
                                CONSTRAINT `FK_ReturnRequests_Users_UserId` 
                                    FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
                            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";
                        await _context.Database.ExecuteSqlRawAsync(createReturnRequestsTable);

                        var createReturnRequestItemsTable = @"
                            CREATE TABLE IF NOT EXISTS `ReturnRequestItems` (
                                `Id` int NOT NULL AUTO_INCREMENT,
                                `ReturnRequestId` int NOT NULL,
                                `OrderItemId` int NOT NULL,
                                `Quantity` int NOT NULL,
                                `RefundAmount` decimal(18,2) NOT NULL,
                                `CreatedAt` datetime(6) NOT NULL,
                                PRIMARY KEY (`Id`),
                                KEY `IX_ReturnRequestItems_ReturnRequestId` (`ReturnRequestId`),
                                KEY `IX_ReturnRequestItems_OrderItemId` (`OrderItemId`),
                                CONSTRAINT `FK_ReturnRequestItems_ReturnRequests_ReturnRequestId` 
                                    FOREIGN KEY (`ReturnRequestId`) REFERENCES `ReturnRequests` (`Id`) ON DELETE CASCADE,
                                CONSTRAINT `FK_ReturnRequestItems_OrderItems_OrderItemId` 
                                    FOREIGN KEY (`OrderItemId`) REFERENCES `OrderItems` (`Id`) ON DELETE RESTRICT
                            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";
                        await _context.Database.ExecuteSqlRawAsync(createReturnRequestItemsTable);

                        var createReturnRequestImagesTable = @"
                            CREATE TABLE IF NOT EXISTS `ReturnRequestImages` (
                                `Id` int NOT NULL AUTO_INCREMENT,
                                `ReturnRequestId` int NOT NULL,
                                `ImageUrl` varchar(500) NOT NULL,
                                `CreatedAt` datetime(6) NOT NULL,
                                PRIMARY KEY (`Id`),
                                KEY `IX_ReturnRequestImages_ReturnRequestId` (`ReturnRequestId`),
                                CONSTRAINT `FK_ReturnRequestImages_ReturnRequests_ReturnRequestId` 
                                    FOREIGN KEY (`ReturnRequestId`) REFERENCES `ReturnRequests` (`Id`) ON DELETE CASCADE
                            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";
                        await _context.Database.ExecuteSqlRawAsync(createReturnRequestImagesTable);
                    }
                    catch (Exception ex)
                    {
                    }
                }

                // Đảm bảo cột RefundProofImageUrl tồn tại trong bảng ReturnRequests
                // Kiểm tra xem bảng ReturnRequests có tồn tại không
                var checkReturnRequestsTableExists = @"
                    SELECT COUNT(*) 
                    FROM information_schema.tables 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'ReturnRequests'";
                
                var returnRequestsTableExists = false;
                try
                {
                    var connection = _context.Database.GetDbConnection();
                    if (connection.State != System.Data.ConnectionState.Open)
                    {
                        await connection.OpenAsync();
                    }
                    using var checkTableCommand = connection.CreateCommand();
                    checkTableCommand.CommandText = checkReturnRequestsTableExists;
                    var tableResult = await checkTableCommand.ExecuteScalarAsync();
                    returnRequestsTableExists = Convert.ToInt32(tableResult) > 0;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Lỗi khi kiểm tra bảng ReturnRequests: {ex.Message}");
                    returnRequestsTableExists = false;
                }

                if (returnRequestsTableExists)
                {
                    try
                    {
                        var checkRefundProofImageUrl = @"
                            SELECT COUNT(*) 
                            FROM information_schema.columns 
                            WHERE table_schema = DATABASE() 
                            AND table_name = 'ReturnRequests' 
                            AND column_name = 'RefundProofImageUrl'";
                        
                        var connection = _context.Database.GetDbConnection();
                        if (connection.State != System.Data.ConnectionState.Open)
                        {
                            await connection.OpenAsync();
                        }
                        using var command = connection.CreateCommand();
                        command.CommandText = checkRefundProofImageUrl;
                        var result = await command.ExecuteScalarAsync();
                        var columnExists = Convert.ToInt32(result) > 0;

                        if (!columnExists)
                        {
                            var addRefundProofImageUrlColumn = @"
                                ALTER TABLE `ReturnRequests` 
                                ADD COLUMN `RefundProofImageUrl` varchar(500) NULL 
                                AFTER `RefundStatus`";
                            await _context.Database.ExecuteSqlRawAsync(addRefundProofImageUrlColumn);
                            Console.WriteLine("✅ Đã thêm cột RefundProofImageUrl vào bảng ReturnRequests");
                        }
                        else
                        {
                            Console.WriteLine("ℹ️ Cột RefundProofImageUrl đã tồn tại trong bảng ReturnRequests");
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"❌ Lỗi khi thêm cột RefundProofImageUrl: {ex.Message}");
                        Console.WriteLine($"Stack trace: {ex.StackTrace}");
                        // Vẫn tiếp tục, không throw để không block app startup
                    }
                }
                else
                {
                    Console.WriteLine("ℹ️ Bảng ReturnRequests chưa tồn tại, sẽ được tạo với cột RefundProofImageUrl");
                }

                // Đảm bảo bảng ProductVariantSizes tồn tại
                var checkProductVariantSizesExists = @"
                    SELECT COUNT(*) 
                    FROM information_schema.tables 
                    WHERE table_schema = DATABASE() 
                    AND table_name = 'ProductVariantSizes'";
                
                var productVariantSizesExists = false;
                try
                {
                    var connection = _context.Database.GetDbConnection();
                    await connection.OpenAsync();
                    using var command = connection.CreateCommand();
                    command.CommandText = checkProductVariantSizesExists;
                    var result = await command.ExecuteScalarAsync();
                    productVariantSizesExists = Convert.ToInt32(result) > 0;
                }
                catch
                {
                    productVariantSizesExists = false;
                }

                if (!productVariantSizesExists)
                {
                    try
                    {
                        var createProductVariantSizesTable = @"
                            CREATE TABLE IF NOT EXISTS `ProductVariantSizes` (
                                `Id` int NOT NULL AUTO_INCREMENT,
                                `ProductVariantId` int NOT NULL,
                                `SizeId` int NOT NULL,
                                `Stock` int NOT NULL,
                                PRIMARY KEY (`Id`),
                                UNIQUE KEY `IX_ProductVariantSizes_ProductVariantId_SizeId` (`ProductVariantId`, `SizeId`),
                                KEY `IX_ProductVariantSizes_ProductVariantId` (`ProductVariantId`),
                                KEY `IX_ProductVariantSizes_SizeId` (`SizeId`),
                                CONSTRAINT `FK_ProductVariantSizes_ProductVariants_ProductVariantId` 
                                    FOREIGN KEY (`ProductVariantId`) REFERENCES `ProductVariants` (`Id`) ON DELETE CASCADE,
                                CONSTRAINT `FK_ProductVariantSizes_Sizes_SizeId` 
                                    FOREIGN KEY (`SizeId`) REFERENCES `Sizes` (`Id`) ON DELETE CASCADE
                            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";
                        await _context.Database.ExecuteSqlRawAsync(createProductVariantSizesTable);
                    }
                    catch (Exception ex)
                    {
                    }
                }

                // Đảm bảo unique index cho ProductVariants đúng
                try
                {
                    // Xóa index cũ nếu có
                    var dropOldIndex = @"
                        ALTER TABLE ProductVariants 
                        DROP INDEX IF EXISTS `IX_ProductVariants_ProductId_ColorId_SizeId`";
                    await _context.Database.ExecuteSqlRawAsync(dropOldIndex);
                    
                    // Thêm index mới nếu chưa có
                    var addNewIndex = @"
                        ALTER TABLE ProductVariants 
                        ADD UNIQUE KEY IF NOT EXISTS `IX_ProductVariants_ProductId_ColorId` (`ProductId`, `ColorId`)";
                    await _context.Database.ExecuteSqlRawAsync(addNewIndex);
                }
                catch (Exception ex)
                {
                }

                // Đảm bảo unique index cho Carts đúng
                try
                {
                    var dropOldCartIndex = @"
                        ALTER TABLE Carts 
                        DROP INDEX IF EXISTS `IX_Carts_UserId_ProductVariantId`";
                    await _context.Database.ExecuteSqlRawAsync(dropOldCartIndex);
                    
                    var addNewCartIndex = @"
                        ALTER TABLE Carts 
                        ADD UNIQUE KEY IF NOT EXISTS `IX_Carts_UserId_ProductVariantId_SizeId` (`UserId`, `ProductVariantId`, `SizeId`)";
                    await _context.Database.ExecuteSqlRawAsync(addNewCartIndex);
                }
                catch (Exception ex)
                {
                }
            }
        }
        catch (Exception ex)
        {
            // Không throw để không chặn việc khởi động ứng dụng
        }
    }
}

