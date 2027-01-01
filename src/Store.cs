using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

/// <summary>
/// Everything he has saved: library.json in one folder, scan pictures in "pictures" and a dated copy
/// from every start in "backups".
/// </summary>
public class Store
{
    const string StampFormat = "yyyyMMdd-HHmmss";
    const int BackupsKept = 30;

    readonly string folder, file, pictures, backups;

    /// <summary>Something was saved: open windows show it again.</summary>
    public event EventHandler Changed;

    public string Folder { get { return folder; } }

    /// <summary>Never null.</summary>
    public Library Library = new Library();
    /// <summary>Null, or a sentence to show him after Load.</summary>
    public string LoadNote;
    /// <summary>The last Load found no data file and no backup: this is a first start.</summary>
    public bool Fresh;

    public Store(string folder)
    {
        this.folder = folder;
        file = Path.Combine(folder, "library.json");
        pictures = Path.Combine(folder, "pictures");
        backups = Path.Combine(folder, "backups");
    }

    /// <summary>Reads the data file. A damaged one is set aside, never overwritten, and the newest good backup
    /// takes its place. A file that is there but cannot be opened throws: that is not damage.</summary>
    public void Load()
    {
        LoadNote = null;
        Fresh = false;
        Library = new Library();
        bool exists = File.Exists(file);
        if (exists)
        {
            var read = Parse<Library>(File.ReadAllText(file));
            if (read != null)
            {
                Library = read;
                Backup();       // before any save, so what an older file held is still to be had
                LoadNote = LeftOutNote(read);
                return;
            }
        }

        string setAside = null;
        if (exists)
        {
            string name = "library.damaged-" + Stamp();
            setAside = name + ".json";
            for (int n = 2; File.Exists(Path.Combine(folder, setAside)); n++) setAside = name + "-" + n + ".json";
            File.Move(file, Path.Combine(folder, setAside));
        }
        string keptAs = exists ? " The damaged file is kept as " + setAside + "." : "";
        foreach (string backup in BackupFiles())
        {
            var good = Parse<Library>(File.ReadAllText(backup));
            if (good == null) continue;
            Library = good;
            Save();     // or the next start would find no data file
            LoadNote = "Your data file was " + (exists ? "damaged" : "missing") + ". Started from the backup of " + BackupTime(backup) + "." + keptAs;
            if (good.LeftOut > 0) LoadNote += " " + LeftOutNote(good);
            return;
        }
        if (exists) LoadNote = "Your data file was damaged and there is no good backup, so this starts empty." + keptAs;
        else Fresh = true;
    }

    // Null when nothing was left out.
    static string LeftOutNote(Library lib)
    {
        return lib.LeftOut == 0 ? null : LeftOutCount(lib) + " left out of your lines; the old file is in backups.";
    }

    static string LeftOutCount(Library lib) { return lib.LeftOut + (lib.LeftOut == 1 ? " culled or spare dino was" : " culled or spare dinos were"); }

    /// <summary>Writes a new file first and then swaps it in, so a crash half way leaves the old one whole.</summary>
    public void Save()
    {
        Directory.CreateDirectory(folder);
        string fresh = file + ".tmp";
        File.WriteAllText(fresh, Json().Serialize(Library));
        if (File.Exists(file)) File.Replace(fresh, file, null);
        else File.Move(fresh, file);
        if (Changed != null) Changed(this, EventArgs.Empty);
    }

    /// <summary>Saves a good scan as a new dino in its species' line, which is made when there is none.
    /// As the male it takes the slot, and the male before it leaves the line.</summary>
    public Dino AddScan(Scan scan, string role, bool project = false)
    {
        if (!scan.Ok) throw new ArgumentException("A scan that failed its checks is never saved.");
        var dino = new Dino
        {
            Id = NewId(), Name = scan.Name, Species = scan.Species, Sex = scan.Sex, Level = scan.Level,
            Stats = scan.Stats, Colors = scan.Colors, Role = role, Project = project,
            ScannedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
        };
        if (scan.Crop != null) SavePicture(dino, scan.Crop);

        var line = Library.Lines.Find(l => l.Species == scan.Species);
        bool isNew = line == null;
        if (isNew)
        {
            line = new Line { Species = scan.Species };
            Library.Lines.Add(line);
        }
        var before = role == Role.Male ? Rules.Male(line) : null;
        Action putBack = before == null ? null : TakeOut(line, before);
        line.Dinos.Add(dino);
        try { Save(); }
        catch
        {
            // He is told it was not saved, so it must not slip in with the next save.
            line.Dinos.Remove(dino);
            if (putBack != null) putBack();
            if (isNew) Library.Lines.Remove(line);
            throw;
        }
        return dino;
    }

    /// <summary>Gives dinos of the line another role, in one save. A new male takes the slot and the one before
    /// him leaves the line. Refused when one of them cannot have the role.</summary>
    public void SetRole(Line line, string role, params Dino[] dinos)
    {
        if (role == Role.Male && dinos.Length != 1 || !Array.TrueForAll(dinos, d => Rules.CanBe(d, role, Library.Settings)))
            throw new ArgumentException("These dinos cannot be given the role " + role + ".");
        var roles = Array.ConvertAll(dinos, d => d.Role);
        var before = role == Role.Male ? Rules.Male(line) : null;
        Action putBack = before == null || before == dinos[0] ? null : TakeOut(line, before);
        foreach (var d in dinos) d.Role = role;
        try { Save(); }
        catch
        {
            for (int i = 0; i < dinos.Length; i++) dinos[i].Role = roles[i];
            if (putBack != null) putBack();
            throw;
        }
    }

    /// <summary>Removes dinos, their chamber slots and their pictures. A line goes with its last dino.</summary>
    public void Remove(Line line, params Dino[] dinos)
    {
        Vacate(dinos);
        line.Dinos.RemoveAll(dinos.Contains);
        if (line.Dinos.Count == 0) Library.Lines.Remove(line);
        Save();
        foreach (var d in dinos)
            if (PicturePath(d) != null) File.Delete(PicturePath(d));
    }

    /// <summary>Puts corrected values on a dino: name, sex, level and points. The species stays.
    /// When the sex was wrong the dino may lose its place: unless he has /cg, a male among the females
    /// goes to the ones to combine and a female in the male slot to the females.</summary>
    public void Fix(Dino dino, Scan values)
    {
        dino.Name = values.Name;
        dino.Sex = values.Sex;
        dino.Level = values.Level;
        dino.Stats = values.Stats;
        if (!Rules.CanBe(dino, dino.Role, Library.Settings)) dino.Role = dino.Sex == "F" ? Role.Female : Role.Combine;
        Save();
    }

    /// <summary>Gives a chamber these values, or makes one when it is null. A dino sits in one chamber at a time:
    /// whoever goes in leaves the old one. A Tier 2 holds a count and no dinos.</summary>
    public Chamber PutChamber(Chamber chamber, Chamber values)
    {
        if (chamber == null)
        {
            chamber = new Chamber { Id = NewId() };
            Library.Chambers.Add(chamber);
        }
        bool breeds = values.Kind != "T2";
        // The same map typed another way is the same map: the limit counts by name.
        var known = Library.Chambers.Where(c => c != chamber).Select(c => c.Map).Concat(Library.Maps.Select(m => m.Map));
        chamber.Map = known.FirstOrDefault(m => string.Equals(m, values.Map, StringComparison.OrdinalIgnoreCase)) ?? values.Map;
        chamber.Name = values.Name;
        chamber.Kind = breeds ? "T1" : "T2";
        chamber.Note = values.Note;
        chamber.GrowingCount = breeds ? 0 : values.GrowingCount;

        Empty(chamber);
        if (breeds)
        {
            var male = Rules.FindDino(Library, values.MaleId);
            var females = values.FemaleIds.Select(id => Rules.FindDino(Library, id)).Where(d => d != null && d != male).Distinct().ToList();
            var all = male == null ? females : females.Concat(new[] { male }).ToList();
            Vacate(all);
            foreach (var d in all) d.ChamberId = chamber.Id;
            chamber.MaleId = male == null ? null : male.Id;
            chamber.FemaleIds = females.Select(d => d.Id).ToList();
        }
        Save();
        return chamber;
    }

    public void DeleteChamber(Chamber chamber)
    {
        Empty(chamber);
        Library.Chambers.Remove(chamber);
        Save();
    }

    /// <summary>What the base on a map is, for the Tier 1 limit.</summary>
    public void SetMap(string map, bool cave, bool booster)
    {
        var flags = Library.Maps.Find(m => m.Map == map);
        if (flags == null) Library.Maps.Add(flags = new MapFlags { Map = map });
        flags.Cave = cave;
        flags.Booster = booster;
        Save();
    }

    /// <summary>Keeps the screen of a failed hotkey read in "debug", over the one before it, when he allows
    /// it. A good read leaves the folder alone. This is for fixing the reader; no dino comes of it.</summary>
    public void KeepFailedRead(Bitmap capture, Scan scan)
    {
        if (scan.Ok || !Library.Settings.KeepFailedCapture) return;
        string debug = Path.Combine(folder, "debug");
        Directory.CreateDirectory(debug);
        capture.Save(Path.Combine(debug, "last-failed.png"), ImageFormat.Png);
        File.WriteAllLines(Path.Combine(debug, "last-failed.txt"), new[]
        {
            "Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            "Screen: " + capture.Width + " x " + capture.Height,
            "Problem: " + scan.Problem
        });
    }

    /// <summary>The full path of a dino's picture, or null when it has none.</summary>
    public string PicturePath(Dino dino)
    {
        return string.IsNullOrEmpty(dino.Picture) ? null : Path.Combine(pictures, dino.Picture);
    }

    /// <summary>Writes the named lines to one file another copy of this program can import, with the chambers
    /// they sit in. A chamber that holds no dino at all (a Tier 2) goes along too.</summary>
    public void Export(string file, IEnumerable<string> species, bool withPictures)
    {
        var lines = Library.Lines.Where(l => species.Contains(l.Species)).ToList();
        var dinos = lines.SelectMany(l => l.Dinos).ToList();
        var ids = new HashSet<string>(dinos.Select(d => d.Id));
        var chambers = new List<Chamber>();
        foreach (var c in Library.Chambers)
        {
            var females = c.FemaleIds.Where(ids.Contains).ToList();
            string male = c.MaleId != null && ids.Contains(c.MaleId) ? c.MaleId : null;
            bool empty = c.MaleId == null && c.FemaleIds.Count == 0;
            if (!empty && male == null && females.Count == 0) continue;
            chambers.Add(new Chamber { Id = c.Id, Name = c.Name, Map = c.Map, Kind = c.Kind, GrowingCount = c.GrowingCount, Note = c.Note, MaleId = male, FemaleIds = females });
        }

        var export = new Dictionary<string, object> { { "Version", Library.Version }, { "Lines", lines }, { "Chambers", chambers }, { "Maps", Library.Maps } };
        if (withPictures)
            export["Pictures"] = dinos.Where(d => PicturePath(d) != null && File.Exists(PicturePath(d)))
                .ToDictionary(d => d.Id, d => Convert.ToBase64String(File.ReadAllBytes(PicturePath(d))));
        File.WriteAllText(file, Json().Serialize(export));
    }

    class ExportFile : Library
    {
        public Dictionary<string, string> Pictures = new Dictionary<string, string>();
    }

    /// <summary>Brings in every line of an exported file. A line he already has is replaced, or comes in beside
    /// it as "... (imported)". Returns a sentence saying what came in.</summary>
    public string Import(string file, bool replace)
    {
        var incoming = Parse<ExportFile>(File.ReadAllText(file));
        if (incoming == null) return "That file is not a Helix export. Nothing was brought in.";
        if (incoming.Lines.Count == 0) return "That file holds no lines. Nothing was brought in.";
        if (replace) Backup();

        var arrived = new Dictionary<string, Dino>();   // by the id it had in the file
        var copies = new HashSet<Dino>();               // dinos of a line that came in beside his own
        var said = new List<string>();
        foreach (var line in incoming.Lines)
        {
            int mine = Library.Lines.FindIndex(l => l.Species == line.Species);
            bool copy = mine >= 0 && !replace;
            if (copy) line.Species = FreeName(line.Species);
            foreach (var dino in line.Dinos)
            {
                string old = dino.Id, picture = null;
                dino.Id = NewId();
                dino.ChamberId = dino.Picture = null;
                if (old != null)
                {
                    arrived[old] = dino;
                    if (incoming.Pictures != null) incoming.Pictures.TryGetValue(old, out picture);
                }
                if (picture != null) SavePicture(dino, picture);
                if (copy) copies.Add(dino);
            }
            if (mine >= 0 && replace)
            {
                Vacate(Library.Lines[mine].Dinos);
                Library.Lines[mine] = line;
            }
            else Library.Lines.Add(line);
            said.Add(line.Species + " (" + line.Dinos.Count + (line.Dinos.Count == 1 ? " dino" : " dinos") + (mine >= 0 && replace ? ", replacing yours" : "") + ")");
        }
        foreach (var c in incoming.Chambers) PlaceChamber(c, arrived, copies);
        foreach (var m in incoming.Maps)
            if (!Library.Maps.Exists(x => x.Map == m.Map)) Library.Maps.Add(m);
        Save();
        return "Brought in " + string.Join(", ", said) + "." + (incoming.LeftOut > 0 ? " " + LeftOutCount(incoming) + " left out." : "");
    }

    /// <summary>A line as plain text for Discord.</summary>
    public string Summary(Line line)
    {
        var text = new StringBuilder();
        var male = Rules.Male(line);
        text.AppendLine(line.Species);
        text.AppendLine("Male: " + (male == null ? "none" : male.Name + " " + male.Level + (male.Sex == "F" ? " (female, needs /cg)" : "")));
        text.AppendLine("Best of each stat that matters:");
        var best = Rules.Best(line);
        for (int i = 0; i < 6; i++)
        {
            if (!line.Matters[i] || line.Dinos.Count == 0) continue;
            var holder = line.Dinos.Where(d => d.Stats[i].Value == best[i]).OrderByDescending(d => d.Level).First();
            text.AppendLine("- " + Rules.StatNames[i] + " " + best[i] + " (" + holder.Name + " " + holder.Level + ")");
        }
        text.Append("Females: " + Rules.Females(line).Count + ", to combine: " + line.Dinos.Count(d => d.Role == Role.Combine));
        return text.ToString();
    }

    // The same chamber (name, map, kind) is not made twice; a new one is added. His own chambers keep what is
    // in them: an arriving male takes only an empty slot, and copies of dinos he already has stay out.
    void PlaceChamber(Chamber c, Dictionary<string, Dino> arrived, HashSet<Dino> copies)
    {
        var target = Library.Chambers.Find(x => x.Name == c.Name && x.Map == c.Map && x.Kind == c.Kind);
        bool isNew = target == null;
        if (isNew)
        {
            target = new Chamber { Id = NewId(), Name = c.Name, Map = c.Map, Kind = c.Kind, GrowingCount = c.GrowingCount, Note = c.Note };
            Library.Chambers.Add(target);
        }
        Dino dino;
        if (c.MaleId != null && target.MaleId == null && arrived.TryGetValue(c.MaleId, out dino) && (isNew || !copies.Contains(dino)))
        {
            target.MaleId = dino.Id;
            dino.ChamberId = target.Id;
        }
        foreach (string id in c.FemaleIds)
            if (id != null && arrived.TryGetValue(id, out dino) && (isNew || !copies.Contains(dino)))
            {
                target.FemaleIds.Add(dino.Id);
                dino.ChamberId = target.Id;
            }
    }

    void Empty(Chamber chamber)
    {
        foreach (var d in Library.Lines.SelectMany(l => l.Dinos).Where(d => d.ChamberId == chamber.Id)) d.ChamberId = null;
        chamber.MaleId = null;
        chamber.FemaleIds.Clear();
    }

    // Takes dinos out of every chamber.
    void Vacate(IEnumerable<Dino> dinos) { Vacate(Library, dinos); }

    static void Vacate(Library library, IEnumerable<Dino> dinos)
    {
        var ids = new HashSet<string>(dinos.Select(d => d.Id));
        foreach (var d in dinos) d.ChamberId = null;
        foreach (var c in library.Chambers)
        {
            if (c.MaleId != null && ids.Contains(c.MaleId)) c.MaleId = null;
            c.FemaleIds.RemoveAll(ids.Contains);
        }
    }

    // Takes a dino out of its line and chamber. The action returned puts it back where it was.
    Action TakeOut(Line line, Dino dino)
    {
        int at = line.Dinos.IndexOf(dino);
        string chamberId = dino.ChamberId;
        var chamber = Library.Chambers.Find(c => c.MaleId == dino.Id || c.FemaleIds.Contains(dino.Id));
        string maleId = chamber == null ? null : chamber.MaleId;
        var femaleIds = chamber == null ? null : chamber.FemaleIds.ToList();
        Vacate(new[] { dino });
        line.Dinos.Remove(dino);
        return delegate
        {
            line.Dinos.Insert(at, dino);
            dino.ChamberId = chamberId;
            if (chamber == null) return;
            chamber.MaleId = maleId;
            chamber.FemaleIds = femaleIds;
        };
    }

    string FreeName(string species)
    {
        string name = species + " (imported)";
        for (int n = 2; Library.Lines.Exists(l => l.Species == name); n++) name = species + " (imported " + n + ")";
        return name;
    }

    void SavePicture(Dino dino, Bitmap picture)
    {
        Directory.CreateDirectory(pictures);
        dino.Picture = dino.Id + ".png";
        picture.Save(PicturePath(dino), ImageFormat.Png);
    }

    // From an imported file: anything that is not a picture is left out.
    void SavePicture(Dino dino, string base64)
    {
        try
        {
            using (var stream = new MemoryStream(Convert.FromBase64String(base64)))
            using (var picture = new Bitmap(stream))
                SavePicture(dino, picture);
        }
        catch (FormatException) { }
        catch (ArgumentException) { }
        catch (System.Runtime.InteropServices.ExternalException) { dino.Picture = null; }
    }

    // Only ever called when library.json is known to be good.
    void Backup()
    {
        Directory.CreateDirectory(backups);
        if (File.Exists(file)) File.Copy(file, Path.Combine(backups, "library-" + Stamp() + ".json"), true);
        foreach (string old in BackupFiles().Skip(BackupsKept)) File.Delete(old);
    }

    // Newest first, by the stamp in the name: a copied file keeps the date of its original.
    List<string> BackupFiles()
    {
        if (!Directory.Exists(backups)) return new List<string>();
        return Directory.GetFiles(backups, "library-*.json").OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();
    }

    static string BackupTime(string backup)
    {
        string stamp = Path.GetFileNameWithoutExtension(backup).Substring("library-".Length);
        DateTime time;
        return DateTime.TryParseExact(stamp, StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time)
            ? time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : stamp;
    }

    // Null when the text is not a whole library: cut off, empty, or with a line or dino the rules could not use.
    static T Parse<T>(string text) where T : Library
    {
        T lib;
        try
        {
            var root = Json().DeserializeObject(text) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("Lines")) return null;
            lib = Json().Deserialize<T>(text);
        }
        catch (Exception) { return null; }      // the serializer throws a bare Exception for a bad number; no file is touched here
        if (lib == null || lib.Lines == null || !lib.Lines.TrueForAll(IsWhole)) return null;
        lib.Chambers = lib.Chambers ?? new List<Chamber>();
        lib.Maps = lib.Maps ?? new List<MapFlags>();
        lib.Settings = lib.Settings ?? new Settings();
        lib.Settings.Hotkey = lib.Settings.Hotkey ?? new Settings().Hotkey;
        lib.Settings.SaveHotkey = lib.Settings.SaveHotkey ?? new Settings().SaveHotkey;
        lib.Chambers.RemoveAll(c => c == null);
        lib.Maps.RemoveAll(m => m == null);
        foreach (var c in lib.Chambers) c.FemaleIds = c.FemaleIds ?? new List<string>();
        ConvertRoles(lib);
        return lib;
    }

    // Files from before the male slot say "breeder" (of any sex), "keep", "candidate" and "culled". The culled
    // and the males that were kept as spares are dropped, and a line goes with its last dino. Only the old
    // words are changed, so a female he put in the slot with /cg stays there.
    static void ConvertRoles(Library lib)
    {
        foreach (var line in lib.Lines)
        {
            var dropped = line.Dinos.FindAll(d => d.Role == "culled" || d.Role == "keep" && d.Sex != "F");
            Vacate(lib, dropped);
            line.Dinos.RemoveAll(dropped.Contains);
            lib.LeftOut += dropped.Count;
            foreach (var d in line.Dinos)
            {
                if (d.Role == "breeder") d.Role = d.Sex == "F" ? Role.Female : Role.Male;
                else if (d.Role == "keep") d.Role = Role.Female;
                else if (d.Role != Role.Male && d.Role != Role.Female) d.Role = Role.Combine;
                // Two males only come from a file edited by hand: the first has the slot.
                if (d.Role == Role.Male && Rules.Male(line) != d) d.Role = Role.Combine;
            }
        }
        if (lib.LeftOut > 0) lib.Lines.RemoveAll(l => l.Dinos.Count == 0);
    }

    static bool IsWhole(Line line)
    {
        return line != null && line.Species != null && line.Matters != null && line.Matters.Length == 6 && line.Dinos != null
            && line.Dinos.TrueForAll(d => d != null && d.Level > 0 && d.Stats != null && d.Stats.Length == 6 && Array.TrueForAll(d.Stats, p => p != null));
    }

    // Pictures make an export far longer than the serializer's own limit of about 2 million characters.
    static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }

    static string Stamp() { return DateTime.Now.ToString(StampFormat, CultureInfo.InvariantCulture); }

    static string NewId() { return Guid.NewGuid().ToString("N"); }
}
