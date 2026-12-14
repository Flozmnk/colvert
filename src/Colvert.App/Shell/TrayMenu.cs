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
        _menu.Items.Add(feed);
        _menu.Items.Add("Jouer à la balle", null, (_, _) => _loop.StartBall());
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        _dnd = new WinForms.ToolStripMenuItem("Ne pas déranger (Ctrl+Alt+C)") { CheckOnClick = false };
        _dnd.Click += (_, _) => _loop.ToggleDoNotDisturb();
        _menu.Items.Add(_dnd);
        _menu.Items.Add("Quitter", null, (_, _) => QuitRequested?.Invoke());

        _icon = new WinForms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Colvert",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _loop.DoNotDisturbChanged += Refresh;
        Refresh();
    }

    public event Action? QuitRequested;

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

    private void Refresh() => _dnd.Checked = _loop.DoNotDisturb;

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
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
