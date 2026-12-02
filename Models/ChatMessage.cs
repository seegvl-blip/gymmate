namespace GymMate.Models;

public class ChatMessage
{
    public int Id { get; init; }
    public string Text { get; init; } = "";
    public DateTime SentAt { get; init; }
    public bool IsMine { get; init; }
    public string DayLabel { get; set; } = "";
    public bool StartsGroup { get; set; }

    public string TimeText => SentAt.ToLocalTime().ToString("HH:mm");
    public bool HasDayLabel => !string.IsNullOrWhiteSpace(DayLabel);
}
