namespace GymMate.Models;

public static class TrainerApplicationStatus
{
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Rejected = "rejected";
}

public class TrainerApplication
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public int Age { get; set; }
    public string City { get; set; } = "";
    public string Gym { get; set; } = "";
    public string Specialization { get; set; } = "";
    public int ExperienceYears { get; set; }
    public string About { get; set; } = "";
    public string Status { get; set; } = TrainerApplicationStatus.Pending;
    public DateTime CreatedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string ReviewComment { get; set; } = "";
    public List<TrainerApplicationDocument> Documents { get; } = new();

    public bool IsPending => Status == TrainerApplicationStatus.Pending;
    public bool IsApproved => Status == TrainerApplicationStatus.Approved;
    public bool IsRejected => Status == TrainerApplicationStatus.Rejected;

    public string Initial => string.IsNullOrWhiteSpace(Name)
        ? "?"
        : Name.Trim()[..1].ToUpperInvariant();
    public string Title => $"{Name}, {Age}";
    public string LocationLine => string.IsNullOrWhiteSpace(City) ? Gym : $"{City} · {Gym}";

    public string StatusLabel => Status switch
    {
        TrainerApplicationStatus.Approved => "Одобрена",
        TrainerApplicationStatus.Rejected => "Отклонена",
        _ => "На проверке"
    };

    public string ExperienceText => ExperienceYears <= 0
        ? "Без опыта"
        : $"{ExperienceYears} {Services.TimeAgo.Plural(ExperienceYears, "год", "года", "лет")} опыта";

    public bool HasDocuments => Documents.Count > 0;
    public string DocumentsText => Documents.Count == 0
        ? "Документы не прикреплены"
        : $"{Documents.Count} {Services.TimeAgo.Plural(Documents.Count, "документ", "документа", "документов")}";
}
