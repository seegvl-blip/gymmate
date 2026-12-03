-- GymMate · статические демонстрационные данные
--
-- Этот файл встроен в приложение и выполняется один раз — только если
-- таблица dbo.Users пуста. Повторный запуск ничего не добавляет и не удаляет.
--
-- В базе ровно 6 учётных записей:
--   admin@gymmate.ru    / Admin#2026     — администратор
--   manager@gymmate.ru  / Manager#2026   — менеджер
--   sergey@gymmate.ru   / Trainer#2026   — тренер
--   elena@gymmate.ru    / Trainer#2026   — тренер
--   alex@gymmate.ru     / Trainee#2026   — тренирующийся
--   masha@gymmate.ru    / Trainee#2026   — тренирующийся
--
-- Пароли хранятся в виде PBKDF2-хеша (100 000 итераций, SHA-256),
-- поэтому в таблице Users нет открытых паролей.

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF NOT EXISTS (SELECT 1 FROM dbo.Users)
BEGIN
    DECLARE @now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @admin INT, @manager INT, @sergey INT, @elena INT, @alex INT, @masha INT;

    -- ── Пользователи ─────────────────────────────────────────────────────
    INSERT INTO dbo.Users
        (Email, PasswordHash, PasswordSalt, Name, Age, City, Gym, Goal, Level,
         Bio, Schedule, Role, RoleChosen, JoinedAt, AvatarPath)
    VALUES
        (N'admin@gymmate.ru', N'we/q5VtwDPlg/VBu8bUOYcl5T6sj2ec/PYfxRkM1X3k=', N'/MZCpBREpxLI1ubiMLf0uw==',
         N'Администратор', 30, N'Москва', N'World Class, Тверская', N'Сила', N'Продвинутый',
         N'Администратор GymMate. Слежу за базой данных и управляю менеджерами.',
         N'Пн–Пт · день', N'admin', 1, DATEADD(DAY, -300, @now), NULL);
    SET @admin = SCOPE_IDENTITY();

    INSERT INTO dbo.Users
        (Email, PasswordHash, PasswordSalt, Name, Age, City, Gym, Goal, Level,
         Bio, Schedule, Role, RoleChosen, JoinedAt, AvatarPath)
    VALUES
        (N'manager@gymmate.ru', N'nQI92yWaE9SFJ4Ypkz96vGp5mUu0+UOmo4bQCAgfZrM=', N'Tta0NvTbXQamKsJw8Gca9g==',
         N'Марина', 30, N'Москва', N'World Class, Тверская', N'Сила', N'Продвинутый',
         N'Менеджер GymMate: поддержка пользователей и проверка анкет будущих тренеров.',
         N'Пн–Пт · день', N'manager', 1, DATEADD(DAY, -300, @now), NULL);
    SET @manager = SCOPE_IDENTITY();

    INSERT INTO dbo.Users
        (Email, PasswordHash, PasswordSalt, Name, Age, City, Gym, Goal, Level,
         Bio, Schedule, Role, RoleChosen, JoinedAt, AvatarPath)
    VALUES
        (N'sergey@gymmate.ru', N'kIXC1VyfkI28+PXq1zIK+Nxu/wRV6xoEEIx8SZ3gNPo=', N'5EWLk2aYty8Fe9t8LAHZAA==',
         N'Сергей', 32, N'Москва', N'World Class, Тверская', N'Сила', N'Продвинутый',
         N'Пауэрлифтинг, базовые упражнения, дисциплина. Помогу с техникой новичкам.',
         N'Ср, Сб · день', N'trainer', 1, DATEADD(DAY, -210, @now),
         N'Assets/Avatars/sergey.png');
    SET @sergey = SCOPE_IDENTITY();

    INSERT INTO dbo.Users
        (Email, PasswordHash, PasswordSalt, Name, Age, City, Gym, Goal, Level,
         Bio, Schedule, Role, RoleChosen, JoinedAt, AvatarPath)
    VALUES
        (N'elena@gymmate.ru', N'IGjqGZC/Kwu2AbQbdMHMpOmS3x40WrXfSxPwqoJGIk4=', N'Xai9gz3mcd9bMCv6zo6/eA==',
         N'Елена', 31, N'Москва', N'World Class, Тверская', N'Тонус', N'Продвинутый',
         N'Тренер по функциональным тренировкам и растяжке. Помогаю сделать занятия регулярными и безопасными.',
         N'Вт, Чт, Сб · утро', N'trainer', 1, DATEADD(DAY, -160, @now),
         N'Assets/Avatars/elena.png');
    SET @elena = SCOPE_IDENTITY();

    INSERT INTO dbo.Users
        (Email, PasswordHash, PasswordSalt, Name, Age, City, Gym, Goal, Level,
         Bio, Schedule, Role, RoleChosen, JoinedAt, AvatarPath)
    VALUES
        (N'alex@gymmate.ru', N'8nYTgN7gFi+RjzWcyrnv1hL1AF1mexsa0gAaCEXcIu8=', N'6LFpr7lwv+kUVewdKGlKPg==',
         N'Алекс', 29, N'Москва', N'World Class, Тверская', N'Сила', N'Средний уровень',
         N'Жим, тяга, немного кардио. Ищу напарника на вечерние тренировки.',
         N'Пн, Ср, Пт · вечер', N'trainee', 1, DATEADD(DAY, -74, @now),
         N'Assets/Avatars/alex.png');
    SET @alex = SCOPE_IDENTITY();

    INSERT INTO dbo.Users
        (Email, PasswordHash, PasswordSalt, Name, Age, City, Gym, Goal, Level,
         Bio, Schedule, Role, RoleChosen, JoinedAt, AvatarPath)
    VALUES
        (N'masha@gymmate.ru', N'sLde+K75KYWvZZQSAqm9EHHGna+dSQ1D16AiDPcUvXI=', N'HRQ68JrrVpSyp7h2yPIBqw==',
         N'Маша', 26, N'Москва', N'World Class, Тверская', N'Тонус', N'Средний уровень',
         N'Люблю функционалку и растяжку. Нужна компания, чтобы не пропускать тренировки.',
         N'Вт, Чт · утро', N'trainee', 1, DATEADD(DAY, -51, @now),
         N'Assets/Avatars/masha.png');
    SET @masha = SCOPE_IDENTITY();

    -- ── Настройки ─────────────────────────────────────────────────────────
    INSERT INTO dbo.UserSettings (UserId, IsDark, NotificationsEnabled) VALUES
        (@admin, 0, 1),
        (@manager, 0, 1),
        (@sergey, 1, 0),
        (@elena, 0, 1),
        (@alex, 0, 1),
        (@masha, 1, 1);

    -- ── Отметки в зале ───────────────────────────────────────────────────
    INSERT INTO dbo.CheckIns
        (UserId, CheckedInAt, Activity, LookingForPartner, MatchPercent)
    VALUES
        (@alex, DATEADD(MINUTE, -25, @now), N'Силовая · грудь и спина', 1, 92),
        (@masha, DATEADD(MINUTE, -45, @now), N'Круговая тренировка', 1, 88),
        (@sergey, DATEADD(MINUTE, -70, @now), N'Жим лёжа · тяжёлый день', 0, 84),
        (@elena, DATEADD(MINUTE, -15, @now), N'Функциональная тренировка', 1, 90),

        (@alex, DATEADD(DAY, -5, @now), N'Силовая тренировка', 1, 92),
        (@masha, DATEADD(DAY, -6, @now), N'Круговая тренировка', 1, 88),
        (@sergey, DATEADD(DAY, -4, @now), N'Жим лёжа', 0, 84),
        (@elena, DATEADD(DAY, -3, @now), N'Функциональная тренировка', 1, 90),

        -- История для серии недель в профиле.
        (@alex, DATEADD(DAY, -12, @now), N'Силовая · ноги', 1, 92),
        (@alex, DATEADD(DAY, -19, @now), N'Силовая · спина', 1, 92),
        (@alex, DATEADD(DAY, -26, @now), N'Силовая · грудь', 1, 92),
        (@alex, DATEADD(DAY, -33, @now), N'Силовая тренировка', 1, 92),
        (@masha, DATEADD(DAY, -13, @now), N'Функциональная тренировка', 1, 88),
        (@masha, DATEADD(DAY, -20, @now), N'Круговая тренировка', 1, 88),
        (@masha, DATEADD(DAY, -27, @now), N'Растяжка и тонус', 1, 88),
        (@masha, DATEADD(DAY, -34, @now), N'Круговая тренировка', 1, 88);

    -- ── Запланированные тренировки ───────────────────────────────────────
    INSERT INTO dbo.WorkoutAssignments
        (CreatorUserId, AssigneeUserId, WorkoutDate, WorkoutTime, Gym,
         ReminderEnabled, CreatedAt)
    VALUES
        (@alex, @masha, CAST(DATEADD(DAY, 1, @now) AS DATE), N'19:00',
         N'World Class, Тверская', 1, DATEADD(HOUR, -3, @now)),
        (@sergey, @alex, CAST(DATEADD(DAY, 2, @now) AS DATE), N'18:30',
         N'World Class, Тверская', 1, DATEADD(HOUR, -2, @now)),
        (@masha, @elena, CAST(DATEADD(DAY, 4, @now) AS DATE), N'10:00',
         N'World Class, Тверская', 1, DATEADD(HOUR, -1, @now));

    -- ── Заявки напарников ────────────────────────────────────────────────
    INSERT INTO dbo.PartnerRequests (FromUserId, ToUserId, Status, CreatedAt) VALUES
        (@alex, @masha, N'accepted', DATEADD(DAY, -18, @now)),
        (@alex, @sergey, N'accepted', DATEADD(DAY, -9, @now)),
        (@masha, @elena, N'accepted', DATEADD(DAY, -7, @now)),
        (@elena, @alex, N'pending', DATEADD(MINUTE, -40, @now));

    -- ── Анкеты тренеров ──────────────────────────────────────────────────
    INSERT INTO dbo.TrainerApplications
        (UserId, Specialization, ExperienceYears, About, Status, CreatedAt,
         ReviewedAt, ReviewedByUserId)
    VALUES
        (@sergey, N'Силовые тренировки', 8,
         N'Тренер по пауэрлифтингу и базовым упражнениям. Помогаю поставить технику, составить программу и безопасно прогрессировать.',
         N'approved', DATEADD(DAY, -70, @now), DATEADD(DAY, -68, @now), @manager),
        (@elena, N'Функциональный тренинг', 6,
         N'Провожу функциональные тренировки и растяжку. Помогаю безопасно начать и не бросить занятия.',
         N'approved', DATEADD(DAY, -150, @now), DATEADD(DAY, -148, @now), @manager),
        (@masha, N'Похудение и тонус', 2,
         N'Помогаю новичкам мягко войти в тренировки: кардио, функционалка и растяжка без перегрузок и осуждения.',
         N'pending', DATEADD(HOUR, -5, @now), NULL, NULL);

    -- ── Переписка ────────────────────────────────────────────────────────
    INSERT INTO dbo.Messages (FromUserId, ToUserId, Text, SentAt, IsRead) VALUES
        -- Алекс ↔ Маша
        (@masha, @alex, N'Привет! Видела, что ты тоже ищешь напарника. Как насчёт тренировки в субботу?',
         DATEADD(DAY, -1, DATEADD(HOUR, -3, @now)), 1),
        (@alex, @masha, N'Привет! Давай, в субботу в 11:00 удобно.',
         DATEADD(DAY, -1, DATEADD(HOUR, -2, @now)), 1),
        (@masha, @alex, N'Отлично! Я буду у беговых дорожек.',
         DATEADD(DAY, -1, DATEADD(HOUR, -1, @now)), 1),
        (@alex, @masha, N'Договорились, до встречи 💪',
         DATEADD(MINUTE, -50, @now), 0),
        (@masha, @alex, N'Не забудь форму 😊',
         DATEADD(MINUTE, -30, @now), 0),

        -- Алекс ↔ Сергей
        (@sergey, @alex, N'Привет! Видел, что ты тоже по силовым. Как насчёт тренировки в среду?',
         DATEADD(DAY, -2, DATEADD(HOUR, -1, @now)), 1),
        (@alex, @sergey, N'Привет! Давай. В 19:00 удобно?',
         DATEADD(DAY, -2, @now), 1),
        (@sergey, @alex, N'Отлично, договорились. Буду у стойки для приседаний.',
         DATEADD(DAY, -1, @now), 1),
        (@sergey, @alex, N'Не забудь про среду 💪',
         DATEADD(MINUTE, -18, @now), 0),

        -- Маша ↔ Елена
        (@elena, @masha, N'Привет! Видела, что ты ищешь компанию на функционалку. Я тренер, могу подсказать по технике.',
         DATEADD(DAY, -3, DATEADD(HOUR, -1, @now)), 1),
        (@masha, @elena, N'Привет! Спасибо, было бы здорово. Завтра в 19:00?',
         DATEADD(DAY, -3, @now), 1),
        (@elena, @masha, N'Да, давай. Подойду к зоне растяжки.',
         DATEADD(DAY, -2, @now), 1),
        (@elena, @masha, N'Если хочешь, возьми с собой тренировочный дневник.',
         DATEADD(HOUR, -4, @now), 0);

    -- ── Жалобы пользователей ─────────────────────────────────────────────
    INSERT INTO dbo.UserReports
        (ReporterUserId, ReportedUserId, Reason, Comment, Status, CreatedAt,
         ReviewedAt, ReviewedByUserId)
    VALUES
        (@masha, @sergey, N'spam',
         N'Пишет одно и то же в личные сообщения и зовёт на платные консультации.',
         N'open', DATEADD(DAY, -3, @now), NULL, NULL),
        (@alex, @masha, N'inappropriate',
         N'Грубо отвечает на отказ тренироваться вместе.',
         N'resolved', DATEADD(DAY, -5, @now), DATEADD(DAY, -4, @now), @manager),
        (@sergey, @elena, N'spam',
         N'Рекламирует платные тренировки в личных сообщениях.',
         N'dismissed', DATEADD(DAY, -6, @now), DATEADD(DAY, -5, @now), @manager),
        (@elena, @alex, N'fraud',
         N'Просит перевести деньги за «бронь» тренировки.',
         N'open', DATEADD(HOUR, -6, @now), NULL, NULL);

    -- ── Блокировки ───────────────────────────────────────────────────────
    INSERT INTO dbo.UserBlocks (BlockerUserId, BlockedUserId, CreatedAt) VALUES
        (@masha, @sergey, DATEADD(DAY, -2, @now));

    -- ── Обращения в поддержку ────────────────────────────────────────────
    INSERT INTO dbo.SupportRequests
        (UserId, Subject, Message, Status, CreatedAt, AnsweredAt,
         AnsweredByUserId, Reply)
    VALUES
        (@alex, N'Не приходят уведомления',
         N'Не вижу уведомлений о новых сообщениях в чате. Подскажите, что проверить?',
         N'open', DATEADD(HOUR, -8, @now), NULL, NULL, NULL),
        (@masha, N'Как изменить зал в профиле?',
         N'Хочу поменять зал, но не нахожу кнопку. Это возможно?',
         N'answered', DATEADD(DAY, -2, @now), DATEADD(DAY, -1, @now), @manager,
         N'Зал меняется в профиле: откройте «Редактировать» и выберите другой зал из списка.');

    PRINT N'Статические данные GymMate созданы: 6 учётных записей.';
END
ELSE
BEGIN
    PRINT N'В базе уже есть пользователи — статические данные не добавлялись.';
END;
