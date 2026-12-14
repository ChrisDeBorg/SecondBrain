-- ============================================================================
-- PRAGMAS: Maximale Performance, Datenintegrität & sauberer Multi-Read-Zugriff
-- ============================================================================
PRAGMA journal_mode = WAL;
PRAGMA synchronous = NORMAL;
PRAGMA foreign_keys = ON;
PRAGMA temp_store = MEMORY;

-- ============================================================================
-- 1. GLOBALE ENTITÄTEN (EntityBase + Detaildaten)
--    Alles, was existiert: Du selbst, Personen, Organisationen, Orte, Ereignisse, Bücher
-- ============================================================================
CREATE TABLE IF NOT EXISTS Entities (
    Id              TEXT PRIMARY KEY NOT NULL, -- GUID oder ULID (sortierbar)
    EntityType      TEXT NOT NULL,             -- z.B. 'Person', 'Organisation', 'Ereignis', 'Ort', 'Buch', 'Gedanke'
    Name            TEXT NOT NULL,             -- Haupttitel / Name (für die schnelle Liste)
    Subtitle        TEXT,                      -- Kurzbeschreibung / Rolle (z.B. "Ehemaliger Arbeitgeber", "Kindheitsfreund")
    ColorHex        TEXT DEFAULT '#5B8DEF',    -- Farbe für Timeline & Graph
    
    -- Zeitliche Einordnung (dein FuzzyTimeSpan-Modell für schnelle SQL-Range-Queries)
    TimeEarliest    REAL,                      -- Astronomisches Jahr (frühester Beginn)
    TimeCoreStart   REAL,                      -- Wahrscheinlichster Beginn
    TimeCoreEnd     REAL,                      -- Wahrscheinlichstes Ende
    TimeLatest      REAL,                      -- Spätestes Ende
    TimePrecision   TEXT,                      -- 'Exact', 'Day', 'Month', 'Season', 'Year', 'Approximate'
    TimeDisplay     TEXT,                      -- Menschenlesbar, z.B. "18.04.1975 12:02" oder "Herbst 2026"

    -- Detailseite (Werdegang, ausführliche Memoiren-Texte, Reflexionen)
    NotesMarkdown   TEXT,                      -- Ausführlicher Freitext / Biografie / Gedanken
    CustomDataJson  TEXT DEFAULT '{}',         -- Flexible Zusatzfelder je Typ (z.B. Geburtsort, Adresse, Autor)

    -- Metadaten
    IsArchived      INTEGER NOT NULL DEFAULT 0,
    CreatedAt       TEXT NOT NULL,             -- ISO-8601 UTC
    UpdatedAt       TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS IX_Entities_Type ON Entities(EntityType);
CREATE INDEX IF NOT EXISTS IX_Entities_Time ON Entities(TimeEarliest, TimeLatest);
CREATE INDEX IF NOT EXISTS IX_Entities_Name ON Entities(Name COLLATE NOCASE);

-- ============================================================================
-- 2. PROJEKTE (Themen-Bündel wie "Meine Memoiren", "Beruflicher Werdegang", "Garten")
-- ============================================================================
CREATE TABLE IF NOT EXISTS Projects (
    Id              TEXT PRIMARY KEY NOT NULL,
    Title           TEXT NOT NULL,
    Description     TEXT,
    ColorHex        TEXT DEFAULT '#4CAF50',
    SortOrder       INTEGER NOT NULL DEFAULT 0,
    CreatedAt       TEXT NOT NULL,
    UpdatedAt       TEXT NOT NULL
);

-- Verknüpfung: Welche globalen Entitäten gehören zu welchem Projekt?
CREATE TABLE IF NOT EXISTS ProjectEntities (
    ProjectId       TEXT NOT NULL,
    EntityId        TEXT NOT NULL,
    ContextRole     TEXT,                      -- Rolle speziell in diesem Projekt (z.B. "Schlüsselfigur Kapitel 2")
    ContextNotes    TEXT,                      -- Projektspezifische Notiz, ohne die globale Entität zu überladen
    SortOrder       INTEGER NOT NULL DEFAULT 0,
    AddedAt         TEXT NOT NULL,

    PRIMARY KEY (ProjectId, EntityId),
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id) ON DELETE CASCADE,
    FOREIGN KEY (EntityId)  REFERENCES Entities(Id) ON DELETE CASCADE
);

-- ============================================================================
-- 3. BEZIEHUNGEN (Gerichtete & zeitlich verortbare Kanten für Graph & Timeline)
-- ============================================================================
CREATE TABLE IF NOT EXISTS Relations (
    Id              TEXT PRIMARY KEY NOT NULL,
    SourceEntityId  TEXT NOT NULL,
    TargetEntityId  TEXT NOT NULL,
    RelationType    TEXT NOT NULL,             -- z.B. 'arbeitete bei', 'befreundet mit', 'führte zu', 'widerspricht'
    Description     TEXT,                      -- Warum besteht diese Verbindung? (Deine Reflexion dazu)
    Strength        INTEGER DEFAULT 1,         -- Gewichtung (1-5) für Graph-Layout & Linienstärke

    -- Optionaler Zeitraum der Beziehung (z.B. Dauer einer Anstellung oder Freundschaft)
    TimeEarliest    REAL,
    TimeCoreStart   REAL,
    TimeCoreEnd     REAL,
    TimeLatest      REAL,
    TimeDisplay     TEXT,

    CreatedAt       TEXT NOT NULL,

    FOREIGN KEY (SourceEntityId) REFERENCES Entities(Id) ON DELETE CASCADE,
    FOREIGN KEY (TargetEntityId) REFERENCES Entities(Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_Relations_Source ON Relations(SourceEntityId);
CREATE INDEX IF NOT EXISTS IX_Relations_Target ON Relations(TargetEntityId);

-- ============================================================================
-- 4. DOKUMENTE (Lokales Datei-Archiv: PDFs, Scans, Briefe, Fotos)
-- ============================================================================
CREATE TABLE IF NOT EXISTS Documents (
    Id              TEXT PRIMARY KEY NOT NULL,
    Title           TEXT NOT NULL,
    RelativePath    TEXT NOT NULL,             -- Relativ zum Vault-Ordner, z.B. "2026/zeugnis_1995.pdf"
    MimeType        TEXT,                      -- z.B. 'application/pdf', 'image/jpeg', 'text/markdown'
    FileSizeBytes   INTEGER,
    Sha256Hash      TEXT,                      -- Integritätsprüfung & Duplikat-Erkennung
    ExtractedText   TEXT,                      -- Optionaler OCR-/Volltext für die Suche
    Notes           TEXT,                      -- Deine Gedanken zu diesem Dokument

    -- Optionales Dokumentendatum
    TimeCoreStart   REAL,
    TimeDisplay     TEXT,

    CreatedAt       TEXT NOT NULL
);

-- Viele-zu-Viele: Ein Dokument kann an mehreren Entitäten hängen (z.B. an dir UND einer Firma)
CREATE TABLE IF NOT EXISTS EntityDocuments (
    EntityId        TEXT NOT NULL,
    DocumentId      TEXT NOT NULL,
    Caption         TEXT,                      -- z.B. "Dienstzeugnis vom Abschluss"

    PRIMARY KEY (EntityId, DocumentId),
    FOREIGN KEY (EntityId)   REFERENCES Entities(Id) ON DELETE CASCADE,
    FOREIGN KEY (DocumentId) REFERENCES Documents(Id) ON DELETE CASCADE
);

-- ============================================================================
-- 5. TAGS (Querschnittsthemen über alles hinweg, z.B. "Loslassen", "Innsbruck")
-- ============================================================================
CREATE TABLE IF NOT EXISTS Tags (
    Id              TEXT PRIMARY KEY NOT NULL,
    Name            TEXT NOT NULL UNIQUE COLLATE NOCASE,
    ColorHex        TEXT DEFAULT '#888888'
);

CREATE TABLE IF NOT EXISTS EntityTags (
    EntityId        TEXT NOT NULL,
    TagId           TEXT NOT NULL,
    PRIMARY KEY (EntityId, TagId),
    FOREIGN KEY (EntityId) REFERENCES Entities(Id) ON DELETE CASCADE,
    FOREIGN KEY (TagId)    REFERENCES Tags(Id) ON DELETE CASCADE
);

-- ============================================================================
-- 6. INTEGRIERTE VOLLTEXTSUCHE (SQLite FTS5 mit automatischen Sync-Triggern)
-- ============================================================================
CREATE VIRTUAL TABLE IF NOT EXISTS EntitiesFts USING fts5(
    EntityId UNINDEXED,
    Name,
    Subtitle,
    NotesMarkdown,
    TimeDisplay,
    tokenize = 'unicode61 remove_diacritics 2'
);

CREATE TRIGGER IF NOT EXISTS TR_Entities_AfterInsert AFTER INSERT ON Entities BEGIN
    INSERT INTO EntitiesFts (EntityId, Name, Subtitle, NotesMarkdown, TimeDisplay)
    VALUES (NEW.Id, NEW.Name, NEW.Subtitle, NEW.NotesMarkdown, NEW.TimeDisplay);
END;

CREATE TRIGGER IF NOT EXISTS TR_Entities_AfterUpdate AFTER UPDATE ON Entities BEGIN
    DELETE FROM EntitiesFts WHERE EntityId = OLD.Id;
    INSERT INTO EntitiesFts (EntityId, Name, Subtitle, NotesMarkdown, TimeDisplay)
    VALUES (NEW.Id, NEW.Name, NEW.Subtitle, NEW.NotesMarkdown, NEW.TimeDisplay);
END;

CREATE TRIGGER IF NOT EXISTS TR_Entities_AfterDelete AFTER DELETE ON Entities BEGIN
    DELETE FROM EntitiesFts WHERE EntityId = OLD.Id;
END;

CREATE TABLE IF NOT EXISTS MemoirChapters (
    Id TEXT PRIMARY KEY,
    Title TEXT NOT NULL,
    Subtitle TEXT NULL,
    SortOrder INTEGER NOT NULL DEFAULT 0,
    Status TEXT NOT NULL DEFAULT 'Entwurf',
    ContentMarkdown TEXT NOT NULL DEFAULT '',
    TimeEarliest REAL NULL,
    TimeCoreStart REAL NULL,
    TimeCoreEnd REAL NULL,
    TimeLatest REAL NULL,
    TimePrecision TEXT NULL,
    TimeDisplay TEXT NULL,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ChapterEntityLinks (
    ChapterId TEXT NOT NULL,
    EntityId TEXT NOT NULL,
    RoleOrNote TEXT NULL,
    PRIMARY KEY (ChapterId, EntityId),
    FOREIGN KEY (ChapterId) REFERENCES MemoirChapters(Id) ON DELETE CASCADE,
    FOREIGN KEY (EntityId) REFERENCES Entities(Id) ON DELETE CASCADE
);

