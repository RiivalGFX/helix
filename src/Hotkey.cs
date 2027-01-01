using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

/// <summary>
/// One system-wide key combination. Windows sends it to a hidden message window of our own; no other
/// program is touched and no key is ever sent.
/// </summary>
public class Hotkey : NativeWindow, IDisposable
{
    const int WM_HOTKEY = 0x0312, HWND_MESSAGE = -3, Id = 1;
    const uint Alt = 1, Ctrl = 2, Shift = 4, NoRepeat = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UnregisterHotKey(IntPtr window, int id);

    static readonly Dictionary<string, uint> named = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
    {
        { "PageUp", 0x21 }, { "PageDown", 0x22 }, { "End", 0x23 }, { "Home", 0x24 }, { "Insert", 0x2D }
    };

    /// <summary>False when the text is no combination or another program already has it.</summary>
    public bool Registered { get; private set; }

    public event EventHandler Pressed;

    public Hotkey(string combo)
    {
        uint modifiers, key;
        if (!TryParse(combo, out modifiers, out key)) return;
        CreateHandle(new CreateParams { Parent = new IntPtr(HWND_MESSAGE) });
        Registered = RegisterHotKey(Handle, Id, modifiers | NoRepeat, key);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg != WM_HOTKEY) { base.WndProc(ref m); return; }
        if (Pressed != null) Pressed(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (Registered) UnregisterHotKey(Handle, Id);
        Registered = false;
        if (Handle != IntPtr.Zero) DestroyHandle();
    }

    /// <summary>Reads "Ctrl+Alt+B". Ctrl or Alt is required: a bare key, or one with only Shift (sprint),
    /// would be taken away from the game.</summary>
    public static bool TryParse(string combo, out uint modifiers, out uint key)
    {
        modifiers = key = 0;
        if (combo == null) return false;
        var parts = combo.Split('+');
        for (int i = 0; i < parts.Length - 1; i++)
        {
            string part = parts[i].Trim().ToUpperInvariant();
            if (part == "CTRL") modifiers |= Ctrl;
            else if (part == "ALT") modifiers |= Alt;
            else if (part == "SHIFT") modifiers |= Shift;
            else return false;
        }
        key = KeyCode(parts[parts.Length - 1].Trim());
        return key != 0 && (modifiers & (Ctrl | Alt)) != 0;
    }

    /// <summary>The combination in its one spelling ("ctrl + alt+b" is "Ctrl+Alt+B"), or null when it is none.</summary>
    public static string Normal(string combo)
    {
        uint modifiers, key;
        return TryParse(combo, out modifiers, out key) ? Name(modifiers, key) : null;
    }

    /// <summary>The combination held down in a key event, or null when it cannot be used.</summary>
    public static string FromKeys(Keys keys)
    {
        uint modifiers = ((keys & Keys.Control) != 0 ? Ctrl : 0) | ((keys & Keys.Alt) != 0 ? Alt : 0) | ((keys & Keys.Shift) != 0 ? Shift : 0);
        uint key = (uint)(keys & Keys.KeyCode);
        // The numpad's codes are the characters of small letters: Num 1 must not turn into A.
        if (key >= 'a' && key < 0x70) return null;
        return Normal(Name(modifiers, key));
    }

    static string Name(uint modifiers, uint key)
    {
        string name = null;
        foreach (var k in named) if (k.Value == key) name = k.Key;
        if (name == null) name = key >= 0x70 ? "F" + (key - 0x6F) : ((char)key).ToString();
        return ((modifiers & Ctrl) != 0 ? "Ctrl+" : "") + ((modifiers & Alt) != 0 ? "Alt+" : "") + ((modifiers & Shift) != 0 ? "Shift+" : "") + name;
    }

    // Letters and digits have their own character as key code; F1 to F24 start at 0x70.
    static uint KeyCode(string name)
    {
        uint code;
        if (named.TryGetValue(name, out code)) return code;
        name = name.ToUpperInvariant();
        if (name.Length == 1 && (name[0] >= 'A' && name[0] <= 'Z' || name[0] >= '0' && name[0] <= '9')) return name[0];
        int n;
        if (name.Length > 1 && name[0] == 'F' && int.TryParse(name.Substring(1), System.Globalization.NumberStyles.None, null, out n) && n >= 1 && n <= 24)
            return (uint)(0x6F + n);
        return 0;
    }
}

/// <summary>The scan key while the program runs, and the switch to other keys.</summary>
public class ScanKey : IDisposable
{
    Hotkey current;
    string combo;

    public event EventHandler Pressed;

    /// <summary>Listens for the scan combination from now on. The save key is only tried, because it is held
    /// just while a card is up; null skips that. Both work or nothing changes: returns null, or the
    /// combination another program has. The two may trade places.</summary>
    public string Use(string scan, string save)
    {
        Hotkey next = current;
        if (current == null || scan != combo)
        {
            next = new Hotkey(scan);
            if (!next.Registered)
            {
                next.Dispose();
                return scan;
            }
        }
        // The key we hold now is free for the other job as soon as it is let go below.
        bool ours = current != null && save == combo;
        if (save != null && !ours)
            using (var trial = new Hotkey(save))
                if (!trial.Registered)
                {
                    if (next != current) next.Dispose();
                    return save;
                }
        if (next == current) return null;
        if (current != null) current.Dispose();
        next.Pressed += delegate { if (Pressed != null) Pressed(this, EventArgs.Empty); };
        current = next;
        combo = scan;
        return null;
    }

    public void Dispose()
    {
        if (current != null) current.Dispose();
        current = null;
    }
}
