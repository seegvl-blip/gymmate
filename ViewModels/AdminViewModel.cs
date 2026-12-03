using System.Collections.ObjectModel;
using System.Data;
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

    [ObservableProperty] private string _adminNotice = "";
    [ObservableProperty] private bool _hasAdminNotice;
    [ObservableProperty] private string _adminError = "";
    [ObservableProperty] private bool _hasAdminError;

    [ObservableProperty] private string _auditCaption = "";
    [ObservableProperty] private bool _hasAuditEntries;

    [ObservableProperty] private AdminTableInfo? _selectedTable;
    [ObservableProperty] private DataTable? _table;
    [ObservableProperty] private DataView? _tableView;
    [ObservableProperty] private DataRowView? _selectedTableRow;
    [ObservableProperty] private bool _hasTable;
    [ObservableProperty] private string _tableSummary = "";
    [ObservableProperty] private string _tableNotice = "";
    [ObservableProperty] private bool _hasTableNotice;
    [ObservableProperty] private string _tableError = "";
    [ObservableProperty] private bool _hasTableError;

    public ObservableCollection<AdminUserInfo> Managers { get; } = new();
    public ObservableCollection<AdminUserInfo> RecentUsers { get; } = new();
    public ObservableCollection<AuditLogEntry> AuditEntries { get; } = new();
    public ObservableCollection<AdminTableInfo> Tables { get; } = new();

    public void Load(int adminId)
    {
        _adminId = adminId;
        ClearAdminMessages();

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

        LoadAudit();
        LoadTables(SelectedTable?.Name);
    }

    private void LoadAudit()
    {
        AuditEntries.Clear();
        foreach (var entry in DatabaseService.Instance.GetAuditLog(30))
            AuditEntries.Add(entry);

        HasAuditEntries = AuditEntries.Count > 0;
        AuditCaption = HasAuditEntries
            ? $"{AuditEntries.Count} последних изменений"
            : "Пока нет изменений";
    }

    private void LoadTables(string? preferredName)
    {
        Tables.Clear();
        foreach (var table in DatabaseService.Instance.GetAdminTables())
            Tables.Add(table);

        var selected = Tables.FirstOrDefault(table =>
                           string.Equals(table.Name, preferredName,
                               StringComparison.OrdinalIgnoreCase))
                       ?? Tables.FirstOrDefault(table => table.Name == "Users")
                       ?? Tables.FirstOrDefault();

        SelectedTable = selected;
        if (selected is null)
            LoadTable();
    }

    partial void OnSelectedTableChanged(AdminTableInfo? value) => LoadTable();

    private void LoadTable()
    {
        ClearTableMessages();
        SelectedTableRow = null;

        if (SelectedTable is null)
        {
            Table = null;
            TableView = null;
            HasTable = false;
            TableSummary = "";
            return;
        }

        var result = DatabaseService.Instance.LoadAdminTable(SelectedTable.Name);
        if (result.Table is null)
        {
            Table = null;
            TableView = null;
            HasTable = false;
            TableSummary = "";
            ShowTableError(result.Error);
            return;
        }

        Table = result.Table;
        TableView = Table.DefaultView;
        HasTable = true;
        UpdateTableSummary();
    }

    private void UpdateTableSummary()
    {
        if (Table is null)
        {
            TableSummary = "";
            return;
        }

        var rows = Table.Rows.Cast<DataRow>()
            .Count(row => row.RowState != DataRowState.Deleted);
        TableSummary =
            $"{rows} {TimeAgo.Plural(rows, "строка", "строки", "строк")} · " +
            $"{Table.Columns.Count} {TimeAgo.Plural(Table.Columns.Count, "колонка", "колонки", "колонок")}";
    }

    [RelayCommand]
    private void CreateManager()
    {
        Error = "";
        HasNotice = false;
        HasGeneratedCredentials = false;

        var result = DatabaseService.Instance.CreateManager(ManagerName, _adminId);
        if (!result.Success || result.User is null)
        {
            Error = result.Error ?? "Не удалось создать менеджера.";
            return;
        }

        GeneratedEmail = result.Email;
        GeneratedPassword = result.Password;
        HasGeneratedCredentials = true;
        ManagerName = "";
        Load(_adminId);
        Notice = $"Менеджер {result.User.Name} создан. Передайте ему логин и пароль — пароль больше не показывается.";
        HasNotice = true;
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
    private void MakeManager(AdminUserInfo? user)
    {
        if (user is null) return;

        if (DatabaseService.Instance.AssignManager(user.Id, _adminId))
        {
            Load(_adminId);
            ShowAdminNotice($"{user.Name} теперь менеджер.");
        }
        else
        {
            ShowAdminError("Не удалось назначить менеджера. Возможно, роль уже изменилась.");
        }
    }

    [RelayCommand]
    private void RemoveManager(AdminUserInfo? user)
    {
        if (user is null) return;

        if (DatabaseService.Instance.RemoveManager(user.Id, _adminId))
        {
            Load(_adminId);
            ShowAdminNotice($"С пользователя {user.Name} снята роль менеджера.");
        }
        else
        {
            ShowAdminError("Не удалось снять роль менеджера. Возможно, роль уже изменилась.");
        }
    }

    [RelayCommand]
    private void RefreshTable() => LoadTable();

    [RelayCommand]
    private void AddTableRow()
    {
        if (Table is null) return;

        ClearTableMessages();
        var row = Table.NewRow();
        Table.Rows.Add(row);
        SelectedTableRow = Table.DefaultView
            .Cast<DataRowView>()
            .FirstOrDefault(view => ReferenceEquals(view.Row, row));
        ShowTableNotice("Строка добавлена. Заполните поля и нажмите «Сохранить».");
        UpdateTableSummary();
    }

    [RelayCommand]
    private void DeleteTableRow()
    {
        if (Table is null) return;

        if (SelectedTableRow is null)
        {
            ShowTableError("Выделите строку, которую нужно удалить.");
            return;
        }

        ClearTableMessages();
        SelectedTableRow.Row.Delete();
        SelectedTableRow = null;
        ShowTableNotice("Строка помечена на удаление. Нажмите «Сохранить», чтобы применить изменения.");
        UpdateTableSummary();
    }

    [RelayCommand]
    private void SaveTable()
    {
        if (Table is null || SelectedTable is null) return;

        ClearTableMessages();
        if (Table.GetChanges() is null)
        {
            ShowTableNotice("Изменений нет.");
            return;
        }

        if (!DatabaseService.Instance.SaveAdminTable(
                SelectedTable.Name, Table, _adminId, out var error))
        {
            ShowTableError(error);
            return;
        }

        Load(_adminId);
        ShowTableNotice($"Изменения сохранены. {TableSummary}");
    }

    [RelayCommand]
    private void Refresh() => Load(_adminId);

    private void ShowAdminNotice(string message)
    {
        AdminError = "";
        HasAdminError = false;
        AdminNotice = message;
        HasAdminNotice = true;
    }

    private void ShowAdminError(string message)
    {
        AdminNotice = "";
        HasAdminNotice = false;
        AdminError = message;
        HasAdminError = true;
    }

    private void ClearAdminMessages()
    {
        AdminNotice = "";
        HasAdminNotice = false;
        AdminError = "";
        HasAdminError = false;
    }

    private void ShowTableNotice(string message)
    {
        TableError = "";
        HasTableError = false;
        TableNotice = message;
        HasTableNotice = true;
    }

    private void ShowTableError(string message)
    {
        TableNotice = "";
        HasTableNotice = false;
        TableError = message;
        HasTableError = !string.IsNullOrWhiteSpace(message);
    }

    private void ClearTableMessages()
    {
        TableNotice = "";
        HasTableNotice = false;
        TableError = "";
        HasTableError = false;
    }
}
