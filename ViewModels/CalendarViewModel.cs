using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class CalendarViewModel : ObservableObject
{
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    private static readonly string[] WeekDays = { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" };

    private UserAccount? _user;
    private DateTime _displayMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    [ObservableProperty] private string _monthTitle = "";
    [ObservableProperty] private string _gym = "";
    [ObservableProperty] private string _selectedDayText = "";
    [ObservableProperty] private bool _hasAssignments;
    [ObservableProperty] private string _assignmentNotice = "";
    [ObservableProperty] private bool _hasAssignmentNotice;

    public ObservableCollection<CalendarDay> Days { get; } = new();
    public ObservableCollection<WorkoutAssignment> Assignments { get; } = new();
    public IReadOnlyList<string> WeekDayLabels => WeekDays;

    public void Load(UserAccount user)
    {
        _user = user;
        Gym = user.Gym;
        HasAssignmentNotice = false;
        AssignmentNotice = "";

        Assignments.Clear();
        foreach (var assignment in DatabaseService.Instance.GetUpcomingWorkoutAssignments(user.Id))
            Assignments.Add(assignment);
        HasAssignments = Assignments.Count > 0;

        _displayMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        BuildMonth();
    }

    [RelayCommand]
    private void PreviousMonth()
    {
        _displayMonth = _displayMonth.AddMonths(-1);
        BuildMonth();
    }

    [RelayCommand]
    private void NextMonth()
    {
        _displayMonth = _displayMonth.AddMonths(1);
        BuildMonth();
    }

    [RelayCommand]
    private void GoToToday()
    {
        _displayMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        BuildMonth(DateTime.Today);
    }

    [RelayCommand]
    private void SelectDay(CalendarDay? day)
    {
        if (day is null) return;

        if (!day.IsCurrentMonth)
        {
            _displayMonth = new DateTime(day.Date.Year, day.Date.Month, 1);
            BuildMonth(day.Date);
            return;
        }

        ApplySelection(day);
    }

    private void BuildMonth(DateTime? selectedDate = null)
    {
        if (_user is null) return;

        MonthTitle = TimeAgo.MonthTitle(_displayMonth);

        var first = new DateTime(_displayMonth.Year, _displayMonth.Month, 1);
        var start = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
        var end = start.AddDays(42);

        var fromUtc = DateTime.SpecifyKind(start, DateTimeKind.Local).ToUniversalTime();
        var toUtc = DateTime.SpecifyKind(end, DateTimeKind.Local).ToUniversalTime();
        var trainingDates = DatabaseService.Instance.GetCheckInTimes(_user.Id, fromUtc, toUtc)
            .Select(time => time.ToLocalTime().Date)
            .ToHashSet();

        var assignmentDates = Assignments
            .Select(assignment => assignment.WorkoutDate.Date)
            .ToHashSet();

        Days.Clear();
        for (var i = 0; i < 42; i++)
        {
            var date = start.AddDays(i);
            Days.Add(new CalendarDay
            {
                Date = date,
                DayName = WeekDays[i % 7],
                IsToday = date == DateTime.Today,
                IsCurrentMonth = date.Month == _displayMonth.Month && date.Year == _displayMonth.Year,
                IsTraining = trainingDates.Contains(date),
                HasAssignment = assignmentDates.Contains(date)
            });
        }

        var target = selectedDate
                     ?? (Days.FirstOrDefault(day => day.IsToday && day.IsCurrentMonth)?.Date
                         ?? Days.First(day => day.IsCurrentMonth).Date);
        ApplySelection(Days.First(day => day.Date == target.Date));
    }

    private void ApplySelection(CalendarDay day)
    {
        foreach (var item in Days)
            item.IsSelected = item == day;

        var local = day.Date.ToString("d MMMM, dddd", Ru);
        local = char.ToUpper(local[0], Ru) + local[1..];

        var status = day switch
        {
            { IsTraining: true, HasAssignment: true } => "тренировка и встреча с напарником",
            { IsTraining: true } => "тренировка в зале",
            { HasAssignment: true } => "запланирована тренировка с напарником",
            _ => "день отдыха"
        };

        SelectedDayText = $"{local} · {status}";
    }

    public void ShowAssignmentNotice(string message)
    {
        AssignmentNotice = message;
        HasAssignmentNotice = true;
    }
}
