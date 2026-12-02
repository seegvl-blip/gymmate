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
