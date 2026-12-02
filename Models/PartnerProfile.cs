using GymMate.Services;

namespace GymMate.Models;

/// <summary>Публичная карточка пользователя, открытая из чата.</summary>
public class PartnerProfile
{
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public int Age { get; set; }
    public string City { get; set; } = "";
    public string Gym { get; set; } = "";
    public string Goal { get; set; } = "";
    public string Level { get; set; } = "";
    public string Bio { get; set; } = "";
    public string Schedule { get; set; } = "";
    public string Role { get; set; } = UserRoles.Trainee;
    public string AvatarPath { get; set; } = "";
    public DateTime JoinedAt { get; set; }

    public int WorkoutsCount { get; set; }
    public int PartnersCount { get; set; }
    public int DaysCount { get; set; }
    public int StreakWeeks { get; set; }

    public string Initial => string.IsNullOrWhiteSpace(Name)
        ? "?"
        : Name.Trim()[..1].ToUpperInvariant();

    public string Title => $"{Name}, {Age}";
    public string GoalLevel => $"{Goal} · {Level}";
    public string LocationLine => string.IsNullOrWhiteSpace(City) ? Gym : $"{City} · {Gym}";
    public string AboutText => string.IsNullOrWhiteSpace(Bio)
        ? "Пользователь пока не рассказал о себе."
        : Bio;
    public string MemberSinceText => $"В GymMate с {TimeAgo.Date(JoinedAt)}";
    public string RoleLabel => UserRoles.Label(Role);

    public string WorkoutsCaption =>
        TimeAgo.Plural(WorkoutsCount, "тренировка", "тренировки", "тренировок");
    public string PartnersCaption =>
        TimeAgo.Plural(PartnersCount, "напарник", "напарника", "напарников");
    public string StreakText => $"{StreakWeeks} {TimeAgo.Plural(StreakWeeks, "неделя", "недели", "недель")}";
    public string StreakCaption => StreakWeeks == 0
        ? "Серия начнётся с первой тренировки"
        : $"{StreakText} серии";
}
