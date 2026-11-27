-- ============================================================
-- GP 通用开发平台 数据库初始化脚本 (MySQL 8)
-- 说明：程序首次启动时也会通过 DbInitializer 自动建表 + 种子数据，
--       本脚本供手动初始化或生产部署使用。
-- 默认库名：gp_platform（与 appsettings.json 保持一致）
-- ============================================================

CREATE DATABASE IF NOT EXISTS `gp_platform`
    DEFAULT CHARACTER SET utf8mb4
    COLLATE utf8mb4_general_ci;

USE `gp_platform`;

-- ------------------------------------------------------------
-- 用户表
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `users` (
    `Id`           BIGINT       NOT NULL AUTO_INCREMENT,
    `UserName`     VARCHAR(64)  NOT NULL,
    `DisplayName`  VARCHAR(128) NOT NULL,
    `PasswordHash` VARCHAR(128) NOT NULL,
    `Email`        VARCHAR(256) NULL,
    `IsEnabled`    TINYINT(1)   NOT NULL DEFAULT 1,
    `Avatar`       VARCHAR(256) NULL,
    `CreatedAt`    DATETIME     NOT NULL,
    `MenuOverride` TINYINT(1)   NOT NULL DEFAULT 0,
    PRIMARY KEY (`Id`),
    UNIQUE KEY `uk_users_username` (`UserName`)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

-- ------------------------------------------------------------
-- 角色表
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `roles` (
    `Id`          BIGINT       NOT NULL AUTO_INCREMENT,
    `RoleCode`    VARCHAR(64)  NOT NULL,
    `RoleName`    VARCHAR(128) NOT NULL,
    `Description` VARCHAR(512) NULL,
    PRIMARY KEY (`Id`),
    UNIQUE KEY `uk_roles_code` (`RoleCode`)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

-- ------------------------------------------------------------
-- 菜单表（数据驱动菜单，WpfTypeName 用于反射打开页面）
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `menus` (
    `Id`          BIGINT       NOT NULL AUTO_INCREMENT,
    `ParentId`    BIGINT       NOT NULL DEFAULT 0,
    `Name`        VARCHAR(128) NOT NULL,
    `NameEn`      VARCHAR(128) NOT NULL,
    `WpfTypeName` VARCHAR(256) NULL,
    `Icon`        VARCHAR(128) NULL,
    `Sort`        INT          NOT NULL DEFAULT 0,
    `IsVisible`   TINYINT(1)   NOT NULL DEFAULT 1,
    `IsPlugin`    TINYINT(1)   NOT NULL DEFAULT 0,
    PRIMARY KEY (`Id`),
    KEY `idx_menus_parent` (`ParentId`)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

-- ------------------------------------------------------------
-- 用户-角色关联表
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `user_roles` (
    `Id`     BIGINT NOT NULL AUTO_INCREMENT,
    `UserId` BIGINT NOT NULL,
    `RoleId` BIGINT NOT NULL,
    PRIMARY KEY (`Id`),
    UNIQUE KEY `uk_user_role` (`UserId`, `RoleId`)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

-- ------------------------------------------------------------
-- 角色-菜单关联表
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `role_menus` (
    `Id`     BIGINT NOT NULL AUTO_INCREMENT,
    `RoleId` BIGINT NOT NULL,
    `MenuId` BIGINT NOT NULL,
    PRIMARY KEY (`Id`),
    UNIQUE KEY `uk_role_menu` (`RoleId`, `MenuId`)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

-- ------------------------------------------------------------
-- 用户-菜单直授关联表（用户级权限，与角色菜单取并集）
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `user_menus` (
    `Id`     BIGINT NOT NULL AUTO_INCREMENT,
    `UserId` BIGINT NOT NULL,
    `MenuId` BIGINT NOT NULL,
    PRIMARY KEY (`Id`),
    UNIQUE KEY `uk_user_menu` (`UserId`, `MenuId`)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

-- ------------------------------------------------------------
-- 日志表
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `logs` (
    `Id`            BIGINT       NOT NULL AUTO_INCREMENT,
    `Level`         VARCHAR(16)  NOT NULL DEFAULT 'Info',
    `Message`       TEXT         NOT NULL,
    `ExceptionText` TEXT         NULL,
    `Source`        VARCHAR(256) NULL,
    `UserId`        BIGINT       NULL,
    `UserName`      VARCHAR(64)  NULL,
    `CreatedAt`     DATETIME     NOT NULL,
    PRIMARY KEY (`Id`),
    KEY `idx_logs_level` (`Level`),
    KEY `idx_logs_created` (`CreatedAt`)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

-- ------------------------------------------------------------
-- 数据库备份设置表（单行配置，Id 固定为 1）
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `backup_settings` (
    `Id`             BIGINT       NOT NULL,
    `AutoBackup`     TINYINT(1)   NOT NULL DEFAULT 0,
    `BackupTime`     VARCHAR(5)   NOT NULL DEFAULT '02:00',
    `RetentionDays`  INT          NOT NULL DEFAULT 30,
    `BackupDirectory` VARCHAR(512) NULL,
    `LastBackupTime` DATETIME     NULL,
    `LastBackupFile` VARCHAR(1024) NULL,
    PRIMARY KEY (`Id`)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

INSERT INTO `backup_settings` (`Id`, `AutoBackup`, `BackupTime`, `RetentionDays`)
VALUES (1, 0, '02:00', 30)
ON DUPLICATE KEY UPDATE `Id` = VALUES(`Id`);

-- ============================================================
-- 种子数据
-- ============================================================

-- 角色
INSERT INTO `roles` (`RoleCode`, `RoleName`, `Description`) VALUES
    ('admin', '管理员',   '拥有全部权限'),
    ('user',  '普通用户', '基础权限')
ON DUPLICATE KEY UPDATE `RoleName` = VALUES(`RoleName`);

-- 管理员账号（admin / admin123，密码为 MD5 哈希）
-- MD5('admin123') = 0192023a7bbd73250516f069df18b500
INSERT INTO `users` (`UserName`, `DisplayName`, `PasswordHash`, `Email`, `IsEnabled`, `CreatedAt`) VALUES
    ('admin', '系统管理员', '0192023a7bbd73250516f069df18b500', 'admin@example.com', 1, NOW())
ON DUPLICATE KEY UPDATE `DisplayName` = VALUES(`DisplayName`);

-- 菜单
INSERT INTO `menus` (`Id`, `ParentId`, `Name`, `NameEn`, `WpfTypeName`, `Icon`, `Sort`, `IsVisible`, `IsPlugin`) VALUES
    (1,  0, '首页',     'Home',          'GP.Presentation.Views.HomeView',            'Home',        1,  1, 0),
    (10, 0, '系统管理', 'System',        NULL,                                        'Cog',         10, 1, 0),
    (11, 10, '用户管理', 'User Management', 'GP.Plugins.UserManagement.Views.UserManagementView', 'AccountGroup', 1, 1, 1),
    (12, 10, '日志管理', 'Logs',          'GP.Presentation.Views.LogViewerView',        'FileDocument', 2, 1, 0),
    (13, 10, '数据库备份', 'Database Backup', 'GP.Presentation.Views.BackupView',          'Database',     3, 1, 0),
    (20, 0, '报表中心', 'Reports',       NULL,                                        'ChartBar',    20, 1, 0),
    (21, 20, '报表列表', 'Report List',  'GP.Plugins.ReportCenter.Views.ReportCenterView', 'ChartBox', 1, 1, 1),
    (90, 0, '关于',     'About',         'GP.Presentation.Views.AboutView',           'Information', 90, 1, 0)
ON DUPLICATE KEY UPDATE `Name` = VALUES(`Name`);

-- 用户-角色关联
INSERT INTO `user_roles` (`UserId`, `RoleId`)
SELECT u.`Id`, r.`Id`
FROM `users` u JOIN `roles` r ON r.`RoleCode` = 'admin'
WHERE u.`UserName` = 'admin'
ON DUPLICATE KEY UPDATE `RoleId` = VALUES(`RoleId`);

-- 角色-菜单关联
-- 管理员：全部菜单（含日志管理）
INSERT INTO `role_menus` (`RoleId`, `MenuId`)
SELECT r.`Id`, m.`Id`
FROM `roles` r JOIN `menus` m
WHERE r.`RoleCode` = 'admin'
ON DUPLICATE KEY UPDATE `MenuId` = VALUES(`MenuId`);

-- 普通用户：首页、报表中心、报表列表、关于
INSERT INTO `role_menus` (`RoleId`, `MenuId`)
SELECT r.`Id`, m.`Id`
FROM `roles` r JOIN `menus` m
WHERE r.`RoleCode` = 'user' AND m.`Id` IN (1, 20, 21, 90)
ON DUPLICATE KEY UPDATE `MenuId` = VALUES(`MenuId`);

-- ============================================================
-- 平台级表（系统监控 / 告警 / 审计 / 流水号 / 操作权限）
-- 说明：程序启动时 IAppHost 也会自动建这些表，此脚本用于离线初始化与版本归档
-- ============================================================

CREATE TABLE IF NOT EXISTS `settings` (
    `Id`        BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `Category`  VARCHAR(64) NOT NULL DEFAULT 'General',
    `Key`       VARCHAR(128) NOT NULL,
    `Value`     TEXT NULL,
    `ValueType` VARCHAR(32) NOT NULL DEFAULT 'String',
    `DefaultValue` TEXT NULL,
    `Description` VARCHAR(512) NULL,
    `IsEditable` TINYINT(1) NOT NULL DEFAULT 1,
    `UpdatedAt` DATETIME NULL,
    `UpdatedBy` VARCHAR(64) NULL,
    UNIQUE KEY `uk_settings` (`Category`, `Key`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `alarms` (
    `Id`       BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `Code`     VARCHAR(128) NOT NULL,
    `Source`   VARCHAR(128) NOT NULL DEFAULT '',
    `Level`    VARCHAR(32) NOT NULL DEFAULT 'Error',
    `Message`  VARCHAR(1024) NOT NULL DEFAULT '',
    `State`    VARCHAR(32) NOT NULL DEFAULT 'Active',
    `Count`    INT NOT NULL DEFAULT 1,
    `OccurredAt` DATETIME NOT NULL,
    `AcknowledgedAt` DATETIME NULL,
    `AcknowledgedBy` VARCHAR(64) NULL,
    `ClearedAt` DATETIME NULL,
    `Data`     TEXT NULL,
    KEY `ix_alarms_code_state` (`Code`, `State`),
    KEY `ix_alarms_occurred` (`OccurredAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `audit_logs` (
    `Id`          BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `UserId`      BIGINT NULL,
    `UserName`    VARCHAR(64) NULL,
    `Action`      VARCHAR(32) NOT NULL DEFAULT 'Update',
    `EntityName`  VARCHAR(128) NULL,
    `EntityId`    VARCHAR(64) NULL,
    `Description` VARCHAR(1024) NULL,
    `OldValue`    TEXT NULL,
    `NewValue`    TEXT NULL,
    `IpAddress`   VARCHAR(64) NULL,
    `CreatedAt`   DATETIME NOT NULL,
    KEY `ix_audit_created` (`CreatedAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `sequences` (
    `Id`           BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `SeqKey`       VARCHAR(64) NOT NULL,
    `BusinessDate` DATETIME NOT NULL,
    `CurrentValue` BIGINT NOT NULL DEFAULT 0,
    `UpdatedAt`    DATETIME NULL,
    UNIQUE KEY `uk_sequences` (`SeqKey`, `BusinessDate`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `role_permissions` (
    `Id`             BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `RoleId`         BIGINT NOT NULL,
    `PermissionCode` VARCHAR(128) NOT NULL,
    `Description`    VARCHAR(256) NULL,
    UNIQUE KEY `uk_role_permissions` (`RoleId`, `PermissionCode`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- 系统监控菜单（Id 15，挂在系统管理下）
INSERT INTO `menus` (`Id`, `ParentId`, `Name`, `NameEn`, `WpfTypeName`, `Icon`, `Sort`, `IsVisible`, `IsPlugin`)
VALUES (15, 10, '系统监控', 'System Monitor', 'GP.Presentation.Views.SystemMonitorView', 'MonitorDashboard', 5, 1, 0)
ON DUPLICATE KEY UPDATE `WpfTypeName` = VALUES(`WpfTypeName`);

-- 管理员超级权限；普通用户基础权限
INSERT INTO `role_permissions` (`RoleId`, `PermissionCode`, `Description`)
SELECT r.`Id`, '*', '超级权限' FROM `roles` r WHERE r.`RoleCode` = 'admin';

INSERT INTO `role_permissions` (`RoleId`, `PermissionCode`, `Description`)
SELECT r.`Id`, 'system.viewDashboard', '查看系统监控' FROM `roles` r WHERE r.`RoleCode` = 'user';

INSERT INTO `role_permissions` (`RoleId`, `PermissionCode`, `Description`)
SELECT r.`Id`, 'report.view', '查看报表' FROM `roles` r WHERE r.`RoleCode` = 'user';
