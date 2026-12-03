namespace GymMate.Models;

public static class UserRoles
{
    public const string Trainee = "trainee";
    public const string Trainer = "trainer";
    public const string Manager = "manager";
    public const string Admin = "admin";

    public static string Label(string? role) => role switch
    {
        Trainer => "Тренер",
        Manager => "Менеджер",
        Admin => "Администратор",
        _ => "Тренирующийся"
    };

    public static string Description(string? role) => role switch
    {
        Trainer => "Проводите тренировки и помогаете другим достигать целей.",
        Manager => "Поддержка пользователей и проверка анкет будущих тренеров.",
        Admin => "Управляете базой данных, журналом изменений и менеджерами.",
        _ => "Тренируетесь для себя и ищете напарников по залу."
    };
}
