using System.IO;
using System.Windows;
using Colvert.App.Shell;
using Colvert.App.Skins;
using Colvert.Core.Save;
using Colvert.Core.Vitals;

namespace Colvert.App;

public partial class App : Application
{
    private Mutex? _mutex;
    private GameLoop? _loop;
    private TrayMenu? _tray;
    private Hotkey? _hotkey;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(initiallyOwned: true, "Colvert.SingleInstance", out bool created);
        if (!created)
        {
            _mutex.Dispose();
            _mutex = null;
            Shutdown();   // Colvert vit déjà sur ce bureau.
            return;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) ErrorLog.Write(ex);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            ErrorLog.Write(args.Exception);
            args.SetObserved();
        };

        try
        {
            Launch();
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
            MessageBox.Show(
                "Colvert n'a pas réussi à se réveiller…\n\nLe détail est dans %APPDATA%\\Colvert\\erreurs.log : envoie-le à Claude.",
                "Colvert", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }

        // Après le démarrage : une erreur pendant la vie de Colvert est notée sans fermer l'appli.
        DispatcherUnhandledException += (_, args) =>
        {
            ErrorLog.Write(args.Exception);
            args.Handled = true;
        };
    }

    private void Launch()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Colvert");
        var store = new SaveStore(dir);
        var now = DateTime.UtcNow;
        bool firstLaunch = !File.Exists(store.SavePath) && !File.Exists(store.BackupPath);
        var save = store.LoadOrCreate(now);
        if (!firstLaunch)
        {
            var needs = save.Needs.ToNeeds();
            NeedsEngine.ApplyOffline(needs, now - save.LastSeenUtc);
            save = save with { Needs = NeedsDto.From(needs) };
        }

        _loop = new GameLoop(store, save, SkinLoader.LoadEmbedded(), firstLaunch);
        _tray = new TrayMenu(_loop);
        _tray.QuitRequested += () => Shutdown();
        _loop.RightClicked += _tray.ShowAtCursor;

        _hotkey = new Hotkey();
        if (_hotkey.Register()) _hotkey.Pressed += _loop.ToggleDoNotDisturb;

        _loop.Start();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        _loop?.Persist();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _loop?.Stop();
        _tray?.Dispose();
        _hotkey?.Dispose();
        if (_mutex is not null)
        {
            _mutex.ReleaseMutex();
            _mutex.Dispose();
        }
        base.OnExit(e);
    }
}
