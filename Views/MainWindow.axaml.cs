using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using SecondBrain.Models;
using SecondBrain.ViewModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SecondBrain.Views;

public partial class MainWindow : Window
{
    private sealed record WindowPlacementState(
        int X,
        int Y,
        double Width,
        double Height,
        bool IsMaximized
    ); 

    private static readonly string StateFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SecondBrain",
        "window-state.json"
    );

    private PixelPoint _lastNormalPosition;
    private Size _lastNormalSize = new(1280, 800);

    public MainWindow()
    {
        InitializeComponent();
        GraphCanvas.NodeDoubleClicked += OnGraphNodeDoubleClicked;

        Opened += OnWindowOpened;
        PositionChanged += OnPositionOrSizeChanged;
        SizeChanged += OnPositionOrSizeChanged;
        Closing += OnWindowClosing;

        TimelineControl.ItemDoubleClicked += entityId =>
        {
            if (DataContext is not MainWindowViewModel vm) return;

            var match = vm.Entities.FirstOrDefault(x => x.Id == entityId);
            if (match is not null)
            {
                vm.SelectedEntity = match;
                vm.SelectEntitiesNavCommand.Execute(null); // Wechselt zurück zur Detail-Ansicht
            }
        };

    }

    private async void OnInlineItemLostFocus(object? sender, FocusChangedEventArgs e)
    {
        if (sender is Control { DataContext: EntityBase item } &&
            DataContext is MainWindowViewModel vm)
        {
            await vm.SaveInlineEditAsync(item);
        }
    }

    private async void OnDeleteRelationClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is Control { DataContext: RelationItem relation } &&
            DataContext is MainWindowViewModel vm)
        {
            await vm.DeleteRelationAsync(relation);
        }
    }


    public void UpdateGraph(IEnumerable<EntityBase> entities, IEnumerable<RelationItem> relations)
    {
        GraphCanvas.SetGraphData(entities, relations);
    }

    private void OnGraphNodeDoubleClicked(string entityId)
    {
        // Hier die Entität anhand von entityId in deiner Liste/deinem ViewModel auswählen
    }

    private void OnWindowOpened(object? sender, EventArgs e)
    {
        var saved = LoadState();
        if (saved is not null)
        {
            _lastNormalPosition = new PixelPoint(saved.X, saved.Y);
            _lastNormalSize = new Size(saved.Width, saved.Height);

            Position = _lastNormalPosition;
            Width = _lastNormalSize.Width;
            Height = _lastNormalSize.Height;

            if (saved.IsMaximized)
                WindowState = WindowState.Maximized;

            return;
        }

        // Erststart: 85 % der nutzbaren Arbeitsfläche (abzüglich Taskbar) & exakt darin zentrieren
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen is null) return;

        var workArea = screen.WorkingArea; // PixelRect ohne Taskbar
        double scale = screen.Scaling;

        double targetWidth = Math.Round((workArea.Width / scale) * 0.85);
        double targetHeight = Math.Round((workArea.Height / scale) * 0.85);

        Width = targetWidth;
        Height = targetHeight;

        int posX = workArea.X + (int)((workArea.Width - targetWidth * scale) / 2.0);
        int posY = workArea.Y + (int)((workArea.Height - targetHeight * scale) / 2.0);

        Position = new PixelPoint(posX, posY);
        _lastNormalPosition = Position;
        _lastNormalSize = new Size(targetWidth, targetHeight);
    }

    private void OnPositionOrSizeChanged(object? sender, EventArgs e)
    {
        // Nur merken, solange das Fenster nicht maximiert oder minimiert ist
        if (WindowState == WindowState.Normal)
        {
            _lastNormalPosition = Position;
            _lastNormalSize = new Size(Width, Height);
        }
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        var state = new WindowPlacementState(
            X: _lastNormalPosition.X,
            Y: _lastNormalPosition.Y,
            Width: _lastNormalSize.Width,
            Height: _lastNormalSize.Height,
            IsMaximized: WindowState == WindowState.Maximized
        );

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StateFilePath)!);
            File.WriteAllText(StateFilePath, JsonSerializer.Serialize(state));
        }
        catch
        {
            // Schreibfehler beim Beenden ignorieren
        }
    }

    private static WindowPlacementState? LoadState()
    {
        try
        {
            if (!File.Exists(StateFilePath)) return null;
            return JsonSerializer.Deserialize<WindowPlacementState>(File.ReadAllText(StateFilePath));
        }
        catch
        {
            return null;
        }
    }

}