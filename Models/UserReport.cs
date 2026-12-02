namespace GymMate.Models;

public class UserReport
{
    public int Id { get; init; }
    public int ReporterUserId { get; init; }
    public string ReporterName { get; init; } = "";
    public int ReportedUserId { get; init; }
    public string ReportedName { get; init; } = "";
    public string Reason { get; init; } = ReportReasons.Other;
    public string Comment { get; init; } = "";
    public string Status { get; init; } = "open";
    public DateTime CreatedAt { get; init; }
    public DateTime? ReviewedAt { get; init; }

    public string ReasonLabel => ReportReasons.Label(Reason);

    public bool IsOpen => Status == "open";
    public bool IsResolved => Status == "resolved";
    public bool IsDismissed => Status == "dismissed";

    public string StatusLabel => Status switch
    {
        "resolved" => "Принята",
        "dismissed" => "Отклонена",
        _ => "Открыта"
    };

    public string CreatedText => CreatedAt.ToLocalTime().ToString("dd.MM.yyyy · HH:mm");

    public string ReporterLine => $"От: {ReporterName}";

    public bool HasComment => !string.IsNullOrWhiteSpace(Comment);
    public bool HasReview => ReviewedAt is not null;

    public string ReviewedText => ReviewedAt is null
        ? ""
        : $"Рассмотрено {ReviewedAt.Value.ToLocalTime():dd.MM.yyyy}";
}
