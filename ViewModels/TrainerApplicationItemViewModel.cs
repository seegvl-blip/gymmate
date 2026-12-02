using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class TrainerApplicationItemViewModel : ObservableObject
{
    private readonly Action<int> _approve;
    private readonly Action<int> _reject;

    public TrainerApplicationItemViewModel(TrainerApplication application,
        Action<int> approve, Action<int> reject)
    {
        _approve = approve;
        _reject = reject;

        Id = application.Id;
        UserId = application.UserId;
        Name = application.Name;
        Initial = application.Initial;
        Age = application.Age;
        City = application.City;
        Gym = application.Gym;
        Specialization = application.Specialization;
        ExperienceText = application.ExperienceText;
        About = application.About;
        Status = application.Status;
        StatusLabel = application.StatusLabel;
        AppliedText = $"Анкета от {TimeAgo.Date(application.CreatedAt)}";
        ReviewedText = application.ReviewedAt is null
            ? AppliedText
            : $"Проверена {TimeAgo.Date(application.ReviewedAt.Value)}";
        ReviewComment = application.ReviewComment;
        Documents = application.Documents
            .Select(document => new DocumentItemViewModel(document.FileName, document.FilePath))
            .ToList();
        DocumentsText = application.DocumentsText;
    }

    public int Id { get; }
    public int UserId { get; }
    public string Name { get; }
    public string Initial { get; }
    public int Age { get; }
    public string City { get; }
    public string Gym { get; }
    public string Specialization { get; }
    public string ExperienceText { get; }
    public string About { get; }
    public string Status { get; }
    public string StatusLabel { get; }
    public string AppliedText { get; }
    public string ReviewedText { get; }
    public string ReviewComment { get; }
    public IReadOnlyList<DocumentItemViewModel> Documents { get; }
    public string DocumentsText { get; }

    public string Title => $"{Name}, {Age}";
    public string LocationLine => string.IsNullOrWhiteSpace(City) ? Gym : $"{City} · {Gym}";
    public bool IsPending => Status == TrainerApplicationStatus.Pending;
    public bool IsApproved => Status == TrainerApplicationStatus.Approved;
    public bool IsRejected => Status == TrainerApplicationStatus.Rejected;
    public bool HasComment => !string.IsNullOrWhiteSpace(ReviewComment);
    public bool HasDocuments => Documents.Count > 0;

    [RelayCommand] private void Approve() => _approve(Id);
    [RelayCommand] private void Reject() => _reject(Id);
}
