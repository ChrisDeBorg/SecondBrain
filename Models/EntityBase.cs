using SecondBrain.ViewModels;
using System;
using System.Text;

namespace SecondBrain.Models;


/// <summary>
/// Schlankes Basismodell für die linke Liste, Inline-Editing, Timeline & Graph.
/// </summary>
public class EntityBase : ViewModelBase
{
    private string _entityType = "Person";
    private string _name = string.Empty;
    private string? _subtitle;
    private string _colorHex = "#5B8DEF";
    private FuzzyTimeSpan? _time;
    private bool _isArchived;

    public string Id { get; init; } = Guid.CreateVersion7().ToString();

    public string EntityType
    {
        get => _entityType;
        set => SetProperty(ref _entityType, value);
    }

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string? Subtitle
    {
        get => _subtitle;
        set => SetProperty(ref _subtitle, value);
    }

    public string ColorHex
    {
        get => _colorHex;
        set => SetProperty(ref _colorHex, value);
    }

    public FuzzyTimeSpan? Time
    {
        get => _time;
        set => SetProperty(ref _time, value);
    }

    public bool IsArchived
    {
        get => _isArchived;
        set => SetProperty(ref _isArchived, value);
    }
    public required DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }

    public override bool Equals(object? obj) =>
    obj is EntityBase other && Id == other.Id;

    public override int GetHashCode() =>
        Id.GetHashCode();

}
