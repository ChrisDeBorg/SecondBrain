
#SecondBrain (Demo Edition)

SecondBrain is a local-first desktop application built with C#/.NET, Avalonia UI, and SQLite for organizing entities, fuzzy time spans, relationships, and long-form Markdown chapters in one workspace.
This public demo repository uses anonymized sample data to showcase the architecture, data layer, and wide-screen UI layout without personal records.

Key Features

• Fuzzy Time Model (FuzzyTimeSpan): Represents exact dates, approximate periods, and broad ranges using earliest, core start/end, and latest boundaries alongside precision metadata.
• Three-Column Chapter & Writing View: Optimized for ultrawide monitors with chapter ordering and status tracking on the left, a centered Markdown editor (820 px reading width) in the center, and linked/suggested entries on the right.
• Automatic Time Matching: Suggests database entries whose time intervals overlap with the active chapter's time span and links them via many-to-many relations.
• Timeline & Relation Views: Dedicated views for chronological browsing and exploring links between entities.
• Markdown Book Export: Exports ordered chapters, subtitles, time ranges, and body text into a single .md file.
• Self-Contained SQLite Storage: Automatic schema initialization (CREATE TABLE IF NOT EXISTS) via Dapper with zero external database setup.

Architecture

• SecondBrain.Models: Domain models (EntityBase, EntityDetail, MemoirChapter, ChapterEntityLink, FuzzyTimeSpan) free of UI dependencies.
• SecondBrain.Data: SQLite connection handling, schema setup, and Dapper repositories (MemoirRepository) using consistent PascalCase table and column names.
• SecondBrain (Desktop UI): Avalonia UI views with compiled bindings (x:DataType), custom INotifyPropertyChanged base view models, and partial view-model organization (MainWindowViewModel.Memoirs.cs).

Tech Stack

• Language & Runtime: C# / .NET
• UI Framework: Avalonia UI (Compiled Bindings, Dark Theme)
• Database & Data Access: SQLite (Microsoft.Data.Sqlite) + Dapper
• Format: Local Markdown import/export

Screenshots

• docs/screenshots/chapters-ultrawide.png (Three-column chapter editor and context panel)
• docs/screenshots/entities-detail.png (Entity list and detail editor)
• docs/screenshots/timeline.png (Chronological timeline view)

Getting Started

1. Clone the repository and open the solution in Visual Studio or JetBrains Rider (or use the .NET CLI).
2. Restore packages and run the desktop project:bash
dotnet restore
dotnet run
Verwende Code mit Vorsicht.
3. On first launch, the SQLite schema (MemoirChapters, ChapterEntityLinks, and core entity tables) is created automatically with anonymized sample records.

Context & License

Developed between 2024 and 2026 as an unpaid independent engineering and learning project focused on maintainable desktop architecture, SQLite data modeling, and local-first workflows. Licensed under the Apache 2.0 License (see LICENSE if included).
