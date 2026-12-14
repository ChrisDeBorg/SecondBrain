using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SecondBrain.Models;

public sealed class MemoirChapter : INotifyPropertyChanged
{
    public required string Id { get; init; }

    private string _title = string.Empty;
    public required string Title
    {
        get => _title;
        set => SetField(ref _title, value);
    }

    private string? _subtitle;
    public string? Subtitle
    {
        get => _subtitle;
        set => SetField(ref _subtitle, value);
    }

    private int _sortOrder;
    public int SortOrder
    {
        get => _sortOrder;
        set => SetField(ref _sortOrder, value);
    }

    private string _status = "Entwurf";
    public string Status
    {
        get => _status;
        set => SetField(ref _status, value);
    }

    private string _contentMarkdown = string.Empty;
    public string ContentMarkdown
    {
        get => _contentMarkdown;
        set => SetField(ref _contentMarkdown, value);
    }

    private FuzzyTimeSpan? _time;
    public FuzzyTimeSpan? Time
    {
        get => _time;
        set => SetField(ref _time, value);
    }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}


public sealed record ChapterEntityLink(
    string ChapterId,
    string EntityId,
    string? RoleOrNote
);