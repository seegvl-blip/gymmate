namespace GymMate.Models;

public class AdminDashboard
{
    public int TotalUsers { get; set; }
    public int Trainees { get; set; }
    public int Trainers { get; set; }
    public int Managers { get; set; }
    public int Admins { get; set; }
    public int PendingApplications { get; set; }
    public int OpenSupportRequests { get; set; }
    public int Messages { get; set; }
    public int CheckIns { get; set; }
    public string ServerName { get; set; } = "";
    public string DatabaseName { get; set; } = "";
}

public class AdminUserInfo
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = UserRoles.Trainee;
    public DateTime JoinedAt { get; set; }

    public string RoleLabel => UserRoles.Label(Role);
    public string JoinedText => $"С {JoinedAt.ToLocalTime():dd.MM.yyyy}";
    public string Initial => string.IsNullOrWhiteSpace(Name)
        ? "?"
        : Name.Trim()[..1].ToUpperInvariant();
    public bool IsManager => Role == UserRoles.Manager;
    public bool IsAdmin => Role == UserRoles.Admin;
    public bool IsTrainer => Role == UserRoles.Trainer;
    public bool CanBecomeManager => Role is UserRoles.Trainee or UserRoles.Trainer;
    public bool CanRemoveManager => Role == UserRoles.Manager;
}

public class AdminTableInfo
{
    public string Name { get; init; } = "";
    public string Label { get; init; } = "";
    public int RowCount { get; init; }

    public string DisplayName => $"{Label} · {RowCount}";

    public override string ToString() => DisplayName;
}

public static class AdminTableCatalog
{
    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Users"] = "Пользователи",
        ["CheckIns"] = "Отметки в зале",
        ["PartnerRequests"] = "Заявки напарников",
        ["WorkoutAssignments"] = "Назначенные тренировки",
        ["UserSettings"] = "Настройки пользователей",
        ["PhoneVerifications"] = "Коды подтверждения",
        ["UserBlocks"] = "Блокировки",
        ["Messages"] = "Сообщения",
        ["TrainerApplications"] = "Анкеты тренеров",
        ["TrainerApplicationDocuments"] = "Документы анкет",
        ["SupportRequests"] = "Обращения в поддержку",
        ["UserReports"] = "Жалобы пользователей"
    };

    public static string Label(string tableName) =>
        Labels.TryGetValue(tableName, out var label) ? label : tableName;

    /// <summary>
    /// Редактор таблиц работает только с известными таблицами приложения:
    /// служебный журнал и случайные таблицы в dbo остаются недоступны.
    /// </summary>
    public static bool IsEditable(string tableName) => Labels.ContainsKey(tableName);
}

public class ManagerCreationResult
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public string Email { get; init; } = "";
    public string Password { get; init; } = "";
    public UserAccount? User { get; init; }

    public static ManagerCreationResult Fail(string error) => new()
    {
        Success = false,
        Error = error
    };

    public static ManagerCreationResult Ok(UserAccount user, string email, string password) => new()
    {
        Success = true,
        User = user,
        Email = email,
        Password = password
    };
}
