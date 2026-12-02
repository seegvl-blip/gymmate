namespace GymMate.Models;

public class UserReportSummary
{
    public int UserId { get; init; }
    public string Name { get; init; } = "";
    public string Email { get; init; } = "";
    public string Role { get; init; } = UserRoles.Trainee;
    public int ReportCount { get; init; }
    public int OpenReportCount { get; init; }
    public int ResolvedReportCount { get; init; }
    public int DismissedReportCount { get; init; }
    public int BlockedByCount { get; init; }
    public int SentReportCount { get; init; }
    public DateTime? LastReportAt { get; init; }
    public List<UserReport> Reports { get; init; } = new();

    public string Initial => string.IsNullOrWhiteSpace(Name)
        ? "?"
        : Name.Trim()[..1].ToUpperInvariant();

    public string RoleLabel => UserRoles.Label(Role);

    public bool HasReports => ReportCount > 0;
    public bool HasOpenReports => OpenReportCount > 0;
    public bool HasSentReports => SentReportCount > 0;

    public string ReportCountText => ReportCount.ToString();

    public string SummaryText => ReportCount == 0
        ? "Жалоб на пользователя нет"
        : $"Жалоб: {ReportCount} · открытых: {OpenReportCount} · заблокировали: {BlockedByCount}";

    public string ReasonsText => ReportCount == 0
        ? ""
        : string.Join(" · ", Reports
            .GroupBy(report => report.ReasonLabel)
            .OrderByDescending(group => group.Count())
            .Select(group => $"{group.Key} ×{group.Count()}"));

    public string LastReportText => LastReportAt is null
        ? ""
        : $"Последняя жалоба: {LastReportAt.Value.ToLocalTime():dd.MM.yyyy}";

    public string SentText => SentReportCount == 0
        ? ""
        : $"Отправил жалоб: {SentReportCount}";
}
