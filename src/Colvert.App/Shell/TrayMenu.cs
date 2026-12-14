using Colvert.Core.Vitals;
using WinForms = System.Windows.Forms;

namespace Colvert.App.Shell;

/// <summary>L'icône près de l'horloge et le menu (le même menu s'ouvre au clic droit sur Colvert).</summary>
public sealed class TrayMenu : IDisposable
{
    private readonly GameLoop _loop;
    private readonly WinForms.NotifyIcon _icon;
    private readonly WinForms.ContextMenuStrip _menu;
    private readonly WinForms.ToolStripMenuItem _dnd;
    private readonly WinForms.ToolStripMenuItem _voice;
    private readonly WinForms.ToolStripMenuItem _test;

    public TrayMenu(GameLoop loop)
    {
        _loop = loop;
        _menu = new WinForms.ContextMenuStrip
        {
            ShowImageMargin = false,
            Font = new System.Drawing.Font("Segoe UI", 10f),
            BackColor = System.Drawing.Color.FromArgb(0xFF, 0xF8, 0xE7),
        };

        var feed = new WinForms.ToolStripMenuItem("Nourrir");
        feed.DropDownItems.Add("Pomme", null, (_, _) => _loop.Feed(FoodKind.Apple));
        feed.DropDownItems.Add("Cookie", null, (_, _) => _loop.Feed(FoodKind.Cookie));
        feed.DropDownItems.Add("Part de gâteau", null, (_, _) => _loop.Feed(FoodKind.Cake));
        if (feed.DropDown is WinForms.ToolStripDropDownMenu dd)
        {
            dd.ShowImageMargin = false;
            dd.BackColor = _menu.BackColor;
        }
        var play = new WinForms.ToolStripMenuItem("Jouer");
        play.DropDownItems.Add("Balle (va chercher !)", null, (_, _) => _loop.StartBall());
        play.DropDownItems.Add("Cache-cache", null, (_, _) => _loop.StartHideAndSeek());
        if (play.DropDown is WinForms.ToolStripDropDownMenu pd)
        {
            pd.ShowImageMargin = false;
            pd.BackColor = _menu.BackColor;
        }
        _menu.Items.Add("Fiche de Colvert", null, (_, _) => _loop.ShowStats());
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        _menu.Items.Add(feed);
        _menu.Items.Add(play);
        _menu.Items.Add("Au coin !", null, (_, _) => _loop.PunishNow());
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        _voice = new WinForms.ToolStripMenuItem("Voix de Colvert") { CheckOnClick = false };
        _voice.Click += (_, _) => _loop.ToggleVoice();
        _menu.Items.Add(_voice);
        _dnd = new WinForms.ToolStripMenuItem("Ne pas déranger (Ctrl+Alt+C)") { CheckOnClick = false };
        _dnd.Click += (_, _) => _loop.ToggleDoNotDisturb();
        _menu.Items.Add(_dnd);
        _menu.Items.Add("Réglages…", null, (_, _) => _loop.ShowSettings());
        _test = BuildTestMenu();
        _menu.Items.Add(_test);
        // Le mode test n'apparaît que si on ouvre le menu en tenant la touche Maj.
        _menu.Opening += (_, _) => _test.Visible = (WinForms.Control.ModifierKeys & WinForms.Keys.Shift) != 0;
        _menu.Items.Add("Quitter", null, (_, _) => QuitRequested?.Invoke());

        _icon = new WinForms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Colvert",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _loop.DoNotDisturbChanged += Refresh;
        _loop.VoiceChanged += Refresh;
        _icon.MouseDoubleClick += (_, _) => _loop.ShowStats();
        Refresh();
    }

    public event Action? QuitRequested;

    private WinForms.ToolStripMenuItem BuildTestMenu()
    {
        var test = new WinForms.ToolStripMenuItem("Mode test") { Visible = false };
        void Add(string text, Action action) => test.DropDownItems.Add(text, null, (_, _) => action());
        Add("Lui donner 3 cœurs (sauts)", () => _loop.TestSetHearts(3));
        Add("Lui donner 7 cœurs (tout débloqué)", () => _loop.TestSetHearts(7));
        Add("Lui donner 10 cœurs", () => _loop.TestSetHearts(10));
        test.DropDownItems.Add(new WinForms.ToolStripSeparator());
        Add("Pot-de-colle : palier 1", () => _loop.TestPester(1));
        Add("Pot-de-colle : palier 2", () => _loop.TestPester(2));
        Add("Pot-de-colle : palier 3 (collé à la vitre)", () => _loop.TestPester(3));
        test.DropDownItems.Add(new WinForms.ToolStripSeparator());
        Add("Raconter une histoire", _loop.TestStory);
        Add("Cadeau maintenant", _loop.TestGift);
        Add("Lettre maintenant", _loop.TestLetter);
        Add("Danser", _loop.TestDance);
        Add("Fêter ton anniversaire", _loop.TestBirthday);
        Add("Endormir / réveiller", _loop.TestSleep);
        test.DropDownItems.Add(new WinForms.ToolStripSeparator());
        Add("Chute de haut (aïe)", _loop.TestOuch);
        Add("Grimper sur une fenêtre", _loop.TestClimb);
        Add("Cache-cache", _loop.StartHideAndSeek);
        if (test.DropDown is WinForms.ToolStripDropDownMenu dd)
        {
            dd.ShowImageMargin = false;
            dd.BackColor = _menu.BackColor;
        }
        return test;
    }

    /// <summary>
    /// Ouvre le menu à la souris. On passe par la méthode interne de NotifyIcon, qui met d'abord
    /// l'appli au premier plan : sinon le menu ne se refermerait pas quand on clique ailleurs.
    /// </summary>
    public void ShowAtCursor()
    {
        Refresh();
        var show = typeof(WinForms.NotifyIcon).GetMethod("ShowContextMenu",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (show is not null)
        {
            try
            {
                show.Invoke(_icon, null);
                return;
            }
            catch (System.Reflection.TargetInvocationException e)
            {
                ErrorLog.Write(e);
            }
        }
        _menu.Show(WinForms.Cursor.Position);
    }

    private void Refresh()
    {
        _dnd.Checked = _loop.DoNotDisturb;
        _voice.Checked = _loop.VoiceOn;
    }

    private static System.Drawing.Icon LoadIcon()
    {
        var info = System.Windows.Application.GetResourceStream(
            new Uri("pack://application:,,,/Colvert;component/colvert.ico", UriKind.Absolute));
        using var stream = info!.Stream;
        return new System.Drawing.Icon(stream);
    }

    public void Dispose()
    {
        _loop.DoNotDisturbChanged -= Refresh;
        _loop.VoiceChanged -= Refresh;
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
