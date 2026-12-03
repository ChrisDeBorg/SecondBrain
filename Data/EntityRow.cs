namespace SecondBrain.Data;


// Interne DTO-Zeile zum sauberen Mapping von SQLite-Spalten auf FuzzyTimeSpan
internal class EntityRow
{
    public string Id { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string ColorHex { get; set; } = "#5B8DEF";
    public double? TimeEarliest { get; set; }
    public double? TimeCoreStart { get; set; }
    public double? TimeCoreEnd { get; set; }
    public double? TimeLatest { get; set; }
    public string? TimePrecision { get; set; }
    public string? TimeDisplay { get; set; }
    public string? NotesMarkdown { get; set; }
    public string? CustomDataJson { get; set; }
    public int IsArchived { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public string UpdatedAt { get; set; } = string.Empty;
}

