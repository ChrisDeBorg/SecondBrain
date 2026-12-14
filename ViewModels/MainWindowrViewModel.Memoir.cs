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