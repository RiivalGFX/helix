using System.Collections.Generic;
using System.Drawing;
using System.Web.Script.Serialization;

// Everything from Dino down is written to the data file as it stands: public fields, and constructors
// that fill the lists, so a key missing from an older file gets its default.

/// <summary>One stat's points: wild, tamed (spent by the player) and from mutations.</summary>
public class StatPoints
{
    public int W, T, M;

    /// <summary>What a baby can inherit. Tamed points are not passed on.</summary>
    [ScriptIgnore]
    public int Value { get { return W + M; } }
}

/// <summary>What was read off one picture. Never written to a file.</summary>
public class Scan
{
    public bool Ok;
    /// <summary>A sentence for the card when not Ok.</summary>
    public string Problem;
    public string Name, Species;
    public int Level;
    /// <summary>"M" or "F".</summary>
    public string Sex;
    /// <summary>Six: health, stamina, weight, melee, oxygen, food.</summary>
    public StatPoints[] Stats;
    /// <summary>Colour-region numbers, or null when they did not read cleanly.</summary>
    public int[] Colors;
    /// <summary>The panel, for keeping beside a saved dino.</summary>
    [ScriptIgnore]
    public Bitmap Crop;
}

/// <summary>What a dino is to its line, laid out as a Tier 1 chamber is. Spares and culls are in no line:
/// they go to the tribe's community fridge.</summary>
public static class Role
{
    /// <summary>In the male slot. At most one per line; a female is there only to be changed with /cg.</summary>
    public const string Male = "male";
    /// <summary>Breeds with the male. Any number; a male is among them only to be changed with /cg.</summary>
    public const string Female = "female";
    /// <summary>Carries a best stat that is not bred into the male yet.</summary>
    public const string Combine = "combine";
}

/// <summary>One animal in a line.</summary>
public class Dino
{
    public string Id;
    public string Name, Species, Sex;
    public int Level;
    public StatPoints[] Stats;
    public int[] Colors;
    /// <summary>One of the words in Role. Older files are converted when read (see Store).</summary>
    public string Role;
    /// <summary>Among the females only until a baby has its best stat as well as the male's.</summary>
    public bool Project;
    public string ChamberId;
    public string Note;
    public string ScannedAt;
    /// <summary>File name in the pictures folder, or null.</summary>
    public string Picture;
}

public class Line
{
    /// <summary>The line's own name: the species, or "ROCK DRAKE (imported)" for a second one.</summary>
    public string Species;
    /// <summary>Six, in the stat order. All count until he picks.</summary>
    public bool[] Matters = { true, true, true, true, true, true };
    public List<Dino> Dinos = new List<Dino>();
}

public class Chamber
{
    public string Id, Name, Map;
    /// <summary>"T1" (breeds) or "T2" (grows).</summary>
    public string Kind;
    public string MaleId;
    public List<string> FemaleIds = new List<string>();
    public int GrowingCount;
    public string Note;
}

public class MapFlags
{
    public string Map;
    public bool Cave, Booster;
}

public class Settings
{
    /// <summary>Scans the screen.</summary>
    public string Hotkey = "Ctrl+Alt+B";
    /// <summary>Saves the dino on the card.</summary>
    public string SaveHotkey = "Ctrl+Alt+S";
    /// <summary>He has /cg (gender swap), a VIP command most players do not have.</summary>
    public bool CanChangeGender = false;
    /// <summary>Keeps the capture of the last failed hotkey read, so the misread can be looked into.</summary>
    public bool KeepFailedCapture = true;
    /// <summary>How many Tier 1 breed chambers he has; 0 when he has not said, and then every line gets one.</summary>
    public int Chambers = 0;
    /// <summary>His base is in a cave, or has a Booster: both raise the TBS limit on chambers.</summary>
    public bool Cave = false, Booster = false;
    /// <summary>He has seen the welcome, or been told where it is.</summary>
    public bool Welcomed = false;
}

public class Library
{
    public int Version = 1;
    public List<Line> Lines = new List<Line>();
    public List<Chamber> Chambers = new List<Chamber>();
    public List<MapFlags> Maps = new List<MapFlags>();
    public Settings Settings = new Settings();
    /// <summary>How many culled and spare dinos of an older file were dropped when it was read.</summary>
    [ScriptIgnore]
    public int LeftOut;
}
