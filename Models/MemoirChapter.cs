using System;
using System.Collections.Generic;
using System.Text;

namespace SecondBrain.Models;

public sealed class MemoirChapter
{
    public required string Id { get; init; }
    public required string Title { get; set; }
    public string? Subtitle { get; set; }
    public long SortOrder { get; set; }
    public string Status { get; set; } = "Entwurf"; // Entwurf | In Arbeit | Fertig
    public string ContentMarkdown { get; set; } = string.Empty;
    public FuzzyTimeSpan? Time { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed record ChapterEntityLink(
    string ChapterId,
    string EntityId,
    string? RoleOrNote
);