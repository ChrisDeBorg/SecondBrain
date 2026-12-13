using Dapper;
using SecondBrain.Models;
using SecondBrain.Time;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace SecondBrain.Data;

public sealed partial class MemoirRepository(SqliteDatabase db)
{
    private static (string? Track, bool PinToTop) ReadTimelineMetadata(string? customDataJson)
    {
        if (string.IsNullOrWhiteSpace(customDataJson) || customDataJson == "{}")
            return (null, false);

        try
        {
            using var doc = JsonDocument.Parse(customDataJson);
            var root = doc.RootElement;

            string? track = root.TryGetProperty("Track", out var t) && t.ValueKind == JsonValueKind.String
                ? t.GetString()
                : null;

            bool pinToTop = root.TryGetProperty("PinToTop", out var p) && p.ValueKind == JsonValueKind.True;

            return (track, pinToTop);
        }
        catch
        {
            return (null, false);
        }
    }

    // =========================================================================
    // 1. SCHNELLE LISTE (Für linkes Menü & Inline-Editing)
    // =========================================================================
    public async Task<List<EntityBase>> GetEntityListAsync(string? entityType = null, string? projectId = null)
    {
        await using var conn = await db.OpenConnectionAsync();

        string sql = projectId is not null
            ? """
              SELECT e.Id, e.EntityType, e.Name, e.Subtitle, e.ColorHex,
                     e.TimeEarliest, e.TimeCoreStart, e.TimeCoreEnd, e.TimeLatest, e.TimePrecision, e.TimeDisplay,
                     e.IsArchived
              FROM Entities e
              INNER JOIN ProjectEntities pe ON pe.EntityId = e.Id
              WHERE pe.ProjectId = @ProjectId AND e.IsArchived = 0
                AND (@EntityType IS NULL OR e.EntityType = @EntityType)
              ORDER BY pe.SortOrder ASC, e.Name COLLATE NOCASE ASC
              """
            : """
              SELECT Id, EntityType, Name, Subtitle, ColorHex,
                     TimeEarliest, TimeCoreStart, TimeCoreEnd, TimeLatest, TimePrecision, TimeDisplay,
                     IsArchived
              FROM Entities
              WHERE IsArchived = 0
                AND (@EntityType IS NULL OR EntityType = @EntityType)
              ORDER BY COALESCE(TimeCoreStart, 999999) ASC, Name COLLATE NOCASE ASC
              """;

        var rows = await conn.QueryAsync<EntityRow>(sql, new { EntityType = entityType, ProjectId = projectId });
        return rows.Select(MapToBase).ToList();
    }

    // =========================================================================
    // 2. INLINE-UPDATE (Wenn du direkt in der linken Liste Titel, Typ oder Zeit änderst)
    // =========================================================================
    public async Task UpdateEntityBaseAsync(EntityBase entity)
    {
        await using var conn = await db.OpenConnectionAsync();

        const string sql = """
            UPDATE Entities SET
                EntityType    = @EntityType,
                Name          = @Name,
                Subtitle      = @Subtitle,
                ColorHex      = @ColorHex,
                TimeEarliest  = @TimeEarliest,
                TimeCoreStart = @TimeCoreStart,
                TimeCoreEnd   = @TimeCoreEnd,
                TimeLatest    = @TimeLatest,
                TimePrecision = @TimePrecision,
                TimeDisplay   = @TimeDisplay,
                UpdatedAt     = @UpdatedAt
            WHERE Id = @Id
            """;

        await conn.ExecuteAsync(sql, new
        {
            entity.Id,
            entity.EntityType,
            entity.Name,
            entity.Subtitle,
            entity.ColorHex,
            TimeEarliest = entity.Time?.EarliestStart,
            TimeCoreStart = entity.Time?.CoreStart,
            TimeCoreEnd = entity.Time?.CoreEnd,
            TimeLatest = entity.Time?.LatestEnd,
            TimePrecision = entity.Time?.Precision.ToString(),
            TimeDisplay = entity.Time?.DisplayText,
            UpdatedAt = DateTime.UtcNow.ToString("O")
        });
    }

    // =========================================================================
    // 3. DETAILSEITE LADEN & SPEICHERN
    // =========================================================================
    public async Task<EntityDetail?> GetEntityDetailAsync(string id)
    {
        await using var conn = await db.OpenConnectionAsync();

        var row = await conn.QuerySingleOrDefaultAsync<EntityRow>(
            "SELECT * FROM Entities WHERE Id = @Id", new { Id = id });

        if (row is null) return null;

        var detail = new EntityDetail
        {
            Id = row.Id,
            EntityType = row.EntityType,
            Name = row.Name,
            Subtitle = row.Subtitle,
            ColorHex = row.ColorHex,
            Time = MapTime(row),
            IsArchived = row.IsArchived != 0,
            NotesMarkdown = row.NotesMarkdown,
            CustomDataJson = row.CustomDataJson ?? "{}",
            CreatedAt = DateTime.Parse(row.CreatedAt),
            UpdatedAt = DateTime.Parse(row.UpdatedAt)
        };

        // Alle ein- und ausgehenden Beziehungen laden
        const string relSql = """
            SELECT r.Id, r.SourceEntityId, s.Name AS SourceName,
                   r.TargetEntityId, t.Name AS TargetName,
                   r.RelationType, r.Description, r.Strength,
                   r.TimeEarliest, r.TimeCoreStart, r.TimeCoreEnd, r.TimeLatest, r.TimeDisplay
            FROM Relations r
            JOIN Entities s ON s.Id = r.SourceEntityId
            JOIN Entities t ON t.Id = r.TargetEntityId
            WHERE r.SourceEntityId = @Id OR r.TargetEntityId = @Id
            """;

        var relRows = await conn.QueryAsync<dynamic>(relSql, new { Id = id });
        foreach (var r in relRows)
        {
            FuzzyTimeSpan? relTime = r.TimeCoreStart is double cs
                ? new FuzzyTimeSpan((double)r.TimeEarliest, cs, (double)r.TimeCoreEnd, (double)r.TimeLatest, TimePrecision.Range, (string?)r.TimeDisplay ?? "")
                : null;

            detail.Relations.Add(new RelationItem(
                (string)r.Id, (string)r.SourceEntityId, (string)r.SourceName,
                (string)r.TargetEntityId, (string)r.TargetName,
                (string)r.RelationType, (string?)r.Description, (int)r.Strength, relTime
            ));
        }

        // Verknüpfte Dokumente laden
        const string docSql = """
            SELECT d.Id, d.Title, d.RelativePath, d.MimeType, ed.Caption, d.Notes
            FROM Documents d
            JOIN EntityDocuments ed ON ed.DocumentId = d.Id
            WHERE ed.EntityId = @Id
            """;
        detail.Documents.AddRange(await conn.QueryAsync<DocumentItem>(docSql, new { Id = id }));

        // Zugehörige Projekte laden
        const string projSql = """
            SELECT p.Id AS ProjectId, p.Title, p.ColorHex, pe.ContextRole
            FROM Projects p
            JOIN ProjectEntities pe ON pe.ProjectId = p.Id
            WHERE pe.EntityId = @Id
            """;
        detail.Projects.AddRange(await conn.QueryAsync<ProjectRef>(projSql, new { Id = id }));

        return detail;
    }

    public async Task UpsertEntityDetailAsync(EntityDetail entity)
    {
        await using var conn = await db.OpenConnectionAsync();
        string now = DateTime.UtcNow.ToString("O");

        const string sql = """
            INSERT INTO Entities (
                Id, EntityType, Name, Subtitle, ColorHex,
                TimeEarliest, TimeCoreStart, TimeCoreEnd, TimeLatest, TimePrecision, TimeDisplay,
                NotesMarkdown, CustomDataJson, IsArchived, CreatedAt, UpdatedAt
            ) VALUES (
                @Id, @EntityType, @Name, @Subtitle, @ColorHex,
                @TimeEarliest, @TimeCoreStart, @TimeCoreEnd, @TimeLatest, @TimePrecision, @TimeDisplay,
                @NotesMarkdown, @CustomDataJson, @IsArchived, @CreatedAt, @UpdatedAt
            )
            ON CONFLICT(Id) DO UPDATE SET
                EntityType     = excluded.EntityType,
                Name           = excluded.Name,
                Subtitle       = excluded.Subtitle,
                ColorHex       = excluded.ColorHex,
                TimeEarliest   = excluded.TimeEarliest,
                TimeCoreStart  = excluded.TimeCoreStart,
                TimeCoreEnd    = excluded.TimeCoreEnd,
                TimeLatest     = excluded.TimeLatest,
                TimePrecision  = excluded.TimePrecision,
                TimeDisplay    = excluded.TimeDisplay,
                NotesMarkdown  = excluded.NotesMarkdown,
                CustomDataJson = excluded.CustomDataJson,
                IsArchived     = excluded.IsArchived,
                UpdatedAt      = excluded.UpdatedAt
            """;

        await conn.ExecuteAsync(sql, new
        {
            entity.Id,
            entity.EntityType,
            entity.Name,
            entity.Subtitle,
            entity.ColorHex,
            TimeEarliest = entity.Time?.EarliestStart,
            TimeCoreStart = entity.Time?.CoreStart,
            TimeCoreEnd = entity.Time?.CoreEnd,
            TimeLatest = entity.Time?.LatestEnd,
            TimePrecision = entity.Time?.Precision.ToString(),
            TimeDisplay = entity.Time?.DisplayText,
            entity.NotesMarkdown,
            entity.CustomDataJson,
            IsArchived = entity.IsArchived ? 1 : 0,
            CreatedAt = entity.CreatedAt.ToString("O"),
            UpdatedAt = now
        });
    }

    // =========================================================================
    // 4. TIMELINE-VIEWPORT & FTS5-VOLLTEXTSUCHE
    // =========================================================================
    public async Task<List<EntityBase>> GetEntitiesInTimeRangeAsync(double visibleStart, double visibleEnd)
    {
        await using var conn = await db.OpenConnectionAsync();

        const string sql = """
            SELECT Id, EntityType, Name, Subtitle, ColorHex,
                   TimeEarliest, TimeCoreStart, TimeCoreEnd, TimeLatest, TimePrecision, TimeDisplay,
                   IsArchived
            FROM Entities
            WHERE IsArchived = 0
              AND TimeEarliest IS NOT NULL
              AND TimeLatest >= @VisibleStart
              AND TimeEarliest <= @VisibleEnd
            ORDER BY TimeCoreStart ASC
            """;

        var rows = await conn.QueryAsync<EntityRow>(sql, new { VisibleStart = visibleStart, VisibleEnd = visibleEnd });
        return rows.Select(MapToBase).ToList();
    }
    public async Task<List<TimelineEntry>> GetTimelineEntriesAsync()
    {
        await using var conn = await db.OpenConnectionAsync();

        const string sql = """
            SELECT Id, EntityType, Name, ColorHex,
                   TimeEarliest, TimeCoreStart, TimeCoreEnd, TimeLatest, TimePrecision, TimeDisplay,
                   CustomDataJson
            FROM Entities
            WHERE IsArchived = 0
              AND TimeCoreStart IS NOT NULL
            ORDER BY TimeCoreStart ASC
            """;

        var rows = await conn.QueryAsync<EntityRow>(sql);
        var result = new List<TimelineEntry>();

        foreach (var r in rows)
        {
            var span = MapTime(r);
            if (span is null) continue;

            var color = Avalonia.Media.Color.TryParse(r.ColorHex, out var c)
                ? c
                : Avalonia.Media.Colors.CornflowerBlue;

            var (track, pinToTop) = ReadTimelineMetadata(r.CustomDataJson);

            result.Add(new TimelineEntry(
                r.Id,
                r.Name,
                r.EntityType,
                span.Value,
                color,
                Track: track,
                PinToTop: pinToTop
            ));
        }

        return result;
    }


    public async Task<List<EntityBase>> SearchFullTextAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return await GetEntityListAsync();

        await using var conn = await db.OpenConnectionAsync();

        // FTS5 Präfix-Suche (z.B. "Innsb*" findet "Innsbruck")
        string ftsQuery = string.Join(" ", query
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(term => $"\"{term.Replace("\"", "")}\"*"));

        const string sql = """
            SELECT e.Id, e.EntityType, e.Name, e.Subtitle, e.ColorHex,
                   e.TimeEarliest, e.TimeCoreStart, e.TimeCoreEnd, e.TimeLatest, e.TimePrecision, e.TimeDisplay,
                   e.IsArchived
            FROM Entities e
            INNER JOIN EntitiesFts fts ON fts.EntityId = e.Id
            WHERE EntitiesFts MATCH @FtsQuery AND e.IsArchived = 0
            ORDER BY rank
            """;

        var rows = await conn.QueryAsync<EntityRow>(sql, new { FtsQuery = ftsQuery });
        return rows.Select(MapToBase).ToList();
    }

    // =========================================================================
    // HILFSMETHODEN
    // =========================================================================
    private static EntityBase MapToBase(EntityRow r) => new()
    {
        Id = r.Id,
        EntityType = r.EntityType,
        Name = r.Name,
        Subtitle = r.Subtitle,
        ColorHex = r.ColorHex,
        Time = MapTime(r),
        IsArchived = r.IsArchived != 0,
        CreatedAt = DateTime.TryParse(r.CreatedAt, out var dt) ? dt : DateTime.UtcNow
    };

    private static FuzzyTimeSpan? MapTime(EntityRow r)
    {
        if (r.TimeCoreStart is not double cs) return null;

        var precision = Enum.TryParse<TimePrecision>(r.TimePrecision, out var p)
            ? p
            : TimePrecision.Approximate;

        return new FuzzyTimeSpan(
            r.TimeEarliest ?? cs,
            cs,
            r.TimeCoreEnd ?? cs,
            r.TimeLatest ?? cs,
            precision,
            r.TimeDisplay ?? AstroTimeConverter.Format(cs)
        );
    }

    public async Task<IEnumerable<RelationItem>> GetAllRelationsAsync()
    {
        await using var conn = await db.OpenConnectionAsync();
        const string sql = """
            SELECT r.Id, r.SourceEntityId, s.Name AS SourceName,
                   r.TargetEntityId, t.Name AS TargetName,
                   r.RelationType, r.Description, r.Strength,
                   r.TimeEarliest, r.TimeCoreStart, r.TimeCoreEnd, r.TimeLatest, r.TimeDisplay
            FROM Relations r
            JOIN Entities s ON s.Id = r.SourceEntityId
            JOIN Entities t ON t.Id = r.TargetEntityId
            """;
        var rows = await conn.QueryAsync<dynamic>(sql);
        return rows.Select(r =>
        {
            FuzzyTimeSpan? relTime = r.TimeCoreStart is double cs
                ? new FuzzyTimeSpan((double)r.TimeEarliest, cs, (double)r.TimeCoreEnd, (double)r.TimeLatest, TimePrecision.Range, (string?)r.TimeDisplay ?? "")
                : null;
            return new RelationItem(
                (string)r.Id,
                (string)r.SourceEntityId,
                (string)r.SourceName,
                (string)r.TargetEntityId,
                (string)r.TargetName,
                (string)r.RelationType,
                (string?)r.Description,
                (int)r.Strength,
                relTime
            );
        });
    }

    public async Task<IEnumerable<RelationItem>> GetRelationsForEntityAsync(string entityId)
    {
        await using var conn = await db.OpenConnectionAsync();
        const string sql = """
            SELECT r.Id, r.SourceEntityId, s.Name AS SourceName,
                   r.TargetEntityId, t.Name AS TargetName,
                   r.RelationType, r.Description, r.Strength,
                   r.TimeEarliest, r.TimeCoreStart, r.TimeCoreEnd, r.TimeLatest, r.TimeDisplay
            FROM Relations r
            JOIN Entities s ON s.Id = r.SourceEntityId
            JOIN Entities t ON t.Id = r.TargetEntityId
            WHERE r.SourceEntityId = @EntityId OR r.TargetEntityId = @EntityId
            """;
        var rows = await conn.QueryAsync<dynamic>(sql, new { EntityId = entityId });
        return rows.Select(r =>
        {
            FuzzyTimeSpan? relTime = r.TimeCoreStart is double cs
                ? new FuzzyTimeSpan((double)r.TimeEarliest, cs, (double)r.TimeCoreEnd, (double)r.TimeLatest, TimePrecision.Range, (string?)r.TimeDisplay ?? "")
                : null;
            return new RelationItem(
                (string)r.Id,
                (string)r.SourceEntityId,
                (string)r.SourceName,
                (string)r.TargetEntityId,
                (string)r.TargetName,
                (string)r.RelationType,
                (string?)r.Description,
                (int)r.Strength,
                relTime
            );
        });
    }

    public async Task<RelationItem> AddRelationAsync(
    string sourceEntityId,
    string targetEntityId,
    string relationType,
    string? description = null,
    int strength = 2,
    FuzzyTimeSpan? time = null)
    {
        await using var conn = await db.OpenConnectionAsync();

        string id = Guid.CreateVersion7().ToString();
        string now = DateTime.UtcNow.ToString("O");

        const string insertSql = """
        INSERT INTO Relations (
            Id, SourceEntityId, TargetEntityId, RelationType, Description, Strength,
            TimeEarliest, TimeCoreStart, TimeCoreEnd, TimeLatest, TimeDisplay, CreatedAt
        ) VALUES (
            @Id, @SourceEntityId, @TargetEntityId, @RelationType, @Description, @Strength,
            @TimeEarliest, @TimeCoreStart, @TimeCoreEnd, @TimeLatest, @TimeDisplay, @CreatedAt
        )
        """;

        await conn.ExecuteAsync(insertSql, new
        {
            Id = id,
            SourceEntityId = sourceEntityId,
            TargetEntityId = targetEntityId,
            RelationType = relationType.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Strength = Math.Clamp(strength, 1, 5),
            TimeEarliest = time?.EarliestStart,
            TimeCoreStart = time?.CoreStart,
            TimeCoreEnd = time?.CoreEnd,
            TimeLatest = time?.LatestEnd,
            TimeDisplay = time?.DisplayText,
            CreatedAt = now
        });

        // Namen für die sofortige Anzeige abrufen
        string sourceName = await conn.QuerySingleAsync<string>("SELECT Name FROM Entities WHERE Id = @Id", new { Id = sourceEntityId });
        string targetName = await conn.QuerySingleAsync<string>("SELECT Name FROM Entities WHERE Id = @Id", new { Id = targetEntityId });

        return new RelationItem(
            id, sourceEntityId, sourceName, targetEntityId, targetName,
            relationType.Trim(), description, strength, time
        );
    }

    public async Task DeleteRelationAsync(string relationId)
    {
        await using var conn = await db.OpenConnectionAsync();
        await conn.ExecuteAsync("DELETE FROM Relations WHERE Id = @Id", new { Id = relationId });
    }

}
