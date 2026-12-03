using System.Data;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.Win32;
using GymMate.Models;

namespace GymMate.Services;

public sealed class SqlServerDatabaseService : IDatabaseService
{
    private const int PasswordIterations = 100_000;
    private const int PasswordKeySize = 32;
    private const string DefaultDatabaseName = "GymMate";
    private const string LocalDbServerName = @"(localdb)\MSSQLLocalDB";

    private const string FullServerConnectionString =
        "Server=localhost;Database=GymMate;Integrated Security=True;" +
        "Encrypt=False;TrustServerCertificate=True;Connect Timeout=30;Application Name=GymMate";

    private const string ExpressConnectionString =
        "Server=.\\SQLEXPRESS;Database=GymMate;Integrated Security=True;" +
        "Encrypt=False;TrustServerCertificate=True;Connect Timeout=30;Application Name=GymMate";

    private const string LocalDbConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;Database=GymMate;Integrated Security=True;" +
        "Encrypt=False;TrustServerCertificate=True;Connect Timeout=30;Application Name=GymMate";

    private const string UserColumns =
        "Id, Email, Name, Age, City, Gym, Goal, Level, Bio, Schedule, JoinedAt, Role, RoleChosen, Phone, PhoneVerified, AvatarPath";

    // Демонстрационные аккаунты из Database/seed.sql. Нужны для починки баз,
    // созданных старыми версиями приложения с другими паролями.
    private static readonly (string Email, string Password)[] DemoAccounts =
    {
        ("admin@gymmate.ru", "Admin#2026"),
        ("manager@gymmate.ru", "Manager#2026"),
        ("sergey@gymmate.ru", "Trainer#2026"),
        ("elena@gymmate.ru", "Trainer#2026"),
        ("alex@gymmate.ru", "Trainee#2026"),
        ("masha@gymmate.ru", "Trainee#2026")
    };

    private readonly object _connectionLock = new();
    private readonly string? _configuredConnectionString;
    private readonly bool _usesLocalDb;
    private string _connectionString = "";
    private string _masterConnectionString = "";
    private string _serverName = "";
    private string _databaseName = "";

    public string ConnectionString
    {
        get { lock (_connectionLock) return _connectionString; }
    }

    public string ServerName
    {
        get { lock (_connectionLock) return _serverName; }
    }

    public string DatabaseName
    {
        get { lock (_connectionLock) return _databaseName; }
    }

    private string MasterConnectionString
    {
        get { lock (_connectionLock) return _masterConnectionString; }
    }

    /// <summary>
    /// Быстрая проверка: есть ли на компьютере доступный SQL Server.
    /// На чистой машине без SQL Server приложение сразу перейдёт на SQLite.
    /// </summary>
    public static bool IsAvailable()
    {
        var configured = Environment.GetEnvironmentVariable("GYMMATE_CONNECTION");
        if (!string.IsNullOrWhiteSpace(configured))
            return CanOpen(configured);

        // На компьютере без SQL Server незачем тратить несколько секунд
        // на сетевые попытки: сразу используем встроенную SQLite-базу.
        if (!HasAnyLocalSqlServer())
            return false;

        return FindLiveConnectionString(preferLocalDb: false) is not null;
    }

    private static bool HasAnyLocalSqlServer()
    {
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var root = baseKey.OpenSubKey(
                    @"SOFTWARE\Microsoft\Microsoft SQL Server");
                if (root is null)
                    continue;

                using var instances = root.OpenSubKey(@"Instance Names\SQL");
                if (instances is not null && instances.GetValueNames().Length > 0)
                    return true;

                // LocalDB регистрируется как отдельный экземпляр MSSQLLocalDB.
                if (root.GetSubKeyNames().Any(name =>
                        name.Contains("LOCALDB", StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }
            catch
            {
                // Проверка реестра не должна мешать запуску приложения.
            }
        }

        try
        {
            var localDbInstances = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "Microsoft SQL Server Local DB", "Instances");
            if (Directory.Exists(localDbInstances) &&
                Directory.EnumerateDirectories(localDbInstances).Any())
            {
                return true;
            }
        }
        catch
        {
            // Ниже всё равно будет предпринята попытка подключения.
        }

        return false;
    }

    public SqlServerDatabaseService()
    {
        _configuredConnectionString = Environment.GetEnvironmentVariable("GYMMATE_CONNECTION");

        var connectionString = string.IsNullOrWhiteSpace(_configuredConnectionString)
            ? SelectDefaultConnectionString()
            : _configuredConnectionString;

        _usesLocalDb = IsDefaultLocalDbDataSource(
            new SqlConnectionStringBuilder(connectionString).DataSource);
        SetConnectionString(connectionString);
    }

    private void SetConnectionString(string connectionString)
    {
        connectionString = ApplyLocalDbBridge(connectionString);

        var builder = new SqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.InitialCatalog))
            builder.InitialCatalog = DefaultDatabaseName;
        if (string.IsNullOrWhiteSpace(builder.ApplicationName))
            builder.ApplicationName = "GymMate";
        if (builder.ConnectTimeout <= 0)
            builder.ConnectTimeout = 30;

        var masterBuilder = new SqlConnectionStringBuilder(builder.ConnectionString)
        {
            InitialCatalog = "master"
        };

        lock (_connectionLock)
        {
            _databaseName = builder.InitialCatalog;
            _serverName = IsLocalDbPipe(builder.DataSource)
                ? LocalDbServerName
                : builder.DataSource;
            _connectionString = builder.ConnectionString;
            _masterConnectionString = masterBuilder.ConnectionString;
        }
    }

    private static bool IsLocalDbPipe(string dataSource) =>
        dataSource.StartsWith(@"np:\\.\pipe\LOCALDB#", StringComparison.OrdinalIgnoreCase);

    private static bool IsDefaultLocalDbDataSource(string dataSource) =>
        IsLocalDbPipe(dataSource) ||
        dataSource.Equals(LocalDbServerName, StringComparison.OrdinalIgnoreCase);

    private static string SelectDefaultConnectionString() =>
        FindLiveConnectionString(preferLocalDb: false) ?? FullServerConnectionString;

    /// <summary>
    /// Ищет доступный сервер. Возвращает null, если ни один экземпляр не
    /// отвечает, — вызывающий код сам решает, что делать дальше.
    /// </summary>
    private static string? FindLiveConnectionString(bool preferLocalDb)
    {
        // Уже запущенный LocalDB доступен мгновенно — пробуем его первым.
        // Microsoft.Data.SqlClient 7.x на некоторых машинах не может сам
        // поднять LocalDB, но к запущенному экземпляру подключается по
        // именованному каналу. Это и есть временный «мост» к LocalDB.
        foreach (var pipe in EnumerateLocalDbPipes())
        {
            var candidate = BuildLocalDbPipeConnectionString(pipe);
            if (CanOpen(candidate))
                return candidate;
        }

        if (!preferLocalDb)
        {
            foreach (var candidate in new[] { FullServerConnectionString, ExpressConnectionString })
            {
                if (CanOpen(candidate))
                    return candidate;
            }
        }

        // Экземпляр LocalDB мог быть остановлен после простоя — запускаем его.
        // Start нужен и тогда, когда в списке остался канал завершающегося
        // экземпляра: одного перечисления недостаточно. Если экземпляр как раз
        // завершает работу, повторяем попытку после короткой паузы.
        var attempts = FindSqlLocalDb() is not null || EnumerateLocalDbPipes().Count > 0
            ? 3
            : 1;

        for (var attempt = 0; attempt < attempts; attempt++)
        {
            foreach (var pipe in EnsureLocalDbPipes(forceStart: true))
            {
                var candidate = BuildLocalDbPipeConnectionString(pipe);
                if (CanOpen(candidate))
                    return candidate;
            }

            if (attempt < attempts - 1)
                Thread.Sleep(750);
        }

        if (CanOpen(LocalDbConnectionString))
            return LocalDbConnectionString;

        return null;
    }

    private static string? FindLiveServerConnectionString()
    {
        foreach (var candidate in new[] { FullServerConnectionString, ExpressConnectionString })
        {
            if (CanOpen(candidate))
                return candidate;
        }

        return null;
    }

    private static bool CanOpen(string connectionString)
    {
        try
        {
            var probe = new SqlConnectionStringBuilder(connectionString)
            {
                InitialCatalog = "master",
                ConnectTimeout = 3
            };

            using var connection = new SqlConnection(probe.ConnectionString);
            connection.Open();
            return true;
        }
        catch (Exception exception) when (exception is SqlException or InvalidOperationException)
        {
            return false;
        }
    }

    private static string BuildLocalDbPipeConnectionString(string pipe)
    {
        var builder = new SqlConnectionStringBuilder(LocalDbConnectionString)
        {
            DataSource = pipe
        };
        return builder.ConnectionString;
    }

    private static string ApplyLocalDbBridge(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        if (!builder.DataSource.StartsWith(LocalDbServerName, StringComparison.OrdinalIgnoreCase))
            return connectionString;

        foreach (var pipe in EnsureLocalDbPipes())
        {
            var candidate = new SqlConnectionStringBuilder(connectionString)
            {
                DataSource = pipe
            };

            if (CanOpen(candidate.ConnectionString))
                return candidate.ConnectionString;

            // Канал мог остаться от остановленного экземпляра — пробуем следующий.
        }

        return connectionString;
    }

    /// <summary>
    /// LocalDB останавливает экземпляр после простоя. Возвращает именованные
    /// каналы запущенного экземпляра, при необходимости запуская его.
    /// </summary>
    private static List<string> EnsureLocalDbPipes(bool forceStart = false)
    {
        var pipes = EnumerateLocalDbPipes();
        if (pipes.Count > 0 && !forceStart)
            return pipes;

        var executable = FindSqlLocalDb();
        if (executable is not null)
        {
            RunSqlLocalDb(executable, "start MSSQLLocalDB");
            pipes = EnumerateLocalDbPipes();
            if (pipes.Count > 0)
                return pipes;
        }

        // Microsoft.Data.SqlClient 7.x на некоторых машинах не подключается
        // к LocalDB, но сам запрос запускает процесс SQL Server. После этого
        // к экземпляру можно подключиться по именованному каналу.
        TriggerLocalDbStartup();

        for (var attempt = 0; attempt < 10 && pipes.Count == 0; attempt++)
        {
            if (attempt > 0)
                Thread.Sleep(200);
            pipes = EnumerateLocalDbPipes();
        }

        return pipes;
    }

    private static void TriggerLocalDbStartup()
    {
        try
        {
            var builder = new SqlConnectionStringBuilder(LocalDbConnectionString)
            {
                InitialCatalog = "master",
                ConnectTimeout = 5
            };

            using var connection = new SqlConnection(builder.ConnectionString);
            connection.Open();
        }
        catch (Exception exception) when (exception is SqlException or InvalidOperationException)
        {
            // Ошибка подключения ожидаема — важен сам запуск экземпляра.
        }
    }

    private static List<string> EnumerateLocalDbPipes()
    {
        var pipes = new List<string>();

        try
        {
            foreach (var path in Directory.GetFiles(@"\\.\pipe\"))
            {
                if (path.Contains(@"\LOCALDB#", StringComparison.OrdinalIgnoreCase) &&
                    path.EndsWith(@"\tsql\query", StringComparison.OrdinalIgnoreCase))
                {
                    pipes.Add("np:" + path);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Перечислить каналы не удалось — останутся обычные кандидаты.
        }

        return pipes;
    }

    private static string? FindSqlLocalDb()
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        };

        foreach (var root in roots)
        {
            foreach (var version in new[] { "170", "160", "150", "140", "130", "120" })
            {
                var path = Path.Combine(root, "Microsoft SQL Server", version,
                    "Tools", "Binn", "SqlLocalDB.exe");
                if (File.Exists(path))
                    return path;
            }
        }

        return null;
    }

    private static string? RunSqlLocalDb(string executable, string arguments)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo(executable, arguments)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };

            process.Start();
            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit(15_000);
            return output;
        }
        catch
        {
            return null;
        }
    }

    public void Initialize()
    {
        EnsureDatabase();

        using var connection = Open();

        ExecuteScript(connection, "GymMate.Database.schema.sql", "Database/schema.sql");

        using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(*) FROM dbo.Users;";
        var userCount = Convert.ToInt32(countCommand.ExecuteScalar());

        // Демо-данные не генерируются при каждом запуске. Статический seed
        // выполняется только один раз — в пустой базе.
        if (userCount == 0)
            ExecuteScript(connection, "GymMate.Database.seed.sql", "Database/seed.sql", useTransaction: true);

        RepairDemoCredentials(connection);
        EnsureUserAvatars(connection);
        EnsureDemoCheckIns(connection);
        EnsureDemoWorkoutAssignments(connection);
        EnsureDemoSocialData(connection);
        EnsureAuditBackfill(connection);
    }

    /// <summary>
    /// В базах, созданных старыми версиями, у демо-аккаунтов оставались
    /// прежние пароли (demo123 и т. п.). Приводим их к паролям из README,
    /// чтобы вход по документированным учётным данным работал.
    /// </summary>
    private static void RepairDemoCredentials(SqlConnection connection)
    {
        foreach (var (email, password) in DemoAccounts)
        {
            int id;
            string hash;
            string salt;

            using (var select = connection.CreateCommand())
            {
                select.CommandText = """
                    SELECT TOP (1) Id, PasswordHash, PasswordSalt
                    FROM dbo.Users
                    WHERE Email = @email;
                    """;
                select.Parameters.AddWithValue("@email", email);

                using var reader = select.ExecuteReader();
                if (!reader.Read())
                    continue;

                id = reader.GetInt32(0);
                hash = reader.GetString(1);
                salt = reader.GetString(2);
            }

            if (VerifyPassword(password, hash, salt))
                continue;

            var (newHash, newSalt) = HashPassword(password);

            using var update = connection.CreateCommand();
            update.CommandText = """
                UPDATE dbo.Users
                SET PasswordHash = @hash,
                    PasswordSalt = @salt
                WHERE Id = @id;
                """;
            update.Parameters.AddWithValue("@hash", newHash);
            update.Parameters.AddWithValue("@salt", newSalt);
            update.Parameters.AddWithValue("@id", id);
            update.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// Выдаёт аватары всем обычным пользователям и тренерам. У менеджеров и
    /// администраторов фото нет — в интерфейсе остаются инициалы.
    /// </summary>
    private static void EnsureUserAvatars(SqlConnection connection)
    {
        using (var staff = connection.CreateCommand())
        {
            staff.CommandText = """
                UPDATE dbo.Users
                SET AvatarPath = NULL
                WHERE Role IN (N'manager', N'admin')
                  AND AvatarPath IS NOT NULL;
                """;
            staff.ExecuteNonQuery();
        }

        var missing = new List<(int Id, string Name, string Email)>();
        using (var select = connection.CreateCommand())
        {
            select.CommandText = """
                SELECT Id, Name, Email
                FROM dbo.Users
                WHERE Role IN (N'trainee', N'trainer')
                  AND (AvatarPath IS NULL OR LTRIM(RTRIM(AvatarPath)) = N'');
                """;

            using var reader = select.ExecuteReader();
            while (reader.Read())
                missing.Add((reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        }

        foreach (var user in missing)
        {
            var avatarPath = AvatarCatalog.ForDemoEmail(user.Email)
                             ?? AvatarCatalog.DefaultFor(user.Id, user.Name);

            using var update = connection.CreateCommand();
            update.CommandText = "UPDATE dbo.Users SET AvatarPath = @avatarPath WHERE Id = @id;";
            update.Parameters.AddWithValue("@avatarPath", avatarPath);
            update.Parameters.AddWithValue("@id", user.Id);
            update.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// Дополняет старые демонстрационные базы историей отметок, чтобы серия
    /// недель в профиле была видна сразу после обновления приложения.
    /// Пользовательские отметки не удаляются и не дублируются.
    /// </summary>
    private static void EnsureDemoCheckIns(SqlConnection connection)
    {
        const int targetWeeks = 6;

        var demos = new[]
        {
            ("alex@gymmate.ru", "Силовая тренировка"),
            ("masha@gymmate.ru", "Круговая тренировка")
        };

        foreach (var (email, activity) in demos)
        {
            int userId;
            var checkIns = new List<DateTime>();

            using (var select = connection.CreateCommand())
            {
                select.CommandText = "SELECT Id FROM dbo.Users WHERE Email = @email;";
                select.Parameters.AddWithValue("@email", email);

                var value = select.ExecuteScalar();
                if (value is not int id)
                    continue;

                userId = id;
            }

            using (var select = connection.CreateCommand())
            {
                select.CommandText = "SELECT CheckedInAt FROM dbo.CheckIns WHERE UserId = @id;";
                select.Parameters.AddWithValue("@id", userId);

                using var reader = select.ExecuteReader();
                while (reader.Read())
                    checkIns.Add(ReadUtc(reader, 0));
            }

            var weeks = checkIns
                .Select(time => WeekStart(time.ToLocalTime().Date))
                .ToHashSet();

            var currentWeek = WeekStart(DateTime.Today);
            var startWeek = weeks.Contains(currentWeek)
                ? currentWeek
                : currentWeek.AddDays(-7);

            var streak = 0;
            for (var week = startWeek; weeks.Contains(week); week = week.AddDays(-7))
                streak++;

            if (streak >= targetWeeks)
                continue;

            // Заполняем ровно шесть последних недель серии. Для текущей
            // недели ставим отметку на сейчас, для прошлых — в среду вечером.
            for (var index = 0; index < targetWeeks; index++)
            {
                var week = startWeek.AddDays(-7 * index);
                if (weeks.Contains(week))
                    continue;

                var when = week == currentWeek
                    ? DateTime.Now
                    : week.AddDays(2).AddHours(19);

                using var insert = connection.CreateCommand();
                insert.CommandText = """
                    INSERT INTO dbo.CheckIns
                        (UserId, CheckedInAt, Activity, LookingForPartner, MatchPercent)
                    SELECT @id, @date, @activity, 1, 90
                    WHERE NOT EXISTS
                    (
                        SELECT 1
                        FROM dbo.CheckIns
                        WHERE UserId = @id
                          AND CAST(CheckedInAt AS DATE) = CAST(@date AS DATE)
                    );
                    """;
                insert.Parameters.AddWithValue("@id", userId);
                insert.Parameters.AddWithValue("@activity", activity);
                AddDate(insert, "@date", when);
                insert.ExecuteNonQuery();
            }
        }
    }

    /// <summary>
    /// Добавляет несколько ближайших тренировок в демонстрационную базу,
    /// созданную до появления календаря с назначениями. Работает только
    /// при пустой таблице, поэтому не перезаписывает планы пользователя.
    /// </summary>
    private static void EnsureDemoWorkoutAssignments(SqlConnection connection)
    {
        using (var existing = connection.CreateCommand())
        {
            existing.CommandText = "SELECT COUNT(*) FROM dbo.WorkoutAssignments;";
            if (Convert.ToInt32(existing.ExecuteScalar()) > 0)
                return;
        }

        var ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        using (var select = connection.CreateCommand())
        {
            select.CommandText = """
                SELECT Email, Id
                FROM dbo.Users
                WHERE Email IN (N'alex@gymmate.ru', N'masha@gymmate.ru',
                                N'sergey@gymmate.ru', N'elena@gymmate.ru');
                """;

            using var reader = select.ExecuteReader();
            while (reader.Read())
                ids[reader.GetString(0)] = reader.GetInt32(1);
        }

        if (!ids.TryGetValue("alex@gymmate.ru", out var alex) ||
            !ids.TryGetValue("masha@gymmate.ru", out var masha) ||
            !ids.TryGetValue("sergey@gymmate.ru", out var sergey) ||
            !ids.TryGetValue("elena@gymmate.ru", out var elena))
            return;

        var today = DateTime.Today;
        var plans = new[]
        {
            (Creator: alex, Assignee: masha, Date: today.AddDays(1),
                Time: new TimeSpan(19, 0, 0)),
            (Creator: sergey, Assignee: alex, Date: today.AddDays(2),
                Time: new TimeSpan(18, 30, 0)),
            (Creator: masha, Assignee: elena, Date: today.AddDays(4),
                Time: new TimeSpan(10, 0, 0))
        };

        var createdAt = DateTime.UtcNow;
        foreach (var plan in plans)
        {
            using var insert = connection.CreateCommand();
            insert.CommandText = """
                INSERT INTO dbo.WorkoutAssignments
                    (CreatorUserId, AssigneeUserId, WorkoutDate, WorkoutTime, Gym,
                     ReminderEnabled, CreatedAt)
                SELECT @creator, @assignee, @date, @time, N'World Class, Тверская', 1, @createdAt
                WHERE NOT EXISTS
                (
                    SELECT 1
                    FROM dbo.UserBlocks b
                    WHERE (b.BlockerUserId = @creator AND b.BlockedUserId = @assignee)
                       OR (b.BlockerUserId = @assignee AND b.BlockedUserId = @creator)
                );
                """;
            insert.Parameters.AddWithValue("@creator", plan.Creator);
            insert.Parameters.AddWithValue("@assignee", plan.Assignee);
            insert.Parameters.Add("@date", System.Data.SqlDbType.Date).Value = plan.Date;
            insert.Parameters.Add("@time", System.Data.SqlDbType.Time).Value = plan.Time;
            AddDate(insert, "@createdAt", createdAt);
            insert.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// В старых демонстрационных базах социальные связи были привязаны к
    /// учётной записи «Демо», поэтому у аккаунтов из README не было заявок
    /// и чатов. Аккуратно добавляем им пару связей, не трогая существующие.
    /// </summary>
    private static void EnsureDemoSocialData(SqlConnection connection)
    {
        using (var legacy = connection.CreateCommand())
        {
            legacy.CommandText =
                "SELECT COUNT(*) FROM dbo.Users WHERE Email = N'demo@gymmate.ru';";
            if (Convert.ToInt32(legacy.ExecuteScalar()) == 0)
                return;
        }

        var ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        using (var select = connection.CreateCommand())
        {
            select.CommandText = """
                SELECT Email, Id
                FROM dbo.Users
                WHERE Email IN (N'alex@gymmate.ru', N'masha@gymmate.ru',
                                N'sergey@gymmate.ru', N'elena@gymmate.ru');
                """;

            using var reader = select.ExecuteReader();
            while (reader.Read())
                ids[reader.GetString(0)] = reader.GetInt32(1);
        }

        if (!ids.TryGetValue("alex@gymmate.ru", out var alex) ||
            !ids.TryGetValue("masha@gymmate.ru", out var masha) ||
            !ids.TryGetValue("sergey@gymmate.ru", out var sergey) ||
            !ids.TryGetValue("elena@gymmate.ru", out var elena))
            return;

        var now = DateTime.UtcNow;
        AddDemoPartnerRequest(connection, alex, sergey, "accepted", now.AddDays(-9));
        AddDemoPartnerRequest(connection, masha, elena, "accepted", now.AddDays(-7));
        AddDemoPartnerRequest(connection, elena, alex, "pending", now.AddMinutes(-40));
    }

    private static void AddDemoPartnerRequest(SqlConnection connection, int fromUserId,
        int toUserId, string status, DateTime createdAt)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO dbo.PartnerRequests (FromUserId, ToUserId, Status, CreatedAt)
            SELECT @from, @to, @status, @createdAt
            WHERE NOT EXISTS
            (
                SELECT 1
                FROM dbo.PartnerRequests
                WHERE (FromUserId = @from AND ToUserId = @to)
                   OR (FromUserId = @to AND ToUserId = @from)
            )
              AND NOT EXISTS
            (
                SELECT 1
                FROM dbo.UserBlocks
                WHERE (BlockerUserId = @from AND BlockedUserId = @to)
                   OR (BlockerUserId = @to AND BlockedUserId = @from)
            );
            """;
        command.Parameters.AddWithValue("@from", fromUserId);
        command.Parameters.AddWithValue("@to", toUserId);
        command.Parameters.AddWithValue("@status", status);
        AddDate(command, "@createdAt", createdAt);
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Заполняет журнал изменениями, которые уже есть в базе. Выполняется один
    /// раз при первом запуске версии с журналом, чтобы администратор сразу
    /// увидел историю, а не пустой список.
    /// </summary>
    private static void EnsureAuditBackfill(SqlConnection connection)
    {
        using (var count = connection.CreateCommand())
        {
            count.CommandText = "SELECT COUNT(*) FROM dbo.AuditLog;";
            if (Convert.ToInt32(count.ExecuteScalar()) > 0)
                return;
        }

        using var command = connection.CreateCommand();
        command.CommandTimeout = 120;
        command.CommandText = """
            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT Id, Name, N'auth.register', N'Аккаунт создан', JoinedAt
            FROM dbo.Users;

            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT TOP (150) c.UserId, u.Name, N'checkin.create',
                   N'Отметка в зале: ' + c.Activity, c.CheckedInAt
            FROM dbo.CheckIns c
            JOIN dbo.Users u ON u.Id = c.UserId
            ORDER BY c.CheckedInAt DESC;

            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT TOP (150)
                   CASE WHEN r.Status = N'pending' THEN r.FromUserId ELSE r.ToUserId END,
                   CASE WHEN r.Status = N'pending' THEN sender.Name ELSE receiver.Name END,
                   CASE WHEN r.Status = N'pending' THEN N'partner.request'
                        WHEN r.Status = N'accepted' THEN N'partner.accept'
                        ELSE N'partner.decline' END,
                   CASE WHEN r.Status = N'pending'
                             THEN N'Заявка отправлена: ' + receiver.Name
                        WHEN r.Status = N'accepted'
                             THEN N'Заявка принята: ' + sender.Name
                        ELSE N'Заявка отклонена: ' + sender.Name END,
                   r.CreatedAt
            FROM dbo.PartnerRequests r
            JOIN dbo.Users sender ON sender.Id = r.FromUserId
            JOIN dbo.Users receiver ON receiver.Id = r.ToUserId
            ORDER BY r.CreatedAt DESC;

            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT TOP (150) m.FromUserId, sender.Name, N'message.send',
                   N'Сообщение для ' + receiver.Name, m.SentAt
            FROM dbo.Messages m
            JOIN dbo.Users sender ON sender.Id = m.FromUserId
            JOIN dbo.Users receiver ON receiver.Id = m.ToUserId
            ORDER BY m.SentAt DESC;

            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT TOP (150) c.CreatorUserId, creator.Name, N'workout.create',
                   N'Тренировка для ' + assignee.Name + N' на ' +
                   CONVERT(NVARCHAR(10), c.WorkoutDate, 104), c.CreatedAt
            FROM dbo.WorkoutAssignments c
            JOIN dbo.Users creator ON creator.Id = c.CreatorUserId
            JOIN dbo.Users assignee ON assignee.Id = c.AssigneeUserId
            ORDER BY c.CreatedAt DESC;

            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT r.ReporterUserId, reporter.Name, N'report.create',
                   N'Жалоба на ' + reported.Name + N': ' +
                   CASE r.Reason
                       WHEN N'spam' THEN N'спам'
                       WHEN N'harassment' THEN N'оскорбления'
                       WHEN N'fraud' THEN N'мошенничество'
                       WHEN N'inappropriate' THEN N'неприемлемое поведение'
                       ELSE N'другое' END,
                   r.CreatedAt
            FROM dbo.UserReports r
            JOIN dbo.Users reporter ON reporter.Id = r.ReporterUserId
            JOIN dbo.Users reported ON reported.Id = r.ReportedUserId;

            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT r.ReviewedByUserId, manager.Name, N'report.review',
                   N'Жалоба на ' + reported.Name + N': ' +
                   CASE WHEN r.Status = N'resolved' THEN N'принята' ELSE N'отклонена' END,
                   r.ReviewedAt
            FROM dbo.UserReports r
            JOIN dbo.Users manager ON manager.Id = r.ReviewedByUserId
            JOIN dbo.Users reported ON reported.Id = r.ReportedUserId
            WHERE r.ReviewedAt IS NOT NULL
              AND r.ReviewedByUserId IS NOT NULL;

            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT r.UserId, u.Name, N'support.create',
                   N'Обращение: ' + r.Subject, r.CreatedAt
            FROM dbo.SupportRequests r
            JOIN dbo.Users u ON u.Id = r.UserId;

            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT r.AnsweredByUserId, manager.Name, N'support.answer',
                   N'Ответ на обращение: ' + r.Subject, r.AnsweredAt
            FROM dbo.SupportRequests r
            JOIN dbo.Users manager ON manager.Id = r.AnsweredByUserId
            WHERE r.AnsweredAt IS NOT NULL
              AND r.AnsweredByUserId IS NOT NULL;

            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT a.UserId, u.Name, N'trainer.submit',
                   N'Анкета тренера: ' + a.Specialization, a.CreatedAt
            FROM dbo.TrainerApplications a
            JOIN dbo.Users u ON u.Id = a.UserId;

            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT a.ReviewedByUserId, manager.Name,
                   CASE WHEN a.Status = N'approved' THEN N'trainer.approve'
                        ELSE N'trainer.reject' END,
                   N'Анкета пользователя ' + applicant.Name + N': ' + a.Specialization,
                   a.ReviewedAt
            FROM dbo.TrainerApplications a
            JOIN dbo.Users manager ON manager.Id = a.ReviewedByUserId
            JOIN dbo.Users applicant ON applicant.Id = a.UserId
            WHERE a.ReviewedAt IS NOT NULL
              AND a.ReviewedByUserId IS NOT NULL
              AND a.Status IN (N'approved', N'rejected');

            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            SELECT b.BlockerUserId, blocker.Name, N'user.block',
                   N'Заблокирован пользователь: ' + blocked.Name, b.CreatedAt
            FROM dbo.UserBlocks b
            JOIN dbo.Users blocker ON blocker.Id = b.BlockerUserId
            JOIN dbo.Users blocked ON blocked.Id = b.BlockedUserId;
            """;
        command.ExecuteNonQuery();
    }

    private static void ExecuteScript(SqlConnection connection, string resourceName,
        string displayName, bool useTransaction = false)
    {
        var script = ReadScript(resourceName, displayName);

        using var command = connection.CreateCommand();
        command.CommandText = script;
        command.CommandTimeout = 120;

        if (!useTransaction)
        {
            command.ExecuteNonQuery();
            return;
        }

        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        try
        {
            command.ExecuteNonQuery();
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static string ReadScript(string resourceName, string displayName)
    {
        // Если рядом с приложением лежит отредактированная копия скрипта,
        // используем её. Иначе читаем встроенную версию из сборки.
        var localPath = Path.Combine(AppContext.BaseDirectory, displayName);
        if (File.Exists(localPath))
            return File.ReadAllText(localPath);

        var assembly = typeof(SqlServerDatabaseService).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Не найден встроенный файл {displayName}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private void EnsureDatabase()
    {
        using var master = OpenWithRecovery(master: true);

        using (var exists = master.CreateCommand())
        {
            exists.CommandText = "SELECT DB_ID(@name);";
            exists.Parameters.Add("@name", System.Data.SqlDbType.NVarChar, 128).Value = DatabaseName;
            var databaseId = exists.ExecuteScalar();
            if (databaseId is not null && databaseId is not DBNull)
                return;
        }

        using var create = master.CreateCommand();
        create.CommandText = $"CREATE DATABASE {QuoteIdentifier(DatabaseName)};";
        create.CommandTimeout = 120;
        create.ExecuteNonQuery();
    }

    private static string QuoteIdentifier(string name) =>
        $"[{name.Replace("]", "]]")}]";

    // ── Авторизация ────────────────────────────────────────────────────────

    public AuthResult Login(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            return AuthResult.Fail("Введите email и пароль.");

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TOP (1) Id, PasswordHash, PasswordSalt
            FROM dbo.Users
            WHERE Email = @email;
            """;
        command.Parameters.AddWithValue("@email", email.Trim());

        int id;
        string hash;
        string salt;

        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read())
                return AuthResult.Fail("Неверный email или пароль.");

            id = reader.GetInt32(0);
            hash = reader.GetString(1);
            salt = reader.GetString(2);
        }

        if (!VerifyPassword(password, hash, salt))
            return AuthResult.Fail("Неверный email или пароль.");

        var user = GetUser(connection, id);
        return user is null
            ? AuthResult.Fail("Не удалось загрузить профиль.")
            : AuthResult.Ok(user);
    }

    public AuthResult Register(string name, string email, string password, int age,
        string city, string gym, TrainerApplicationDraft? trainer = null)
    {
        name = name.Trim();
        email = email.Trim();
        city = string.IsNullOrWhiteSpace(city) ? "Москва" : city.Trim();
        gym = string.IsNullOrWhiteSpace(gym) ? "World Class, Тверская" : gym.Trim();
        var avatarPath = AvatarCatalog.DefaultFor(name, email);

        if (name.Length < 2)
            return AuthResult.Fail("Имя должно содержать хотя бы 2 символа.");
        if (!email.Contains('@') || !email.Contains('.'))
            return AuthResult.Fail("Введите корректный email.");
        if (password.Length < 6)
            return AuthResult.Fail("Пароль должен быть не короче 6 символов.");
        if (age is < 14 or > 99)
            return AuthResult.Fail("Возраст должен быть от 14 до 99 лет.");

        if (trainer is not null)
        {
            if (string.IsNullOrWhiteSpace(trainer.Specialization))
                return AuthResult.Fail("Выберите специализацию тренера.");
            if (trainer.ExperienceYears is < 0 or > 60)
                return AuthResult.Fail("Опыт должен быть числом от 0 до 60 лет.");
            if (trainer.About.Trim().Length < 20)
                return AuthResult.Fail("Расскажите о себе подробнее — хотя бы 20 символов.");

            var documentError = DocumentStorage.Validate(trainer.DocumentPaths);
            if (documentError is not null)
                return AuthResult.Fail(documentError);
        }

        IReadOnlyList<StoredDocument> storedDocuments = Array.Empty<StoredDocument>();

        try
        {
            using var connection = Open();
            using var transaction = connection.BeginTransaction();

            using (var exists = connection.CreateCommand())
            {
                exists.Transaction = transaction;
                exists.CommandText = "SELECT COUNT(*) FROM dbo.Users WHERE Email = @email;";
                exists.Parameters.AddWithValue("@email", email);
                if (Convert.ToInt32(exists.ExecuteScalar()) > 0)
                    return AuthResult.Fail("Аккаунт с таким email уже существует.");
            }

            var (hash, salt) = HashPassword(password);

            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO dbo.Users
                    (Email, PasswordHash, PasswordSalt, Name, Age, City, Gym,
                     Goal, Level, Bio, Schedule, Role, RoleChosen, JoinedAt, AvatarPath)
                OUTPUT INSERTED.Id
                VALUES
                    (@email, @hash, @salt, @name, @age, @city, @gym,
                     N'Сила', N'Средний уровень', N'', N'Пн, Ср, Пт · вечер',
                     N'trainee', 1, @joinedAt, @avatarPath);
                """;
            command.Parameters.AddWithValue("@email", email);
            command.Parameters.AddWithValue("@hash", hash);
            command.Parameters.AddWithValue("@salt", salt);
            command.Parameters.AddWithValue("@name", name);
            command.Parameters.AddWithValue("@age", age);
            command.Parameters.AddWithValue("@city", city);
            command.Parameters.AddWithValue("@gym", gym);
            command.Parameters.AddWithValue("@avatarPath", avatarPath);
            AddDate(command, "@joinedAt", DateTime.UtcNow);

            var id = Convert.ToInt32(command.ExecuteScalar());

            using (var settings = connection.CreateCommand())
            {
                settings.Transaction = transaction;
                settings.CommandText = """
                    INSERT INTO dbo.UserSettings (UserId, IsDark, NotificationsEnabled)
                    VALUES (@id, 0, 1);
                    """;
                settings.Parameters.AddWithValue("@id", id);
                settings.ExecuteNonQuery();
            }

            if (trainer is not null)
            {
                var saved = DocumentStorage.Save(id, trainer.DocumentPaths);
                if (!saved.Success)
                {
                    transaction.Rollback();
                    return AuthResult.Fail(saved.Error ?? "Не удалось сохранить документы.");
                }

                storedDocuments = saved.Documents;
                var applicationId = InsertTrainerApplication(connection, transaction, id,
                    trainer.Specialization.Trim(), trainer.ExperienceYears,
                    trainer.About.Trim(), TrainerApplicationStatus.Pending,
                    DateTime.UtcNow, reviewedAt: null);
                InsertTrainerDocuments(connection, transaction, applicationId, storedDocuments);
            }

            var user = GetUser(connection, id, transaction);
            if (user is null)
            {
                DocumentStorage.Delete(storedDocuments.Select(document => document.FilePath));
                transaction.Rollback();
                return AuthResult.Fail("Не удалось создать профиль.");
            }

            AddAudit(connection, transaction, id, AuditActions.Register,
                "Аккаунт создан");
            transaction.Commit();
            return AuthResult.Ok(user);
        }
        catch (Exception exception)
        {
            DocumentStorage.Delete(storedDocuments.Select(document => document.FilePath));
            return AuthResult.Fail($"Не удалось создать аккаунт: {exception.Message}");
        }
    }

    // ── Профиль ────────────────────────────────────────────────────────────

    public UserAccount? GetUser(int id)
    {
        using var connection = Open();
        return GetUser(connection, id);
    }

    public void UpdateProfile(UserAccount user)
    {
        using var connection = Open();
        var previous = GetUser(connection, user.Id);

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.Users
            SET Name = @name,
                Age = @age,
                City = @city,
                Gym = @gym,
                Goal = @goal,
                Level = @level,
                Bio = @bio,
                Schedule = @schedule,
                AvatarPath = @avatarPath
            WHERE Id = @id;
            """;
        command.Parameters.AddWithValue("@name", user.Name.Trim());
        command.Parameters.AddWithValue("@age", user.Age);
        command.Parameters.AddWithValue("@city", user.City.Trim());
        command.Parameters.AddWithValue("@gym", user.Gym.Trim());
        command.Parameters.AddWithValue("@goal", user.Goal.Trim());
        command.Parameters.AddWithValue("@level", user.Level.Trim());
        command.Parameters.AddWithValue("@bio", user.Bio.Trim());
        command.Parameters.AddWithValue("@schedule", user.Schedule.Trim());
        command.Parameters.AddWithValue("@avatarPath", user.AvatarPath ?? "");
        command.Parameters.AddWithValue("@id", user.Id);
        command.ExecuteNonQuery();

        var changed = new List<string>();
        if (previous is not null)
        {
            if (previous.Name != user.Name) changed.Add("имя");
            if (previous.Age != user.Age) changed.Add("возраст");
            if (previous.City != user.City) changed.Add("город");
            if (previous.Gym != user.Gym) changed.Add("зал");
            if (previous.Goal != user.Goal) changed.Add("цель");
            if (previous.Level != user.Level) changed.Add("уровень");
            if (previous.Bio != user.Bio) changed.Add("о себе");
            if (previous.Schedule != user.Schedule) changed.Add("расписание");
            if ((previous.AvatarPath ?? "") != (user.AvatarPath ?? "")) changed.Add("фото");
        }

        if (changed.Count > 0)
        {
            AddAudit(connection, null, user.Id, AuditActions.ProfileUpdate,
                "Изменено: " + string.Join(", ", changed));
        }
    }

    public ProfileStats GetProfileStats(int userId)
    {
        using var connection = Open();
        return GetProfileStats(connection, userId);
    }

    private static ProfileStats GetProfileStats(SqlConnection connection, int userId)
    {
        using var workouts = connection.CreateCommand();
        workouts.CommandText = "SELECT COUNT(*) FROM dbo.CheckIns WHERE UserId = @id;";
        workouts.Parameters.AddWithValue("@id", userId);

        using var partners = connection.CreateCommand();
        partners.CommandText = """
            SELECT COUNT(*)
            FROM dbo.PartnerRequests
            WHERE Status = N'accepted'
              AND (FromUserId = @id OR ToUserId = @id);
            """;
        partners.Parameters.AddWithValue("@id", userId);

        using var joined = connection.CreateCommand();
        joined.CommandText = "SELECT JoinedAt FROM dbo.Users WHERE Id = @id;";
        joined.Parameters.AddWithValue("@id", userId);

        using var checkIns = connection.CreateCommand();
        checkIns.CommandText = "SELECT CheckedInAt FROM dbo.CheckIns WHERE UserId = @id;";
        checkIns.Parameters.AddWithValue("@id", userId);

        var workoutsCount = Convert.ToInt32(workouts.ExecuteScalar());
        var partnersCount = Convert.ToInt32(partners.ExecuteScalar());
        var joinedValue = joined.ExecuteScalar();
        var joinedAt = joinedValue is DateTime joinedDate ? AsUtc(joinedDate) : DateTime.UtcNow;
        var days = Math.Max(1, (int)(DateTime.UtcNow - joinedAt).TotalDays);

        var checkInTimes = new List<DateTime>();
        using (var reader = checkIns.ExecuteReader())
        {
            while (reader.Read())
                checkInTimes.Add(ReadUtc(reader, 0));
        }

        return new ProfileStats(workoutsCount, partnersCount, days,
            CalculateWeekStreak(checkInTimes));
    }

    // ── Подтверждение телефона ─────────────────────────────────────────────

    public PhoneVerificationStartResult StartPhoneVerification(int userId, string phone)
    {
        var normalized = NormalizePhone(phone);
        if (normalized is null)
            return PhoneVerificationStartResult.Fail(
                "Введите номер в формате +7 999 123-45-67.");

        using var connection = Open();

        using (var busy = connection.CreateCommand())
        {
            busy.CommandText = """
                SELECT COUNT(*)
                FROM dbo.Users
                WHERE Phone = @phone
                  AND PhoneVerified = 1
                  AND Id <> @id;
                """;
            busy.Parameters.AddWithValue("@phone", normalized);
            busy.Parameters.AddWithValue("@id", userId);
            if (Convert.ToInt32(busy.ExecuteScalar()) > 0)
                return PhoneVerificationStartResult.Fail(
                    "Этот номер уже подтверждён у другого аккаунта.");
        }

        var code = RandomNumberGenerator.GetInt32(1000, 10000).ToString("D4");
        var now = DateTime.UtcNow;

        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM dbo.PhoneVerifications WHERE UserId = @id;

            INSERT INTO dbo.PhoneVerifications
                (UserId, Phone, Code, ExpiresAt, CreatedAt)
            VALUES
                (@id, @phone, @code, @expiresAt, @createdAt);
            """;
        command.Parameters.AddWithValue("@id", userId);
        command.Parameters.AddWithValue("@phone", normalized);
        command.Parameters.AddWithValue("@code", code);
        AddDate(command, "@expiresAt", now.AddMinutes(10));
        AddDate(command, "@createdAt", now);
        command.ExecuteNonQuery();

        return PhoneVerificationStartResult.Ok(code, MaskPhone(normalized));
    }

    public PhoneVerificationResult ConfirmPhoneVerification(int userId, string code)
    {
        code = (code ?? "").Trim();
        if (code.Length != 4 || !code.All(char.IsDigit))
            return PhoneVerificationResult.Fail("Введите 4 цифры из СМС.");

        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        string phone;
        string expectedCode;
        DateTime expiresAt;

        using (var select = connection.CreateCommand())
        {
            select.Transaction = transaction;
            select.CommandText = """
                SELECT TOP (1) Phone, Code, ExpiresAt
                FROM dbo.PhoneVerifications
                WHERE UserId = @id;
                """;
            select.Parameters.AddWithValue("@id", userId);

            using var reader = select.ExecuteReader();
            if (!reader.Read())
                return PhoneVerificationResult.Fail("Сначала запросите код подтверждения.");

            phone = reader.GetString(0);
            expectedCode = reader.GetString(1);
            expiresAt = ReadUtc(reader, 2);
        }

        if (expiresAt < DateTime.UtcNow)
        {
            using var delete = connection.CreateCommand();
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM dbo.PhoneVerifications WHERE UserId = @id;";
            delete.Parameters.AddWithValue("@id", userId);
            delete.ExecuteNonQuery();
            transaction.Commit();
            return PhoneVerificationResult.Fail("Код истёк. Запросите новый.");
        }

        if (!string.Equals(code, expectedCode, StringComparison.Ordinal))
            return PhoneVerificationResult.Fail("Неверный код. Проверьте цифры и попробуйте ещё раз.");

        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE dbo.Users
                SET Phone = @phone,
                    PhoneVerified = 1
                WHERE Id = @id;
                """;
            update.Parameters.AddWithValue("@phone", phone);
            update.Parameters.AddWithValue("@id", userId);
            update.ExecuteNonQuery();
        }

        using (var delete = connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM dbo.PhoneVerifications WHERE UserId = @id;";
            delete.Parameters.AddWithValue("@id", userId);
            delete.ExecuteNonQuery();
        }

        AddAudit(connection, transaction, userId, AuditActions.PhoneVerify,
            "Номер телефона подтверждён");
        transaction.Commit();
        return PhoneVerificationResult.Ok();
    }

    private static string? NormalizePhone(string? phone)
    {
        var digits = new string((phone ?? "").Where(char.IsDigit).ToArray());

        if (digits.Length == 11 && digits[0] is '7' or '8')
            digits = digits[1..];

        if (digits.Length != 10 || digits[0] != '9')
            return null;

        return "+7" + digits;
    }

    private static string MaskPhone(string normalized)
    {
        var digits = normalized.Length == 12 ? normalized[2..] : normalized;
        return digits.Length == 10
            ? $"+7 {digits[..3]} ***-**-{digits[8..]}"
            : normalized;
    }

    // ── Назначение тренировок ──────────────────────────────────────────────

    public List<AssignableUser> GetAssignableUsers(int currentUserId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.Id, u.Name, u.Gym,
                   CASE WHEN EXISTS
                   (
                       SELECT 1
                       FROM dbo.PartnerRequests r
                       WHERE r.Status = N'accepted'
                         AND ((r.FromUserId = @id AND r.ToUserId = u.Id)
                           OR (r.FromUserId = u.Id AND r.ToUserId = @id))
                   ) THEN CAST(1 AS BIT) ELSE CAST(0 AS BIT) END AS IsPartner
            FROM dbo.Users u
            WHERE u.Id <> @id
              AND u.Role IN (N'trainee', N'trainer')
              AND NOT EXISTS
              (
                  SELECT 1
                  FROM dbo.UserBlocks b
                  WHERE (b.BlockerUserId = @id AND b.BlockedUserId = u.Id)
                     OR (b.BlockerUserId = u.Id AND b.BlockedUserId = @id)
              )
            ORDER BY IsPartner DESC, u.Name;
            """;
        command.Parameters.AddWithValue("@id", currentUserId);

        var users = new List<AssignableUser>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            users.Add(new AssignableUser
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Gym = reader.GetString(2),
                IsPartner = reader.GetBoolean(3)
            });
        }

        return users;
    }

    public bool CreateWorkoutAssignment(int creatorId, int assigneeId, DateTime date,
        TimeSpan time, string gym, bool reminderEnabled)
    {
        if (creatorId == assigneeId)
            return false;

        gym = (gym ?? "").Trim();
        if (gym.Length == 0)
            return false;

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO dbo.WorkoutAssignments
                (CreatorUserId, AssigneeUserId, WorkoutDate, WorkoutTime, Gym,
                 ReminderEnabled, CreatedAt)
            SELECT @creatorId, @assigneeId, @date, @time, @gym, @reminder, @createdAt
            WHERE EXISTS
            (
                SELECT 1
                FROM dbo.Users
                WHERE Id = @assigneeId
                  AND Role IN (N'trainee', N'trainer')
            )
              AND NOT EXISTS
              (
                  SELECT 1
                  FROM dbo.UserBlocks b
                  WHERE (b.BlockerUserId = @creatorId AND b.BlockedUserId = @assigneeId)
                     OR (b.BlockerUserId = @assigneeId AND b.BlockedUserId = @creatorId)
              );
            """;
        command.Parameters.AddWithValue("@creatorId", creatorId);
        command.Parameters.AddWithValue("@assigneeId", assigneeId);
        command.Parameters.Add("@date", System.Data.SqlDbType.Date).Value = date.Date;
        command.Parameters.Add("@time", System.Data.SqlDbType.Time).Value = time;
        command.Parameters.AddWithValue("@gym", gym);
        command.Parameters.AddWithValue("@reminder", reminderEnabled);
        AddDate(command, "@createdAt", DateTime.UtcNow);

        var created = command.ExecuteNonQuery() > 0;
        if (created)
        {
            var assigneeName = GetUserName(connection, null, assigneeId);
            AddAudit(connection, null, creatorId, AuditActions.Workout,
                $"Тренировка для {assigneeName}: {date:dd.MM.yyyy} в {time:hh\\:mm}");
        }

        return created;
    }

    public List<WorkoutAssignment> GetUpcomingWorkoutAssignments(int userId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.Id, a.CreatorUserId, creator.Name, creator.AvatarPath,
                   a.AssigneeUserId, assignee.Name, assignee.AvatarPath,
                   a.WorkoutDate, a.WorkoutTime, a.Gym, a.ReminderEnabled, a.CreatedAt
            FROM dbo.WorkoutAssignments a
            JOIN dbo.Users creator ON creator.Id = a.CreatorUserId
            JOIN dbo.Users assignee ON assignee.Id = a.AssigneeUserId
            WHERE (a.CreatorUserId = @id OR a.AssigneeUserId = @id)
              AND a.WorkoutDate >= CAST(GETDATE() AS DATE)
            ORDER BY a.WorkoutDate, a.WorkoutTime, a.Id;
            """;
        command.Parameters.AddWithValue("@id", userId);

        var assignments = new List<WorkoutAssignment>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            assignments.Add(new WorkoutAssignment
            {
                Id = reader.GetInt32(0),
                CreatorUserId = reader.GetInt32(1),
                CreatorName = reader.GetString(2),
                CreatorAvatarPath = reader.IsDBNull(3) ? "" : reader.GetString(3),
                AssigneeUserId = reader.GetInt32(4),
                AssigneeName = reader.GetString(5),
                AssigneeAvatarPath = reader.IsDBNull(6) ? "" : reader.GetString(6),
                WorkoutDate = reader.GetDateTime(7).Date,
                WorkoutTime = reader.GetTimeSpan(8),
                Gym = reader.GetString(9),
                ReminderEnabled = reader.GetBoolean(10),
                CreatedAt = ReadUtc(reader, 11),
                IsIncoming = reader.GetInt32(4) == userId
            });
        }

        return assignments;
    }

    // ── Администрирование ─────────────────────────────────────────────────

    public AdminDashboard GetAdminDashboard()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM dbo.Users),
                (SELECT COUNT(*) FROM dbo.Users WHERE Role = N'trainee'),
                (SELECT COUNT(*) FROM dbo.Users WHERE Role = N'trainer'),
                (SELECT COUNT(*) FROM dbo.Users WHERE Role = N'manager'),
                (SELECT COUNT(*) FROM dbo.Users WHERE Role = N'admin'),
                (SELECT COUNT(*) FROM dbo.TrainerApplications WHERE Status = N'pending'),
                (SELECT COUNT(*) FROM dbo.SupportRequests WHERE Status = N'open'),
                (SELECT COUNT(*) FROM dbo.Messages),
                (SELECT COUNT(*) FROM dbo.CheckIns);
            """;

        using var reader = command.ExecuteReader();
        reader.Read();

        return new AdminDashboard
        {
            TotalUsers = reader.GetInt32(0),
            Trainees = reader.GetInt32(1),
            Trainers = reader.GetInt32(2),
            Managers = reader.GetInt32(3),
            Admins = reader.GetInt32(4),
            PendingApplications = reader.GetInt32(5),
            OpenSupportRequests = reader.GetInt32(6),
            Messages = reader.GetInt32(7),
            CheckIns = reader.GetInt32(8),
            ServerName = this.ServerName,
            DatabaseName = this.DatabaseName
        };
    }

    public List<AdminUserInfo> GetAdminUsers(int limit = 50)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TOP (@limit) Id, Name, Email, Role, JoinedAt
            FROM dbo.Users
            ORDER BY JoinedAt DESC;
            """;
        command.Parameters.AddWithValue("@limit", Math.Clamp(limit, 1, 500));
        return ReadAdminUsers(command);
    }

    public List<AdminUserInfo> GetManagers()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, Name, Email, Role, JoinedAt
            FROM dbo.Users
            WHERE Role = N'manager'
            ORDER BY JoinedAt ASC;
            """;
        return ReadAdminUsers(command);
    }

    private static List<AdminUserInfo> ReadAdminUsers(SqlCommand command)
    {
        var result = new List<AdminUserInfo>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new AdminUserInfo
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Email = reader.GetString(2),
                Role = reader.GetString(3),
                JoinedAt = ReadUtc(reader, 4)
            });
        }

        return result;
    }

    public ManagerCreationResult CreateManager(string name, int adminId)
    {
        name = name.Trim();
        if (name.Length < 2)
            return ManagerCreationResult.Fail("Имя менеджера должно содержать хотя бы 2 символа.");

        using var connection = Open();

        var suffix = 1;
        string email;
        do
        {
            email = $"manager{suffix}@gymmate.ru";
            suffix++;
        } while (EmailExists(connection, email) && suffix <= 9999);

        if (EmailExists(connection, email))
            return ManagerCreationResult.Fail("Не удалось подобрать свободный логин.");

        var password = GeneratePassword();
        var (hash, salt) = HashPassword(password);

        using var transaction = connection.BeginTransaction();
        try
        {
            int id;
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = """
                    INSERT INTO dbo.Users
                        (Email, PasswordHash, PasswordSalt, Name, Age, City, Gym,
                         Goal, Level, Bio, Schedule, Role, RoleChosen, JoinedAt)
                    OUTPUT INSERTED.Id
                    VALUES
                        (@email, @hash, @salt, @name, 30, N'Москва', N'World Class, Тверская',
                         N'Сила', N'Продвинутый',
                         N'Менеджер GymMate: поддержка пользователей и проверка анкет тренеров.',
                         N'Пн–Пт · день', N'manager', 1, @joinedAt);
                    """;
                command.Parameters.AddWithValue("@email", email);
                command.Parameters.AddWithValue("@hash", hash);
                command.Parameters.AddWithValue("@salt", salt);
                command.Parameters.AddWithValue("@name", name);
                AddDate(command, "@joinedAt", DateTime.UtcNow);
                id = Convert.ToInt32(command.ExecuteScalar());
            }

            using (var settings = connection.CreateCommand())
            {
                settings.Transaction = transaction;
                settings.CommandText = """
                    INSERT INTO dbo.UserSettings (UserId, IsDark, NotificationsEnabled)
                    VALUES (@id, 0, 1);
                    """;
                settings.Parameters.AddWithValue("@id", id);
                settings.ExecuteNonQuery();
            }

            var user = GetUser(connection, id, transaction);
            if (user is null)
            {
                transaction.Rollback();
                return ManagerCreationResult.Fail("Не удалось создать аккаунт менеджера.");
            }

            AddAudit(connection, transaction, adminId, AuditActions.ManagerCreate,
                $"Создан менеджер {name} · {email}");
            transaction.Commit();
            return ManagerCreationResult.Ok(user, email, password);
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            return ManagerCreationResult.Fail($"Не удалось создать менеджера: {exception.Message}");
        }
    }

    private static bool EmailExists(SqlConnection connection, string email)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM dbo.Users WHERE Email = @email;";
        command.Parameters.AddWithValue("@email", email);
        return Convert.ToInt32(command.ExecuteScalar()) > 0;
    }

    private static string GeneratePassword()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%";
        Span<char> buffer = stackalloc char[12];
        for (var index = 0; index < buffer.Length; index++)
            buffer[index] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        return new string(buffer);
    }

    public List<AuditLogEntry> GetAuditLog(int limit = 30)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TOP (@limit) Id, UserId, UserName, Action, Details, CreatedAt
            FROM dbo.AuditLog
            ORDER BY CreatedAt DESC, Id DESC;
            """;
        command.Parameters.AddWithValue("@limit", Math.Clamp(limit, 1, 300));

        var entries = new List<AuditLogEntry>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            entries.Add(new AuditLogEntry
            {
                Id = reader.GetInt64(0),
                UserId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                UserName = reader.GetString(2),
                Action = reader.GetString(3),
                Details = reader.GetString(4),
                CreatedAt = ReadUtc(reader, 5)
            });
        }

        return entries;
    }

    public List<AdminTableInfo> GetAdminTables()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.name,
                   COALESCE(SUM(CASE WHEN p.index_id IN (0, 1) THEN p.rows ELSE 0 END), 0)
            FROM sys.tables t
            LEFT JOIN sys.partitions p ON p.object_id = t.object_id
            WHERE t.schema_id = SCHEMA_ID(N'dbo')
              AND t.name <> N'AuditLog'
            GROUP BY t.name
            ORDER BY t.name;
            """;

        var tables = new List<AdminTableInfo>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var name = reader.GetString(0);
            if (!AdminTableCatalog.IsEditable(name))
                continue;

            tables.Add(new AdminTableInfo
            {
                Name = name,
                Label = AdminTableCatalog.Label(name),
                RowCount = Convert.ToInt32(reader.GetValue(1))
            });
        }

        return tables;
    }

    public (DataTable? Table, string Error) LoadAdminTable(string tableName)
    {
        using var connection = Open();
        var metadata = GetAdminTableMetadata(connection, tableName);
        if (metadata is null)
            return (null, "Таблица не найдена или недоступна для редактирования.");

        try
        {
            using var adapter = new SqlDataAdapter(
                $"SELECT * FROM dbo.{QuoteIdentifier(metadata.Name)};", connection)
            {
                MissingSchemaAction = MissingSchemaAction.AddWithKey
            };

            var table = new DataTable(metadata.Name);
            adapter.Fill(table);

            foreach (var column in metadata.Columns)
            {
                if (!table.Columns.Contains(column.Name))
                    continue;

                var dataColumn = table.Columns[column.Name]!;
                if (column.IsIdentity)
                {
                    dataColumn.AutoIncrement = true;
                    dataColumn.AutoIncrementSeed = -1;
                    dataColumn.AutoIncrementStep = -1;
                }

                if (column.IsReadOnly)
                    dataColumn.ReadOnly = true;

                // SQL Server сам подставит значение по умолчанию, если поле
                // оставить пустым при добавлении строки. Разрешаем DBNull на
                // уровне DataTable, иначе DataGrid не даст создать запись.
                if (column.HasDefault && !column.IsReadOnly && !dataColumn.ReadOnly)
                    dataColumn.AllowDBNull = true;
            }

            var primaryKey = metadata.PrimaryKey
                .Where(name => table.Columns.Contains(name))
                .Select(name => table.Columns[name]!)
                .ToArray();
            if (primaryKey.Length == metadata.PrimaryKey.Count && primaryKey.Length > 0)
                table.PrimaryKey = primaryKey;

            // Редактор добавляет пустую строку, которую администратор заполняет
            // вручную. Для таблиц с неидентификационным первичным ключом
            // (UserSettings, UserBlocks, PhoneVerifications) проверка DataTable
            // не должна отклонять такую строку до ввода значений — ограничения
            // всё равно проверит SQL Server при сохранении.
            var dataSet = new DataSet();
            dataSet.Tables.Add(table);
            dataSet.EnforceConstraints = false;

            return (table, "");
        }
        catch (Exception exception)
        {
            return (null, $"Не удалось загрузить таблицу: {exception.Message}");
        }
    }

    public bool SaveAdminTable(string tableName, DataTable table, int adminId, out string error)
    {
        error = "";

        using var connection = Open();
        var metadata = GetAdminTableMetadata(connection, tableName);
        if (metadata is null)
        {
            error = "Таблица не найдена или недоступна для редактирования.";
            return false;
        }

        if (metadata.PrimaryKey.Count == 0)
        {
            error = "В таблице нет первичного ключа, поэтому строки нельзя безопасно изменить.";
            return false;
        }

        var changes = table.GetChanges();
        if (changes is null)
        {
            error = "Нет изменений для сохранения.";
            return false;
        }

        var added = 0;
        var updated = 0;
        var deleted = 0;

        using var transaction = connection.BeginTransaction();
        try
        {
            foreach (DataRow row in changes.Rows)
            {
                switch (row.RowState)
                {
                    case DataRowState.Added:
                        InsertAdminRow(connection, transaction, metadata, row);
                        added++;
                        break;
                    case DataRowState.Modified:
                        UpdateAdminRow(connection, transaction, metadata, row);
                        updated++;
                        break;
                    case DataRowState.Deleted:
                        DeleteAdminRow(connection, transaction, metadata, row);
                        deleted++;
                        break;
                }
            }

            AddAudit(connection, transaction, adminId, AuditActions.TableUpdate,
                $"Таблица «{AdminTableCatalog.Label(metadata.Name)}»: " +
                $"изменено {updated}, добавлено {added}, удалено {deleted}");
            transaction.Commit();
            return true;
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            error = $"Не удалось сохранить изменения: {exception.Message}";
            return false;
        }
    }

    private static void InsertAdminRow(SqlConnection connection, SqlTransaction transaction,
        AdminTableMetadata metadata, DataRow row)
    {
        var columns = metadata.Columns
            .Where(column => !column.IsReadOnly)
            .Where(column => row.Table.Columns.Contains(column.Name))
            .Where(column => !(row[column.Name] is DBNull && column.HasDefault))
            .ToList();

        if (columns.Count == 0)
            throw new InvalidOperationException("В таблице нет полей, доступных для добавления.");

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            $"INSERT INTO dbo.{QuoteIdentifier(metadata.Name)} " +
            $"({string.Join(", ", columns.Select(column => QuoteIdentifier(column.Name)))}) " +
            $"VALUES ({string.Join(", ", columns.Select((_, index) => $"@p{index}"))});";

        for (var index = 0; index < columns.Count; index++)
            command.Parameters.AddWithValue($"@p{index}", row[columns[index].Name]);

        command.ExecuteNonQuery();
    }

    private static void UpdateAdminRow(SqlConnection connection, SqlTransaction transaction,
        AdminTableMetadata metadata, DataRow row)
    {
        var columns = metadata.Columns
            .Where(column => !column.IsReadOnly)
            .Where(column => row.Table.Columns.Contains(column.Name))
            .ToList();

        if (columns.Count == 0)
            throw new InvalidOperationException("В таблице нет полей, доступных для изменения.");

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            $"UPDATE dbo.{QuoteIdentifier(metadata.Name)} SET " +
            string.Join(", ", columns.Select((column, index) =>
                $"{QuoteIdentifier(column.Name)} = @p{index}")) +
            " WHERE " +
            string.Join(" AND ", metadata.PrimaryKey.Select((name, index) =>
                $"{QuoteIdentifier(name)} = @k{index}"));

        for (var index = 0; index < columns.Count; index++)
            command.Parameters.AddWithValue($"@p{index}",
                row[columns[index].Name, DataRowVersion.Current]);
        for (var index = 0; index < metadata.PrimaryKey.Count; index++)
            command.Parameters.AddWithValue($"@k{index}",
                row[metadata.PrimaryKey[index], DataRowVersion.Original]);

        command.ExecuteNonQuery();
    }

    private static void DeleteAdminRow(SqlConnection connection, SqlTransaction transaction,
        AdminTableMetadata metadata, DataRow row)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            $"DELETE FROM dbo.{QuoteIdentifier(metadata.Name)} WHERE " +
            string.Join(" AND ", metadata.PrimaryKey.Select((name, index) =>
                $"{QuoteIdentifier(name)} = @k{index}"));

        for (var index = 0; index < metadata.PrimaryKey.Count; index++)
            command.Parameters.AddWithValue($"@k{index}",
                row[metadata.PrimaryKey[index], DataRowVersion.Original]);

        command.ExecuteNonQuery();
    }

    private static AdminTableMetadata? GetAdminTableMetadata(SqlConnection connection,
        string tableName)
    {
        tableName = (tableName ?? "").Trim();
        if (tableName.Length == 0 || !AdminTableCatalog.IsEditable(tableName))
            return null;

        int objectId;
        string actualName;

        using (var lookup = connection.CreateCommand())
        {
            lookup.CommandText = """
                SELECT t.object_id, t.name
                FROM sys.tables t
                WHERE t.schema_id = SCHEMA_ID(N'dbo')
                  AND t.name = @name;
                """;
            lookup.Parameters.AddWithValue("@name", tableName);

            using var reader = lookup.ExecuteReader();
            if (!reader.Read())
                return null;

            objectId = reader.GetInt32(0);
            actualName = reader.GetString(1);
        }

        var columns = new List<AdminTableColumnInfo>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT c.name, c.is_identity, c.is_computed, c.default_object_id,
                       ty.name,
                       CASE WHEN EXISTS
                       (
                           SELECT 1
                           FROM sys.index_columns ic
                           JOIN sys.indexes i ON i.object_id = ic.object_id
                                              AND i.index_id = ic.index_id
                           WHERE ic.object_id = c.object_id
                             AND ic.column_id = c.column_id
                             AND i.is_primary_key = 1
                       ) THEN 1 ELSE 0 END
                FROM sys.columns c
                JOIN sys.types ty ON ty.user_type_id = c.user_type_id
                WHERE c.object_id = @objectId
                ORDER BY c.column_id;
                """;
            command.Parameters.AddWithValue("@objectId", objectId);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                columns.Add(new AdminTableColumnInfo
                {
                    Name = reader.GetString(0),
                    IsIdentity = reader.GetBoolean(1),
                    IsComputed = reader.GetBoolean(2),
                    HasDefault = reader.GetInt32(3) != 0,
                    TypeName = reader.GetString(4),
                    IsPrimaryKey = reader.GetInt32(5) == 1
                });
            }
        }

        return new AdminTableMetadata
        {
            ObjectId = objectId,
            Name = actualName,
            Columns = columns,
            PrimaryKey = columns.Where(column => column.IsPrimaryKey)
                .Select(column => column.Name)
                .ToList()
        };
    }

    public bool AssignManager(int userId, int adminId)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        var name = GetUserName(connection, transaction, userId);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE dbo.Users
            SET Role = N'manager',
                RoleChosen = 1
            WHERE Id = @id
              AND Role IN (N'trainee', N'trainer');
            """;
        command.Parameters.AddWithValue("@id", userId);

        if (command.ExecuteNonQuery() == 0)
        {
            transaction.Rollback();
            return false;
        }

        AddAudit(connection, transaction, adminId, AuditActions.ManagerAssign,
            $"{name} назначен менеджером");
        transaction.Commit();
        return true;
    }

    public bool RemoveManager(int userId, int adminId)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        var name = GetUserName(connection, transaction, userId);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE dbo.Users
            SET Role = N'trainee',
                RoleChosen = 1
            WHERE Id = @id
              AND Role = N'manager';
            """;
        command.Parameters.AddWithValue("@id", userId);

        if (command.ExecuteNonQuery() == 0)
        {
            transaction.Rollback();
            return false;
        }

        AddAudit(connection, transaction, adminId, AuditActions.ManagerRemove,
            $"С пользователя {name} снята роль менеджера");
        transaction.Commit();
        return true;
    }

    // ── Настройки ──────────────────────────────────────────────────────────

    public (bool IsDark, bool NotificationsEnabled) GetSettings(int userId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT IsDark, NotificationsEnabled
            FROM dbo.UserSettings
            WHERE UserId = @id;
            """;
        command.Parameters.AddWithValue("@id", userId);

        using var reader = command.ExecuteReader();
        return reader.Read()
            ? (reader.GetBoolean(0), reader.GetBoolean(1))
            : (false, true);
    }

    public void SaveSettings(int userId, bool isDark, bool notificationsEnabled)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.UserSettings
            SET IsDark = @isDark,
                NotificationsEnabled = @notifications
            WHERE UserId = @id;

            IF @@ROWCOUNT = 0
            BEGIN
                INSERT INTO dbo.UserSettings (UserId, IsDark, NotificationsEnabled)
                VALUES (@id, @isDark, @notifications);
            END;
            """;
        command.Parameters.AddWithValue("@id", userId);
        command.Parameters.Add("@isDark", System.Data.SqlDbType.Bit).Value = isDark;
        command.Parameters.Add("@notifications", System.Data.SqlDbType.Bit).Value = notificationsEnabled;
        command.ExecuteNonQuery();
    }

    // ── Роли и анкеты тренеров ─────────────────────────────────────────────

    public void SetRole(int userId, string role)
    {
        if (role is not (UserRoles.Trainee or UserRoles.Trainer)) return;

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.Users
            SET Role = @role,
                RoleChosen = 1
            WHERE Id = @id;
            """;
        command.Parameters.AddWithValue("@role", role);
        command.Parameters.AddWithValue("@id", userId);
        command.ExecuteNonQuery();

        AddAudit(connection, null, userId, AuditActions.RoleChange,
            $"Роль изменена на «{UserRoles.Label(role)}»");
    }

    public void SetRoleChosen(int userId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE dbo.Users SET RoleChosen = 1 WHERE Id = @id;";
        command.Parameters.AddWithValue("@id", userId);
        command.ExecuteNonQuery();
    }

    public TrainerApplication? GetTrainerApplication(int userId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TOP (1) Id, UserId, Specialization, ExperienceYears, About,
                   Status, CreatedAt, ReviewedAt, ReviewComment
            FROM dbo.TrainerApplications
            WHERE UserId = @id
            ORDER BY CreatedAt DESC;
            """;
        command.Parameters.AddWithValue("@id", userId);

        TrainerApplication? application = null;
        using (var reader = command.ExecuteReader())
        {
            if (reader.Read())
            {
                application = new TrainerApplication
                {
                    Id = reader.GetInt32(0),
                    UserId = reader.GetInt32(1),
                    Specialization = reader.GetString(2),
                    ExperienceYears = reader.GetInt32(3),
                    About = reader.GetString(4),
                    Status = reader.GetString(5),
                    CreatedAt = ReadUtc(reader, 6),
                    ReviewedAt = reader.IsDBNull(7) ? null : ReadUtc(reader, 7),
                    ReviewComment = reader.IsDBNull(8) ? "" : reader.GetString(8)
                };
            }
        }

        if (application is not null)
            application.Documents.AddRange(GetDocuments(connection, application.Id));

        return application;
    }

    public bool SubmitTrainerApplication(int userId, string specialization,
        int experienceYears, string about, IReadOnlyList<string>? documentPaths = null)
    {
        IReadOnlyList<StoredDocument> storedDocuments = Array.Empty<StoredDocument>();
        if (documentPaths is { Count: > 0 })
        {
            var saved = DocumentStorage.Save(userId, documentPaths);
            if (!saved.Success)
                return false;
            storedDocuments = saved.Documents;
        }

        try
        {
            using var connection = Open();
            using var transaction = connection.BeginTransaction();

            int applicationId;
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = """
                    MERGE dbo.TrainerApplications AS target
                    USING (SELECT @userId AS UserId) AS source
                    ON target.UserId = source.UserId
                    WHEN MATCHED THEN
                        UPDATE SET Specialization = @specialization,
                                   ExperienceYears = @experience,
                                   About = @about,
                                   Status = N'pending',
                                   CreatedAt = @createdAt,
                                   ReviewedAt = NULL,
                                   ReviewedByUserId = NULL,
                                   ReviewComment = NULL
                    WHEN NOT MATCHED THEN
                        INSERT (UserId, Specialization, ExperienceYears, About, Status, CreatedAt)
                        VALUES (@userId, @specialization, @experience, @about, N'pending', @createdAt)
                    OUTPUT INSERTED.Id;
                    """;
                command.Parameters.AddWithValue("@userId", userId);
                command.Parameters.AddWithValue("@specialization", specialization.Trim());
                command.Parameters.AddWithValue("@experience", experienceYears);
                command.Parameters.AddWithValue("@about", about.Trim());
                AddDate(command, "@createdAt", DateTime.UtcNow);
                applicationId = Convert.ToInt32(command.ExecuteScalar());
            }

            var oldDocuments = GetDocuments(connection, applicationId, transaction);
            if (storedDocuments.Count > 0)
            {
                using (var delete = connection.CreateCommand())
                {
                    delete.Transaction = transaction;
                    delete.CommandText =
                        "DELETE FROM dbo.TrainerApplicationDocuments WHERE ApplicationId = @id;";
                    delete.Parameters.AddWithValue("@id", applicationId);
                    delete.ExecuteNonQuery();
                }

                InsertTrainerDocuments(connection, transaction, applicationId, storedDocuments);
            }

            AddAudit(connection, transaction, userId, AuditActions.TrainerSubmit,
                $"Анкета тренера: {specialization.Trim()}");
            transaction.Commit();

            if (storedDocuments.Count > 0)
            {
                var newPaths = storedDocuments
                    .Select(document => document.FilePath)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                DocumentStorage.Delete(oldDocuments
                    .Select(document => document.FilePath)
                    .Where(path => !newPaths.Contains(path)));
            }

            return true;
        }
        catch
        {
            DocumentStorage.Delete(storedDocuments.Select(document => document.FilePath));
            throw;
        }
    }

    public List<TrainerApplicationDocument> GetDocuments(int applicationId)
    {
        using var connection = Open();
        return GetDocuments(connection, applicationId);
    }

    private static List<TrainerApplicationDocument> GetDocuments(
        SqlConnection connection, int applicationId, SqlTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT Id, ApplicationId, FileName, FilePath, UploadedAt
            FROM dbo.TrainerApplicationDocuments
            WHERE ApplicationId = @id
            ORDER BY UploadedAt ASC;
            """;
        command.Parameters.AddWithValue("@id", applicationId);

        var documents = new List<TrainerApplicationDocument>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            documents.Add(new TrainerApplicationDocument
            {
                Id = reader.GetInt32(0),
                ApplicationId = reader.GetInt32(1),
                FileName = reader.GetString(2),
                FilePath = reader.GetString(3),
                UploadedAt = ReadUtc(reader, 4)
            });
        }

        return documents;
    }

    public List<TrainerApplication> GetTrainerApplications()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.Id, a.UserId, u.Name, u.Email, u.Age, u.City, u.Gym,
                   a.Specialization, a.ExperienceYears, a.About, a.Status,
                   a.CreatedAt, a.ReviewedAt, a.ReviewComment
            FROM dbo.TrainerApplications a
            JOIN dbo.Users u ON u.Id = a.UserId
            ORDER BY CASE WHEN a.Status = N'pending' THEN 0 ELSE 1 END,
                     a.CreatedAt DESC;
            """;

        var result = new List<TrainerApplication>();
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                result.Add(new TrainerApplication
                {
                    Id = reader.GetInt32(0),
                    UserId = reader.GetInt32(1),
                    Name = reader.GetString(2),
                    Email = reader.GetString(3),
                    Age = reader.GetInt32(4),
                    City = reader.GetString(5),
                    Gym = reader.GetString(6),
                    Specialization = reader.GetString(7),
                    ExperienceYears = reader.GetInt32(8),
                    About = reader.GetString(9),
                    Status = reader.GetString(10),
                    CreatedAt = ReadUtc(reader, 11),
                    ReviewedAt = reader.IsDBNull(12) ? null : ReadUtc(reader, 12),
                    ReviewComment = reader.IsDBNull(13) ? "" : reader.GetString(13)
                });
            }
        }

        foreach (var application in result)
            application.Documents.AddRange(GetDocuments(connection, application.Id));

        return result;
    }

    public bool ApproveTrainerApplication(int applicationId, int managerId)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        int userId;
        using (var approve = connection.CreateCommand())
        {
            approve.Transaction = transaction;
            approve.CommandText = """
                UPDATE dbo.TrainerApplications
                SET Status = N'approved',
                    ReviewedAt = @reviewedAt,
                    ReviewedByUserId = @managerId,
                    ReviewComment = NULL
                OUTPUT INSERTED.UserId
                WHERE Id = @id AND Status = N'pending';
                """;
            approve.Parameters.AddWithValue("@id", applicationId);
            approve.Parameters.AddWithValue("@managerId", managerId);
            AddDate(approve, "@reviewedAt", DateTime.UtcNow);

            var value = approve.ExecuteScalar();
            if (value is null || value is DBNull)
            {
                transaction.Rollback();
                return false;
            }

            userId = Convert.ToInt32(value);
        }

        using (var updateUser = connection.CreateCommand())
        {
            updateUser.Transaction = transaction;
            updateUser.CommandText = """
                UPDATE dbo.Users
                SET Role = N'trainer',
                    RoleChosen = 1
                WHERE Id = @id;
                """;
            updateUser.Parameters.AddWithValue("@id", userId);
            updateUser.ExecuteNonQuery();
        }

        AddAudit(connection, transaction, managerId, AuditActions.TrainerApprove,
            $"Одобрена анкета тренера: {GetUserName(connection, transaction, userId)}");
        transaction.Commit();
        return true;
    }

    public bool RejectTrainerApplication(int applicationId, int managerId, string? comment = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.TrainerApplications
            SET Status = N'rejected',
                ReviewedAt = @reviewedAt,
                ReviewedByUserId = @managerId,
                ReviewComment = @comment
            WHERE Id = @id AND Status = N'pending';
            """;
        command.Parameters.AddWithValue("@id", applicationId);
        command.Parameters.AddWithValue("@managerId", managerId);
        command.Parameters.AddWithValue("@comment",
            string.IsNullOrWhiteSpace(comment)
                ? "Анкета отклонена менеджером. Дополните информацию и отправьте повторно."
                : comment.Trim());
        AddDate(command, "@reviewedAt", DateTime.UtcNow);
        var rejected = command.ExecuteNonQuery() > 0;
        if (rejected)
        {
            AddAudit(connection, null, managerId, AuditActions.TrainerReject,
                $"Отклонена анкета тренера №{applicationId}");
        }

        return rejected;
    }

    // ── Поддержка ──────────────────────────────────────────────────────────

    public bool CreateSupportRequest(int userId, string subject, string message)
    {
        subject = subject.Trim();
        message = message.Trim();
        if (subject.Length < 3 || message.Length < 10) return false;

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO dbo.SupportRequests (UserId, Subject, Message, Status, CreatedAt)
            VALUES (@userId, @subject, @message, N'open', @createdAt);
            """;
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@subject", subject);
        command.Parameters.AddWithValue("@message", message);
        AddDate(command, "@createdAt", DateTime.UtcNow);
        var created = command.ExecuteNonQuery() > 0;
        if (created)
        {
            AddAudit(connection, null, userId, AuditActions.Support,
                $"Обращение: {subject}");
        }

        return created;
    }

    public List<SupportRequest> GetSupportRequests(int? userId = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT r.Id, r.UserId, u.Name, u.Email, r.Subject, r.Message, r.Status,
                   r.CreatedAt, r.AnsweredAt, r.AnsweredByUserId,
                   ISNULL(m.Name, N''), ISNULL(r.Reply, N'')
            FROM dbo.SupportRequests r
            JOIN dbo.Users u ON u.Id = r.UserId
            LEFT JOIN dbo.Users m ON m.Id = r.AnsweredByUserId
            WHERE (@userId IS NULL OR r.UserId = @userId)
            ORDER BY CASE WHEN r.Status = N'open' THEN 0 ELSE 1 END,
                     r.CreatedAt DESC;
            """;
        command.Parameters.Add("@userId", System.Data.SqlDbType.Int).Value =
            userId is null ? DBNull.Value : userId.Value;

        var result = new List<SupportRequest>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new SupportRequest
            {
                Id = reader.GetInt32(0),
                UserId = reader.GetInt32(1),
                UserName = reader.GetString(2),
                UserEmail = reader.GetString(3),
                Subject = reader.GetString(4),
                Message = reader.GetString(5),
                Status = reader.GetString(6),
                CreatedAt = ReadUtc(reader, 7),
                AnsweredAt = reader.IsDBNull(8) ? null : ReadUtc(reader, 8),
                AnsweredByUserId = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                AnsweredByName = reader.GetString(10),
                Reply = reader.GetString(11)
            });
        }

        return result;
    }

    public bool AnswerSupportRequest(int requestId, int managerId, string reply)
    {
        reply = reply.Trim();
        if (reply.Length < 2) return false;

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.SupportRequests
            SET Status = N'answered',
                AnsweredAt = @answeredAt,
                AnsweredByUserId = @managerId,
                Reply = @reply
            WHERE Id = @id AND Status = N'open';
            """;
        command.Parameters.AddWithValue("@id", requestId);
        command.Parameters.AddWithValue("@managerId", managerId);
        command.Parameters.AddWithValue("@reply", reply);
        AddDate(command, "@answeredAt", DateTime.UtcNow);
        var answered = command.ExecuteNonQuery() > 0;
        if (answered)
        {
            AddAudit(connection, null, managerId, AuditActions.SupportAnswer,
                $"Ответ на обращение №{requestId}");
        }

        return answered;
    }

    // ── Жалобы пользователей ───────────────────────────────────────────────

    public bool SubmitUserReport(int reporterId, int reportedUserId, string reason, string comment)
    {
        if (reporterId == reportedUserId) return false;
        if (!ReportReasons.IsValid(reason)) return false;

        comment = (comment ?? "").Trim();
        if (comment.Length > 1000) comment = comment[..1000];

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            IF EXISTS
            (
                SELECT 1
                FROM dbo.UserReports
                WHERE ReporterUserId = @reporter
                  AND ReportedUserId = @reported
                  AND Reason = @reason
                  AND Status = N'open'
            )
            BEGIN
                SELECT CAST(0 AS INT);
            END
            ELSE
            BEGIN
                INSERT INTO dbo.UserReports
                    (ReporterUserId, ReportedUserId, Reason, Comment, Status, CreatedAt)
                VALUES
                    (@reporter, @reported, @reason, @comment, N'open', @createdAt);

                SELECT CAST(1 AS INT);
            END;
            """;
        command.Parameters.AddWithValue("@reporter", reporterId);
        command.Parameters.AddWithValue("@reported", reportedUserId);
        command.Parameters.AddWithValue("@reason", reason);
        command.Parameters.AddWithValue("@comment", comment);
        AddDate(command, "@createdAt", DateTime.UtcNow);

        var created = Convert.ToInt32(command.ExecuteScalar()) > 0;
        if (created)
        {
            var reportedName = GetUserName(connection, null, reportedUserId);
            AddAudit(connection, null, reporterId, AuditActions.Report,
                $"Жалоба на {reportedName}: {ReportReasons.Label(reason)}");
        }

        return created;
    }

    public List<UserReportSummary> GetUserReportSummaries()
    {
        using var connection = Open();

        var users = new List<(int Id, string Name, string Email, string Role)>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT Id, Name, Email, Role
                FROM dbo.Users
                WHERE Role IN (N'trainee', N'trainer')
                ORDER BY Name;
                """;

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                users.Add((
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3)));
            }
        }

        var reports = new List<UserReport>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT r.Id, r.ReporterUserId, reporter.Name,
                       r.ReportedUserId, reported.Name,
                       r.Reason, r.Comment, r.Status, r.CreatedAt, r.ReviewedAt
                FROM dbo.UserReports r
                JOIN dbo.Users reporter ON reporter.Id = r.ReporterUserId
                JOIN dbo.Users reported ON reported.Id = r.ReportedUserId
                ORDER BY r.CreatedAt DESC, r.Id DESC;
                """;

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                reports.Add(new UserReport
                {
                    Id = reader.GetInt32(0),
                    ReporterUserId = reader.GetInt32(1),
                    ReporterName = reader.GetString(2),
                    ReportedUserId = reader.GetInt32(3),
                    ReportedName = reader.GetString(4),
                    Reason = reader.GetString(5),
                    Comment = reader.GetString(6),
                    Status = reader.GetString(7),
                    CreatedAt = ReadUtc(reader, 8),
                    ReviewedAt = reader.IsDBNull(9) ? null : ReadUtc(reader, 9)
                });
            }
        }

        var blockedCounts = new Dictionary<int, int>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT BlockedUserId, COUNT(*)
                FROM dbo.UserBlocks
                GROUP BY BlockedUserId;
                """;

            using var reader = command.ExecuteReader();
            while (reader.Read())
                blockedCounts[reader.GetInt32(0)] = reader.GetInt32(1);
        }

        var sentCounts = new Dictionary<int, int>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT ReporterUserId, COUNT(*)
                FROM dbo.UserReports
                GROUP BY ReporterUserId;
                """;

            using var reader = command.ExecuteReader();
            while (reader.Read())
                sentCounts[reader.GetInt32(0)] = reader.GetInt32(1);
        }

        var summaries = new List<UserReportSummary>();
        foreach (var user in users)
        {
            var userReports = reports
                .Where(report => report.ReportedUserId == user.Id)
                .ToList();

            summaries.Add(new UserReportSummary
            {
                UserId = user.Id,
                Name = user.Name,
                Email = user.Email,
                Role = user.Role,
                ReportCount = userReports.Count,
                OpenReportCount = userReports.Count(report => report.IsOpen),
                ResolvedReportCount = userReports.Count(report => report.IsResolved),
                DismissedReportCount = userReports.Count(report => report.IsDismissed),
                BlockedByCount = blockedCounts.GetValueOrDefault(user.Id),
                SentReportCount = sentCounts.GetValueOrDefault(user.Id),
                LastReportAt = userReports.Count > 0
                    ? userReports.Max(report => report.CreatedAt)
                    : null,
                Reports = userReports
            });
        }

        return summaries
            .OrderByDescending(summary => summary.OpenReportCount)
            .ThenByDescending(summary => summary.ReportCount)
            .ThenBy(summary => summary.Name)
            .ToList();
    }

    public bool UpdateUserReportStatus(int reportId, int managerId, string status)
    {
        if (status is not ("resolved" or "dismissed")) return false;

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.UserReports
            SET Status = @status,
                ReviewedAt = @reviewedAt,
                ReviewedByUserId = @manager
            WHERE Id = @id
              AND Status = N'open';
            """;
        command.Parameters.AddWithValue("@status", status);
        command.Parameters.AddWithValue("@manager", managerId);
        command.Parameters.AddWithValue("@id", reportId);
        AddDate(command, "@reviewedAt", DateTime.UtcNow);
        var updated = command.ExecuteNonQuery() > 0;
        if (updated)
        {
            AddAudit(connection, null, managerId, AuditActions.ReportReview,
                $"Жалоба №{reportId}: " +
                (status == "resolved" ? "принята" : "отклонена"));
        }

        return updated;
    }

    // ── Лента товарищей по залу ────────────────────────────────────────────

    public List<Buddy> GetFeed(int currentUserId, string gym)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.Id, u.Name, u.Age, u.Goal, u.Level, u.Gym, u.Bio, u.Role,
                   u.AvatarPath, c.CheckedInAt, c.Activity, c.LookingForPartner, c.MatchPercent
            FROM dbo.Users u
            CROSS APPLY
            (
                SELECT TOP (1)
                       c2.CheckedInAt, c2.Activity, c2.LookingForPartner, c2.MatchPercent
                FROM dbo.CheckIns c2
                WHERE c2.UserId = u.Id
                ORDER BY c2.CheckedInAt DESC
            ) c
            WHERE u.Id <> @me
              AND u.Gym = @gym
              AND u.Role IN (N'trainee', N'trainer')
              AND NOT EXISTS
              (
                  SELECT 1
                  FROM dbo.UserBlocks b
                  WHERE (b.BlockerUserId = @me AND b.BlockedUserId = u.Id)
                     OR (b.BlockerUserId = u.Id AND b.BlockedUserId = @me)
              )
            ORDER BY c.CheckedInAt DESC;
            """;
        command.Parameters.AddWithValue("@me", currentUserId);
        command.Parameters.AddWithValue("@gym", gym);

        var result = new List<Buddy>();
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                result.Add(new Buddy
                {
                    UserId = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Age = reader.GetInt32(2),
                    Goal = reader.GetString(3),
                    Level = reader.GetString(4),
                    Gym = reader.GetString(5),
                    Bio = reader.GetString(6),
                    Role = reader.GetString(7),
                    AvatarPath = reader.IsDBNull(8) ? "" : reader.GetString(8),
                    CheckedInAt = ReadUtc(reader, 9),
                    Activity = reader.GetString(10),
                    LookingForPartner = reader.GetBoolean(11),
                    MatchPercent = reader.GetInt32(12)
                });
            }
        }

        foreach (var buddy in result)
            buddy.RelationStatus = GetRelationStatus(connection, currentUserId, buddy.UserId);

        return result;
    }

    public DateTime? GetTodayCheckIn(int userId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TOP (1) CheckedInAt
            FROM dbo.CheckIns
            WHERE UserId = @id AND CheckedInAt >= @start
            ORDER BY CheckedInAt DESC;
            """;
        command.Parameters.AddWithValue("@id", userId);
        AddDate(command, "@start", DateTime.Today.ToUniversalTime());

        var value = command.ExecuteScalar();
        return value is DateTime checkedIn ? AsUtc(checkedIn) : null;
    }

    /// <summary>Все отметки в зале пользователя (при необходимости — за период).</summary>
    public List<DateTime> GetCheckInTimes(int userId, DateTime? fromUtc = null,
        DateTime? toUtc = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();

        var sql = "SELECT CheckedInAt FROM dbo.CheckIns WHERE UserId = @id";
        if (fromUtc is not null) sql += " AND CheckedInAt >= @from";
        if (toUtc is not null) sql += " AND CheckedInAt < @to";
        sql += " ORDER BY CheckedInAt DESC;";

        command.CommandText = sql;
        command.Parameters.AddWithValue("@id", userId);
        if (fromUtc is not null)
            command.Parameters.Add("@from", System.Data.SqlDbType.DateTime2).Value =
                fromUtc.Value.ToUniversalTime();
        if (toUtc is not null)
            command.Parameters.Add("@to", System.Data.SqlDbType.DateTime2).Value =
                toUtc.Value.ToUniversalTime();

        var result = new List<DateTime>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            result.Add(ReadUtc(reader, 0));

        return result;
    }

    public void CheckIn(int userId, string activity = "Тренировка в зале")
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO dbo.CheckIns (UserId, CheckedInAt, Activity, LookingForPartner, MatchPercent)
            VALUES (@id, @date, @activity, 0, 80);
            """;
        command.Parameters.AddWithValue("@id", userId);
        AddDate(command, "@date", DateTime.UtcNow);
        command.Parameters.AddWithValue("@activity", activity);
        command.ExecuteNonQuery();

        AddAudit(connection, null, userId, AuditActions.CheckIn,
            $"Отметка в зале: {activity}");
    }

    // ── Заявки ─────────────────────────────────────────────────────────────

    public bool SendPartnerRequest(int fromUserId, int toUserId)
    {
        if (fromUserId == toUserId) return false;

        using var connection = Open();
        if (HasBlock(connection, fromUserId, toUserId)) return false;

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.PartnerRequests
            SET Status = N'pending',
                CreatedAt = @createdAt
            WHERE FromUserId = @from
              AND ToUserId = @to;

            IF @@ROWCOUNT = 0
            BEGIN
                INSERT INTO dbo.PartnerRequests (FromUserId, ToUserId, Status, CreatedAt)
                VALUES (@from, @to, N'pending', @createdAt);
            END;
            """;
        command.Parameters.AddWithValue("@from", fromUserId);
        command.Parameters.AddWithValue("@to", toUserId);
        AddDate(command, "@createdAt", DateTime.UtcNow);
        var sent = command.ExecuteNonQuery() > 0;
        if (sent)
        {
            var recipient = GetUserName(connection, null, toUserId);
            AddAudit(connection, null, fromUserId, AuditActions.PartnerRequest,
                $"Заявка отправлена: {recipient}");
        }

        return sent;
    }

    public bool AcceptIncomingRequest(int fromUserId, int toUserId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.PartnerRequests
            SET Status = N'accepted'
            WHERE FromUserId = @from
              AND ToUserId = @to
              AND Status = N'pending';
            """;
        command.Parameters.AddWithValue("@from", fromUserId);
        command.Parameters.AddWithValue("@to", toUserId);
        var accepted = command.ExecuteNonQuery() > 0;
        if (accepted)
        {
            var sender = GetUserName(connection, null, fromUserId);
            AddAudit(connection, null, toUserId, AuditActions.PartnerAccept,
                $"Заявка принята: {sender}");
        }

        return accepted;
    }

    public void UpdateRequestStatus(int requestId, string status)
    {
        if (status is not ("accepted" or "declined")) return;

        using var connection = Open();

        int fromUserId;
        int toUserId;
        using (var select = connection.CreateCommand())
        {
            select.CommandText = """
                SELECT FromUserId, ToUserId
                FROM dbo.PartnerRequests
                WHERE Id = @id AND Status = N'pending';
                """;
            select.Parameters.AddWithValue("@id", requestId);

            using var reader = select.ExecuteReader();
            if (!reader.Read()) return;
            fromUserId = reader.GetInt32(0);
            toUserId = reader.GetInt32(1);
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.PartnerRequests
            SET Status = @status
            WHERE Id = @id AND Status = N'pending';
            """;
        command.Parameters.AddWithValue("@status", status);
        command.Parameters.AddWithValue("@id", requestId);
        if (command.ExecuteNonQuery() == 0) return;

        var sender = GetUserName(connection, null, fromUserId);
        AddAudit(connection, null, toUserId,
            status == "accepted" ? AuditActions.PartnerAccept : AuditActions.PartnerDecline,
            status == "accepted"
                ? $"Заявка принята: {sender}"
                : $"Заявка отклонена: {sender}");
    }

    public List<PartnerRequestInfo> GetIncomingRequests(int userId)
    {
        return GetRequests(userId, incoming: true);
    }

    public List<PartnerRequestInfo> GetOutgoingRequests(int userId)
    {
        return GetRequests(userId, incoming: false);
    }

    private List<PartnerRequestInfo> GetRequests(int userId, bool incoming)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = incoming
            ? """
              SELECT r.Id, r.Status, r.CreatedAt, u.Id, u.Name, u.Age, u.Goal, u.Level, u.Gym, u.AvatarPath
              FROM dbo.PartnerRequests r
              JOIN dbo.Users u ON u.Id = r.FromUserId
              WHERE r.ToUserId = @id
                AND NOT EXISTS
                (
                    SELECT 1
                    FROM dbo.UserBlocks b
                    WHERE (b.BlockerUserId = @id AND b.BlockedUserId = u.Id)
                       OR (b.BlockerUserId = u.Id AND b.BlockedUserId = @id)
                )
              ORDER BY r.CreatedAt DESC;
              """
            : """
              SELECT r.Id, r.Status, r.CreatedAt, u.Id, u.Name, u.Age, u.Goal, u.Level, u.Gym, u.AvatarPath
              FROM dbo.PartnerRequests r
              JOIN dbo.Users u ON u.Id = r.ToUserId
              WHERE r.FromUserId = @id
                AND NOT EXISTS
                (
                    SELECT 1
                    FROM dbo.UserBlocks b
                    WHERE (b.BlockerUserId = @id AND b.BlockedUserId = u.Id)
                       OR (b.BlockerUserId = u.Id AND b.BlockedUserId = @id)
                )
              ORDER BY r.CreatedAt DESC;
              """;
        command.Parameters.AddWithValue("@id", userId);

        var result = new List<PartnerRequestInfo>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new PartnerRequestInfo
            {
                Id = reader.GetInt32(0),
                Status = reader.GetString(1),
                CreatedAt = ReadUtc(reader, 2),
                OtherUserId = reader.GetInt32(3),
                Name = reader.GetString(4),
                Age = reader.GetInt32(5),
                Goal = reader.GetString(6),
                Level = reader.GetString(7),
                Gym = reader.GetString(8),
                AvatarPath = reader.IsDBNull(9) ? "" : reader.GetString(9),
                IsIncoming = incoming
            });
        }

        return result;
    }

    // ── Блокировки ────────────────────────────────────────────────────────

    public void BlockUser(int blockerId, int blockedId)
    {
        if (blockerId == blockedId) return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                IF NOT EXISTS
                (
                    SELECT 1
                    FROM dbo.UserBlocks
                    WHERE BlockerUserId = @blocker
                      AND BlockedUserId = @blocked
                )
                BEGIN
                    INSERT INTO dbo.UserBlocks (BlockerUserId, BlockedUserId, CreatedAt)
                    VALUES (@blocker, @blocked, @createdAt);
                END;

                UPDATE dbo.PartnerRequests
                SET Status = N'declined'
                WHERE Status = N'pending'
                  AND ((FromUserId = @blocker AND ToUserId = @blocked)
                    OR (FromUserId = @blocked AND ToUserId = @blocker));
                """;
            command.Parameters.AddWithValue("@blocker", blockerId);
            command.Parameters.AddWithValue("@blocked", blockedId);
            AddDate(command, "@createdAt", DateTime.UtcNow);
            command.ExecuteNonQuery();
        }

        var blockedName = GetUserName(connection, transaction, blockedId);
        AddAudit(connection, transaction, blockerId, AuditActions.Block,
            $"Заблокирован пользователь: {blockedName}");
        transaction.Commit();
    }

    public void UnblockUser(int blockerId, int blockedId)
    {
        using var connection = Open();
        var blockedName = GetUserName(connection, null, blockedId);

        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM dbo.UserBlocks
            WHERE BlockerUserId = @blocker
              AND BlockedUserId = @blocked;
            """;
        command.Parameters.AddWithValue("@blocker", blockerId);
        command.Parameters.AddWithValue("@blocked", blockedId);
        if (command.ExecuteNonQuery() == 0) return;

        AddAudit(connection, null, blockerId, AuditActions.Unblock,
            $"Разблокирован пользователь: {blockedName}");
    }

    public List<BlockedUserInfo> GetBlockedUsers(int userId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.Id, u.Name, u.Gym, b.CreatedAt
            FROM dbo.UserBlocks b
            JOIN dbo.Users u ON u.Id = b.BlockedUserId
            WHERE b.BlockerUserId = @id
            ORDER BY b.CreatedAt DESC;
            """;
        command.Parameters.AddWithValue("@id", userId);

        var result = new List<BlockedUserInfo>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new BlockedUserInfo
            {
                UserId = reader.GetInt32(0),
                Name = reader.GetString(1),
                Gym = reader.GetString(2),
                BlockedAt = ReadUtc(reader, 3)
            });
        }

        return result;
    }

    private static bool HasBlock(SqlConnection connection, int firstUserId, int secondUserId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM dbo.UserBlocks
            WHERE (BlockerUserId = @first AND BlockedUserId = @second)
               OR (BlockerUserId = @second AND BlockedUserId = @first);
            """;
        command.Parameters.AddWithValue("@first", firstUserId);
        command.Parameters.AddWithValue("@second", secondUserId);
        return Convert.ToInt32(command.ExecuteScalar()) > 0;
    }

    // ── Чаты ───────────────────────────────────────────────────────────────

    public List<ChatSummary> GetChats(int userId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            ;WITH Partners AS
            (
                SELECT CASE WHEN r.FromUserId = @me THEN r.ToUserId ELSE r.FromUserId END AS UserId,
                       MAX(r.CreatedAt) AS Since
                FROM dbo.PartnerRequests r
                WHERE r.Status = N'accepted'
                  AND (r.FromUserId = @me OR r.ToUserId = @me)
                GROUP BY CASE WHEN r.FromUserId = @me THEN r.ToUserId ELSE r.FromUserId END
            )
            SELECT u.Id, u.Name, u.AvatarPath,
                   CASE WHEN c.CheckedInAt >= DATEADD(HOUR, -2, SYSUTCDATETIME())
                        THEN 1 ELSE 0 END AS IsOnline,
                   m.Text, m.SentAt, m.FromUserId,
                   (
                       SELECT COUNT(*)
                       FROM dbo.Messages um
                       WHERE um.FromUserId = u.Id
                         AND um.ToUserId = @me
                         AND um.IsRead = 0
                   ) AS UnreadCount
            FROM Partners p
            JOIN dbo.Users u ON u.Id = p.UserId
            OUTER APPLY
            (
                SELECT TOP (1) msg.Text, msg.SentAt, msg.FromUserId
                FROM dbo.Messages msg
                WHERE (msg.FromUserId = @me AND msg.ToUserId = u.Id)
                   OR (msg.FromUserId = u.Id AND msg.ToUserId = @me)
                ORDER BY msg.SentAt DESC, msg.Id DESC
            ) m
            OUTER APPLY
            (
                SELECT TOP (1) ci.CheckedInAt
                FROM dbo.CheckIns ci
                WHERE ci.UserId = u.Id
                ORDER BY ci.CheckedInAt DESC
            ) c
            WHERE NOT EXISTS
            (
                SELECT 1
                FROM dbo.UserBlocks b
                WHERE (b.BlockerUserId = @me AND b.BlockedUserId = u.Id)
                   OR (b.BlockerUserId = u.Id AND b.BlockedUserId = @me)
            )
            ORDER BY COALESCE(m.SentAt, p.Since) DESC, u.Name;
            """;
        command.Parameters.AddWithValue("@me", userId);

        var result = new List<ChatSummary>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new ChatSummary
            {
                UserId = reader.GetInt32(0),
                Name = reader.GetString(1),
                AvatarPath = reader.IsDBNull(2) ? "" : reader.GetString(2),
                IsOnline = reader.GetInt32(3) == 1,
                LastMessage = reader.IsDBNull(4) ? "" : reader.GetString(4),
                LastMessageAt = reader.IsDBNull(5) ? null : ReadUtc(reader, 5),
                LastMessageFromMe = !reader.IsDBNull(6) && reader.GetInt32(6) == userId,
                UnreadCount = reader.GetInt32(7)
            });
        }

        return result;
    }

    public ChatSummary? GetChatPartner(int currentUserId, int otherUserId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TOP (1) u.Id, u.Name, u.AvatarPath,
                   CASE WHEN c.CheckedInAt >= DATEADD(HOUR, -2, SYSUTCDATETIME())
                        THEN 1 ELSE 0 END AS IsOnline
            FROM dbo.Users u
            OUTER APPLY
            (
                SELECT TOP (1) ci.CheckedInAt
                FROM dbo.CheckIns ci
                WHERE ci.UserId = u.Id
                ORDER BY ci.CheckedInAt DESC
            ) c
            WHERE u.Id = @other
              AND EXISTS
              (
                  SELECT 1
                  FROM dbo.PartnerRequests r
                  WHERE r.Status = N'accepted'
                    AND ((r.FromUserId = @me AND r.ToUserId = u.Id)
                      OR (r.FromUserId = u.Id AND r.ToUserId = @me))
              )
              AND NOT EXISTS
              (
                  SELECT 1
                  FROM dbo.UserBlocks b
                  WHERE (b.BlockerUserId = @me AND b.BlockedUserId = u.Id)
                     OR (b.BlockerUserId = u.Id AND b.BlockedUserId = @me)
              );
            """;
        command.Parameters.AddWithValue("@me", currentUserId);
        command.Parameters.AddWithValue("@other", otherUserId);

        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;

        return new ChatSummary
        {
            UserId = reader.GetInt32(0),
            Name = reader.GetString(1),
            AvatarPath = reader.IsDBNull(2) ? "" : reader.GetString(2),
            IsOnline = reader.GetInt32(3) == 1
        };
    }

    /// <summary>Публичная карточка напарника для просмотра из чата.</summary>
    public PartnerProfile? GetPartnerProfile(int currentUserId, int partnerUserId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.Id, u.Name, u.Age, u.City, u.Gym, u.Goal, u.Level, u.Bio,
                   u.Schedule, u.Role, u.AvatarPath, u.JoinedAt
            FROM dbo.Users u
            WHERE u.Id = @other
              AND u.Role IN (N'trainee', N'trainer')
              AND NOT EXISTS
              (
                  SELECT 1
                  FROM dbo.UserBlocks b
                  WHERE (b.BlockerUserId = @me AND b.BlockedUserId = u.Id)
                     OR (b.BlockerUserId = u.Id AND b.BlockedUserId = @me)
              );
            """;
        command.Parameters.AddWithValue("@me", currentUserId);
        command.Parameters.AddWithValue("@other", partnerUserId);

        PartnerProfile profile;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read()) return null;

            profile = new PartnerProfile
            {
                UserId = reader.GetInt32(0),
                Name = reader.GetString(1),
                Age = reader.GetInt32(2),
                City = reader.GetString(3),
                Gym = reader.GetString(4),
                Goal = reader.GetString(5),
                Level = reader.GetString(6),
                Bio = reader.GetString(7),
                Schedule = reader.GetString(8),
                Role = reader.GetString(9),
                AvatarPath = reader.IsDBNull(10) ? "" : reader.GetString(10),
                JoinedAt = ReadUtc(reader, 11)
            };
        }

        var stats = GetProfileStats(connection, partnerUserId);
        profile.WorkoutsCount = stats.Workouts;
        profile.PartnersCount = stats.Partners;
        profile.DaysCount = stats.Days;
        profile.StreakWeeks = stats.StreakWeeks;
        return profile;
    }

    public List<ChatMessage> GetMessages(int userId, int otherUserId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, Text, SentAt, FromUserId
            FROM dbo.Messages
            WHERE (FromUserId = @me AND ToUserId = @other)
               OR (FromUserId = @other AND ToUserId = @me)
            ORDER BY SentAt, Id;
            """;
        command.Parameters.AddWithValue("@me", userId);
        command.Parameters.AddWithValue("@other", otherUserId);

        var result = new List<ChatMessage>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new ChatMessage
            {
                Id = reader.GetInt32(0),
                Text = reader.GetString(1),
                SentAt = ReadUtc(reader, 2),
                IsMine = reader.GetInt32(3) == userId
            });
        }

        return result;
    }

    public void MarkMessagesRead(int userId, int otherUserId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.Messages
            SET IsRead = 1
            WHERE FromUserId = @other
              AND ToUserId = @me
              AND IsRead = 0;
            """;
        command.Parameters.AddWithValue("@me", userId);
        command.Parameters.AddWithValue("@other", otherUserId);
        command.ExecuteNonQuery();
    }

    public bool SendMessage(int fromUserId, int toUserId, string text)
    {
        if (fromUserId == toUserId) return false;

        text = text.Trim();
        if (text.Length == 0) return false;
        if (text.Length > 2000) text = text[..2000];

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO dbo.Messages (FromUserId, ToUserId, Text, SentAt, IsRead)
            SELECT @from, @to, @text, @sentAt, 0
            WHERE EXISTS
            (
                SELECT 1
                FROM dbo.PartnerRequests r
                WHERE r.Status = N'accepted'
                  AND ((r.FromUserId = @from AND r.ToUserId = @to)
                    OR (r.FromUserId = @to AND r.ToUserId = @from))
            )
            AND NOT EXISTS
            (
                SELECT 1
                FROM dbo.UserBlocks b
                WHERE (b.BlockerUserId = @from AND b.BlockedUserId = @to)
                   OR (b.BlockerUserId = @to AND b.BlockedUserId = @from)
            );
            """;
        command.Parameters.AddWithValue("@from", fromUserId);
        command.Parameters.AddWithValue("@to", toUserId);
        command.Parameters.AddWithValue("@text", text);
        AddDate(command, "@sentAt", DateTime.UtcNow);
        var sent = command.ExecuteNonQuery() > 0;
        if (sent)
        {
            var recipient = GetUserName(connection, null, toUserId);
            AddAudit(connection, null, fromUserId, AuditActions.Message,
                $"Сообщение для {recipient}");
        }

        return sent;
    }

    /// <summary>
    /// Удаляет сообщение из переписки. Пользователь может удалить только
    /// собственное сообщение — чужие сообщения удалить нельзя.
    /// </summary>
    public bool DeleteMessage(int userId, int messageId)
    {
        using var connection = Open();

        string recipient;
        using (var lookup = connection.CreateCommand())
        {
            lookup.CommandText = """
                SELECT TOP (1) u.Name
                FROM dbo.Messages m
                JOIN dbo.Users u ON u.Id = m.ToUserId
                WHERE m.Id = @id
                  AND m.FromUserId = @userId;
                """;
            lookup.Parameters.AddWithValue("@id", messageId);
            lookup.Parameters.AddWithValue("@userId", userId);

            var name = lookup.ExecuteScalar();
            if (name is not string recipientName)
                return false;

            recipient = recipientName;
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM dbo.Messages
            WHERE Id = @id
              AND FromUserId = @userId;
            """;
        command.Parameters.AddWithValue("@id", messageId);
        command.Parameters.AddWithValue("@userId", userId);

        var deleted = command.ExecuteNonQuery() > 0;
        if (deleted)
        {
            AddAudit(connection, null, userId, AuditActions.MessageDelete,
                $"Удалено сообщение для {recipient}");
        }

        return deleted;
    }

    // ── Вспомогательные методы ─────────────────────────────────────────────

    private sealed class AdminTableColumnInfo
    {
        public string Name { get; init; } = "";
        public bool IsIdentity { get; init; }
        public bool IsComputed { get; init; }
        public bool HasDefault { get; init; }
        public string TypeName { get; init; } = "";
        public bool IsPrimaryKey { get; init; }

        public bool IsReadOnly =>
            IsIdentity || IsComputed || TypeName is "timestamp" or "rowversion";
    }

    private sealed class AdminTableMetadata
    {
        public int ObjectId { get; init; }
        public string Name { get; init; } = "";
        public List<AdminTableColumnInfo> Columns { get; init; } = new();
        public List<string> PrimaryKey { get; init; } = new();
    }

    private static string GetUserName(SqlConnection connection, SqlTransaction? transaction,
        int userId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT Name FROM dbo.Users WHERE Id = @id;";
        command.Parameters.AddWithValue("@id", userId);

        var value = command.ExecuteScalar();
        return value is string name && name.Length > 0 ? name : $"#{userId}";
    }

    private static void AddAudit(SqlConnection connection, SqlTransaction? transaction,
        int? userId, string action, string details, DateTime? createdAt = null)
    {
        details = string.IsNullOrWhiteSpace(details) ? "—" : details.Trim();
        if (details.Length > 500)
            details = details[..500];

        var userName = "Система";
        if (userId is not null)
        {
            userName = GetUserName(connection, transaction, userId.Value);
            if (userName.Length > 100)
                userName = userName[..100];
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO dbo.AuditLog (UserId, UserName, Action, Details, CreatedAt)
            VALUES (@userId, @userName, @action, @details, @createdAt);
            """;
        command.Parameters.Add("@userId", SqlDbType.Int).Value =
            userId is null ? DBNull.Value : userId.Value;
        command.Parameters.AddWithValue("@userName", userName);
        command.Parameters.AddWithValue("@action", action);
        command.Parameters.AddWithValue("@details", details);
        AddDate(command, "@createdAt", createdAt ?? DateTime.UtcNow);
        command.ExecuteNonQuery();
    }

    private SqlConnection Open() => OpenWithRecovery(master: false);

    /// <summary>
    /// Открывает соединение. Если LocalDB успел остановиться после простоя
    /// (его именованный канал исчезает), строка подключения пересобирается
    /// по актуальному каналу и попытка повторяется. Так приложение не падает
    /// с ошибкой «provider: Named Pipes, error: 40», если экземпляр был
    /// запущен при старте, а затем автоматически остановился.
    /// </summary>
    private SqlConnection OpenWithRecovery(bool master)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var connectionString = master ? MasterConnectionString : ConnectionString;
            try
            {
                return OpenOnce(connectionString);
            }
            catch (Exception exception) when (exception is SqlException or TimeoutException)
            {
                if (attempt > 0 || _configuredConnectionString is not null)
                    throw;

                if (!TryRefreshConnectionString())
                    throw;
            }
        }

        throw new InvalidOperationException("Не удалось открыть соединение с SQL Server.");
    }

    private static SqlConnection OpenOnce(string connectionString)
    {
        var connection = new SqlConnection(connectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private bool TryRefreshConnectionString()
    {
        lock (_connectionLock)
        {
            // Если приложение уже работало с LocalDB, не переключаемся
            // молча на другой сервер — перезапускаем именно LocalDB.
            // И наоборот: выбранный обычный сервер не заменяем на LocalDB.
            var refreshed = _usesLocalDb
                ? FindLiveConnectionString(preferLocalDb: true)
                : FindLiveServerConnectionString();

            if (refreshed is null ||
                string.Equals(refreshed, _connectionString, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // В пуле могли остаться соединения со старым (уже удалённым)
            // именованным каналом — очищаем его перед повторной попыткой.
            using (var stale = new SqlConnection(_connectionString))
                SqlConnection.ClearPool(stale);

            SetConnectionString(refreshed);
            return true;
        }
    }

    private static UserAccount? GetUser(SqlConnection connection, int id,
        SqlTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {UserColumns} FROM dbo.Users WHERE Id = @id;";
        command.Parameters.AddWithValue("@id", id);

        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;

        return new UserAccount
        {
            Id = reader.GetInt32(0),
            Email = reader.GetString(1),
            Name = reader.GetString(2),
            Age = reader.GetInt32(3),
            City = reader.GetString(4),
            Gym = reader.GetString(5),
            Goal = reader.GetString(6),
            Level = reader.GetString(7),
            Bio = reader.GetString(8),
            Schedule = reader.GetString(9),
            JoinedAt = ReadUtc(reader, 10),
            Role = reader.GetString(11),
            RoleChosen = reader.GetBoolean(12),
            Phone = reader.IsDBNull(13) ? "" : reader.GetString(13),
            PhoneVerified = reader.GetBoolean(14),
            AvatarPath = reader.IsDBNull(15) ? "" : reader.GetString(15)
        };
    }

    private static string GetRelationStatus(SqlConnection connection, int currentUserId, int otherUserId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TOP (1) FromUserId, Status
            FROM dbo.PartnerRequests
            WHERE (FromUserId = @me AND ToUserId = @other)
               OR (FromUserId = @other AND ToUserId = @me)
            ORDER BY CreatedAt DESC;
            """;
        command.Parameters.AddWithValue("@me", currentUserId);
        command.Parameters.AddWithValue("@other", otherUserId);

        using var reader = command.ExecuteReader();
        if (!reader.Read()) return "none";

        var from = reader.GetInt32(0);
        var status = reader.GetString(1);
        return status switch
        {
            "accepted" => "accepted",
            "pending" => from == currentUserId ? "outgoing" : "incoming",
            _ => "none"
        };
    }

    private static int InsertTrainerApplication(SqlConnection connection,
        SqlTransaction transaction, int userId, string specialization,
        int experienceYears, string about, string status, DateTime createdAt,
        DateTime? reviewedAt)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO dbo.TrainerApplications
                (UserId, Specialization, ExperienceYears, About, Status, CreatedAt, ReviewedAt)
            OUTPUT INSERTED.Id
            VALUES
                (@userId, @specialization, @experience, @about, @status, @createdAt, @reviewedAt);
            """;
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@specialization", specialization);
        command.Parameters.AddWithValue("@experience", experienceYears);
        command.Parameters.AddWithValue("@about", about);
        command.Parameters.AddWithValue("@status", status);
        AddDate(command, "@createdAt", createdAt);
        if (reviewedAt is null)
            command.Parameters.Add("@reviewedAt", System.Data.SqlDbType.DateTime2).Value = DBNull.Value;
        else
            AddDate(command, "@reviewedAt", reviewedAt.Value);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static void InsertTrainerDocuments(SqlConnection connection,
        SqlTransaction transaction, int applicationId, IEnumerable<StoredDocument> documents)
    {
        foreach (var document in documents)
        {
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO dbo.TrainerApplicationDocuments
                    (ApplicationId, FileName, FilePath, UploadedAt)
                VALUES
                    (@id, @fileName, @filePath, @uploadedAt);
                """;
            insert.Parameters.AddWithValue("@id", applicationId);
            insert.Parameters.AddWithValue("@fileName", document.FileName);
            insert.Parameters.AddWithValue("@filePath", document.FilePath);
            AddDate(insert, "@uploadedAt", DateTime.UtcNow);
            insert.ExecuteNonQuery();
        }
    }

    private static (string Hash, string Salt) HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password, salt, PasswordIterations, HashAlgorithmName.SHA256, PasswordKeySize);
        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
    }

    private static bool VerifyPassword(string password, string hash, string salt)
    {
        try
        {
            var saltBytes = Convert.FromBase64String(salt);
            var expected = Convert.FromBase64String(hash);
            var actual = Rfc2898DeriveBytes.Pbkdf2(
                password, saltBytes, PasswordIterations, HashAlgorithmName.SHA256, PasswordKeySize);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static void AddDate(SqlCommand command, string name, DateTime value) =>
        command.Parameters.Add(name, System.Data.SqlDbType.DateTime2).Value = value.ToUniversalTime();

    /// <summary>
    /// Недели подряд, в каждой из которых была хотя бы одна отметка в зале.
    /// Текущая неделя ещё идёт, поэтому при отсутствии отметки серия
    /// отсчитывается от прошлой недели.
    /// </summary>
    private static int CalculateWeekStreak(IEnumerable<DateTime> checkInsUtc)
    {
        var weeks = checkInsUtc
            .Select(time => time.Kind == DateTimeKind.Utc ? time.ToLocalTime() : time)
            .Select(time => WeekStart(time.Date))
            .Distinct()
            .ToHashSet();

        if (weeks.Count == 0) return 0;

        var currentWeek = WeekStart(DateTime.Today);
        var start = weeks.Contains(currentWeek) ? currentWeek : currentWeek.AddDays(-7);

        var streak = 0;
        for (var week = start; weeks.Contains(week); week = week.AddDays(-7))
            streak++;

        return streak;
    }

    private static DateTime WeekStart(DateTime date)
    {
        var offset = ((int)date.DayOfWeek + 6) % 7;
        return date.Date.AddDays(-offset);
    }

    private static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static DateTime ReadUtc(SqlDataReader reader, int ordinal) =>
        AsUtc(reader.GetDateTime(ordinal));
}
