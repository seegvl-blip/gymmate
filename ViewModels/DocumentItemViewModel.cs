using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class DocumentItemViewModel : ObservableObject
{
    private readonly Action<DocumentItemViewModel>? _remove;

    public DocumentItemViewModel(string fileName, string filePath,
        bool canRemove = false, Action<DocumentItemViewModel>? remove = null)
    {
        FileName = fileName;
        FilePath = filePath;
        CanRemove = canRemove;
        _remove = remove;
    }

    public string FileName { get; }
    public string FilePath { get; }
    public bool CanRemove { get; }

    [RelayCommand] private void Open() => DocumentStorage.Open(FilePath);
    [RelayCommand] private void Remove() => _remove?.Invoke(this);
}
