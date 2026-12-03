using System;
using System.Collections.Generic;

namespace SecondBrain.Models;

/// <summary>
/// Vollständiges Modell für die rechte Detailseite (inkl. Memoiren-Text, Beziehungen & Dokumenten).
/// </summary>
public sealed class EntityDetail : EntityBase
{
    public string? NotesMarkdown { get; set; }
    public string CustomDataJson { get; set; } = "{}";

    public List<RelationItem> Relations { get; init; } = [];
    public List<DocumentItem> Documents { get; init; } = [];
    public List<ProjectRef> Projects { get; init; } = [];
}
