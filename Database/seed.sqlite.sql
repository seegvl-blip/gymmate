-- GymMate · статические демонстрационные данные для SQLite
--
-- Выполняется один раз — только если таблица Users пуста.
-- Демо-учётные записи:
--   admin@gymmate.ru    / Admin#2026
--   manager@gymmate.ru  / Manager#2026
--   sergey@gymmate.ru   / Trainer#2026
--   elena@gymmate.ru    / Trainer#2026
--   alex@gymmate.ru     / Trainee#2026
--   masha@gymmate.ru    / Trainee#2026

INSERT INTO Users
    (Id, Email, PasswordHash, PasswordSalt, Name, Age, City, Gym, Goal, Level,
     Bio, Schedule, Role, RoleChosen, JoinedAt, AvatarPath)
VALUES
    (1, 'admin@gymmate.ru', 'we/q5VtwDPlg/VBu8bUOYcl5T6sj2ec/PYfxRkM1X3k=', '/MZCpBREpxLI1ubiMLf0uw==',
     'Администратор', 30, 'Москва', 'World Class, Тверская', 'Сила', 'Продвинутый',
     'Администратор GymMate. Слежу за базой данных и управляю менеджерами.',
     'Пн–Пт · день', 'admin', 1, datetime('now', '-300 days'), NULL),
    (2, 'manager@gymmate.ru', 'nQI92yWaE9SFJ4Ypkz96vGp5mUu0+UOmo4bQCAgfZrM=', 'Tta0NvTbXQamKsJw8Gca9g==',
     'Марина', 30, 'Москва', 'World Class, Тверская', 'Сила', 'Продвинутый',
     'Менеджер GymMate: поддержка пользователей и проверка анкет будущих тренеров.',
     'Пн–Пт · день', 'manager', 1, datetime('now', '-300 days'), NULL),
    (3, 'sergey@gymmate.ru', 'kIXC1VyfkI28+PXq1zIK+Nxu/wRV6xoEEIx8SZ3gNPo=', '5EWLk2aYty8Fe9t8LAHZAA==',
     'Сергей', 32, 'Москва', 'World Class, Тверская', 'Сила', 'Продвинутый',
     'Пауэрлифтинг, базовые упражнения, дисциплина. Помогу с техникой новичкам.',
     'Ср, Сб · день', 'trainer', 1, datetime('now', '-210 days'),
     'Assets/Avatars/sergey.png'),
    (4, 'elena@gymmate.ru', 'IGjqGZC/Kwu2AbQbdMHMpOmS3x40WrXfSxPwqoJGIk4=', 'Xai9gz3mcd9bMCv6zo6/eA==',
     'Елена', 31, 'Москва', 'World Class, Тверская', 'Тонус', 'Продвинутый',
     'Тренер по функциональным тренировкам и растяжке. Помогаю сделать занятия регулярными и безопасными.',
     'Вт, Чт, Сб · утро', 'trainer', 1, datetime('now', '-160 days'),
     'Assets/Avatars/elena.png'),
    (5, 'alex@gymmate.ru', '8nYTgN7gFi+RjzWcyrnv1hL1AF1mexsa0gAaCEXcIu8=', '6LFpr7lwv+kUVewdKGlKPg==',
     'Алекс', 29, 'Москва', 'World Class, Тверская', 'Сила', 'Средний уровень',
     'Жим, тяга, немного кардио. Ищу напарника на вечерние тренировки.',
     'Пн, Ср, Пт · вечер', 'trainee', 1, datetime('now', '-74 days'),
     'Assets/Avatars/alex.png'),
    (6, 'masha@gymmate.ru', 'sLde+K75KYWvZZQSAqm9EHHGna+dSQ1D16AiDPcUvXI=', 'HRQ68JrrVpSyp7h2yPIBqw==',
     'Маша', 26, 'Москва', 'World Class, Тверская', 'Тонус', 'Средний уровень',
     'Люблю функционалку и растяжку. Нужна компания, чтобы не пропускать тренировки.',
     'Вт, Чт · утро', 'trainee', 1, datetime('now', '-51 days'),
     'Assets/Avatars/masha.png');

INSERT INTO UserSettings (UserId, IsDark, NotificationsEnabled) VALUES
    (1, 0, 1),
    (2, 0, 1),
    (3, 1, 0),
    (4, 0, 1),
    (5, 0, 1),
    (6, 1, 1);

INSERT INTO CheckIns
    (UserId, CheckedInAt, Activity, LookingForPartner, MatchPercent)
VALUES
    (5, datetime('now', '-25 minutes'), 'Силовая · грудь и спина', 1, 92),
    (6, datetime('now', '-45 minutes'), 'Круговая тренировка', 1, 88),
    (3, datetime('now', '-70 minutes'), 'Жим лёжа · тяжёлый день', 0, 84),
    (4, datetime('now', '-15 minutes'), 'Функциональная тренировка', 1, 90),

    (5, datetime('now', '-5 days'), 'Силовая тренировка', 1, 92),
    (6, datetime('now', '-6 days'), 'Круговая тренировка', 1, 88),
    (3, datetime('now', '-4 days'), 'Жим лёжа', 0, 84),
    (4, datetime('now', '-3 days'), 'Функциональная тренировка', 1, 90),

    (5, datetime('now', '-12 days'), 'Силовая · ноги', 1, 92),
    (5, datetime('now', '-19 days'), 'Силовая · спина', 1, 92),
    (5, datetime('now', '-26 days'), 'Силовая · грудь', 1, 92),
    (5, datetime('now', '-33 days'), 'Силовая тренировка', 1, 92),
    (6, datetime('now', '-13 days'), 'Функциональная тренировка', 1, 88),
    (6, datetime('now', '-20 days'), 'Круговая тренировка', 1, 88),
    (6, datetime('now', '-27 days'), 'Растяжка и тонус', 1, 88),
    (6, datetime('now', '-34 days'), 'Круговая тренировка', 1, 88);

INSERT INTO WorkoutAssignments
    (CreatorUserId, AssigneeUserId, WorkoutDate, WorkoutTime, Gym,
     ReminderEnabled, CreatedAt)
VALUES
    (5, 6, date('now', '+1 day'), '19:00',
     'World Class, Тверская', 1, datetime('now', '-3 hours')),
    (3, 5, date('now', '+2 day'), '18:30',
     'World Class, Тверская', 1, datetime('now', '-2 hours')),
    (6, 4, date('now', '+4 day'), '10:00',
     'World Class, Тверская', 1, datetime('now', '-1 hours'));

INSERT INTO PartnerRequests (FromUserId, ToUserId, Status, CreatedAt) VALUES
    (5, 6, 'accepted', datetime('now', '-18 days')),
    (5, 3, 'accepted', datetime('now', '-9 days')),
    (6, 4, 'accepted', datetime('now', '-7 days')),
    (4, 5, 'pending', datetime('now', '-40 minutes'));

INSERT INTO TrainerApplications
    (UserId, Specialization, ExperienceYears, About, Status, CreatedAt,
     ReviewedAt, ReviewedByUserId)
VALUES
    (3, 'Силовые тренировки', 8,
     'Тренер по пауэрлифтингу и базовым упражнениям. Помогаю поставить технику, составить программу и безопасно прогрессировать.',
     'approved', datetime('now', '-70 days'), datetime('now', '-68 days'), 2),
    (4, 'Функциональный тренинг', 6,
     'Провожу функциональные тренировки и растяжку. Помогаю безопасно начать и не бросить занятия.',
     'approved', datetime('now', '-150 days'), datetime('now', '-148 days'), 2),
    (6, 'Похудение и тонус', 2,
     'Помогаю новичкам мягко войти в тренировки: кардио, функционалка и растяжка без перегрузок и осуждения.',
     'pending', datetime('now', '-5 hours'), NULL, NULL);

INSERT INTO Messages (FromUserId, ToUserId, Text, SentAt, IsRead) VALUES
    (6, 5, 'Привет! Видела, что ты тоже ищешь напарника. Как насчёт тренировки в субботу?',
     datetime('now', '-1 day', '-3 hours'), 1),
    (5, 6, 'Привет! Давай, в субботу в 11:00 удобно.',
     datetime('now', '-1 day', '-2 hours'), 1),
    (6, 5, 'Отлично! Я буду у беговых дорожек.',
     datetime('now', '-1 day', '-1 hours'), 1),
    (5, 6, 'Договорились, до встречи 💪',
     datetime('now', '-50 minutes'), 0),
    (6, 5, 'Не забудь форму 😊',
     datetime('now', '-30 minutes'), 0),

    (3, 5, 'Привет! Видел, что ты тоже по силовым. Как насчёт тренировки в среду?',
     datetime('now', '-2 days', '-1 hours'), 1),
    (5, 3, 'Привет! Давай. В 19:00 удобно?',
     datetime('now', '-2 days'), 1),
    (3, 5, 'Отлично, договорились. Буду у стойки для приседаний.',
     datetime('now', '-1 day'), 1),
    (3, 5, 'Не забудь про среду 💪',
     datetime('now', '-18 minutes'), 0),

    (4, 6, 'Привет! Видела, что ты ищешь компанию на функционалку. Я тренер, могу подсказать по технике.',
     datetime('now', '-3 days', '-1 hours'), 1),
    (6, 4, 'Привет! Спасибо, было бы здорово. Завтра в 19:00?',
     datetime('now', '-3 days'), 1),
    (4, 6, 'Да, давай. Подойду к зоне растяжки.',
     datetime('now', '-2 days'), 1),
    (4, 6, 'Если хочешь, возьми с собой тренировочный дневник.',
     datetime('now', '-4 hours'), 0);

INSERT INTO UserReports
    (ReporterUserId, ReportedUserId, Reason, Comment, Status, CreatedAt,
     ReviewedAt, ReviewedByUserId)
VALUES
    (6, 3, 'spam',
     'Пишет одно и то же в личные сообщения и зовёт на платные консультации.',
     'open', datetime('now', '-3 days'), NULL, NULL),
    (5, 6, 'inappropriate',
     'Грубо отвечает на отказ тренироваться вместе.',
     'resolved', datetime('now', '-5 days'), datetime('now', '-4 days'), 2),
    (3, 4, 'spam',
     'Рекламирует платные тренировки в личных сообщениях.',
     'dismissed', datetime('now', '-6 days'), datetime('now', '-5 days'), 2),
    (4, 5, 'fraud',
     'Просит перевести деньги за «бронь» тренировки.',
     'open', datetime('now', '-6 hours'), NULL, NULL);

INSERT INTO UserBlocks (BlockerUserId, BlockedUserId, CreatedAt) VALUES
    (6, 3, datetime('now', '-2 days'));

INSERT INTO SupportRequests
    (UserId, Subject, Message, Status, CreatedAt, AnsweredAt,
     AnsweredByUserId, Reply)
VALUES
    (5, 'Не приходят уведомления',
     'Не вижу уведомлений о новых сообщениях в чате. Подскажите, что проверить?',
     'open', datetime('now', '-8 hours'), NULL, NULL, NULL),
    (6, 'Как изменить зал в профиле?',
     'Хочу поменять зал, но не нахожу кнопку. Это возможно?',
     'answered', datetime('now', '-2 days'), datetime('now', '-1 day'), 2,
     'Зал меняется в профиле: откройте «Редактировать» и выберите другой зал из списка.');
