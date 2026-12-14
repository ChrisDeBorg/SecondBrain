using CommunityToolkit.Mvvm.Input;
using SecondBrain.Models;
using SecondBrain.Time;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace SecondBrain.ViewModels;

public partial class MainWindowViewModel
{
    public ObservableCollection<MemoirChapter> Chapters { get; } = [];
    public ObservableCollection<EntityBase> LinkedChapterEntities { get; } = [];
    public ObservableCollection<EntityBase> SuggestedChapterEntities { get; } = [];

    public IReadOnlyList<string> ChapterStatuses { get; } = ["Entwurf", "In Arbeit", "Fertig"];

    private MemoirChapter? _selectedChapter;
    public MemoirChapter? SelectedChapter
    {
        get => _selectedChapter;
        set
        {
            if (SetProperty(ref _selectedChapter, value))
                OnSelectedChapterChanged(value);
        }
    }

    private string _chapterTimeInput = string.Empty;
    public string ChapterTimeInput
    {
        get => _chapterTimeInput;
        set => SetProperty(ref _chapterTimeInput, value);
    }

    private EntityDetail? _previewEntityDetail;
    public EntityDetail? PreviewEntityDetail
    {
        get => _previewEntityDetail;
        set => SetProperty(ref _previewEntityDetail, value);
    }

    private int _chapterWordCount;
    public int ChapterWordCount
    {
        get => _chapterWordCount;
        set => SetProperty(ref _chapterWordCount, value);
    }

    public ICommand AddChapterCommand => new AsyncRelayCommand(AddChapterAsync);
    public ICommand SaveChapterCommand => new AsyncRelayCommand(SaveChapterAsync);
    public ICommand DeleteChapterCommand => new AsyncRelayCommand(DeleteChapterAsync);
    public ICommand MoveChapterUpCommand => new AsyncRelayCommand(MoveChapterUpAsync);
    public ICommand MoveChapterDownCommand => new AsyncRelayCommand(MoveChapterDownAsync);
    public ICommand LinkEntityToChapterCommand => new AsyncRelayCommand<EntityBase>(LinkEntityToChapterAsync);
    public ICommand UnlinkEntityFromChapterCommand => new AsyncRelayCommand<EntityBase>(UnlinkEntityFromChapterAsync);
    public ICommand InspectChapterEntityCommand => new AsyncRelayCommand<EntityBase>(InspectChapterEntityAsync);


    public ICommand GenerateChaptersFromDashasCommand => new AsyncRelayCommand(GenerateChaptersFromDashasAsync);

    private async Task GenerateChaptersFromDashasAsync()
    {
        var templates = new (string Id, int Order, string Title, string Subtitle, string TimeText, string Status, string MahadashaId, string StarterMarkdown)[]
        {
        (
            "chapter-01-jupiter",
            1,
            "Kapitel 1: Kindheit & Aufbruch",
            "Jupiter Mahadasha – Wurzeln, Prägung und frühe Neugier",
            "1975-04-18 - 1985-06-25",
            "Entwurf",
            "dasha-01-jupiter",
            "### Leitmotiv: Jupiter (Guru)\n*Wachstum, Sinnorientierung, frühe Prägungen und Familie.*\n\n- **Erste Erinnerungen:** \n- **Prägende Orte & Menschen:** \n- **Was mich damals begeistert hat:** \n"
        ),
        (
            "chapter-02-saturn",
            2,
            "Kapitel 2: Struktur, Lehre & Fundament",
            "Saturn Mahadasha – Disziplin, Ausbildung und Berufseinstieg",
            "1985-06-25 - 2004-06-25",
            "Entwurf",
            "dasha-02-saturn",
            "### Leitmotiv: Saturn (Shani)\n*Verantwortung, Ausdauer, Lernen und Aufbau belastbarer Grundlagen.*\n\n- **Schule, Ausbildung & Werdegang:** \n- **Wichtige Prüfungen & Wendepunkte:** \n- **Welche Stärken hier gewachsen sind:** \n"
        ),
        (
            "chapter-03-merkur",
            3,
            "Kapitel 3: Intellekt, Technik & Vernetzung",
            "Merkur Mahadasha – Analyse, Kommunikation und Vielseitigkeit",
            "2004-06-25 - 2021-06-25",
            "Entwurf",
            "dasha-03-merkur",
            "### Leitmotiv: Merkur (Budha)\n*Geistige Beweglichkeit, Projekte, Sprache und Systemdenken.*\n\n- **Berufliche Meilensteine & Projekte:** \n- **Begegnungen & Ideen, die alles bewegt haben:** \n- **Rückblick auf 17 Jahre Merkur:** \n"
        ),
        (
            "chapter-04-ketu",
            4,
            "Kapitel 4: Innenschau, Loslassen & Essenz",
            "Ketu Mahadasha – Neuorientierung und Rückzug auf das Wesentliche",
            "2021-06-25 - 2028-06-25",
            "In Arbeit",
            "dasha-04-ketu",
            "### Leitmotiv: Ketu (Absteigender Mondknoten)\n*Loslassen überholter Muster, Tiefgang und innere Klarheit.*\n\n- **Was ich bewusst hinter mir gelassen habe:** \n- **Wichtige Erkenntnisse der letzten Jahre:** \n- **Worauf ich mich bis 2028 ausrichte:** \n"
        ),
        (
            "chapter-05-venus",
            5,
            "Kapitel 5: Gestaltung, Harmonie & Ausblick",
            "Venus Mahadasha – Kreativität, Lebensfreude und kommende Visionen",
            "2028-06-25 - 2048-06-25",
            "Entwurf",
            "dasha-05-venus",
            "### Leitmotiv: Venus (Shukra)\n*Schöpferische Entfaltung, Verbundenheit, Ästhetik und Genuss.*\n\n- **Wünsche & Vorhaben für die kommenden 20 Jahre:** \n- **Was ich erschaffen und teilen möchte:** \n"
        )
        };

        var existingIds = Chapters.Select(c => c.Id).ToHashSet();
        int createdCount = 0;

        foreach (var t in templates)
        {
            if (existingIds.Contains(t.Id))
                continue;

            var span = FuzzyTimeParser.Parse(t.TimeText);
            var chapter = new MemoirChapter
            {
                Id = t.Id,
                Title = t.Title,
                Subtitle = t.Subtitle,
                SortOrder = t.Order,
                Status = t.Status,
                Time = span,
                ContentMarkdown = t.StarterMarkdown
            };

            await _repo.UpsertChapterAsync(chapter);
            Chapters.Add(chapter);
            createdCount++;

            // 1. Haupt-Mahadasha verknüpfen (falls in Entities vorhanden)
            if (Entities.Any(e => e.Id == t.MahadashaId))
            {
                await _repo.LinkEntityToChapterAsync(
                    new ChapterEntityLink(chapter.Id, t.MahadashaId, "Haupt-Mahadasha"));
            }

            // 2. Alle zeitlich passenden Antardashas automatisch verknüpfen
            var matchingAntardashas = Entities.Where(e =>
                e.EntityType == "Periode" &&
                e.Id != t.MahadashaId &&
                !e.Id.StartsWith("dasha-") &&
                e.Time is FuzzyTimeSpan eTime &&
                eTime.CoreStart >= span.CoreStart &&
                eTime.CoreEnd <= span.CoreEnd);

            foreach (var antar in matchingAntardashas)
            {
                await _repo.LinkEntityToChapterAsync(
                    new ChapterEntityLink(chapter.Id, antar.Id, "Antardasha"));
            }
        }

        // Neu sortieren & erstes Kapitel auswählen
        var sorted = Chapters.OrderBy(c => c.SortOrder).ToList();
        Chapters.Clear();
        foreach (var ch in sorted)
            Chapters.Add(ch);

        if (Chapters.Count > 0)
        {
            SelectedChapter = Chapters[0];
            await LoadChapterContextAsync(Chapters[0]);
        }

        StatusMessage = createdCount > 0
            ? $"{createdCount} Kapitel aus deinen Mahadashas generiert"
            : "Alle Mahadasha-Kapitel sind bereits vorhanden";
    }



    private void OnSelectedChapterChanged(MemoirChapter? value)
    {
        PreviewEntityDetail = null;
        if (value is null)
        {
            ChapterTimeInput = string.Empty;
            ChapterWordCount = 0;
            LinkedChapterEntities.Clear();
            SuggestedChapterEntities.Clear();
            return;
        }

        ChapterTimeInput = value.Time?.DisplayText ?? string.Empty;
        UpdateChapterWordCount();
        _ = LoadChapterContextAsync(value);
    }

    public void UpdateChapterWordCount()
    {
        if (SelectedChapter is null || string.IsNullOrWhiteSpace(SelectedChapter.ContentMarkdown))
        {
            ChapterWordCount = 0;
            return;
        }

        ChapterWordCount = SelectedChapter.ContentMarkdown
            .Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Length;
    }

    public async Task LoadChaptersAsync()
    {
        var list = await _repo.GetChaptersAsync();
        Chapters.Clear();
        foreach (var ch in list)
            Chapters.Add(ch);

        if (SelectedChapter is null && Chapters.Count > 0)
            SelectedChapter = Chapters[0];
    }

    private async Task AddChapterAsync()
    {
        int nextIndex = Chapters.Count + 1;
        var chapter = new MemoirChapter
        {
            Id = Guid.CreateVersion7().ToString(),
            Title = $"Kapitel {nextIndex}",
            Subtitle = "Neuer Lebensabschnitt",
            SortOrder = nextIndex,
            Status = "Entwurf",
            ContentMarkdown = string.Empty
        };

        await _repo.UpsertChapterAsync(chapter);
        Chapters.Add(chapter);
        SelectedChapter = chapter;
    }

    private async Task SaveChapterAsync()
    {
        if (SelectedChapter is null) return;

        SelectedChapter.Time = string.IsNullOrWhiteSpace(ChapterTimeInput)
            ? null
            : FuzzyTimeParser.Parse(ChapterTimeInput);

        await _repo.UpsertChapterAsync(SelectedChapter);
        UpdateChapterWordCount();
        await LoadChapterContextAsync(SelectedChapter);
        int idx = Chapters.IndexOf(SelectedChapter);
        if (idx >= 0)
        {
            var updated = SelectedChapter;
            Chapters[idx] = updated;
            SelectedChapter = updated;
        }

    }

    private async Task DeleteChapterAsync()
    {
        if (SelectedChapter is null) return;

        var toDelete = SelectedChapter;
        await _repo.DeleteChapterAsync(toDelete.Id);
        Chapters.Remove(toDelete);
        SelectedChapter = Chapters.FirstOrDefault();
    }

    private async Task MoveChapterUpAsync()
    {
        if (SelectedChapter is null) return;
        int idx = Chapters.IndexOf(SelectedChapter);
        if (idx <= 0) return;

        Chapters.Move(idx, idx - 1);
        await PersistChapterOrderAsync();
    }

    private async Task MoveChapterDownAsync()
    {
        if (SelectedChapter is null) return;
        int idx = Chapters.IndexOf(SelectedChapter);
        if (idx < 0 || idx >= Chapters.Count - 1) return;

        Chapters.Move(idx, idx + 1);
        await PersistChapterOrderAsync();
    }

    private async Task PersistChapterOrderAsync()
    {
        for (int i = 0; i < Chapters.Count; i++)
        {
            Chapters[i].SortOrder = i + 1;
            await _repo.UpsertChapterAsync(Chapters[i]);
        }
    }

    private async Task LoadChapterContextAsync(MemoirChapter chapter)
    {
        var links = await _repo.GetChapterLinksAsync(chapter.Id);
        var linkedIds = links.Select(l => l.EntityId).ToHashSet();

        LinkedChapterEntities.Clear();
        foreach (var e in Entities.Where(x => linkedIds.Contains(x.Id)))
            LinkedChapterEntities.Add(e);

        SuggestedChapterEntities.Clear();
        if (chapter.Time is FuzzyTimeSpan span)
        {
            var matches = Entities
                .Where(e => !linkedIds.Contains(e.Id) &&
                            e.Time is FuzzyTimeSpan eTime &&
                            eTime.EarliestStart <= span.LatestEnd &&
                            eTime.LatestEnd >= span.EarliestStart)
                .OrderBy(e => e.Time!.Value.EarliestStart);

            foreach (var m in matches)
                SuggestedChapterEntities.Add(m);
        }
    }

    private async Task LinkEntityToChapterAsync(EntityBase? entity)
    {
        if (SelectedChapter is null || entity is null) return;

        await _repo.LinkEntityToChapterAsync(new ChapterEntityLink(SelectedChapter.Id, entity.Id, null));
        await LoadChapterContextAsync(SelectedChapter);
    }

    private async Task UnlinkEntityFromChapterAsync(EntityBase? entity)
    {
        if (SelectedChapter is null || entity is null) return;

        await _repo.UnlinkEntityFromChapterAsync(SelectedChapter.Id, entity.Id);
        await LoadChapterContextAsync(SelectedChapter);
    }

    private async Task InspectChapterEntityAsync(EntityBase? entity)
    {
        if (entity is null) return;
        PreviewEntityDetail = await _repo.GetEntityDetailAsync(entity.Id);
    }

    public async Task ExportBookMarkdownToFileAsync(string filePath)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Memoiren – Gesamtmanuskript");
        sb.AppendLine();

        foreach (var ch in Chapters.OrderBy(c => c.SortOrder))
        {
            sb.AppendLine($"## {ch.SortOrder}. {ch.Title}");
            if (!string.IsNullOrWhiteSpace(ch.Subtitle))
                sb.AppendLine($"*{ch.Subtitle}*");
            if (ch.Time is FuzzyTimeSpan span)
                sb.AppendLine($"**Zeitraum:** {span.DisplayText}");

            sb.AppendLine();
            sb.AppendLine(ch.ContentMarkdown);
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
        }

        await File.WriteAllTextAsync(filePath, sb.ToString(), Encoding.UTF8);
    }
}