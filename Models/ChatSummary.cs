using GymMate.Services;

namespace GymMate.Models;

public class ChatSummary
{
    public int UserId { get; init; }
    public string Name { get; init; } = "";
    public string AvatarPath { get; init; } = "";
    public bool IsOnline { get; init; }
    public string LastMessage { get; init; } = "";
    public DateTime? LastMessageAt { get; init; }
    public bool LastMessageFromMe { get; init; }
    public int UnreadCount { get; init; }

    public bool HasMessages => LastMessageAt.HasValue;

    public string Initial => string.IsNullOrWhiteSpace(Name)
        ? "?"
        : Name.Trim()[..1].ToUpperInvariant();

    public string Preview => !HasMessages
        ? "Начните общение"
        : LastMessageFromMe
            ? $"Вы: {LastMessage}"
            : LastMessage;

    public string TimeText => LastMessageAt is null ? "" : TimeAgo.Short(LastMessageAt.Value);

    public bool HasUnread => UnreadCount > 0;

    public string UnreadText => UnreadCount > 99 ? "99+" : UnreadCount.ToString();
}
