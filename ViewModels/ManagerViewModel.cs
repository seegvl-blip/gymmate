using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class ManagerViewModel : ObservableObject
{
    private int _managerId;

    [ObservableProperty] private bool _hasPending;
    [ObservableProperty] private bool _hasHistory;
    [ObservableProperty] private bool _showNoPendingHint;
    [ObservableProperty] private bool _isEmpty = true;
    [ObservableProperty] private string _pendingCaption = "Анкеты тренеров";
    [ObservableProperty] private string _historyCaption = "Обработанные анкеты";
    [ObservableProperty] private int _pendingCount;
    [ObservableProperty] private int _historyCount;
    [ObservableProperty] private bool _hasNotice;
    [ObservableProperty] private string _notice = "";

    // ── Разделы ────────────────────────────────────────────────────────────
    [ObservableProperty] private bool _isApplicationsSection = true;
    [ObservableProperty] private bool _isSupportSection;
    [ObservableProperty] private bool _isUsersSection;

    // ── Поддержка ──────────────────────────────────────────────────────────
    [ObservableProperty] private int _openSupportCount;
    [ObservableProperty] private int _supportCount;
    [ObservableProperty] private bool _hasSupportRequests;
    [ObservableProperty] private bool _supportEmpty = true;
    [ObservableProperty] private bool _hasSupportNotice;
    [ObservableProperty] private string _supportNotice = "";

    // ── Статистика пользователей ───────────────────────────────────────────
    [ObservableProperty] private int _reportedUsersCount;
    [ObservableProperty] private int _totalReports;
    [ObservableProperty] private int _openReports;
    [ObservableProperty] private bool _hasUserStats;
    [ObservableProperty] private bool _userStatsEmpty = true;
    [ObservableProperty] private bool _hasReportsNotice;
    [ObservableProperty] private string _reportsNotice = "";

    public ObservableCollection<TrainerApplicationItemViewModel> Pending { get; } = new();
    public ObservableCollection<TrainerApplicationItemViewModel> History { get; } = new();
    public ObservableCollection<SupportRequestItemViewModel> SupportRequests { get; } = new();
    public ObservableCollection<UserReportSummary> UserStats { get; } = new();

    public void Load(int managerId)
    {
        _managerId = managerId;
        HasNotice = false;
        Notice = "";
        HasSupportNotice = false;
        SupportNotice = "";
        HasReportsNotice = false;
        ReportsNotice = "";
        IsApplicationsSection = true;
        IsSupportSection = false;
        IsUsersSection = false;

        LoadApplications();
        LoadSupportRequests();
        LoadUserStats();
    }

    private void LoadApplications()
    {
        var applications = DatabaseService.Instance.GetTrainerApplications();

        Pending.Clear();
        History.Clear();

        foreach (var application in applications)
        {
            var item = new TrainerApplicationItemViewModel(application, Approve, Reject);
            if (application.IsPending)
                Pending.Add(item);
            else
                History.Add(item);
        }

        PendingCount = Pending.Count;
        HistoryCount = History.Count;
        HasPending = Pending.Count > 0;
        HasHistory = History.Count > 0;
        ShowNoPendingHint = !HasPending && HasHistory;
        IsEmpty = !HasPending && !HasHistory;
        PendingCaption = HasPending
            ? $"{PendingCount} {TimeAgo.Plural(PendingCount, "анкета", "анкеты", "анкет")} на проверке"
            : "Новых анкет нет";
        HistoryCaption = "Обработанные анкеты";
    }

    private void LoadSupportRequests()
    {
        SupportRequests.Clear();

        foreach (var request in DatabaseService.Instance.GetSupportRequests())
            SupportRequests.Add(new SupportRequestItemViewModel(request, AnswerSupport));

        SupportCount = SupportRequests.Count;
        OpenSupportCount = SupportRequests.Count(request => request.IsOpen);
        HasSupportRequests = SupportRequests.Count > 0;
        SupportEmpty = SupportRequests.Count == 0;
    }

    [RelayCommand]
    private void ShowApplications()
    {
        IsApplicationsSection = true;
        IsSupportSection = false;
        IsUsersSection = false;
        HasNotice = false;
        HasSupportNotice = false;
        HasReportsNotice = false;
    }

    [RelayCommand]
    private void ShowSupport()
    {
        IsApplicationsSection = false;
        IsSupportSection = true;
        IsUsersSection = false;
        HasNotice = false;
        HasSupportNotice = false;
        HasReportsNotice = false;
        LoadSupportRequests();
    }

    [RelayCommand]
    private void ShowUsers()
    {
        IsApplicationsSection = false;
        IsSupportSection = false;
        IsUsersSection = true;
        HasNotice = false;
        HasSupportNotice = false;
        HasReportsNotice = false;
        LoadUserStats();
    }

    partial void OnIsSupportSectionChanged(bool value)
    {
        if (!value) return;

        LoadSupportRequests();
        HasSupportNotice = false;
        SupportNotice = "";
    }

    partial void OnIsUsersSectionChanged(bool value)
    {
        if (!value) return;

        LoadUserStats();
        HasReportsNotice = false;
        ReportsNotice = "";
    }

    private void LoadUserStats()
    {
        UserStats.Clear();

        var summaries = DatabaseService.Instance.GetUserReportSummaries();
        foreach (var summary in summaries)
            UserStats.Add(summary);

        TotalReports = summaries.Sum(summary => summary.ReportCount);
        OpenReports = summaries.Sum(summary => summary.OpenReportCount);
        ReportedUsersCount = summaries.Count(summary => summary.ReportCount > 0);
        HasUserStats = summaries.Count > 0;
        UserStatsEmpty = summaries.Count == 0;
    }

    [RelayCommand]
    private void ResolveReport(int reportId) =>
        UpdateReportStatus(reportId, "resolved", "Жалоба принята. Статистика обновлена.");

    [RelayCommand]
    private void DismissReport(int reportId) =>
        UpdateReportStatus(reportId, "dismissed", "Жалоба отклонена. Статистика обновлена.");

    private void UpdateReportStatus(int reportId, string status, string successMessage)
    {
        var updated = DatabaseService.Instance.UpdateUserReportStatus(reportId, _managerId, status);
        LoadUserStats();
        ReportsNotice = updated
            ? successMessage
            : "Не удалось обновить жалобу: возможно, она уже обработана.";
        HasReportsNotice = true;
    }

    private void Approve(int applicationId)
    {
        var approved = DatabaseService.Instance.ApproveTrainerApplication(applicationId, _managerId);
        LoadApplications();
        Notice = approved
            ? "Анкета одобрена — пользователь получил роль тренера."
            : "Не удалось одобрить анкету: возможно, она уже обработана.";
        HasNotice = true;
    }

    private void Reject(int applicationId)
    {
        var rejected = DatabaseService.Instance.RejectTrainerApplication(applicationId, _managerId);
        LoadApplications();
        Notice = rejected
            ? "Анкета отклонена. Пользователь сможет отправить её повторно."
            : "Не удалось отклонить анкету: возможно, она уже обработана.";
        HasNotice = true;
    }

    private bool AnswerSupport(int requestId, string reply)
    {
        var answered = DatabaseService.Instance.AnswerSupportRequest(requestId, _managerId, reply);
        if (!answered) return false;

        LoadSupportRequests();
        SupportNotice = "Ответ отправлен пользователю.";
        HasSupportNotice = true;
        return true;
    }
}
