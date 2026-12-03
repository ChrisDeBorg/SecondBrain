using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using Avalonia.Markup.Xaml;
using SecondBrain.Data;
using SecondBrain.ViewModels;
using SecondBrain.Views;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace SecondBrain;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override async void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindow = new MainWindow();
            desktop.MainWindow = mainWindow;

            var secondBrainAppDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "secondbrain");

            var db = new SqliteDatabase(Path.Combine(secondBrainAppDir, "secondbrain.db"));
            await db.InitializeSchemaAsync();

            var repo = new MemoirRepository(db);
            var mainVm = new MainWindowViewModel(repo);
            await mainVm.InitializeAsync();

            mainWindow.DataContext = mainVm;
        }

        base.OnFrameworkInitializationCompleted();
    }

    
}