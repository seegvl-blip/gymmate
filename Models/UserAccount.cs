namespace GymMate.Models;

public class UserAccount
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    public int Age { get; set; } = 25;
    public string City { get; set; } = "Москва";
    public string Gym { get; set; } = "World Class, Тверская";
    public string Goal { get; set; } = "Сила";
    public string Level { get; set; } = "Средний уровень";
    public string Bio { get; set; } = "";
    public string Schedule { get; set; } = "Пн, Ср, Пт · вечер";
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    /// <summary>trainee | trainer | manager | admin</summary>
    public string Role { get; set; } = UserRoles.Trainee;

    /// <summary>Выбрал ли пользователь роль после регистрации.</summary>
    public bool RoleChosen { get; set; }

    /// <summary>Подтверждённый номер телефона в формате +7XXXXXXXXXX.</summary>
    public string Phone { get; set; } = "";

    /// <summary>Подтверждён ли номер телефона.</summary>
    public bool PhoneVerified { get; set; }

    /// <summary>Путь к аватару: ресурс приложения или файл в папке пользователя.</summary>
    public string AvatarPath { get; set; } = "";

    public bool IsTrainee => Role == UserRoles.Trainee;
    public bool IsTrainer => Role == UserRoles.Trainer;
    public bool IsManager => Role == UserRoles.Manager;
    public bool IsAdmin => Role == UserRoles.Admin;
    public bool IsStaff => IsManager || IsAdmin;
    public string RoleLabel => UserRoles.Label(Role);
    public string RoleDescription => UserRoles.Description(Role);

    public string Initial => string.IsNullOrWhiteSpace(Name)
        ? "?"
        : Name.Trim()[..1].ToUpperInvariant();

    public string FirstName =>
        Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? Name;

    public string Title => $"{Name}, {Age}";
}
