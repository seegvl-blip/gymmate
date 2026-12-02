namespace GymMate.Models;

/// <summary>Пользователь, которому можно назначить тренировку.</summary>
public class AssignableUser
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Gym { get; set; } = "";
    public bool IsPartner { get; set; }

    public string Caption => IsPartner
        ? $"Напарник · {Gym}"
        : string.IsNullOrWhiteSpace(Gym) ? "Пользователь GymMate" : Gym;

    public override string ToString() => Name;
}
