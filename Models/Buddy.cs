using GymMate.Services;

namespace GymMate.Models;

public class Buddy
{
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public int Age { get; set; }
    public string Goal { get; set; } = "";
    public string Level { get; set; } = "";
    public string Gym { get; set; } = "";
    public string Bio { get; set; } = "";
    public string Role { get; set; } = UserRoles.Trainee;
    public string AvatarPath { get; set; } = "";
    public DateTime CheckedInAt { get; set; }
    public string Activity { get; set; } = "";
    public bool LookingForPartner { get; set; }
    public int MatchPercent { get; set; }

    /// <summary>none | outgoing | incoming | accepted</summary>
    public string RelationStatus { get; set; } = "none";

    public string Initial => string.IsNullOrWhiteSpace(Name)
        ? "?"
        : Name.Trim()[..1].ToUpperInvariant();

    public string Title => $"{Name}, {Age}";
    public string GoalLevel => $"{Goal} · {Level}";
    public bool IsTrainer => Role == UserRoles.Trainer;
    public bool IsOnline => DateTime.UtcNow - CheckedInAt < TimeSpan.FromHours(2);
    public string CheckedInText => IsOnline ? "В зале сейчас" : TimeAgo.Format(CheckedInAt);
    public string MatchText => $"{MatchPercent}%";
}
