using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class WorkoutAssignmentViewModel : ObservableObject
{
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    private readonly Action<string> _onAssigned;
    private UserAccount? _user;

    public WorkoutAssignmentViewModel(Action<string> onAssigned) => _onAssigned = onAssigned;

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private string _dateText = "";
    [ObservableProperty] private string _timeText = "18:30";
    [ObservableProperty] private string _gym = "";
    [ObservableProperty] private AssignableUser? _selectedPartner;
    [ObservableProperty] private bool _reminderEnabled = true;
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _hasPartners = true;
    [ObservableProperty] private string _partnerHint = "";

    public ObservableCollection<AssignableUser> Partners { get; } = new();

    public void Open(UserAccount user)
    {
        _user = user;
        DateText = DateTime.Today.AddDays(1).ToString("d MMMM yyyy", Ru);
        TimeText = ExtractTime(user.Schedule) ?? "18:30";
        Gym = user.Gym;
        ReminderEnabled = true;
        Error = "";
        LoadPartners();
        IsOpen = true;
    }

    private void LoadPartners()
    {
        Partners.Clear();

        if (_user is null)
            return;

        foreach (var partner in DatabaseService.Instance.GetAssignableUsers(_user.Id))
            Partners.Add(partner);

        HasPartners = Partners.Count > 0;
        SelectedPartner = Partners.FirstOrDefault();
        PartnerHint = HasPartners
            ? ""
            : "Пока нет других пользователей, которым можно назначить тренировку.";
    }

    [RelayCommand]
    private void Close()
    {
        Error = "";
        IsOpen = false;
    }

    [RelayCommand]
    private void Assign()
    {
        Error = "";

        if (_user is null || SelectedPartner is null)
        {
            Error = "Выберите напарника.";
            return;
        }

        if (!TryParseDate(DateText, out var date) || date.Date < DateTime.Today)
        {
            Error = "Укажите дату в формате «30 сентября 2026» — сегодня или позже.";
            return;
        }

        if (!TryParseTime(TimeText, out var time))
        {
            Error = "Укажите время в формате ЧЧ:ММ, например 18:30.";
            return;
        }

        var gym = Gym.Trim();
        if (gym.Length == 0)
        {
            Error = "Укажите зал.";
            return;
        }

        if (!DatabaseService.Instance.CreateWorkoutAssignment(
                _user.Id, SelectedPartner.Id, date, time, gym, ReminderEnabled))
        {
            Error = "Не удалось назначить тренировку. Попробуйте ещё раз.";
            return;
        }

        var message = $"Тренировка для {SelectedPartner.Name} назначена на " +
                      $"{date.ToString("d MMMM", Ru)} в {time:hh\\:mm}.";
        IsOpen = false;
        _onAssigned(message);
    }

    private static string? ExtractTime(string schedule)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            schedule, @"\b\d{1,2}:\d{2}\b");
        return match.Success ? match.Value : null;
    }

    private static bool TryParseDate(string text, out DateTime date)
    {
        text = (text ?? "").Trim();
        return DateTime.TryParse(text, Ru, DateTimeStyles.None, out date)
            || DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out date);
    }

    private static bool TryParseTime(string text, out TimeSpan time)
    {
        text = (text ?? "").Trim();
        return TimeSpan.TryParseExact(text, new[] { @"h\:mm", @"hh\:mm" },
                   CultureInfo.InvariantCulture, out time)
            || TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out time);
    }
}
