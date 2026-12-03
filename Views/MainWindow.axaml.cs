using Avalonia.Controls;
using Avalonia.Input;
using SecondBrain.Models;
using SecondBrain.ViewModels;
using System.Collections.Generic;

namespace SecondBrain.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        GraphCanvas.NodeDoubleClicked += OnGraphNodeDoubleClicked;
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

}