namespace SecondBrain.Models;

public sealed record RelationItem(
    string Id,
    string SourceEntityId,
    string SourceName,
    string TargetEntityId,
    string TargetName,
    string RelationType,
    string? Description,
    int Strength,
    FuzzyTimeSpan? Time
);
