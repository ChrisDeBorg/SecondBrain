namespace SecondBrain.Models;

public sealed record ProjectRef(
    string ProjectId,
    string Title,
    string ColorHex,
    string? ContextRole
);
