using Avalonia.Media;
using SecondBrain.Data;
using SecondBrain.Models;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace SecondBrain.ViewModels;

public enum NavSection
{
    Entities,
    Projects,
    Timeline,
    Graph,
    Documents,
    Memoirs
}

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly MemoirRepository _repo;
    
    private NavSection _activeSection = NavSection.Entities;
    private string _searchQuery = string.Empty;
    private string? _selectedTypeFilter;
    private EntityBase? _selectedEntity;
    private EntityDetail? _currentDetail;
    private string _timeInputText = string.Empty;
    private string _statusMessage = "Bereit";
    
    public ObservableCollection<EntityBase> Entities { get; } = [];
    public ObservableCollection<TimelineEntry> TimelineEntries { get; } = [];
    //public ObservableCollection<RelationItem> Relations { get; init; } = [];
    
    public ObservableCollection<RelationItem> Relations { get; } = new();
    
    public string[] EntityTypes { get; } =
    [
        "Alle",
        .. new[]
        {
            "Person", "Organisation", "Ereignis", "Ort", "Buch", "Gedanke", "Film",
            "Musik", "Dokument", "Sonstiges", "Projekt", "Periode", "Epoche", "Zeitraum",
            "Historisches Ereignis", "Kunstwerk", "Philosophische Idee", "Technologie",
            "Naturphänomen", "Politisches Ereignis", "Wissenschaftliche Entdeckung"
        }.OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
    ];
    
    
    public MainWindowViewModel(MemoirRepository repo)
    {
        _repo = repo;
    
        SelectEntitiesNavCommand = new AsyncRelayCommand(() => SwitchSectionAsync(NavSection.Entities));
        SelectProjectsNavCommand = new AsyncRelayCommand(() => SwitchSectionAsync(NavSection.Projects));
        SelectTimelineNavCommand = new AsyncRelayCommand(() => SwitchSectionAsync(NavSection.Timeline));
        SelectMemoirsNavCommand = new AsyncRelayCommand(() => SwitchSectionAsync(NavSection.Memoirs));
        SelectGraphNavCommand = new AsyncRelayCommand(() => SwitchSectionAsync(NavSection.Graph));
        SelectDocumentsNavCommand = new AsyncRelayCommand(() => SwitchSectionAsync(NavSection.Documents));
    
        CreateNewEntityCommand = new AsyncRelayCommand(CreateNewEntityAsync);
        SaveDetailCommand = new AsyncRelayCommand(SaveCurrentDetailAsync);
    
        AddRelationCommand = new AsyncRelayCommand(AddRelationToCurrentDetailAsync);

        //var allDashaEntities = MemoirRepository.CreateKetuAntardashas();
        //    .Concat(MemoirRepository.CreateMyVimshottariDashas())
        //    .Concat(MemoirRepository.CreateSaturnAntardashas())
        //    .Concat(MemoirRepository.CreateMerkurAntardashas())
        //    .Concat(MemoirRepository.CreateVenusAntardashas());

        //foreach (var item in allDashaEntities)
        //{
        //    _repo.UpsertEntityDetailAsync(item).Wait();
        //}
    }


    // --- Navigation ---
    public NavSection ActiveSection
    {
        get => _activeSection;
        set
        {
            if (SetProperty(ref _activeSection, value))
            {
                OnPropertyChanged(nameof(IsEntitiesVisible));
                OnPropertyChanged(nameof(IsTimelineVisible));
                OnPropertyChanged(nameof(IsProjectsVisible));
                OnPropertyChanged(nameof(IsMemoirsVisible));
                OnPropertyChanged(nameof(IsGraphVisible));
                OnPropertyChanged(nameof(IsDocumentsVisible));
            }
        }
    }
    
    public bool IsEntitiesVisible => ActiveSection == NavSection.Entities;
    public bool IsProjectsVisible => ActiveSection == NavSection.Projects;
    public bool IsTimelineVisible => ActiveSection == NavSection.Timeline;
    public bool IsMemoirsVisible => ActiveSection == NavSection.Memoirs;
    public bool IsGraphVisible => ActiveSection == NavSection.Graph;
    public bool IsDocumentsVisible => ActiveSection == NavSection.Documents;
    
    public ICommand SelectEntitiesNavCommand { get; }
    public ICommand SelectProjectsNavCommand { get; }
    public ICommand SelectTimelineNavCommand { get; }
    public ICommand SelectMemoirsNavCommand { get; }
    public ICommand SelectGraphNavCommand { get; }
    public ICommand SelectDocumentsNavCommand { get; }
    public ICommand CreateNewEntityCommand { get; }
    public ICommand SaveDetailCommand { get; }
    
    // --- Suche & Filter ---
    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
                _ = LoadEntitiesAsync();
        }
    }
    
    public string? SelectedTypeFilter
    {
        get => _selectedTypeFilter;
        set
        {
            if (SetProperty(ref _selectedTypeFilter, value))
                _ = LoadEntitiesAsync();
        }
    }
    
    // --- Auswahl & Detailseite ---
    public EntityBase? SelectedEntity
    {
        get => _selectedEntity;
        set
        {
            if (SetProperty(ref _selectedEntity, value))
                _ = LoadDetailForSelectedAsync();
        }
    }
    
    public EntityDetail? CurrentDetail
    {
        get => _currentDetail;
        set => SetProperty(ref _currentDetail, value);
    }
    
    public string TimeInputText
    {
        get => _timeInputText;
        set => SetProperty(ref _timeInputText, value);
    }
    
    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }
    
    // --- Aktionen ---
    public async Task InitializeAsync()
    {
        await LoadEntitiesAsync();
    }
    
    private async Task SwitchSectionAsync(NavSection section)
    {
        ActiveSection = section;

        if (section == NavSection.Timeline)
            await RefreshTimelineAsync();
        else if (section == NavSection.Memoirs)
            await LoadChaptersAsync();
    }
    
    public async Task LoadEntitiesAsync()
    {
        var entities = string.IsNullOrWhiteSpace(SearchQuery)
            ? await _repo.GetEntityListAsync(SelectedTypeFilter is "Alle" ? null : SelectedTypeFilter)
            : await _repo.SearchFullTextAsync(SearchQuery);
    
        Entities.Clear();
        foreach (var item in entities)
            Entities.Add(item);
    
        Relations.Clear();
        foreach (var rel in await _repo.GetAllRelationsAsync())
            Relations.Add(rel);
    
        StatusMessage = $"{Entities.Count} Entitäten geladen";
    }
    
    private async Task LoadDetailForSelectedAsync()
    {
        if (SelectedEntity is null)
        {
            CurrentDetail = null;
            TimeInputText = string.Empty;
            return;
        }
    
        CurrentDetail = await _repo.GetEntityDetailAsync(SelectedEntity.Id);
        OnPropertyChanged(nameof(CurrentTrack));
        OnPropertyChanged(nameof(CurrentPinToTop));
        TimeInputText = CurrentDetail?.Time?.DisplayText ?? string.Empty;
    
        if (CurrentDetail is not null)
            await RefreshAvailableTargetsAsync(CurrentDetail.Id);
    }
    
    private async Task CreateNewEntityAsync()
    {
        // Erst einmal nichts in die DB schreiben, sondern direkt ein frisches Detail-Formular öffnen
        //SelectedEntity = null;
        TimeInputText = string.Empty;
    
        CurrentDetail = new EntityDetail
        {
            EntityType = SelectedTypeFilter is null or "Alle" ? "Person" : SelectedTypeFilter,
            Name = string.Empty,
            ColorHex = "#5B8DEF",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    
        OnPropertyChanged(nameof(CurrentTrack));
        OnPropertyChanged(nameof(CurrentPinToTop));
    
        StatusMessage = "Neue Entität eingeben und speichern...";
    }
    
    public async Task SaveInlineEditAsync(EntityBase item)
    {
        await _repo.UpdateEntityBaseAsync(item);
        if (CurrentDetail?.Id == item.Id)
        {
            CurrentDetail.Name = item.Name;
            CurrentDetail.Subtitle = item.Subtitle;
            CurrentDetail.EntityType = item.EntityType;
        }
        StatusMessage = $"'{item.Name}' gespeichert";
    }

    private async Task SaveCurrentDetailAsync()
    {
        if (CurrentDetail is null) return;

        if (string.IsNullOrWhiteSpace(CurrentDetail.Name))
        {
            StatusMessage = "Bitte gib zuerst einen Namen oder Titel ein.";
            return;
        }

        // 1. Zeitangabe über FuzzyTimeParser auflösen
        if (!string.IsNullOrWhiteSpace(TimeInputText))
        {
            try
            {
                CurrentDetail.Time = FuzzyTimeParser.Parse(TimeInputText);
            }
            catch (Exception ex)
            {
                StatusMessage = $"Zeitformat nicht erkannt: {ex.Message}";
                return;
            }
        }
        else
        {
            CurrentDetail.Time = null;
        }

        // 2. In SQLite speichern (Insert oder Update)
        await _repo.UpsertEntityDetailAsync(CurrentDetail);

        // 3. In der mittleren Liste suchen oder neu einfügen
        var existingInList = Entities.FirstOrDefault(e => e.Id == CurrentDetail.Id);

        if (existingInList is not null)
        {
            existingInList.Name = CurrentDetail.Name;
            existingInList.Subtitle = CurrentDetail.Subtitle;
            existingInList.EntityType = CurrentDetail.EntityType;
            existingInList.ColorHex = CurrentDetail.ColorHex;
            existingInList.Time = CurrentDetail.Time;
        }
        else
        {
            var listEntry = new EntityBase
            {
                Id = CurrentDetail.Id,
                EntityType = CurrentDetail.EntityType,
                Name = CurrentDetail.Name,
                Subtitle = CurrentDetail.Subtitle,
                ColorHex = CurrentDetail.ColorHex,
                Time = CurrentDetail.Time,
                CreatedAt = CurrentDetail.CreatedAt
            };

            Entities.Insert(0, listEntry);

            // WICHTIG: Backing-Field _selectedEntity direkt setzen, damit SelectedEntity-Setter
            // nicht noch einmal LoadDetailForSelectedAsync() auslöst und deine Eingabe überschreibt!
            _selectedEntity = listEntry;
            OnPropertyChanged(nameof(SelectedEntity));
        }

        //// 4. Auch die Ziel-Auswahl für Beziehungen aktualisieren
        //await RefreshAvailableTargetsAsync(CurrentDetail.Id);

        StatusMessage = $"'{CurrentDetail.Name}' gespeichert ({DateTime.Now:HH:mm:ss})";
    }


    private async Task RefreshTimelineAsync()
    {
        var entries = await _repo.GetTimelineEntriesAsync();
        TimelineEntries.Clear();

        foreach (var entry in entries)
            TimelineEntries.Add(entry);
    }


    // --- Neue Properties im MainWindowViewModel ---
    public ObservableCollection<EntityBase> AvailableTargetEntities { get; } = [];

    public string[] CommonRelationTypes { get; } =
    [
        "arbeitete bei",
        "lebte in",
        "befreundet mit",
        "verwandt mit",
        "begegnete",
        "erlebte",
        "führte zu",
        "geprägt durch",
        "widerspricht",
        "Bruder von",
        "Schwester von",
        "Vater von",
        "Mutter von",
        "Sohn von",
        "Tochter von",
    ];

    private EntityBase? _targetRelation;
    public EntityBase? TargetRelation
    {
        get => _targetRelation;
        set => SetProperty(ref _targetRelation, value);
    }

    private string _relationType = "befreundet mit";
    public string RelationType
    {
        get => _relationType;
        set => SetProperty(ref _relationType, value);
    }

    private string _relationTimeText = string.Empty;
    public string RelationTimeText
    {
        get => _relationTimeText;
        set => SetProperty(ref _relationTimeText, value);
    }

    private string _relationDescription = string.Empty;
    public string RelationDescription
    {
        get => _relationDescription;
        set => SetProperty(ref _relationDescription, value);
    }

    public ICommand AddRelationCommand { get; }


    private async Task RefreshAvailableTargetsAsync(string excludeEntityId)
    {
        var all = await _repo.GetEntityListAsync();
        AvailableTargetEntities.Clear();
        foreach (var e in all.Where(x => x.Id != excludeEntityId))
            AvailableTargetEntities.Add(e);
    }

    private async Task AddRelationToCurrentDetailAsync()
    {
        if (CurrentDetail is null || TargetRelation is null)
        {
            StatusMessage = "Bitte wähle zuerst eine Ziel-Entität aus.";
            return;
        }

        if (string.IsNullOrWhiteSpace(RelationType))
        {
            StatusMessage = "Bitte gib einen Beziehungstyp an.";
            return;
        }

        // Falls die aktuelle Entität noch neu und ungespeichert ist, zuerst sichern
        var target = this.TargetRelation;
        await SaveCurrentDetailAsync();

        FuzzyTimeSpan? relTime = null;
        if (!string.IsNullOrWhiteSpace(RelationTimeText))
        {
            try
            {
                relTime = FuzzyTimeParser.Parse(RelationTimeText);
            }
            catch (Exception ex)
            {
                StatusMessage = $"Beziehungs-Zeitraum ungültig: {ex.Message}";
                return;
            }
        }

        var created = await _repo.AddRelationAsync(
            CurrentDetail.Id,
            target.Id,
            RelationType,
            RelationDescription,
            strength: 2,
            time: relTime
        );

        CurrentDetail.Relations.Add(created);
        
        // Eingabefelder zurücksetzen
        TargetRelation = null;
        RelationTimeText = string.Empty;
        RelationDescription = string.Empty;
        StatusMessage = $"Beziehung '{created.RelationType}' verknüpft";

        await RefreshAvailableTargetsAsync(CurrentDetail.Id);
    }

    public async Task DeleteRelationAsync(RelationItem relation)
    {
        if (CurrentDetail is null) return;
        await _repo.DeleteRelationAsync(relation.Id);
        CurrentDetail.Relations.Remove(relation);
        StatusMessage = "Beziehung entfernt";
    }

    public void NavigateToEntityById(string entityId)
    {
        var target = Entities.FirstOrDefault(e => e.Id == entityId);
        if (target is not null)
            SelectedEntity = target;
    }

    public string CurrentTrack
    {
        get
        {
            if (CurrentDetail is null || string.IsNullOrWhiteSpace(CurrentDetail.CustomDataJson))
                return string.Empty;
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(CurrentDetail.CustomDataJson);
                return doc.RootElement.TryGetProperty("Track", out var t) ? t.GetString() ?? string.Empty : string.Empty;
            }
            catch { return string.Empty; }
        }
        set
        {
            if (CurrentDetail is null) return;
            UpdateCustomDataJson(value, CurrentPinToTop);
            OnPropertyChanged();
        }
    }

    public bool CurrentPinToTop
    {
        get
        {
            if (CurrentDetail is null || string.IsNullOrWhiteSpace(CurrentDetail.CustomDataJson))
                return false;
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(CurrentDetail.CustomDataJson);
                return doc.RootElement.TryGetProperty("PinToTop", out var p) && p.ValueKind == System.Text.Json.JsonValueKind.True;
            }
            catch { return false; }
        }
        set
        {
            if (CurrentDetail is null) return;
            UpdateCustomDataJson(CurrentTrack, value);
            OnPropertyChanged();
        }
    }

    private void UpdateCustomDataJson(string? track, bool pinToTop)
    {
        if (CurrentDetail is null) return;
        var dict = new System.Collections.Generic.Dictionary<string, object?>();

        if (!string.IsNullOrWhiteSpace(track))
            dict["Track"] = track.Trim();
        if (pinToTop)
            dict["PinToTop"] = true;

        CurrentDetail.CustomDataJson = dict.Count == 0
            ? "{}"
            : System.Text.Json.JsonSerializer.Serialize(dict);
    }

}
