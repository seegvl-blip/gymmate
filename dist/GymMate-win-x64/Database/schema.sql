-- GymMate · схема базы данных Microsoft SQL Server
-- Скрипт встроен в приложение и выполняется при запуске.
-- База данных создаётся автоматически, таблицы — только если их ещё нет.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users
    (
        Id              INT             IDENTITY(1,1) NOT NULL
                        CONSTRAINT PK_Users PRIMARY KEY,
        Email           NVARCHAR(256)   COLLATE Latin1_General_CI_AS NOT NULL,
        PasswordHash    NVARCHAR(200)   NOT NULL,
        PasswordSalt    NVARCHAR(100)   NOT NULL,
        Name            NVARCHAR(100)   NOT NULL,
        Age             INT             NOT NULL
                        CONSTRAINT DF_Users_Age DEFAULT (25)
                        CONSTRAINT CK_Users_Age CHECK (Age BETWEEN 14 AND 99),
        City            NVARCHAR(100)   NOT NULL
                        CONSTRAINT DF_Users_City DEFAULT (N'Москва'),
        Gym             NVARCHAR(200)   NOT NULL
                        CONSTRAINT DF_Users_Gym DEFAULT (N'World Class, Тверская'),
        Goal            NVARCHAR(50)    NOT NULL
                        CONSTRAINT DF_Users_Goal DEFAULT (N'Сила'),
        Level           NVARCHAR(50)    NOT NULL
                        CONSTRAINT DF_Users_Level DEFAULT (N'Средний уровень'),
        Bio             NVARCHAR(1000)  NOT NULL
                        CONSTRAINT DF_Users_Bio DEFAULT (N''),
        Schedule        NVARCHAR(200)   NOT NULL
                        CONSTRAINT DF_Users_Schedule DEFAULT (N'Пн, Ср, Пт · вечер'),
        Role            NVARCHAR(20)    NOT NULL
                        CONSTRAINT DF_Users_Role DEFAULT (N'trainee')
                        CONSTRAINT CK_Users_Role
                            CHECK (Role IN (N'trainee', N'trainer', N'manager', N'admin')),
        RoleChosen      BIT             NOT NULL
                        CONSTRAINT DF_Users_RoleChosen DEFAULT (0),
        Phone           NVARCHAR(20)    NULL,
        PhoneVerified   BIT             NOT NULL
                        CONSTRAINT DF_Users_PhoneVerified DEFAULT (0),
        AvatarPath      NVARCHAR(500)   NULL,
        JoinedAt        DATETIME2(3)    NOT NULL,
        CONSTRAINT UQ_Users_Email UNIQUE (Email)
    );
END;

-- Миграция существующей базы: подтверждение номера телефона.
IF COL_LENGTH(N'dbo.Users', N'Phone') IS NULL
BEGIN
    ALTER TABLE dbo.Users
        ADD Phone NVARCHAR(20) NULL;
END;

IF COL_LENGTH(N'dbo.Users', N'PhoneVerified') IS NULL
BEGIN
    ALTER TABLE dbo.Users
        ADD PhoneVerified BIT NOT NULL
            CONSTRAINT DF_Users_PhoneVerified DEFAULT (0);
END;

-- Миграция существующей базы: аватары пользователей.
IF COL_LENGTH(N'dbo.Users', N'AvatarPath') IS NULL
BEGIN
    ALTER TABLE dbo.Users
        ADD AvatarPath NVARCHAR(500) NULL;
END;

-- Миграция существующей базы: роли появились позже.
IF COL_LENGTH(N'dbo.Users', N'Role') IS NULL
BEGIN
    ALTER TABLE dbo.Users
        ADD Role NVARCHAR(20) NOT NULL
            CONSTRAINT DF_Users_Role DEFAULT (N'trainee');

    ALTER TABLE dbo.Users
        ADD CONSTRAINT CK_Users_Role
            CHECK (Role IN (N'trainee', N'trainer', N'manager', N'admin'));
END;

IF COL_LENGTH(N'dbo.Users', N'RoleChosen') IS NULL
BEGIN
    -- Для уже существующих аккаунтов считаем роль выбранной,
    -- чтобы не показывать им экран выбора после обновления.
    ALTER TABLE dbo.Users
        ADD RoleChosen BIT NOT NULL
            CONSTRAINT DF_Users_RoleChosen DEFAULT (1);
END;

-- Миграция: добавлена роль администратора.
IF EXISTS
(
    SELECT 1
    FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Users')
      AND name = N'CK_Users_Role'
      AND definition NOT LIKE N'%admin%'
)
BEGIN
    ALTER TABLE dbo.Users DROP CONSTRAINT CK_Users_Role;
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Users')
      AND name = N'CK_Users_Role'
)
BEGIN
    ALTER TABLE dbo.Users
        ADD CONSTRAINT CK_Users_Role
            CHECK (Role IN (N'trainee', N'trainer', N'manager', N'admin'));
END;

IF OBJECT_ID(N'dbo.CheckIns', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CheckIns
    (
        Id                 INT            IDENTITY(1,1) NOT NULL
                           CONSTRAINT PK_CheckIns PRIMARY KEY,
        UserId             INT            NOT NULL,
        CheckedInAt        DATETIME2(3)   NOT NULL,
        Activity           NVARCHAR(200)  NOT NULL
                           CONSTRAINT DF_CheckIns_Activity DEFAULT (N''),
        LookingForPartner  BIT            NOT NULL
                           CONSTRAINT DF_CheckIns_LookingForPartner DEFAULT (0),
        MatchPercent       INT            NOT NULL
                           CONSTRAINT DF_CheckIns_MatchPercent DEFAULT (75)
                           CONSTRAINT CK_CheckIns_MatchPercent CHECK (MatchPercent BETWEEN 0 AND 100),
        CONSTRAINT FK_CheckIns_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_CheckIns_User_Time'
      AND object_id = OBJECT_ID(N'dbo.CheckIns')
)
BEGIN
    CREATE INDEX IX_CheckIns_User_Time
        ON dbo.CheckIns (UserId, CheckedInAt DESC);
END;

IF OBJECT_ID(N'dbo.PartnerRequests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PartnerRequests
    (
        Id          INT            IDENTITY(1,1) NOT NULL
                    CONSTRAINT PK_PartnerRequests PRIMARY KEY,
        FromUserId  INT            NOT NULL,
        ToUserId    INT            NOT NULL,
        Status      NVARCHAR(20)   NOT NULL
                    CONSTRAINT DF_PartnerRequests_Status DEFAULT (N'pending')
                    CONSTRAINT CK_PartnerRequests_Status
                        CHECK (Status IN (N'pending', N'accepted', N'declined')),
        CreatedAt   DATETIME2(3)   NOT NULL,
        CONSTRAINT FK_PartnerRequests_FromUser FOREIGN KEY (FromUserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        CONSTRAINT FK_PartnerRequests_ToUser FOREIGN KEY (ToUserId)
            REFERENCES dbo.Users (Id) ON DELETE NO ACTION,
        CONSTRAINT UQ_PartnerRequests_Pair UNIQUE (FromUserId, ToUserId),
        CONSTRAINT CK_PartnerRequests_Self CHECK (FromUserId <> ToUserId)
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_PartnerRequests_To'
      AND object_id = OBJECT_ID(N'dbo.PartnerRequests')
)
BEGIN
    CREATE INDEX IX_PartnerRequests_To
        ON dbo.PartnerRequests (ToUserId, Status);
END;

-- Тренировки, которые пользователь назначает другому человеку.
IF OBJECT_ID(N'dbo.WorkoutAssignments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WorkoutAssignments
    (
        Id               INT            IDENTITY(1,1) NOT NULL
                         CONSTRAINT PK_WorkoutAssignments PRIMARY KEY,
        CreatorUserId    INT            NOT NULL,
        AssigneeUserId   INT            NOT NULL,
        WorkoutDate      DATE           NOT NULL,
        WorkoutTime      TIME(0)        NOT NULL,
        Gym              NVARCHAR(200)  NOT NULL,
        ReminderEnabled  BIT            NOT NULL
                         CONSTRAINT DF_WorkoutAssignments_Reminder DEFAULT (1),
        CreatedAt        DATETIME2(3)   NOT NULL,
        CONSTRAINT FK_WorkoutAssignments_Creator FOREIGN KEY (CreatorUserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        CONSTRAINT FK_WorkoutAssignments_Assignee FOREIGN KEY (AssigneeUserId)
            REFERENCES dbo.Users (Id) ON DELETE NO ACTION,
        CONSTRAINT CK_WorkoutAssignments_NotSelf CHECK (CreatorUserId <> AssigneeUserId)
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_WorkoutAssignments_Assignee'
      AND object_id = OBJECT_ID(N'dbo.WorkoutAssignments')
)
BEGIN
    CREATE INDEX IX_WorkoutAssignments_Assignee
        ON dbo.WorkoutAssignments (AssigneeUserId, WorkoutDate, WorkoutTime);
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_WorkoutAssignments_Creator'
      AND object_id = OBJECT_ID(N'dbo.WorkoutAssignments')
)
BEGIN
    CREATE INDEX IX_WorkoutAssignments_Creator
        ON dbo.WorkoutAssignments (CreatorUserId, WorkoutDate, WorkoutTime);
END;

IF OBJECT_ID(N'dbo.UserSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserSettings
    (
        UserId                INT   NOT NULL
                              CONSTRAINT PK_UserSettings PRIMARY KEY,
        IsDark                BIT   NOT NULL
                              CONSTRAINT DF_UserSettings_IsDark DEFAULT (0),
        NotificationsEnabled  BIT   NOT NULL
                              CONSTRAINT DF_UserSettings_Notifications DEFAULT (1),
        CONSTRAINT FK_UserSettings_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );
END;

-- Одноразовые коды подтверждения номера телефона.
IF OBJECT_ID(N'dbo.PhoneVerifications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PhoneVerifications
    (
        UserId      INT            NOT NULL
                    CONSTRAINT PK_PhoneVerifications PRIMARY KEY,
        Phone       NVARCHAR(20)   NOT NULL,
        Code        NVARCHAR(4)    NOT NULL,
        ExpiresAt   DATETIME2(3)   NOT NULL,
        CreatedAt   DATETIME2(3)   NOT NULL,
        CONSTRAINT FK_PhoneVerifications_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.UserBlocks', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserBlocks
    (
        BlockerUserId  INT            NOT NULL,
        BlockedUserId  INT            NOT NULL,
        CreatedAt      DATETIME2(3)   NOT NULL,
        CONSTRAINT PK_UserBlocks PRIMARY KEY (BlockerUserId, BlockedUserId),
        CONSTRAINT FK_UserBlocks_Blocker FOREIGN KEY (BlockerUserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        CONSTRAINT FK_UserBlocks_Blocked FOREIGN KEY (BlockedUserId)
            REFERENCES dbo.Users (Id) ON DELETE NO ACTION,
        CONSTRAINT CK_UserBlocks_NotSelf CHECK (BlockerUserId <> BlockedUserId)
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_UserBlocks_Blocked'
      AND object_id = OBJECT_ID(N'dbo.UserBlocks')
)
BEGIN
    CREATE INDEX IX_UserBlocks_Blocked
        ON dbo.UserBlocks (BlockedUserId);
END;

IF OBJECT_ID(N'dbo.Messages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Messages
    (
        Id          INT            IDENTITY(1,1) NOT NULL
                    CONSTRAINT PK_Messages PRIMARY KEY,
        FromUserId  INT            NOT NULL,
        ToUserId    INT            NOT NULL,
        Text        NVARCHAR(2000) NOT NULL,
        SentAt      DATETIME2(3)   NOT NULL,
        IsRead      BIT            NOT NULL
                    CONSTRAINT DF_Messages_IsRead DEFAULT (0),
        CONSTRAINT FK_Messages_FromUser FOREIGN KEY (FromUserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        CONSTRAINT FK_Messages_ToUser FOREIGN KEY (ToUserId)
            REFERENCES dbo.Users (Id) ON DELETE NO ACTION,
        CONSTRAINT CK_Messages_NotSelf CHECK (FromUserId <> ToUserId),
        CONSTRAINT CK_Messages_Text CHECK (LEN(Text) > 0)
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_Messages_From_To_Time'
      AND object_id = OBJECT_ID(N'dbo.Messages')
)
BEGIN
    CREATE INDEX IX_Messages_From_To_Time
        ON dbo.Messages (FromUserId, ToUserId, SentAt DESC);
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_Messages_To_Unread'
      AND object_id = OBJECT_ID(N'dbo.Messages')
)
BEGIN
    CREATE INDEX IX_Messages_To_Unread
        ON dbo.Messages (ToUserId, IsRead);
END;

IF OBJECT_ID(N'dbo.TrainerApplications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TrainerApplications
    (
        Id                INT            IDENTITY(1,1) NOT NULL
                          CONSTRAINT PK_TrainerApplications PRIMARY KEY,
        UserId            INT            NOT NULL,
        Specialization    NVARCHAR(100)  NOT NULL,
        ExperienceYears   INT            NOT NULL
                          CONSTRAINT DF_TrainerApplications_Experience DEFAULT (0)
                          CONSTRAINT CK_TrainerApplications_Experience
                              CHECK (ExperienceYears BETWEEN 0 AND 60),
        About             NVARCHAR(1000) NOT NULL
                          CONSTRAINT DF_TrainerApplications_About DEFAULT (N''),
        Status            NVARCHAR(20)   NOT NULL
                          CONSTRAINT DF_TrainerApplications_Status DEFAULT (N'pending')
                          CONSTRAINT CK_TrainerApplications_Status
                              CHECK (Status IN (N'pending', N'approved', N'rejected')),
        CreatedAt         DATETIME2(3)   NOT NULL,
        ReviewedAt        DATETIME2(3)   NULL,
        ReviewedByUserId  INT            NULL,
        ReviewComment     NVARCHAR(500)  NULL,
        CONSTRAINT FK_TrainerApplications_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        CONSTRAINT FK_TrainerApplications_Reviewer FOREIGN KEY (ReviewedByUserId)
            REFERENCES dbo.Users (Id) ON DELETE NO ACTION,
        CONSTRAINT UQ_TrainerApplications_User UNIQUE (UserId)
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_TrainerApplications_Status'
      AND object_id = OBJECT_ID(N'dbo.TrainerApplications')
)
BEGIN
    CREATE INDEX IX_TrainerApplications_Status
        ON dbo.TrainerApplications (Status, CreatedAt DESC);
END;

IF OBJECT_ID(N'dbo.TrainerApplicationDocuments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TrainerApplicationDocuments
    (
        Id             INT            IDENTITY(1,1) NOT NULL
                       CONSTRAINT PK_TrainerApplicationDocuments PRIMARY KEY,
        ApplicationId  INT            NOT NULL,
        FileName       NVARCHAR(260)  NOT NULL,
        FilePath       NVARCHAR(500)  NOT NULL,
        UploadedAt     DATETIME2(3)   NOT NULL,
        CONSTRAINT FK_TrainerApplicationDocuments_Application FOREIGN KEY (ApplicationId)
            REFERENCES dbo.TrainerApplications (Id) ON DELETE CASCADE
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_TrainerApplicationDocuments_Application'
      AND object_id = OBJECT_ID(N'dbo.TrainerApplicationDocuments')
)
BEGIN
    CREATE INDEX IX_TrainerApplicationDocuments_Application
        ON dbo.TrainerApplicationDocuments (ApplicationId);
END;

IF OBJECT_ID(N'dbo.SupportRequests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SupportRequests
    (
        Id                INT            IDENTITY(1,1) NOT NULL
                          CONSTRAINT PK_SupportRequests PRIMARY KEY,
        UserId            INT            NOT NULL,
        Subject           NVARCHAR(200)  NOT NULL,
        Message           NVARCHAR(2000) NOT NULL,
        Status            NVARCHAR(20)   NOT NULL
                          CONSTRAINT DF_SupportRequests_Status DEFAULT (N'open')
                          CONSTRAINT CK_SupportRequests_Status
                              CHECK (Status IN (N'open', N'answered', N'closed')),
        CreatedAt         DATETIME2(3)   NOT NULL,
        AnsweredAt        DATETIME2(3)   NULL,
        AnsweredByUserId  INT            NULL,
        Reply             NVARCHAR(2000) NULL,
        CONSTRAINT FK_SupportRequests_User FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        CONSTRAINT FK_SupportRequests_Reviewer FOREIGN KEY (AnsweredByUserId)
            REFERENCES dbo.Users (Id) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_SupportRequests_Status'
      AND object_id = OBJECT_ID(N'dbo.SupportRequests')
)
BEGIN
    CREATE INDEX IX_SupportRequests_Status
        ON dbo.SupportRequests (Status, CreatedAt DESC);
END;

-- Жалобы пользователей. Менеджер видит статистику по каждому пользователю:
-- сколько жалоб получено, за что и сколько ещё не рассмотрено.
IF OBJECT_ID(N'dbo.UserReports', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserReports
    (
        Id                INT            IDENTITY(1,1) NOT NULL
                          CONSTRAINT PK_UserReports PRIMARY KEY,
        ReporterUserId    INT            NOT NULL,
        ReportedUserId    INT            NOT NULL,
        Reason            NVARCHAR(20)   NOT NULL
                          CONSTRAINT CK_UserReports_Reason
                              CHECK (Reason IN (N'spam', N'harassment', N'fraud',
                                                N'inappropriate', N'other')),
        Comment           NVARCHAR(1000) NOT NULL
                          CONSTRAINT DF_UserReports_Comment DEFAULT (N''),
        Status            NVARCHAR(20)   NOT NULL
                          CONSTRAINT DF_UserReports_Status DEFAULT (N'open')
                          CONSTRAINT CK_UserReports_Status
                              CHECK (Status IN (N'open', N'resolved', N'dismissed')),
        CreatedAt         DATETIME2(3)   NOT NULL,
        ReviewedAt        DATETIME2(3)   NULL,
        ReviewedByUserId  INT            NULL,
        CONSTRAINT FK_UserReports_Reporter FOREIGN KEY (ReporterUserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        CONSTRAINT FK_UserReports_Reported FOREIGN KEY (ReportedUserId)
            REFERENCES dbo.Users (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_UserReports_Reviewer FOREIGN KEY (ReviewedByUserId)
            REFERENCES dbo.Users (Id) ON DELETE NO ACTION,
        CONSTRAINT CK_UserReports_NotSelf CHECK (ReporterUserId <> ReportedUserId)
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_UserReports_Reported_Status'
      AND object_id = OBJECT_ID(N'dbo.UserReports')
)
BEGIN
    CREATE INDEX IX_UserReports_Reported_Status
        ON dbo.UserReports (ReportedUserId, Status, CreatedAt DESC);
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_UserReports_Reporter'
      AND object_id = OBJECT_ID(N'dbo.UserReports')
)
BEGIN
    CREATE INDEX IX_UserReports_Reporter
        ON dbo.UserReports (ReporterUserId, CreatedAt DESC);
END;

-- Одна открытая жалоба от одного пользователя на другого по одной причине.
IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'UX_UserReports_OpenReporter'
      AND object_id = OBJECT_ID(N'dbo.UserReports')
)
BEGIN
    CREATE UNIQUE INDEX UX_UserReports_OpenReporter
        ON dbo.UserReports (ReporterUserId, ReportedUserId, Reason)
        WHERE Status = N'open';
END;

-- Журнал изменений: что пользователи и администраторы меняют в приложении.
IF OBJECT_ID(N'dbo.AuditLog', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLog
    (
        Id          BIGINT         IDENTITY(1,1) NOT NULL
                    CONSTRAINT PK_AuditLog PRIMARY KEY,
        UserId      INT            NULL,
        UserName    NVARCHAR(100)  NOT NULL
                    CONSTRAINT DF_AuditLog_UserName DEFAULT (N''),
        Action      NVARCHAR(50)   NOT NULL,
        Details     NVARCHAR(500)  NOT NULL
                    CONSTRAINT DF_AuditLog_Details DEFAULT (N''),
        CreatedAt   DATETIME2(3)   NOT NULL,
        CONSTRAINT FK_AuditLog_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE SET NULL
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_AuditLog_CreatedAt'
      AND object_id = OBJECT_ID(N'dbo.AuditLog')
)
BEGIN
    CREATE INDEX IX_AuditLog_CreatedAt
        ON dbo.AuditLog (CreatedAt DESC, Id DESC);
END;
