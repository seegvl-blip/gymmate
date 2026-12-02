using System.Globalization;

namespace GymMate.Models;

/// <summary>Тренировка, назначенная другому пользователю.</summary>
public class WorkoutAssignment
{
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    public int Id { get; set; }
    public int CreatorUserId { get; set; }
    public string CreatorName { get; set; } = "";
    public string CreatorAvatarPath { get; set; } = "";
    public int AssigneeUserId { get; set; }
    public string AssigneeName { get; set; } = "";
    public string AssigneeAvatarPath { get; set; } = "";
    public DateTime WorkoutDate { get; set; }
    public TimeSpan WorkoutTime { get; set; }
    public string Gym { get; set; } = "";
    public bool ReminderEnabled { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsIncoming { get; set; }

    public string DateText
    {
        get
        {
            var text = WorkoutDate.ToString("d MMMM, dddd", Ru);
            return char.ToUpper(text[0], Ru) + text[1..];
        }
    }

    public string TimeText => WorkoutTime.ToString(@"hh\:mm");
    public string WhenText => $"{DateText} · {TimeText}";
    public string DirectionText => IsIncoming ? "Вам" : "Вы назначили";
    public string PartnerText => IsIncoming ? $"От: {CreatorName}" : $"Кому: {AssigneeName}";
    public string PartnerName => IsIncoming ? CreatorName : AssigneeName;
    public string PartnerAvatarPath => IsIncoming ? CreatorAvatarPath : AssigneeAvatarPath;
    public string PartnerActionText => IsIncoming ? "Вас пригласили" : "Вы пригласили";
    public string PartnerInitial => string.IsNullOrWhiteSpace(PartnerName)
        ? "?"
        : PartnerName.Trim()[..1].ToUpperInvariant();
    public string ReminderText => ReminderEnabled
        ? "Напоминание за 2 часа"
        : "Без напоминания";
}
