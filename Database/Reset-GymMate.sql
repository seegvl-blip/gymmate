-- GymMate · сброс базы данных
--
-- ВНИМАНИЕ: скрипт полностью удаляет базу GymMate со всеми пользователями,
-- сообщениями и заявками. Используйте его, если хотите вернуть исходные
-- 6 тестовых учётных записей из Database/GymMate.sql.
--
-- После выполнения запустите приложение или Database/GymMate.sql заново.

USE master;
GO

IF DB_ID(N'GymMate') IS NOT NULL
BEGIN
    ALTER DATABASE GymMate SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE GymMate;
    PRINT N'База GymMate удалена.';
END
ELSE
BEGIN
    PRINT N'Базы GymMate не было — удалять нечего.';
END;
GO
