using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

/// <summary>The two keys, whether he has /cg, the failed-read picture, and where the data is.</summary>
public class SettingsForm : Form
{
    readonly Store store;
    readonly Func<string, string, string> useKeys;
    readonly TextBox scanKey = new TextBox(), saveKey = new TextBox();
    readonly CheckBox cg = Theme.Check("I have /cg (gender swap)");
    readonly CheckBox keepFailed = Theme.Check("Keep the picture of the last failed read (for fixing misreads)");
    readonly Label said = Theme.Label("", Theme.Body, Theme.Bad);

    /// <summary>useKeys switches to a scan and a save combination and returns null, or the one that is taken.</summary>
    public SettingsForm(Store store, Func<string, string, string> useKeys)
    {
        this.store = store;
        this.useKeys = useKeys;
        Theme.Window(this, "Helix: settings", 640, 500);
        foreach (var box in new[] { scanKey, saveKey }) box.KeyDown += TakeKeys;
        ShowKeys();
        cg.Checked = store.Library.Settings.CanChangeGender;
        cg.CheckedChanged += delegate
        {
            store.Library.Settings.CanChangeGender = cg.Checked;
            Try(delegate { store.Save(); return ""; });
        };

        keepFailed.Checked = store.Library.Settings.KeepFailedCapture;
        keepFailed.CheckedChanged += delegate
        {
            store.Library.Settings.KeepFailedCapture = keepFailed.Checked;
            Try(delegate { store.Save(); return ""; });
        };

        var keys = Theme.Table(2, 2);
        keys.AutoSize = true;
        keys.Controls.Add(Theme.Label("Scan the pod on screen", Theme.Body, Theme.Silver), 0, 0);
        keys.Controls.Add(Theme.Boxed(scanKey, 190), 1, 0);
        keys.Controls.Add(Theme.Label("Save the dino on the card", Theme.Body, Theme.Silver), 0, 1);
        keys.Controls.Add(Theme.Boxed(saveKey, 190), 1, 1);
        var keyRow = Theme.Row();
        keyRow.Controls.Add(Theme.Primary("Use these keys", delegate { UseKeys(scanKey.Text, saveKey.Text); }));
        keyRow.Controls.Add(Theme.Button("Reset to defaults", delegate { UseKeys(new Settings().Hotkey, new Settings().SaveHotkey); }));
        keyRow.Controls.Add(Theme.Label("click in a box and press the keys, or type them", Theme.Small, Theme.Dim));
        var folderRow = Theme.Row();
        folderRow.Controls.Add(Theme.Button("Open folder", delegate { Try(OpenFolder); }));
        var where = Theme.Label(store.Folder, Theme.Small, Theme.Dim);
        where.MaximumSize = new System.Drawing.Size(Theme.Px(600), 0);
        Func<string, Control> part = delegate(string name)
        {
            var label = Theme.Label(name, Theme.SmallHeading, System.Drawing.Color.White);
            label.Margin = new Padding(Theme.Px(4), Theme.Px(16), Theme.Px(4), Theme.Px(2));
            return label;
        };
        var all = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        all.Controls.AddRange(new Control[] { part("Keys"), keys, keyRow, said, part("Breeding"), cg, part("Reading the screen"), keepFailed, part("Your data"), where, folderRow });
        foreach (Control row in all.Controls) row.Dock = DockStyle.None;
        Controls.Add(all);
        Controls.Add(Theme.Header("Settings"));
    }

    /// <summary>Switches both keys and saves them. Returns null, or why the old ones stay.</summary>
    public static string SetKeys(Store store, string scan, string save, Func<string, string, string> use)
    {
        scan = Hotkey.Normal(scan);
        save = Hotkey.Normal(save);
        if (scan == null || save == null)
            return "The " + (scan == null ? "scan" : "save") + " key needs Ctrl or Alt with a letter, a digit or F1 to F24, such as Ctrl+Alt+B.";
        if (scan == save) return "The scan key and the save key can't be the same.";
        string taken = use(scan, save);
        if (taken != null) return TrayApp.TakenText(taken);
        store.Library.Settings.Hotkey = scan;
        store.Library.Settings.SaveHotkey = save;
        store.Save();
        return null;
    }

    void UseKeys(string scan, string save)
    {
        Try(() => SetKeys(store, scan, save, useKeys));
        if (said.Text == "") ShowKeys();
    }

    void ShowKeys()
    {
        scanKey.Text = store.Library.Settings.Hotkey;
        saveKey.Text = store.Library.Settings.SaveHotkey;
    }

    // Writes the combination he presses; plain typing still works.
    void TakeKeys(object sender, KeyEventArgs e)
    {
        string pressed = Hotkey.FromKeys(e.KeyData);
        if (pressed == null) return;
        ((TextBox)sender).Text = pressed;
        e.SuppressKeyPress = true;
    }

    string OpenFolder()
    {
        Directory.CreateDirectory(store.Folder);
        using (Process.Start(store.Folder)) { }
        return null;
    }

    void Try(Func<string> change)
    {
        try { said.Text = change() ?? ""; }
        catch (Exception e)
        {
            if (!(e is IOException) && !(e is UnauthorizedAccessException) && !(e is System.ComponentModel.Win32Exception)) throw;
            said.Text = "That did not work: " + e.Message;
        }
    }
}
