namespace GymMate.Models;

public static class SupportRequestStatus
{
    public const string Open = "open";
    public const string Answered = "answered";
    public const string Closed = "closed";
}

public class SupportRequest
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string UserName { get; set; } = "";
    public string UserEmail { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Message { get; set; } = "";
    public string Status { get; set; } = SupportRequestStatus.Open;
    public DateTime CreatedAt { get; set; }
    public DateTime? AnsweredAt { get; set; }
    public int? AnsweredByUserId { get; set; }
    public string AnsweredByName { get; set; } = "";
    public string Reply { get; set; } = "";

    public bool IsOpen => Status == SupportRequestStatus.Open;
    public bool IsAnswered => Status == SupportRequestStatus.Answered;
    public bool HasReply => !string.IsNullOrWhiteSpace(Reply);

    public string StatusLabel => Status switch
    {
        SupportRequestStatus.Answered => "Отвечено",
        SupportRequestStatus.Closed => "Закрыто",
        _ => "Открыто"
    };

    public string CreatedText => $"Создано {CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}";
    public string AnsweredText => AnsweredAt is null
        ? ""
        : $"Ответил {AnsweredByName} · {AnsweredAt.Value.ToLocalTime():dd.MM.yyyy HH:mm}";
}
