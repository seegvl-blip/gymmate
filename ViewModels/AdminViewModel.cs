using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class AdminViewModel : ObservableObject
{
    private int _adminId;

    [ObservableProperty] private string _serverName = "";
    [ObservableProperty] private string _databaseName = "";
    [ObservableProperty] private int _totalUsers;
    [ObservableProperty] private int _traineeCount;
    [ObservableProperty] private int _trainerCount;
    [ObservableProperty] private int _managerCount;
    [ObservableProperty] private int _adminCount;
    [ObservableProperty] private int _pendingApplications;
    [ObservableProperty] private int _openSupportRequests;
    [ObservableProperty] private int _messageCount;
    [ObservableProperty] private int _checkInCount;

    [ObservableProperty] private string _managerName = "";
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _hasNotice;
    [ObservableProperty] private string _notice = "";
    [ObservableProperty] private bool _hasGeneratedCredentials;
    [ObservableProperty] private string _generatedEmail = "";
    [ObservableProperty] private string _generatedPassword = "";

    public ObservableCollection<AdminUserInfo> Managers { get; } = new();
    public ObservableCollection<AdminUserInfo> RecentUsers { get; } = new();

    public void Load(int adminId)
    {
        _adminId = adminId;

        var dashboard = DatabaseService.Instance.GetAdminDashboard();
        ServerName = dashboard.ServerName;
        DatabaseName = dashboard.DatabaseName;
        TotalUsers = dashboard.TotalUsers;
        TraineeCount = dashboard.Trainees;
        TrainerCount = dashboard.Trainers;
        ManagerCount = dashboard.Managers;
        AdminCount = dashboard.Admins;
        PendingApplications = dashboard.PendingApplications;
        OpenSupportRequests = dashboard.OpenSupportRequests;
        MessageCount = dashboard.Messages;
        CheckInCount = dashboard.CheckIns;

        Managers.Clear();
        foreach (var manager in DatabaseService.Instance.GetManagers())
            Managers.Add(manager);

        RecentUsers.Clear();
        foreach (var user in DatabaseService.Instance.GetAdminUsers())
            RecentUsers.Add(user);
    }

    [RelayCommand]
    private void CreateManager()
    {
        Error = "";
        HasNotice = false;
        HasGeneratedCredentials = false;

        var result = DatabaseService.Instance.CreateManager(ManagerName);
        if (!result.Success || result.User is null)
        {
            Error = result.Error ?? "Не удалось создать менеджера.";
            return;
        }

        GeneratedEmail = result.Email;
        GeneratedPassword = result.Password;
        HasGeneratedCredentials = true;
        ManagerName = "";
        Notice = $"Менеджер {result.User.Name} создан. Передайте ему логин и пароль — пароль больше не показывается.";
        HasNotice = true;
        Load(_adminId);
    }

    [RelayCommand]
    private void CopyCredentials()
    {
        if (!HasGeneratedCredentials) return;

        try
        {
            Clipboard.SetText($"Логин: {GeneratedEmail}\nПароль: {GeneratedPassword}");
            Notice = "Логин и пароль скопированы в буфер обмена.";
            HasNotice = true;
        }
        catch (Exception exception)
        {
            Error = $"Не удалось скопировать данные: {exception.Message}";
        }
    }

    [RelayCommand]
    private void Refresh() => Load(_adminId);
}
