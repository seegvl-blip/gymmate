namespace GymMate.Services;

/// <summary>
/// Выбирает хранилище при запуске. На компьютере с SQL Server используется
/// прежняя база, а если сервера нет (например, архив распакован на другом
/// компьютере), автоматически включается встроенная SQLite-база.
/// </summary>
public static class DatabaseService
{
    private static readonly object SyncRoot = new();
    private static IDatabaseService? _instance;

    public static IDatabaseService Instance
    {
        get
        {
            if (_instance is not null)
                return _instance;

            lock (SyncRoot)
            {
                _instance ??= Create();
                return _instance;
            }
        }
    }

    public static bool IsPortable => Instance is SqliteDatabaseService;

    /// <summary>
    /// Переключает приложение на встроенную базу, если SQL Server оказался
    /// недоступен уже после выбора хранилища.
    /// </summary>
    public static IDatabaseService UsePortableFallback()
    {
        lock (SyncRoot)
        {
            if (_instance is SqliteDatabaseService sqlite)
                return sqlite;

            var portable = new SqliteDatabaseService();
            portable.Initialize();
            _instance = portable;
            return portable;
        }
    }

    private static IDatabaseService Create()
    {
        var storage = Environment.GetEnvironmentVariable("GYMMATE_STORAGE");
        if (string.Equals(storage, "sqlite", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(storage, "portable", StringComparison.OrdinalIgnoreCase))
        {
            return new SqliteDatabaseService();
        }

        try
        {
            if (SqlServerDatabaseService.IsAvailable())
                return new SqlServerDatabaseService();
        }
        catch
        {
            // Любая ошибка поиска SQL Server не должна мешать запуску:
            // ниже будет использована переносимая база.
        }

        return new SqliteDatabaseService();
    }
}
