using GymMate.Services;

namespace GymMate.Models;

public class PartnerRequestInfo
{
    public int Id { get; set; }
    public int OtherUserId { get; set; }
    public string Name { get; set; } = "";
    public int Age { get; set; }
    public string Goal { get; set; } = "";
    public string Level { get; set; } = "";
    public string Gym { get; set; } = "";
    public string AvatarPath { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string Status { get; set; } = "pending";
    public bool IsIncoming { get; set; }

    public string Initial => string.IsNullOrWhiteSpace(Name)
        ? "?"
        : Name.Trim()[..1].ToUpperInvariant();

    public string Title => $"{Name}, {Age}";
    public string GoalLevel => $"{Goal} · {Level}";
    public string CreatedText => TimeAgo.Format(CreatedAt);

    public string StatusText => Status switch
    {
        "accepted" => "Заявка принята",
        "declined" => "Заявка отклонена",
        _ => IsIncoming ? "Хочет тренироваться с вами" : "Ожидает ответа"
    };
}
