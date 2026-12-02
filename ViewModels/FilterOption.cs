using CommunityToolkit.Mvvm.ComponentModel;

namespace GymMate.ViewModels;

public partial class FilterOption : ObservableObject
{
    private readonly Action _changed;

    public FilterOption(string value, string label, Action changed)
    {
        Value = value;
        Label = label;
        _changed = changed;
    }

    public string Value { get; }
    public string Label { get; }

    [ObservableProperty] private bool _isSelected;

    partial void OnIsSelectedChanged(bool value) => _changed();
}
