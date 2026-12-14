using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using SecondBrain.ViewModels;

namespace SecondBrain.Views
{
    public partial class MemoirView : UserControl
    {
        public MemoirView()
        {
            InitializeComponent();
        }

        private void OnMarkdownTextChanged(object? sender, TextChangedEventArgs e)
        {
            if (DataContext is MainWindowViewModel vm)
                vm.UpdateChapterWordCount();
        }

        private async void OnExportBookClick(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not MainWindowViewModel vm) return;

            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel is null) return;

            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Memoiren als Markdown exportieren",
                SuggestedFileName = "Memoiren.md",
                DefaultExtension = "md"
            });

            if (file is not null)
                await vm.ExportBookMarkdownToFileAsync(file.Path.LocalPath);
        }
    }
}