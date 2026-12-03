namespace SecondBrain.Models;

public sealed record DocumentItem(
    string Id,
    string Title,
    string RelativePath,
    string? MimeType,
    string? Caption,
    string? Notes
);
