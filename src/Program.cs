using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

/// <summary>
/// No arguments: the tray program. For the developer:
///   --selftest [filter]               runs the tests, shows nothing
///   --card picture [--screen n]       the card for a picture, as the hotkey would show it
///   --lines [--screen n]              the lines window, filled with the sample pictures the first time
/// n counts the screens from 1; without it the last one is used. These work on a scratch data folder.
/// </summary>
public static class Program
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [STAThread]
    public static int Main(string[] args)
    {
        SetProcessDPIAware();       // before anything asks for a size: captures must be in real pixels
        if (args.Length > 0 && args[0] == "--selftest")
        {
            // A failure in a form must reach the report, not a dialog.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            return SelfTest.Run(args.Length > 1 ? args[1] : null);
        }
        if (args.Length > 2 && args[0] == "--read") return RunRead(args[1], args[2]);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length == 0) return RunTray();
        if (args[0] == "--card" && args.Length > 1) return RunCard(args[1], PickScreen(args));
        if (args[0] == "--lines") return RunLines(PickScreen(args));
        return 2;
    }

    /// <summary>Developer check with no window: read a picture and write what was read to a text file.</summary>
    static int RunRead(string picture, string report)
    {
        var sb = new System.Text.StringBuilder();
        try
        {
            using (var b = new System.Drawing.Bitmap(picture))
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var grids = PanelFinder.Find(b);
                sb.AppendLine("picture " + b.Width + "x" + b.Height + ", grids found " + grids.Count + ", " + sw.ElapsedMilliseconds + " ms");
                foreach (var g in grids) sb.AppendLine("grid bounds " + g.Bounds + " scale " + g.Scale.ToString("0.00") + " box " + g.Boxes[0, 0]);
                var scan = PodReader.Read(b, new string[0]);
                sb.AppendLine("ok " + scan.Ok + (scan.Ok ? "" : " problem: " + scan.Problem) + ", " + sw.ElapsedMilliseconds + " ms");
                sb.AppendLine("name [" + scan.Name + "] species [" + scan.Species + "] level " + scan.Level + " sex " + scan.Sex);
                if (scan.Stats != null)
                    for (int i = 0; i < scan.Stats.Length; i++)
                        if (scan.Stats[i] != null) sb.AppendLine("stat " + i + " W " + scan.Stats[i].W + " T " + scan.Stats[i].T + " M " + scan.Stats[i].M);
                if (scan.Crop != null) scan.Crop.Dispose();
            }
        }
        catch (Exception e) { sb.AppendLine("error " + e); }
        File.WriteAllText(report, sb.ToString());
        return 0;
    }

    public static string DataFolder
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Helix"); }
    }

    /// <summary>Where the data lived while the app was called TBS Breeder.</summary>
    public static string OldDataFolder
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TbsBreeder"); }
    }

    /// <summary>The folder to keep the data in: the new one, after copying the old one into it the first time.
    /// The old folder is left as it is. When the copy cannot be made the old folder goes on being used.</summary>
    public static string AdoptFolder(string old, string now)
    {
        if (Directory.Exists(now) || !Directory.Exists(old)) return now;
        string half = now + ".copying";
        try
        {
            if (Directory.Exists(half)) Directory.Delete(half, true);
            foreach (string dir in new[] { old }.Concat(Directory.GetDirectories(old, "*", SearchOption.AllDirectories)))
                Directory.CreateDirectory(half + dir.Substring(old.Length));
            foreach (string file in Directory.GetFiles(old, "*", SearchOption.AllDirectories))
                File.Copy(file, half + file.Substring(old.Length));
            Directory.Move(half, now);      // in one step, so a copy that stopped half way is never taken for the data
            return now;
        }
        catch (IOException) { return old; }
        catch (UnauthorizedAccessException) { return old; }
    }

    /// <summary>Where the developer arguments save, so trying a card never touches his lines.</summary>
    public static string ScratchFolder { get { return Path.Combine(Path.GetTempPath(), "Helix-dev"); } }

    /// <summary>The index of the screen named by "--screen n", or the last one.</summary>
    public static int ScreenIndex(string[] args, int count)
    {
        int at = Array.IndexOf(args, "--screen"), n;
        if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out n) && n >= 1 && n <= count) return n - 1;
        return count - 1;
    }

    static Screen PickScreen(string[] args) { return Screen.AllScreens[ScreenIndex(args, Screen.AllScreens.Length)]; }

    static int RunTray()
    {
        bool first;
        // The name from before the app was called Helix, so a copy of the old exe and this one never run together.
        using (new Mutex(true, "Local\\TbsBreeder", out first))
        {
            if (!first) return 0;
            var store = new Store(AdoptFolder(OldDataFolder, DataFolder));
            if (!Load(store)) return 1;
            using (var tray = new TrayApp(store)) Application.Run(tray);
        }
        return 0;
    }

    // False when the data file is there but cannot be opened. It is left as it is.
    static bool Load(Store store)
    {
        try
        {
            store.Load();
            return true;
        }
        catch (Exception e)
        {
            if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
            MessageBox.Show("Your data file could not be opened, so Helix is closing. Nothing was changed.\n\n" + e.Message, "Helix");
            return false;
        }
    }

    static int RunCard(string file, Screen screen)
    {
        var store = new Store(ScratchFolder);
        if (!Load(store)) return 1;
        using (var loop = new ApplicationContext())
        using (var deck = new CardDeck(store))
        using (var picture = File.Exists(file) ? Capture.FromFile(file) : null)
        {
            if (picture == null) deck.Show("That file is not a picture.", screen);
            else deck.Show(PodCheck.Of(picture, store.Library), screen);
            deck.Closed += delegate { loop.ExitThread(); };
            Application.Run(loop);
        }
        return 0;
    }

    static int RunLines(Screen screen)
    {
        var store = new Store(ScratchFolder);
        if (!Load(store)) return 1;
        if (store.Library.Lines.Count == 0) FillWithSamples(store);
        using (var form = new LinesForm(store) { Quiet = true, StartPosition = FormStartPosition.Manual })
        {
            var area = screen.WorkingArea;
            form.Location = new System.Drawing.Point(area.Left + (area.Width - form.Width) / 2, area.Top + (area.Height - form.Height) / 2);
            Application.Run(form);
        }
        return 0;
    }

    /// <summary>Reads the sample pictures in order and saves each that belongs in a line.</summary>
    public static void FillWithSamples(Store store)
    {
        foreach (string file in Directory.GetFiles(SelfTest.SamplesDir, "?.png").OrderBy(f => f, StringComparer.Ordinal))
            using (var picture = Capture.FromFile(file))
            using (var check = PodCheck.Of(picture, store.Library))
                if (check.CanSave) check.Save(store);
    }
}

/// <summary>The program in normal use: a tray icon and the hotkey.</summary>
public class TrayApp : ApplicationContext
{
    readonly Store store;
    readonly CardDeck deck;
    readonly NotifyIcon icon;
    readonly ScanKey scanKey = new ScanKey();
    LinesForm lines;
    ChambersForm chambers;
    SettingsForm settings;
    bool reading;

    public TrayApp(Store store)
    {
        this.store = store;
        deck = new CardDeck(store);
        var menu = Theme.Menu();
        menu.Items.Add("Lines", null, delegate { ShowLines(); });
        menu.Items.Add("Chambers", null, delegate { ShowChambers(); });
        menu.Items.Add("Guide", null, delegate { GuideForm.Open(store); });
        menu.Items.Add("Getting started", null, delegate { ShowWelcome(); });
        menu.Items.Add("Settings", null, delegate { ShowSettings(); });
        menu.Items.Add("Read a screenshot...", null, delegate { ShowLines(); lines.ReadScreenshot(); });
        menu.Items.Add("Exit", null, delegate { Application.Exit(); });
        icon = new NotifyIcon { Icon = Theme.MakeIcon(), Text = "Helix", ContextMenuStrip = menu, Visible = true };
        icon.DoubleClick += delegate { ShowLines(); };

        string said = store.LoadNote;
        scanKey.Pressed += delegate { Scan(); };
        if (scanKey.Use(store.Library.Settings.Hotkey, null) != null) said = (said == null ? "" : said + "\n") + TakenText(store.Library.Settings.Hotkey) + " Pick another key in Settings.";
        string hello = Hello(store);
        if (hello != null) said = (said == null ? "" : said + "\n") + hello;
        if (said != null) icon.ShowBalloonTip(10000, "Helix", said, ToolTipIcon.Info);
        // A first start opens the welcome by itself. Never over someone's lines: he may be in the game.
        if (store.Fresh && !store.Library.Settings.Welcomed) ShowWelcome();
    }

    /// <summary>A word for someone who used the app before it had a welcome: where it is, said once. Null for a
    /// first start (the welcome opens instead) and once it has been said.</summary>
    public static string Hello(Store store)
    {
        if (store.Fresh || store.Library.Settings.Welcomed) return null;
        store.Library.Settings.Welcomed = true;
        try { store.Save(); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return "TBS Breeder is now called Helix. Same app, same lines. Getting started is in this icon's menu.";
    }

    void ShowWelcome()
    {
        WelcomeForm.Open(store, delegate(string name)
        {
            if (name == "Lines") ShowLines();
            else if (name == "Guide") GuideForm.Open(store);
            else if (name == "Chambers") ShowChambers();
            else ShowSettings();
        });
    }

    public static string TakenText(string combo) { return combo + " is taken by another program."; }

    // A card that is up holds the old save key, so it goes; the next one uses the new key.
    string UseKeys(string scan, string save)
    {
        deck.Close();
        return scanKey.Use(scan, save);
    }

    void ShowChambers()
    {
        if (chambers == null || chambers.IsDisposed) chambers = new ChambersForm(store);
        Front(chambers);
    }

    void ShowSettings()
    {
        if (settings == null || settings.IsDisposed) settings = new SettingsForm(store, UseKeys);
        Front(settings);
    }

    void ShowLines()
    {
        if (lines == null || lines.IsDisposed) lines = new LinesForm(store);
        Front(lines);
    }

    static void Front(Form form)
    {
        form.Show();
        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
        form.Activate();
    }

    // Copies the screen, reads it on another thread and shows the card. A press during a read is ignored.
    async void Scan()
    {
        if (reading) return;
        reading = true;
        var screen = Capture.UnderCursor();
        try
        {
            if (deck.IsOpen)
            {
                deck.Close();               // it could cover the panel
                await Task.Delay(60);       // and it is on the screen until the next frame
            }
            using (var picture = Capture.Screen(screen))
            {
                var known = PodCheck.KnownSpecies(store.Library);
                var scan = await Task.Run(() => Capture.IsBlack(picture) ? null : PodReader.Read(picture, known));
                if (scan != null)
                {
                    deck.Show(new PodCheck(scan, store.Library), screen);
                    await Task.Run(() => KeepIfFailed(picture, scan));
                }
                else
                {
                    var all = Screen.AllScreens;
                    deck.Show(Capture.BlackText, all[Capture.CardScreen(Array.IndexOf(all, screen), all.Length, true)]);
                }
            }
        }
        catch (Exception e)
        {
            deck.Show("The screen could not be read: " + e.GetBaseException().Message, screen);
        }
        finally { reading = false; }
    }

    void KeepIfFailed(System.Drawing.Bitmap picture, Scan scan)
    {
        try { store.KeepFailedRead(picture, scan); }
        catch (IOException) { }                     // only a help for fixing misreads: the card already says what failed
        catch (UnauthorizedAccessException) { }
        catch (ExternalException) { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            scanKey.Dispose();
            deck.Dispose();
            icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
