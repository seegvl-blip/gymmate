using CommunityToolkit.Mvvm.ComponentModel;

namespace GymMate.Models;

public partial class CalendarDay : ObservableObject
{
    public DateTime Date { get; init; }
    public string DayName { get; init; } = "";
    public bool IsToday { get; init; }
    public bool IsTraining { get; init; }
    public bool HasAssignment { get; init; }
    public bool IsCurrentMonth { get; init; } = true;
    public bool HasWorkout => IsTraining || HasAssignment;
    public string DayNumber => Date.Day.ToString();

    [ObservableProperty] private bool _isSelected;
}
