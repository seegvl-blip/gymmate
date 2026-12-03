-- GymMate · схема встроенной базы SQLite
-- Используется в переносимой сборке, когда Microsoft SQL Server недоступен.
-- Даты хранятся в виде текста UTC: yyyy-MM-dd HH:mm:ss.

PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS Users
(
    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
    Email           TEXT    NOT NULL COLLATE NOCASE UNIQUE,
    PasswordHash    TEXT    NOT NULL,
    PasswordSalt    TEXT    NOT NULL,
    Name            TEXT    NOT NULL,
    Age             INTEGER NOT NULL DEFAULT 25
                    CHECK (Age BETWEEN 14 AND 99),
    City            TEXT    NOT NULL DEFAULT 'Москва',
    Gym             TEXT    NOT NULL DEFAULT 'World Class, Тверская',
    Goal            TEXT    NOT NULL DEFAULT 'Сила',
    Level           TEXT    NOT NULL DEFAULT 'Средний уровень',
    Bio             TEXT    NOT NULL DEFAULT '',
    Schedule        TEXT    NOT NULL DEFAULT 'Пн, Ср, Пт · вечер',
    Role            TEXT    NOT NULL DEFAULT 'trainee'
                    CHECK (Role IN ('trainee', 'trainer', 'manager', 'admin')),
    RoleChosen      INTEGER NOT NULL DEFAULT 0,
    Phone           TEXT    NULL,
    PhoneVerified   INTEGER NOT NULL DEFAULT 0,
    AvatarPath      TEXT    NULL,
    JoinedAt        TEXT    NOT NULL
);

CREATE TABLE IF NOT EXISTS CheckIns
(
    Id                 INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId             INTEGER NOT NULL,
    CheckedInAt        TEXT    NOT NULL,
    Activity           TEXT    NOT NULL DEFAULT '',
    LookingForPartner  INTEGER NOT NULL DEFAULT 0,
    MatchPercent       INTEGER NOT NULL DEFAULT 75
                       CHECK (MatchPercent BETWEEN 0 AND 100),
    FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_CheckIns_User_Time
    ON CheckIns (UserId, CheckedInAt DESC);

CREATE TABLE IF NOT EXISTS PartnerRequests
(
    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
    FromUserId  INTEGER NOT NULL,
    ToUserId    INTEGER NOT NULL,
    Status      TEXT    NOT NULL DEFAULT 'pending'
                CHECK (Status IN ('pending', 'accepted', 'declined')),
    CreatedAt   TEXT    NOT NULL,
    FOREIGN KEY (FromUserId) REFERENCES Users (Id) ON DELETE CASCADE,
    FOREIGN KEY (ToUserId) REFERENCES Users (Id),
    UNIQUE (FromUserId, ToUserId),
    CHECK (FromUserId <> ToUserId)
);

CREATE INDEX IF NOT EXISTS IX_PartnerRequests_To
    ON PartnerRequests (ToUserId, Status);

CREATE TABLE IF NOT EXISTS WorkoutAssignments
(
    Id               INTEGER PRIMARY KEY AUTOINCREMENT,
    CreatorUserId    INTEGER NOT NULL,
    AssigneeUserId   INTEGER NOT NULL,
    WorkoutDate      TEXT    NOT NULL,
    WorkoutTime      TEXT    NOT NULL,
    Gym              TEXT    NOT NULL,
    ReminderEnabled  INTEGER NOT NULL DEFAULT 1,
    CreatedAt        TEXT    NOT NULL,
    FOREIGN KEY (CreatorUserId) REFERENCES Users (Id) ON DELETE CASCADE,
    FOREIGN KEY (AssigneeUserId) REFERENCES Users (Id),
    CHECK (CreatorUserId <> AssigneeUserId)
);

CREATE INDEX IF NOT EXISTS IX_WorkoutAssignments_Assignee
    ON WorkoutAssignments (AssigneeUserId, WorkoutDate, WorkoutTime);

CREATE INDEX IF NOT EXISTS IX_WorkoutAssignments_Creator
    ON WorkoutAssignments (CreatorUserId, WorkoutDate, WorkoutTime);

CREATE TABLE IF NOT EXISTS UserSettings
(
    UserId                INTEGER PRIMARY KEY,
    IsDark                INTEGER NOT NULL DEFAULT 0,
    NotificationsEnabled  INTEGER NOT NULL DEFAULT 1,
    FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS PhoneVerifications
(
    UserId      INTEGER PRIMARY KEY,
    Phone       TEXT    NOT NULL,
    Code        TEXT    NOT NULL,
    ExpiresAt   TEXT    NOT NULL,
    CreatedAt   TEXT    NOT NULL,
    FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS UserBlocks
(
    BlockerUserId  INTEGER NOT NULL,
    BlockedUserId  INTEGER NOT NULL,
    CreatedAt      TEXT    NOT NULL,
    PRIMARY KEY (BlockerUserId, BlockedUserId),
    FOREIGN KEY (BlockerUserId) REFERENCES Users (Id) ON DELETE CASCADE,
    FOREIGN KEY (BlockedUserId) REFERENCES Users (Id),
    CHECK (BlockerUserId <> BlockedUserId)
);

CREATE INDEX IF NOT EXISTS IX_UserBlocks_Blocked
    ON UserBlocks (BlockedUserId);

CREATE TABLE IF NOT EXISTS Messages
(
    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
    FromUserId  INTEGER NOT NULL,
    ToUserId    INTEGER NOT NULL,
    Text        TEXT    NOT NULL CHECK (length(Text) > 0),
    SentAt      TEXT    NOT NULL,
    IsRead      INTEGER NOT NULL DEFAULT 0,
    FOREIGN KEY (FromUserId) REFERENCES Users (Id) ON DELETE CASCADE,
    FOREIGN KEY (ToUserId) REFERENCES Users (Id),
    CHECK (FromUserId <> ToUserId)
);

CREATE INDEX IF NOT EXISTS IX_Messages_From_To_Time
    ON Messages (FromUserId, ToUserId, SentAt DESC);

CREATE INDEX IF NOT EXISTS IX_Messages_To_Unread
    ON Messages (ToUserId, IsRead);

CREATE TABLE IF NOT EXISTS TrainerApplications
(
    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId            INTEGER NOT NULL UNIQUE,
    Specialization    TEXT    NOT NULL,
    ExperienceYears   INTEGER NOT NULL DEFAULT 0
                      CHECK (ExperienceYears BETWEEN 0 AND 60),
    About             TEXT    NOT NULL DEFAULT '',
    Status            TEXT    NOT NULL DEFAULT 'pending'
                      CHECK (Status IN ('pending', 'approved', 'rejected')),
    CreatedAt         TEXT    NOT NULL,
    ReviewedAt        TEXT    NULL,
    ReviewedByUserId  INTEGER NULL,
    ReviewComment     TEXT    NULL,
    FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE,
    FOREIGN KEY (ReviewedByUserId) REFERENCES Users (Id)
);

CREATE INDEX IF NOT EXISTS IX_TrainerApplications_Status
    ON TrainerApplications (Status, CreatedAt DESC);

CREATE TABLE IF NOT EXISTS TrainerApplicationDocuments
(
    Id             INTEGER PRIMARY KEY AUTOINCREMENT,
    ApplicationId  INTEGER NOT NULL,
    FileName       TEXT    NOT NULL,
    FilePath       TEXT    NOT NULL,
    UploadedAt     TEXT    NOT NULL,
    FOREIGN KEY (ApplicationId) REFERENCES TrainerApplications (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_TrainerApplicationDocuments_Application
    ON TrainerApplicationDocuments (ApplicationId);

CREATE TABLE IF NOT EXISTS SupportRequests
(
    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId            INTEGER NOT NULL,
    Subject           TEXT    NOT NULL,
    Message           TEXT    NOT NULL,
    Status            TEXT    NOT NULL DEFAULT 'open'
                      CHECK (Status IN ('open', 'answered', 'closed')),
    CreatedAt         TEXT    NOT NULL,
    AnsweredAt        TEXT    NULL,
    AnsweredByUserId  INTEGER NULL,
    Reply             TEXT    NULL,
    FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE,
    FOREIGN KEY (AnsweredByUserId) REFERENCES Users (Id)
);

CREATE INDEX IF NOT EXISTS IX_SupportRequests_Status
    ON SupportRequests (Status, CreatedAt DESC);

CREATE TABLE IF NOT EXISTS UserReports
(
    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
    ReporterUserId    INTEGER NOT NULL,
    ReportedUserId    INTEGER NOT NULL,
    Reason            TEXT    NOT NULL
                      CHECK (Reason IN ('spam', 'harassment', 'fraud',
                                        'inappropriate', 'other')),
    Comment           TEXT    NOT NULL DEFAULT '',
    Status            TEXT    NOT NULL DEFAULT 'open'
                      CHECK (Status IN ('open', 'resolved', 'dismissed')),
    CreatedAt         TEXT    NOT NULL,
    ReviewedAt        TEXT    NULL,
    ReviewedByUserId  INTEGER NULL,
    FOREIGN KEY (ReporterUserId) REFERENCES Users (Id) ON DELETE CASCADE,
    FOREIGN KEY (ReportedUserId) REFERENCES Users (Id),
    FOREIGN KEY (ReviewedByUserId) REFERENCES Users (Id),
    CHECK (ReporterUserId <> ReportedUserId)
);

CREATE INDEX IF NOT EXISTS IX_UserReports_Reported_Status
    ON UserReports (ReportedUserId, Status, CreatedAt DESC);

CREATE INDEX IF NOT EXISTS IX_UserReports_Reporter
    ON UserReports (ReporterUserId, CreatedAt DESC);

CREATE UNIQUE INDEX IF NOT EXISTS UX_UserReports_OpenReporter
    ON UserReports (ReporterUserId, ReportedUserId, Reason)
    WHERE Status = 'open';

CREATE TABLE IF NOT EXISTS AuditLog
(
    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId      INTEGER NULL,
    UserName    TEXT    NOT NULL DEFAULT '',
    Action      TEXT    NOT NULL,
    Details     TEXT    NOT NULL DEFAULT '',
    CreatedAt   TEXT    NOT NULL,
    FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE SET NULL
);

CREATE INDEX IF NOT EXISTS IX_AuditLog_CreatedAt
    ON AuditLog (CreatedAt DESC, Id DESC);
