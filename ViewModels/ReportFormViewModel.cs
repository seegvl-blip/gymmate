using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;

namespace GymMate.ViewModels;

public partial class ReportFormViewModel : ObservableObject
{
    private readonly Func<int, string, string, bool> _submit;
    private int _targetUserId;

    public ReportFormViewModel(Func<int, string, string, bool> submit)
    {
        _submit = submit;

        foreach (var reason in ReportReasons.All)
            Reasons.Add(new ReportReasonOption(reason.Value, reason.Label, reason.Description));

        Reasons[0].IsSelected = true;
    }

    public ObservableCollection<ReportReasonOption> Reasons { get; } = new();

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private string _targetName = "";
    [ObservableProperty] private string _comment = "";
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _hasError;
    [ObservableProperty] private bool _isSubmitted;
    [ObservableProperty] private string _successMessage = "";

    public string SelectedReason => Reasons
        .FirstOrDefault(reason => reason.IsSelected)?.Value ?? ReportReasons.Other;

    public void Open(int targetUserId, string targetName)
    {
        _targetUserId = targetUserId;
        TargetName = targetName;
        Comment = "";
        Error = "";
        HasError = false;
        IsSubmitted = false;
        SuccessMessage = "";

        foreach (var reason in Reasons)
            reason.IsSelected = false;

        Reasons[0].IsSelected = true;
        IsOpen = true;
    }

    [RelayCommand]
    private void Close() => IsOpen = false;

    [RelayCommand]
    private void Submit()
    {
        if (IsSubmitted) return;

        Error = "";
        HasError = false;
        if (!_submit(_targetUserId, SelectedReason, Comment))
        {
            Error = "Не удалось отправить жалобу. Возможно, такая жалоба уже открыта.";
            HasError = true;
            return;
        }

        IsSubmitted = true;
        SuccessMessage = "Жалоба отправлена менеджеру. Спасибо, что помогаете поддерживать порядок.";
    }
}

public partial class ReportReasonOption : ObservableObject
{
    public ReportReasonOption(string value, string label, string description)
    {
        Value = value;
        Label = label;
        Description = description;
    }

    public string Value { get; }
    public string Label { get; }
    public string Description { get; }

    [ObservableProperty] private bool _isSelected;
}
