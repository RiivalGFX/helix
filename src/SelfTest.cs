using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

/// <summary>The program's own tests: "Helix.exe --selftest [filter]". The report goes to selftest.log beside the exe.</summary>
public static class SelfTest
{
    static string filter;
    static int passed, failed;
    static StringBuilder report;

    /// <summary>Runs every test, or only checks whose name contains the filter. Returns the number of failures.</summary>
    public static int Run(string nameFilter)
    {
        filter = nameFilter;
        passed = failed = 0;
        report = new StringBuilder();

        Group("ocr", OcrTests);
        Group("grid", GridTests);
        Group("digits", DigitTests);
        foreach (var e in LoadExpected())
        {
            var sample = e;
            Group("boxes." + sample.File, delegate { BoxTests(sample); });
            Group("pod." + sample.File, delegate { PodTests(sample); });
        }
        Group("pod", PodSceneTests);
        Group("pod.sex", SexTests);
        Group("rules.verdict", VerdictTests);
        Group("rules.openslot", OpenSlotTests);
        Group("rules.swap", SwapTests);
        Group("rules.do", InstructionTests);
        Group("rules.same", FindSameTests);
        Group("rules.pairs", PairTests);
        Group("rules.chambers", ChamberTests);
        Group("store.roundtrip", InFolder(RoundTripTests));
        Group("store.roles", InFolder(RoleTests));
        Group("store.convert", InFolder(ConvertTests));
        Group("store.backups", InFolder(BackupTests));
        Group("store.damaged", InFolder(DamagedTests));
        Group("store.missing", InFolder(MissingTests));
        Group("store.import", InFolder(ImportTests));
        Group("store.import.replace", InFolder(ReplaceTests));
        Group("store.import.bad", InFolder(BadImportTests));
        Group("store.summary", InFolder(SummaryTests));

        Group("hotkey", HotkeyTests);
        Group("capture", CaptureTests);
        Group("card.roles", InFolder(SaveRoleTests));
        Group("card", InFolder(CardTests));
        Group("lines", LinesTests);
        Group("lines.edit", InFolder(EditTests));
        Group("lines.window", InFolder(LinesWindowTests));
        Group("plan", PlanTests);
        Group("plan.window", InFolder(PlanWindowTests));
        Group("welcome", InFolder(WelcomeTests));
        Group("settings", InFolder(SettingsTests));
        Group("failed", InFolder(FailedReadTests));
        Group("guide", GuideTests);
        Group("guide.window", InFolder(GuideWindowTests));

        if (passed + failed == 0) Fail("selftest", "no check ran");
        report.AppendLine("SELFTEST " + passed + " passed, " + failed + " failed");
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "selftest.log"), report.ToString(), Encoding.UTF8);
        return failed;
    }

    public static void Check(string name, bool ok, string detail)
    {
        if (filter != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) return;
        if (ok) passed++;
        else Fail(name, detail);
    }

    /// <summary>Words the shared texts must never hold (a builder's own name, tribe or map), one per line in
    /// private-words.txt beside the samples folder. The file is not in the repository; without it nothing is checked.</summary>
    static string[] PrivateWords
    {
        get
        {
            string file = Path.Combine(Path.GetDirectoryName(SamplesDir), "private-words.txt");
            if (!File.Exists(file)) return new string[0];
            var words = new List<string>();
            foreach (string line in File.ReadAllLines(file)) if (line.Trim().Length > 0) words.Add(line.Trim());
            return words.ToArray();
        }
    }

    /// <summary>The samples folder, found by walking up from the exe.</summary>
    public static string SamplesDir
    {
        get
        {
            for (var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); d != null; d = d.Parent)
            {
                string s = Path.Combine(d.FullName, "samples");
                if (File.Exists(Path.Combine(s, "expected.json"))) return s;
            }
            throw new DirectoryNotFoundException("No samples\\expected.json above " + AppDomain.CurrentDomain.BaseDirectory);
        }
    }

    static void Fail(string name, string detail)
    {
        failed++;
        report.AppendLine("FAIL " + name + ": " + detail);
    }

    // A crash inside a group is a failure whatever the filter, never a hung crash dialog.
    static void Group(string name, Action tests)
    {
        try { tests(); }
        catch (Exception e) { Fail(name + ".crashed", e.ToString()); }
    }

    static void OcrTests()
    {
        using (var b = new Bitmap(Path.Combine(SamplesDir, "7.png")))
        {
            var lines = Ocr.Read(b);
            Check("ocr.title.sample7", lines.Count > 0 && lines[0].Text.Contains("LVL 366"), lines.Count > 0 ? lines[0].Text : "no lines");
        }
    }

    class Expected
    {
        public string File { get; set; }
        public string Name { get; set; }
        public string Species { get; set; }
        public string Sex { get; set; }
        public int Level { get; set; }
        public int[] W { get; set; }
        public int[] M { get; set; }

        /// <summary>Null when the scan says exactly this, else what is different.</summary>
        public string Differs(Scan s)
        {
            if (!s.Ok) return "not ok: " + s.Problem;
            if (s.Name != Name || s.Species != Species || s.Level != Level || s.Sex != Sex)
                return "read " + s.Name + " / " + s.Species + " / " + s.Level + " / " + s.Sex;
            for (int i = 0; i < 6; i++)
                if (s.Stats[i].W != W[i] || s.Stats[i].T != 0 || s.Stats[i].M != M[i])
                    return "stat " + i + " read W" + s.Stats[i].W + " T" + s.Stats[i].T + " M" + s.Stats[i].M;
            return null;
        }
    }

    static List<Expected> LoadExpected()
    {
        string json = File.ReadAllText(Path.Combine(SamplesDir, "expected.json"));
        return new JavaScriptSerializer().Deserialize<List<Expected>>(json);
    }

    static Bitmap Sample(string file)
    {
        return new Bitmap(Path.Combine(SamplesDir, file));
    }

    static void GridTests()
    {
        using (var blank = new Bitmap(800, 600))
            Check("grid.none.blank", PanelFinder.Find(blank).Count == 0, "found a grid in an empty picture");
        using (var two = SideBySide("5.png", "6.png"))
        {
            int n = PanelFinder.Find(two).Count;
            Check("grid.two", n == 2, n.ToString());
        }
    }

    // No box in the samples holds a 3 or a 9, so those two are proved on other numbers in the same font,
    // none of which a template was made from.
    static void DigitTests()
    {
        using (var six = Sample("6.png"))
        using (var seven = Sample("7.png"))
        {
            CheckDigits("digits.region43", six, new Rectangle(231, 158, 42, 17), "43");
            CheckDigits("digits.region29", seven, new Rectangle(423, 160, 42, 17), "29");
            var melee = PanelFinder.Find(seven)[0].Boxes[3, 0];
            CheckDigits("digits.melee513.9", seven, new Rectangle(melee.X - 114, melee.Y, 70, melee.Height), "5139");
        }
    }

    static void CheckDigits(string name, Bitmap bmp, Rectangle where, string want)
    {
        string read = "";
        foreach (var g in BoxReader.Glyphs(bmp, where))
        {
            double score, lead;
            int d = BoxReader.Match(g, out score, out lead);
            if (score >= BoxReader.MinScore && lead >= BoxReader.MinLead) read += d;
        }
        Check(name, read == want, "read " + read);
    }

    static void BoxTests(Expected e)
    {
        using (var bmp = Sample(e.File))
        {
            var grids = PanelFinder.Find(bmp);
            Check("grid.count." + e.File, grids.Count == 1, grids.Count.ToString());
            for (int s = 0; s < 6; s++)
            {
                int[] want = { e.W[s], 0, e.M[s] };
                for (int k = 0; k < 3; k++)
                {
                    int got = grids.Count == 0 ? -1 : BoxReader.Read(bmp, grids[0].Boxes[s, k]);
                    Check("box." + "WTM"[k] + "." + e.File + "." + s, got == want[k], "read " + got + ", should be " + want[k]);
                }
            }
        }
    }

    static readonly string[] noSpecies = new string[0];

    // Colour-region numbers of the samples, read by eye. They may stay unread, but never be wrong.
    static readonly Dictionary<string, string> regionColors = new Dictionary<string, string>
    {
        { "1.png", "40,38,204,36,33" }, { "2.png", "40,36,243,36,33" }, { "3.png", "62,40,29,75,41,19" },
        { "4.png", "64,40,35,75,41,19" }, { "5.png", "24,41,63,25,24,21" }, { "6.png", "24,52,43,25,24,32" },
        { "7.png", "24,52,63,25,29,32" }
    };

    static void PodTests(Expected e)
    {
        using (var bmp = Sample(e.File))
        {
            var s = PodReader.Read(bmp, noSpecies);
            string differs = e.Differs(s);
            Check("pod." + e.File, differs == null, differs);
            Check("pod.checksum." + e.File, s.Ok && PodReader.Checksum(s), s.Problem);
            string colors = s.Colors == null ? null : string.Join(",", s.Colors);
            Check("pod.colors." + e.File, colors == null || colors == regionColors[e.File], colors);
            Check("pod.crop." + e.File, s.Crop != null && s.Crop.Width >= bmp.Width * 0.9 && s.Crop.Height >= bmp.Height * 0.9,
                s.Crop == null ? "no crop" : s.Crop.Size.ToString());
        }
    }

    static void PodSceneTests()
    {
        // Two title forms: a named dino, and an unnamed one (seen on a video frame of the breed chamber).
        var t = new Scan();
        Check("title.named", PodReader.ParseTitle("ROCKDRAKE - LVL 366 (ROCK DRAKE)", t) && t.Name == "ROCKDRAKE" && t.Level == 366 && t.Species == "ROCK DRAKE", t.Name + "|" + t.Level + "|" + t.Species);
        t = new Scan();
        Check("title.unnamed", PodReader.ParseTitle("DODO  LVL 34", t) && t.Name == "DODO" && t.Level == 34 && t.Species == "DODO", t.Name + "|" + t.Level + "|" + t.Species);
        t = new Scan();
        Check("title.unnamed.two.words", PodReader.ParseTitle("rock drake LVL 345", t) && t.Species == "ROCK DRAKE" && t.Level == 345, t.Species + "|" + t.Level);
        Check("title.no.name", !PodReader.ParseTitle("LVL 34", new Scan()), "");
        Check("title.no.level", !PodReader.ParseTitle("DODO LVL", new Scan()), "");
        Check("title.junk", !PodReader.ParseTitle("CRYOPOD THROW TO DEPLOY", new Scan()) && !PodReader.ParseTitle("", new Scan()) && !PodReader.ParseTitle(null, new Scan()), "");
        var all = LoadExpected();
        Expected five = all.Find(e => e.File == "5.png"), six = all.Find(e => e.File == "6.png");

        using (var seven = Sample("7.png"))
        {
            Check("pod.fix.species", PodReader.Read(seven, new[] { "ROCK DRAKE" }).Species == "ROCK DRAKE", "");
            // One letter off a known species is corrected; the name never is.
            var s = PodReader.Read(seven, new[] { "ROCK DRAKF", "MANAGARMR" });
            Check("pod.fix.near", s.Species == "ROCK DRAKF" && s.Name == "ROCKDRAKE", s.Name + " / " + s.Species);
            s = PodReader.Read(seven, new[] { "ROCK DRAKF", "ROCK DRAKX" });
            Check("pod.fix.ambiguous", s.Species == "ROCK DRAKE", s.Species);
        }

        // X-YUTYRANNUS is another species than YUTYRANNUS, though only two letters away.
        using (var one = Sample("1.png"))
        {
            var s = PodReader.Read(one, new[] { "YUTYRANNUS" });
            Check("pod.fix.variant", s.Species == "X-YUTYRANNUS", s.Species);
        }

        using (var empty = new Bitmap(1920, 1080))
        {
            var s = PodReader.Read(empty, noSpecies);
            Check("pod.none", !s.Ok && s.Problem == "No pod panel found.", s.Problem);
        }
        using (var two = SideBySide("5.png", "6.png"))
        {
            var s = PodReader.Read(two, noSpecies);
            Check("pod.two", !s.Ok && s.Problem == "More than one pod panel on screen.", s.Problem);
        }
        using (var headless = Sample("5.png"))
        using (var g = Graphics.FromImage(headless))
        {
            g.FillRectangle(Brushes.Black, 0, 0, headless.Width, 40);
            var s = PodReader.Read(headless, noSpecies);
            Check("pod.notitle", !s.Ok && s.Problem == "Couldn't read the name and level.", s.Problem);
        }
        using (var hidden = Sample("5.png"))
        {
            var box = PanelFinder.Find(hidden)[0].Boxes[2, 0];
            using (var g = Graphics.FromImage(hidden))
            using (var orange = new SolidBrush(hidden.GetPixel(box.X + 2, box.Y + 2)))
                g.FillRectangle(orange, box);
            var s = PodReader.Read(hidden, noSpecies);
            Check("pod.nobox", !s.Ok && s.Problem == "Couldn't read a stat box.", s.Problem);
        }
        // Sample 5 with sample 6's title: every part reads, but they belong to different dinos.
        using (var mixed = Sample("5.png"))
        using (var other = Sample("6.png"))
        {
            using (var g = Graphics.FromImage(mixed))
                g.DrawImage(other, new Rectangle(0, 0, 599, 34), new Rectangle(0, 0, 599, 34), GraphicsUnit.Pixel);
            var s = PodReader.Read(mixed, noSpecies);
            Check("pod.sum", !s.Ok && s.Problem == "The numbers don't add up to the level (read 345, boxes give 369).", s.Problem);
        }

        using (var screen = OnCanvas("5.png", 1f))
        {
            string differs = five.Differs(PodReader.Read(screen, noSpecies));
            Check("pod.fullscreen", differs == null, differs);
        }
        using (var screen = OnCanvas("5.png", 1.5f))
        {
            string differs = five.Differs(PodReader.Read(screen, noSpecies));
            Check("pod.fullscreen.scaled", differs == null, differs);
        }

        foreach (int quality in new[] { 90, 75, 60, 40 })
            using (var picture = Sample("6.png"))
            using (var jpeg = AsJpeg(picture, quality))
            {
                var s = PodReader.Read(jpeg, noSpecies);
                string differs = s.Ok ? six.Differs(s) : null;
                Check("pod.jpeg" + quality, differs == null, differs);
            }

        var hand = new Scan { Level = 369, Stats = new StatPoints[6] };
        for (int i = 0; i < 6; i++) hand.Stats[i] = new StatPoints { W = five.W[i], M = five.M[i] };
        Check("pod.checksum.right", PodReader.Checksum(hand), "");
        hand.Stats[2].W++;
        Check("pod.checksum.offbyone", !PodReader.Checksum(hand), "");
    }

    // The corner triangle must be pink or the male cyan; anything else is no answer, never "male".
    static void SexTests()
    {
        using (var grey = Sample("5.png"))
        {
            using (var g = Graphics.FromImage(grey))
                g.FillRectangle(Brushes.Gray, 12, 44, 34, 34);
            var s = PodReader.Read(grey, noSpecies);
            Check("pod.sex.grey", !s.Ok && s.Problem == "Couldn't read the sex.", s.Problem + " / " + s.Sex);
        }
        // Both corners at once: sample 7's pink one beside the cyan one of sample 5.
        using (var both = Sample("5.png"))
        using (var seven = Sample("7.png"))
        {
            using (var g = Graphics.FromImage(both))
                g.DrawImage(seven, new Rectangle(30, 62, 20, 20), new Rectangle(18, 52, 20, 20), GraphicsUnit.Pixel);
            var s = PodReader.Read(both, noSpecies);
            Check("pod.sex.both", !s.Ok && s.Problem == "Couldn't read the sex.", s.Problem + " / " + s.Sex);
        }
        // Compression shifts the colours: right or refused at any quality, and light compression still reads.
        foreach (var e in LoadExpected())
            foreach (int quality in new[] { 90, 75, 40 })
                using (var picture = Sample(e.File))
                using (var jpeg = AsJpeg(picture, quality))
                {
                    var s = PodReader.Read(jpeg, noSpecies);
                    Check("pod.sex.jpeg" + quality + "." + e.File, s.Ok ? s.Sex == e.Sex : quality < 75 || s.Problem != "Couldn't read the sex.", s.Problem + " / " + s.Sex);
                }
    }

    static StatPoints[] Points(int[] w, int[] m)
    {
        var stats = new StatPoints[6];
        for (int i = 0; i < 6; i++) stats[i] = new StatPoints { W = w[i], M = m[i] };
        return stats;
    }

    static Scan ScanOf(int sample)
    {
        var e = LoadExpected().Find(x => x.File == sample + ".png");
        return new Scan { Ok = true, Name = e.Name, Species = e.Species, Level = e.Level, Sex = e.Sex, Stats = Points(e.W, e.M) };
    }

    // A made-up Rock Drake: health, stamina, weight, melee; oxygen and food are the 369's.
    static Scan Drake(string sex, int health, int stamina, int weight, int melee)
    {
        int[] w = { health, stamina, weight, melee, 62, 64 };
        return new Scan { Ok = true, Name = "DRAKE", Species = "ROCK DRAKE", Sex = sex, Stats = Points(w, new int[6]), Level = 1 + health + stamina + weight + melee + 126 };
    }

    static Dino DinoOf(Scan s, string id, string role)
    {
        return new Dino { Id = id, Name = s.Name, Species = s.Species, Sex = s.Sex, Level = s.Level, Stats = s.Stats, Role = role };
    }

    static bool[] Matter(params int[] stats)
    {
        var m = new bool[6];
        foreach (int s in stats) m[s] = true;
        return m;
    }

    static Line LineOf(bool[] matters, params Dino[] dinos)
    {
        var line = new Line { Species = dinos[0].Species, Matters = matters };
        line.Dinos.AddRange(dinos);
        return line;
    }

    static void CheckVerdict(string name, Verdict v, VerdictKind kind, string headline, string reason)
    {
        Check(name, v.Kind == kind && v.Headline == headline && v.Reason == reason, v.Kind + " / " + v.Headline + " / " + v.Reason);
    }

    static void CheckInstruction(string name, Scan scan, Line line, Settings settings, string want)
    {
        string got = Rules.Instruction(Rules.Judge(scan, line, settings), scan, line, settings);
        Check(name + ".do", got == want, got);
    }

    static readonly Settings withCg = new Settings { CanChangeGender = true }, withoutCg = new Settings { CanChangeGender = false };

    static void VerdictTests()
    {
        Check("rules.defaults", !new Settings().CanChangeGender && Array.TrueForAll(new Line().Matters, m => m) && new Line().Matters.Length == 6, "");

        // His real calls (the spec), with the stats he judged them by.
        bool[] healthMelee = Matter(0, 3), four = Matter(0, 1, 2, 3);
        CheckVerdict("rules.real.yuty343", Rules.Judge(ScanOf(2), LineOf(healthMelee, DinoOf(ScanOf(1), "a", "male")), withCg),
            VerdictKind.Cull, "CULL", "Nothing here beats your male.");
        CheckVerdict("rules.real.mana309", Rules.Judge(ScanOf(3), LineOf(Matter(0, 1, 3), DinoOf(ScanOf(4), "a", "male")), withCg),
            VerdictKind.NewMale, "NEW MALE", "His stamina 43 beats your male's 41. Replace your male with him.");
        var drakes = LineOf(four, DinoOf(ScanOf(5), "369", "male"));
        CheckVerdict("rules.real.drake366", Rules.Judge(ScanOf(7), drakes, withCg),
            VerdictKind.NewMaleByCg, "NEW MALE (/cg her and put her in the male slot)", "Her health 61 beats your male's 56.");
        CheckVerdict("rules.real.drake366.nocg", Rules.Judge(ScanOf(7), drakes, withoutCg),
            VerdictKind.NewTopFemale, "NEW TOP FEMALE", "Her health 61 beats your male's 56. Breed her with your male for a son with these stats.");
        // The 366 covers the 345 from among the females and from the dinos to combine.
        foreach (string role in new[] { "female", "combine" })
            foreach (var settings in new[] { withCg, withoutCg })
                CheckVerdict("rules.real.drake345." + role + (settings == withCg ? "" : ".nocg"),
                    Rules.Judge(ScanOf(6), LineOf(four, DinoOf(ScanOf(5), "369", "male"), DinoOf(ScanOf(7), "366", role)), settings),
                    VerdictKind.Cull, "CULL", "ROCKDRAKE 366 already has everything she has.");
        CheckVerdict("rules.uncovered", Rules.Judge(ScanOf(6), drakes, withCg),
            VerdictKind.BreedHer, "BREED HER: CARRIES A BEST", "Her health 61 beats your male's 56, but weight 48 is below 72.");
        // Equal to a dino in the line is not covered: "above it in at least one".
        Check("rules.covered.equal", Rules.Judge(ScanOf(6), LineOf(four, DinoOf(ScanOf(5), "369", "male"), DinoOf(ScanOf(6), "345", "female")), withCg).Kind == VerdictKind.BreedHer, "");

        var line = LineOf(healthMelee, DinoOf(ScanOf(5), "369", "male"));
        CheckVerdict("rules.spare", Rules.Judge(ScanOf(5), line, withCg), VerdictKind.SpareMale, "SPARE MALE", "Matches your male: health 56, melee 57.");
        foreach (var settings in new[] { withCg, withoutCg })
            CheckVerdict("rules.matches.female", Rules.Judge(Drake("F", 56, 57, 72, 57), line, settings), VerdictKind.AddToFemales, "ADD TO FEMALES", "Matches your male: health 56, melee 57.");
        CheckVerdict("rules.cull", Rules.Judge(Drake("M", 50, 50, 50, 50), line, withCg), VerdictKind.Cull, "CULL", "Nothing here beats your male.");
        CheckVerdict("rules.carries", Rules.Judge(Drake("F", 61, 57, 72, 50), line, withCg), VerdictKind.BreedHer, "BREED HER: CARRIES A BEST", "Her health 61 beats your male's 56, but melee 50 is below 57.");
        CheckVerdict("rules.new.two", Rules.Judge(Drake("M", 61, 57, 72, 60), line, withoutCg), VerdictKind.NewMale, "NEW MALE", "His health 61 beats your male's 56, melee 60 beats 57. Replace your male with him.");
        Check("rules.ignored.stat", Rules.Judge(Drake("M", 56, 57, 48, 57), line, withCg).Kind == VerdictKind.SpareMale, "");
        // With a male in the slot a better female is not what a scan is held against.
        Check("rules.standard.male", Rules.Standard(LineOf(four, DinoOf(ScanOf(7), "366", "female"), DinoOf(ScanOf(5), "369", "male"))).Id == "369", "");

        CheckVerdict("rules.nothingticked", Rules.Judge(ScanOf(6), LineOf(new bool[6], DinoOf(ScanOf(5), "369", "male")), withCg), VerdictKind.AddToFemales, "ADD TO FEMALES", "No stat is ticked for this line.");

        // Mutation points count, tamed points do not.
        var mutated = Drake("M", 56, 57, 72, 57);
        mutated.Stats[0].T = 40;
        Check("rules.tamed", Rules.Judge(mutated, line, withCg).Kind == VerdictKind.SpareMale, "");
        mutated.Stats[0].M = 2;
        CheckVerdict("rules.mutation", Rules.Judge(mutated, line, withCg), VerdictKind.NewMale, "NEW MALE", "His health 58 beats your male's 56. Replace your male with him.");
    }

    // The male slot is empty.
    static void OpenSlotTests()
    {
        const string first = "First ROCK DRAKE. Pick the stats that matter for this line.";
        foreach (int sample in new[] { 5, 7 })
        {
            CheckVerdict("rules.starts", Rules.Judge(ScanOf(sample), null, withCg), VerdictKind.StartsLine, "STARTS THE LINE", first);
            CheckVerdict("rules.starts.empty", Rules.Judge(ScanOf(sample), new Line { Species = "ROCK DRAKE" }, withCg), VerdictKind.StartsLine, "STARTS THE LINE", first);
        }
        // Only dinos to combine: nothing to hold a scan against.
        var loose = LineOf(Matter(0, 1, 2, 3), DinoOf(ScanOf(7), "366", "combine"));
        Check("rules.standard.none", Rules.Standard(loose) == null, "");
        CheckVerdict("rules.loose.male", Rules.Judge(ScanOf(5), loose, withCg), VerdictKind.YourMale, "YOUR MALE", "Your line has no male right now.");
        CheckVerdict("rules.loose.female", Rules.Judge(ScanOf(6), loose, withCg), VerdictKind.StartsLine, "STARTS THE LINE", "This line has no male and no females right now.");

        // A female started the line. /cg makes no difference to the first male.
        var line = LineOf(Matter(0, 1, 2, 3), DinoOf(ScanOf(7), "366", "female"));
        foreach (var settings in new[] { withCg, withoutCg })
        {
            CheckVerdict("rules.firstmale.fornow", Rules.Judge(ScanOf(5), line, settings), VerdictKind.YourMaleForNow, "YOUR MALE FOR NOW", "Your line has no male yet, but your best female's health 61 beats his 56.");
            CheckVerdict("rules.firstmale.equal", Rules.Judge(Drake("M", 61, 57, 72, 57), line, settings), VerdictKind.YourMale, "YOUR MALE", "Matches your best female: health 61, stamina 57, weight 72, melee 57.");
            CheckVerdict("rules.firstmale.above", Rules.Judge(Drake("M", 62, 57, 72, 57), line, settings), VerdictKind.YourMale, "YOUR MALE", "His health 62 beats your best female's 61.");
            CheckVerdict("rules.firstmale.worst", Rules.Judge(Drake("M", 50, 57, 50, 57), line, settings), VerdictKind.YourMaleForNow, "YOUR MALE FOR NOW", "Your line has no male yet, but your best female's health 61 beats his 50, weight 72 beats 50.");
            CheckVerdict("rules.nomale.match", Rules.Judge(Drake("F", 61, 57, 72, 57), line, settings), VerdictKind.AddToFemales, "ADD TO FEMALES", "Matches your best female: health 61, stamina 57, weight 72, melee 57.");
            CheckVerdict("rules.nomale.cull", Rules.Judge(Drake("F", 50, 57, 72, 57), line, settings), VerdictKind.Cull, "CULL", "Nothing here beats your best female.");
        }
        CheckVerdict("rules.nomale", Rules.Judge(Drake("F", 62, 57, 72, 57), line, withoutCg), VerdictKind.NewTopFemale, "NEW TOP FEMALE",
            "Her health 62 beats your best female's 61. Breed her with a male for a son with these stats.");
        CheckVerdict("rules.nomale.cg", Rules.Judge(Drake("F", 62, 57, 72, 57), line, withCg), VerdictKind.NewMaleByCg, "NEW MALE (/cg her and put her in the male slot)",
            "Her health 62 beats your best female's 61.");
        CheckInstruction("rules.nomale.swap", Drake("F", 62, 57, 72, 57), line, withoutCg, "Add her to the females. Swap her in for ROCKDRAKE 366 (health 61 against her 62).");
        // A better male waits among the dinos to combine: he goes in, not this one.
        line.Dinos.Add(DinoOf(ScanOf(5), "369", "combine"));
        CheckVerdict("rules.firstmale.covered", Rules.Judge(Drake("M", 50, 50, 50, 50), line, withoutCg), VerdictKind.Cull, "CULL", "ROCKDRAKE 369 already has everything he has.");

        // The best female is one no other beats; of two such, the higher level.
        Dino low = DinoOf(Drake("F", 50, 50, 50, 50), "low", "female"), health = DinoOf(Drake("F", 70, 50, 50, 50), "health", "female"), weight = DinoOf(Drake("F", 50, 50, 80, 50), "weight", "female");
        low.Level = 999;
        Check("rules.standard.female", Rules.Standard(LineOf(Matter(0, 1, 2, 3), low, health, weight)) == weight, "");
        Check("rules.standard.ticked", Rules.Standard(LineOf(Matter(0), low, health, weight)) == health, "");
    }

    static void InstructionTests()
    {
        var line = LineOf(Matter(0, 1, 2, 3), DinoOf(ScanOf(5), "369", "male"));
        const string addHer = "Add her to the females.", slot = "Put him in the male slot.";
        foreach (var settings in new[] { withCg, withoutCg })
        {
            bool cg = settings == withCg;
            string on = cg ? ".cg" : "";
            CheckInstruction("rules.do.match" + on, Drake("F", 56, 57, 72, 57), line, settings, addHer);
            CheckInstruction("rules.do.better" + on, ScanOf(7), line, settings, cg ? "/cg her and put her in the male slot." : addHer);
            CheckInstruction("rules.do.cull.female" + on, Drake("F", 50, 50, 50, 50), line, settings, "Don't add her. Community fridge.");
            CheckInstruction("rules.do.newmale" + on, Drake("M", 61, 57, 72, 57), line, settings, slot);
            CheckInstruction("rules.do.spare" + on, ScanOf(5), line, settings, "Not needed in the line. Community fridge.");
            CheckInstruction("rules.do.cull.male" + on, Drake("M", 50, 50, 50, 50), line, settings, "Don't use him. Community fridge.");
            CheckInstruction("rules.do.breedher" + on, ScanOf(6), line, settings, "Add her to the females until a baby has both, then pull her.");
            CheckInstruction("rules.do.project" + on, Drake("M", 61, 57, 48, 57), line, settings, cg ? "/cg him and add him to the females until a baby has both."
                : "He can't breed with your male. Pair him with your best female in a second chamber, or fridge him.");
            CheckVerdict("rules.project" + on, Rules.Judge(Drake("M", 61, 57, 48, 57), line, settings), VerdictKind.ProjectMale, "PROJECT MALE: CARRIES A BEST", "His health 61 beats your male's 56, but weight 48 is below 72.");
            var open = LineOf(Matter(0, 1, 2, 3), DinoOf(ScanOf(7), "366", "female"));
            CheckInstruction("rules.do.yourmale" + on, Drake("M", 61, 57, 72, 57), open, settings, slot);
            CheckInstruction("rules.do.fornow" + on, ScanOf(5), open, settings, slot);
            CheckInstruction("rules.do.starts.male" + on, ScanOf(5), null, settings, slot);
            CheckInstruction("rules.do.starts.female" + on, ScanOf(7), null, settings, addHer);
        }
    }

    static void SwapTests()
    {
        var four = Matter(0, 1, 2, 3);
        Dino d369 = DinoOf(ScanOf(5), "369", "male"), d345 = DinoOf(ScanOf(6), "345", "female");
        var line = LineOf(four, d369, d345);
        const string swap = " Swap her in for ROCKDRAKE 345 (weight 48 against her 72).";
        CheckInstruction("rules.swap", ScanOf(7), line, withoutCg, "Add her to the females." + swap);
        CheckInstruction("rules.swap.cg", ScanOf(7), line, withCg, "/cg her and put her in the male slot." + swap);
        Check("rules.swap.male", Rules.SwapOut(Drake("M", 61, 57, 72, 57), line, withoutCg) == null && Rules.SwapOut(ScanOf(7), null, withoutCg) == null, "");
        // The 345 has a stat the newcomer has not, so she stays.
        var match = Drake("F", 56, 57, 72, 57);
        CheckInstruction("rules.swap.above", match, line, withoutCg, "Add her to the females.");
        // Females that match the male are as good as another match.
        CheckInstruction("rules.swap.allmatch", match, LineOf(four, d369, DinoOf(match, "a", "female"), DinoOf(match, "b", "female")), withoutCg, "Add her to the females.");
        // The lowest odds go first (two stats below him), then the lowest level.
        Dino one = DinoOf(Drake("F", 40, 57, 72, 57), "one", "female"), two = DinoOf(Drake("F", 55, 57, 71, 57), "two", "female"), twoHigher = DinoOf(Drake("F", 55, 57, 72, 56), "higher", "female");
        twoHigher.Level = 400;
        var weak = LineOf(four, d369, one, twoHigher, two);
        Check("rules.swap.weakest", Rules.SwapOut(match, weak, withoutCg) == two, "");
        CheckInstruction("rules.swap.two", match, weak, withoutCg, "Add her to the females. Swap her in for DRAKE 367 (health 55 against her 56, weight 71 against 72).");
        // No advice when she is not going to the females herself, or for a dino that is not among them.
        Check("rules.swap.cull", Rules.SwapOut(Drake("F", 56, 57, 71, 57), weak, withoutCg) == null, "");
        d345.Role = "combine";
        Check("rules.swap.combine", Rules.SwapOut(ScanOf(7), line, withoutCg) == null, "");
    }

    static void FindSameTests()
    {
        var line = LineOf(Matter(0, 3), DinoOf(ScanOf(5), "369", "male"));
        Check("rules.same", Rules.FindSame(ScanOf(5), line) == line.Dinos[0], "");
        Check("rules.same.other", Rules.FindSame(ScanOf(7), line) == null, "");
        Check("rules.same.noline", Rules.FindSame(ScanOf(5), null) == null, "");
        var s = ScanOf(5);
        s.Name = "ROCKDRAI<E";
        Check("rules.same.misreadname", Rules.FindSame(s, line) == line.Dinos[0], "");
        s.Sex = "F";
        Check("rules.same.sex", Rules.FindSame(s, line) == null, "");
        // The same level and values, but one point moved from wild to mutation.
        s = ScanOf(5);
        s.Stats[0].W--;
        s.Stats[0].M++;
        Check("rules.same.moved", Rules.FindSame(s, line) == null, "");
        // Put in the slot as a female, and scanned again after /cg.
        s = ScanOf(7);
        s.Sex = "M";
        var her = LineOf(Matter(0, 3), DinoOf(ScanOf(7), "366", "male"));
        Check("rules.same.cg", Rules.FindSame(s, her) == her.Dinos[0], "");
        s.Sex = "F";
        her.Dinos[0].Sex = "M";
        her.Dinos[0].Role = "female";
        Check("rules.same.cg.him", Rules.FindSame(s, her) == her.Dinos[0], "");
        s.Sex = "M";
        her.Dinos[0].Sex = "F";
        Check("rules.same.nocg", Rules.FindSame(s, her) == null, "");
    }

    static void PairTests()
    {
        Dino d369 = DinoOf(ScanOf(5), "369", "male"), d366 = DinoOf(ScanOf(7), "366", "female"), d345 = DinoOf(ScanOf(6), "345", "female");
        bool[] healthMelee = Matter(0, 3);
        Action<string, double, double> near = delegate(string name, double got, double want) { Check(name, Math.Abs(got - want) < 1e-9, got.ToString()); };
        near("rules.odds.one", Rules.PairOdds(d369, d366, healthMelee, false), 0.55);
        near("rules.odds.male", Rules.PairOdds(d369, d366, healthMelee, true), 0.275);
        near("rules.odds.split", Rules.PairOdds(d369, DinoOf(Drake("F", 61, 57, 72, 50), "x", "female"), healthMelee, false), 0.55 * 0.55);
        near("rules.odds.same", Rules.PairOdds(d369, d369, healthMelee, false), 1);

        double odds;
        var line = LineOf(healthMelee, d369, d366, d345);
        Check("rules.mate.tie", Rules.BestMate(line, withCg, out odds) == d366, "");       // both 55%, the higher level wins
        near("rules.mate.odds", odds, 0.55);
        Rules.BestMate(line, withoutCg, out odds);
        near("rules.mate.odds.nocg", odds, 0.275);
        // A female equal to the male is a certain copy of him and no step forward.
        var twin = DinoOf(Drake("F", 56, 57, 72, 57), "twin", "female");
        Check("rules.mate.twin", Rules.BestMate(LineOf(healthMelee, d369, twin, d366), withoutCg, out odds) == d366, "");
        Check("rules.mate.onlytwin", Rules.BestMate(LineOf(healthMelee, d369, twin), withoutCg, out odds) == twin && odds == 0.5, odds.ToString());
        // Only the breeding females are mates: not a male, nor a female still to combine, /cg or not.
        foreach (var settings in new[] { withCg, withoutCg })
        {
            Check("rules.mate.notplaced", Rules.BestMate(LineOf(healthMelee, d369, DinoOf(Drake("M", 61, 57, 72, 57), "m", "combine"), DinoOf(ScanOf(7), "f", "combine")), settings, out odds) == null && odds == 0, "");
            Check("rules.mate.none", Rules.BestMate(LineOf(healthMelee, d369), settings, out odds) == null, "");
            Check("rules.mate.nomale", Rules.BestMate(LineOf(healthMelee, d366), settings, out odds) == null, "");
        }

        Check("rules.best", string.Join(",", Rules.Best(line)) == "61,57,72,57,62,67", string.Join(",", Rules.Best(line)));
        Check("rules.best.mutations", Rules.Best(LineOf(healthMelee, DinoOf(ScanOf(1), "a", "male")))[0] == 56, "");
    }

    static void ChamberTests()
    {
        var lib = new Library();
        Action<int> tier1 = delegate(int n)
        {
            lib.Chambers.Clear();
            for (int i = 0; i < n; i++) lib.Chambers.Add(new Chamber { Map = "The Island", Kind = "T1" });
            for (int i = 0; i < 20; i++) lib.Chambers.Add(new Chamber { Map = "The Island", Kind = "T2" });
            for (int i = 0; i < 20; i++) lib.Chambers.Add(new Chamber { Map = "Ragnarok", Kind = "T1" });
        };
        Action<string, int, int> limit = delegate(string name, int n, int allowed)
        {
            tier1(n);
            string want = n <= allowed ? null : "The Island has " + n + " Tier 1 chambers; the TBS limit reads as " + allowed + ". Check the TBS post.";
            string got = Rules.ChamberWarning(lib, "The Island");
            Check("rules.chambers." + name + n, got == want, got);
        };
        limit("plain", 4, 4);
        limit("plain", 5, 4);
        Check("rules.chambers.words", Rules.ChamberWarning(lib, "The Island") == "The Island has 5 Tier 1 chambers; the TBS limit reads as 4. Check the TBS post.", "");
        var flags = new MapFlags { Map = "The Island", Cave = true };
        lib.Maps.Add(flags);
        limit("cave", 5, 8);
        limit("cave", 9, 8);
        flags.Booster = true;
        limit("both", 16, 16);
        flags.Cave = false;
        limit("booster", 9, 16);
        limit("booster", 17, 16);
    }

    // Runs a test in its own new folder under the temp folder and removes it afterwards.
    static Action InFolder(Action<string> test)
    {
        return delegate
        {
            string folder = Path.Combine(Path.GetTempPath(), "TbsBreederTest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try { test(folder); }
            finally { Directory.Delete(folder, true); }
        };
    }

    static void GuideTests()
    {
        var kinds = new HashSet<VerdictKind>();
        foreach (var settings in new[] { withCg, withoutCg })
        {
            string tag = settings == withCg ? "" : ".nocg";
            var topics = Guide.Topics(settings);
            foreach (string title in new[] { "Breeding basics", "Mutations", "Top dinos" })
                Check("guide.topic" + tag, topics.Exists(t => t.Title == title && t.Body.Trim().Length > 200), title);
            // Every line is a heading or says where it comes from.
            foreach (var topic in topics)
                foreach (string raw in topic.Body.Split('\n'))
                {
                    string text = raw.Trim();
                    if (text.Length > 0)
                        Check("guide.labelled" + tag, text.StartsWith("# ") || Array.Exists(Guide.Labels, l => text.StartsWith(l) && text.Length > l.Length + 10), topic.Title + ": " + text);
                }

            // The card's own headlines, as Rules gives them, are the ones the guide explains.
            string card = topics.Find(t => t.Title == "What the card says").Body;
            var male = LineOf(Matter(0, 3), DinoOf(ScanOf(5), "369", "male"));
            var noMale = LineOf(Matter(0, 3), DinoOf(Drake("F", 56, 57, 72, 57), "f", "female"));
            var verdicts = new[]
            {
                Rules.Judge(ScanOf(5), null, settings),
                Rules.Judge(Drake("M", 56, 57, 72, 57), noMale, settings),
                Rules.Judge(Drake("M", 50, 57, 72, 57), noMale, settings),
                Rules.Judge(Drake("M", 61, 57, 72, 60), male, settings),
                Rules.Judge(Drake("F", 61, 57, 72, 60), male, settings),
                Rules.Judge(Drake("F", 56, 57, 72, 57), male, settings),
                Rules.Judge(Drake("M", 56, 57, 72, 57), male, settings),
                Rules.Judge(Drake("F", 61, 57, 72, 50), male, settings),
                Rules.Judge(Drake("M", 61, 57, 72, 50), male, settings),
                Rules.Judge(Drake("M", 50, 50, 50, 50), male, settings),
            };
            foreach (var v in verdicts)
            {
                kinds.Add(v.Kind);
                Check("guide.headline" + tag, card.Contains("[TIP] " + v.Headline + ": "), v.Headline);
            }
            // The headline he cannot get with this setting is left out.
            Check("guide.cg" + tag, card.Contains("NEW TOP FEMALE") != settings.CanChangeGender && card.Contains("NEW MALE (/cg her") == settings.CanChangeGender, "");
        }
        Check("guide.headline.all", kinds.Count == Enum.GetValues(typeof(VerdictKind)).Length, kinds.Count + " kinds");

        string a = string.Join("\n", Guide.Topics(withCg).ConvertAll(t => t.Body)), b = string.Join("\n", Guide.Topics(withoutCg).ConvertAll(t => t.Body));
        Check("guide.cg.differs", a != b && a.Contains("55 times in 100") && a.Contains("about 30%") && a.Contains("about 17%") && a.Contains("about 9%"), "");
        // A mutation in a stat that is not ticked changes nothing, as the guide says.
        var mutated = Drake("M", 56, 57, 72, 57);
        mutated.Stats[2].M = 2;
        Check("guide.unticked", a.Contains("A mutation in a stat you did not tick changes nothing.")
            && Rules.Judge(mutated, LineOf(Matter(0, 3), DinoOf(ScanOf(5), "369", "male")), withCg).Kind == VerdictKind.SpareMale, "");
        Check("guide.legend", Guide.Labels.Length == Guide.LabelWords.Length && Array.TrueForAll(Guide.LabelWords, w => Guide.Legend.Contains(w + ":")), "");
        // The app may be shared: nobody is named.
        foreach (string word in PrivateWords)
            Check("guide.private", a.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0 && b.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0, word);
    }

    static void GuideWindowTests(string folder)
    {
        var store = Loaded(folder);
        using (var form = new GuideForm(store))
        {
            var topics = Guide.Topics(store.Library.Settings);
            for (int i = 0; i < topics.Count; i++)
            {
                string page = form.ShowTopic(i);
                Check("guide.window.page", page.Length > 200 && !page.Contains("[TIP]") && !page.Contains("[GAME]") && !page.Contains("# ") && page.Contains("TIP  "), topics[i].Title + ": " + page.Length);
            }
            Check("guide.window.cg", form.ShowTopic(2).Contains("NEW TOP FEMALE") && !form.ShowTopic(2).Contains("/cg her"), "");
        }
        store.Library.Settings.CanChangeGender = true;
        using (var form = new GuideForm(store))
            Check("guide.window.cg.on", form.ShowTopic(2).Contains("/cg her and put her in the male slot") && !form.ShowTopic(2).Contains("NEW TOP FEMALE"), "");
    }

    static Store Loaded(string folder)
    {
        var store = new Store(folder);
        store.Load();
        return store;
    }

    static void RoundTripTests(string folder)
    {
        folder = Path.Combine(folder, "new");      // the store makes its own folder
        string file = Path.Combine(folder, "library.json");
        var store = Loaded(folder);
        Check("store.first", store.Library.Lines.Count == 0 && store.LoadNote == null, store.LoadNote);
        using (var seven = Sample("7.png"))
        {
            var scan = PodReader.Read(seven, noSpecies);
            using (scan.Crop)
            {
                var added = store.AddScan(scan, "female");
                added.Note = "caf\u00e9 \"quoted\"";
                added.Stats[1].T = 7;
                store.Library.Lines[0].Matters[5] = false;
                store.Library.Settings.CanChangeGender = true;
                store.Library.Maps.Add(new MapFlags { Map = "The Island", Cave = true });
                store.Library.Chambers.Add(new Chamber { Id = "c", Name = "Cave 1", Map = "The Island", Kind = "T1", FemaleIds = { added.Id }, GrowingCount = 3 });
                store.Save();
            }
        }
        var again = Loaded(folder);
        var lib = again.Library;
        Check("store.roundtrip.line", again.LoadNote == null && lib.Lines.Count == 1 && lib.Lines[0].Species == "ROCK DRAKE" && lib.Lines[0].Dinos.Count == 1, again.LoadNote);
        var d = lib.Lines[0].Dinos[0];
        Check("store.roundtrip.dino", d.Level == 366 && d.Name == "ROCKDRAKE" && d.Sex == "F" && d.Role == "female" && d.Stats[0].W == 61 && d.Stats[1].T == 7
            && d.Note == "caf\u00e9 \"quoted\"" && !string.IsNullOrEmpty(d.ScannedAt), d.Name + " " + d.Level + " " + d.Note);
        Check("store.roundtrip.role", Rules.Females(lib.Lines[0])[0] == d && Rules.Male(lib.Lines[0]) == null, "");
        Check("store.roundtrip.rest", !lib.Lines[0].Matters[5] && lib.Lines[0].Matters[4] && lib.Settings.CanChangeGender && lib.Settings.Hotkey == "Ctrl+Alt+B"
            && lib.Maps[0].Cave && lib.Chambers[0].FemaleIds[0] == d.Id && lib.Chambers[0].GrowingCount == 3, "");
        string picture = Path.Combine(folder, "pictures", d.Id + ".png");
        Check("store.picture", File.Exists(picture) && again.PicturePath(d) == picture, again.PicturePath(d));
        using (var saved = new Bitmap(picture))
        {
            var scan = PodReader.Read(saved, noSpecies);
            using (scan.Crop)       // cut from the file's bitmap, it keeps the file open until disposed
                Check("store.picture.reads", scan.Ok && scan.Level == 366, scan.Problem);
        }
        string json = File.ReadAllText(file);
        using (var crop = new Bitmap(4, 4))
        {
            string scanned = new JavaScriptSerializer().Serialize(new Scan { Name = "X", Crop = crop });
            Check("store.json.nocrop", scanned.Contains("Name") && !scanned.Contains("Crop"), scanned);
        }
        Check("store.json.clean", !json.Contains("Crop") && !json.Contains("LeftOut") && !json.Contains("\"Value\"") && !File.Exists(file + ".tmp"), "");
    }

    static void RoleTests(string folder)
    {
        var store = Loaded(folder);
        var first = store.AddScan(ScanOf(5), "male");
        var second = store.AddScan(ScanOf(7), "combine");
        var line = store.Library.Lines[0];
        Check("store.add.sameline", store.Library.Lines.Count == 1 && line.Dinos.Count == 2 && first.Id != second.Id && Rules.Male(line) == first, "");
        Check("store.add.nopicture", first.Picture == null && store.PicturePath(first) == null, first.Picture);
        // A new male: the old one leaves the line and his chamber.
        var cave = store.PutChamber(null, new Chamber { Name = "Cave 1", Map = "The Island", Kind = "T1", MaleId = first.Id, FemaleIds = { second.Id } });
        var third = store.AddScan(ScanOf(5), "male");
        Check("store.add.newmale", Rules.Male(line) == third && !line.Dinos.Contains(first) && line.Dinos.Count == 2 && cave.MaleId == null && cave.FemaleIds.Count == 1, line.Dinos.Count.ToString());
        store.AddScan(ScanOf(1), "male");
        Check("store.add.otherline", store.Library.Lines.Count == 2 && store.Library.Lines[1].Species == "X-YUTYRANNUS" && Rules.Male(line) == third, "");
        bool refused = false;
        try { store.AddScan(new Scan { Problem = "Couldn't read the sex." }, "female"); }
        catch (ArgumentException) { refused = true; }
        Check("store.add.failedscan", refused && store.Library.Lines.Count == 2, "");
    }

    static string OldDino(string id, string sex, string role)
    {
        return "{\"Id\":\"" + id + "\",\"Name\":\"" + id + "\",\"Species\":\"X\",\"Sex\":\"" + sex + "\",\"Level\":5" + (role == null ? "" : ",\"Role\":\"" + role + "\"") + ",\"Stats\":[{},{},{},{},{},{}]}";
    }

    static string OldLine(string species, params string[] dinos)
    {
        return "{\"Species\":\"" + species + "\",\"BreederId\":\"b\",\"Dinos\":[" + string.Join(",", dinos) + "]}";
    }

    // A file from before the male slot, with the roles "breeder", "keep", "candidate" and "culled".
    static void ConvertTests(string folder)
    {
        string old = "{\"Version\":1,\"Lines\":["
            + OldLine("X", OldDino("b", "M", "breeder"), OldDino("k", "F", "keep"), OldDino("s", "M", "keep"), OldDino("cf", "F", "candidate"), OldDino("cm", "M", "candidate"), OldDino("cu", "F", "culled"), OldDino("n", "F", null))
            + "," + OldLine("Y", OldDino("bf", "F", "breeder"), OldDino("cx", "M", "culled")) + "," + OldLine("Z", OldDino("cz", "M", "culled"))
            + "],\"Chambers\":[{\"Id\":\"c\",\"Name\":\"Cave 1\",\"Map\":\"A\",\"Kind\":\"T1\",\"MaleId\":\"s\",\"FemaleIds\":[\"k\"]}]}";
        Func<Library, string> roles = lib => string.Join(" ", lib.Lines.ConvertAll(l => l.Species + ":" + string.Join(",", l.Dinos.ConvertAll(d => d.Name + "=" + d.Role))));
        const string want = "X:b=male,k=female,cf=combine,cm=combine,n=combine Y:bf=female";
        const string note = "4 culled or spare dinos were left out of your lines; the old file is in backups.";
        string file = Path.Combine(folder, "library.json");
        File.WriteAllText(file, old);
        var store = Loaded(folder);
        Check("store.convert.roles", roles(store.Library) == want, roles(store.Library));
        Check("store.convert.note", store.LoadNote == note, store.LoadNote);
        Check("store.convert.chamber", store.Library.Chambers[0].MaleId == null && store.Library.Chambers[0].FemaleIds.Count == 1, "");
        // The backup holds the old file before anything is saved over it.
        var backups = Backups(folder);
        Check("store.convert.backup", backups.Length == 1 && File.ReadAllText(Path.Combine(folder, "backups", backups[0])) == old && File.ReadAllText(file) == old, backups.Length.ToString());
        // A female in the slot by /cg is no old "breeder": she is still there after a restart.
        store.Library.Settings.CanChangeGender = true;
        store.SetRole(store.Library.Lines[1], "male", store.Library.Lines[1].Dinos[0]);
        var next = Loaded(folder);
        Check("store.convert.once", next.LoadNote == null && roles(next.Library) == want.Replace("bf=female", "bf=male"), roles(next.Library) + " " + next.LoadNote);

        // One dino, and an old file recovered from a backup.
        string other = Path.Combine(folder, "other");
        Directory.CreateDirectory(Path.Combine(other, "backups"));
        File.WriteAllText(Path.Combine(other, "backups", "library-20260101-000000.json"), "{\"Lines\":[" + OldLine("X", OldDino("b", "M", "breeder"), OldDino("s", "M", "keep")) + "]}");
        next = Loaded(other);
        Check("store.convert.recovered", roles(next.Library) == "X:b=male" && next.LoadNote.EndsWith(". 1 culled or spare dino was left out of your lines; the old file is in backups."), next.LoadNote);

        // An old export, and a file edited to hold two males.
        string export = Path.Combine(folder, "old.tbsbreeder");
        File.WriteAllText(export, old);
        var to = Loaded(Path.Combine(folder, "import"));
        string said = to.Import(export, false);
        Check("store.convert.import", roles(to.Library) == want && said == "Brought in X (5 dinos), Y (1 dino). 4 culled or spare dinos were left out.", said + " / " + roles(to.Library));
        File.WriteAllText(export, "{\"Lines\":[" + OldLine("W", OldDino("1", "M", "male"), OldDino("2", "M", "male")) + "]}");
        to.Import(export, false);
        Check("store.convert.twomales", roles(to.Library).EndsWith("W:1=male,2=combine"), roles(to.Library));
    }

    static string[] Backups(string folder)
    {
        string backups = Path.Combine(folder, "backups");
        if (!Directory.Exists(backups)) return new string[0];
        var files = Array.ConvertAll(Directory.GetFiles(backups), f => Path.GetFileName(f));
        Array.Sort(files, StringComparer.Ordinal);
        return files;
    }

    static void BackupTests(string folder)
    {
        Loaded(folder).AddScan(ScanOf(5), "male");
        Check("store.backup.none", Backups(folder).Length == 0, "");
        string old = Path.Combine(folder, "backups");
        Directory.CreateDirectory(old);
        for (int i = 10; i < 45; i++) File.WriteAllText(Path.Combine(old, "library-202001" + "01-0000" + i + ".json"), "old");
        Loaded(folder);
        var files = Backups(folder);
        Check("store.backup.keeps30", files.Length == 30 && files[0] == "library-20200101-000016.json", files.Length + " from " + files[0]);
        Check("store.backup.new", System.Text.RegularExpressions.Regex.IsMatch(files[29], @"^library-20[2-9]\d{5}-\d{6}\.json$") && !files[29].StartsWith("library-2020")
            && File.ReadAllText(Path.Combine(old, files[29])) == File.ReadAllText(Path.Combine(folder, "library.json")), files[29]);
        Loaded(folder);
        Check("store.backup.samesecond", Backups(folder).Length == 30, "");
    }

    static string WithLevel(string level)
    {
        return "{\"Lines\":[{\"Species\":\"X\",\"Dinos\":[{\"Level\":" + level + ",\"Stats\":[{},{},{},{},{},{}]}]}]}";
    }

    static void DamagedTests(string folder)
    {
        string file = Path.Combine(folder, "library.json"), backups = Path.Combine(folder, "backups");
        Loaded(folder).AddScan(ScanOf(5), "male");
        Loaded(folder);                                                     // makes the good backup
        // A newer backup that is itself broken is passed over.
        File.WriteAllText(Path.Combine(backups, "library-20990101-000000.json"), "{ \"Version\": 1, \"Li");
        string[] bad = { "{ \"Version\": 1, \"Lines\": [ {", "", "null", "[]", "{}", "{\"Lines\":null}", "{\"Lines\":[{\"Species\":\"X\",\"Dinos\":[{\"Level\":5}]}]}",
            WithLevel("\"abc\""), WithLevel("99999999999"), WithLevel("{}"), new string('\0', 200) };
        for (int i = 0; i < bad.Length; i++)
        {
            int before = Directory.GetFiles(folder, "library.damaged-*.json").Length;
            File.WriteAllText(file, bad[i]);
            var store = Loaded(folder);
            Check("store.damaged.recovers" + i, store.Library.Lines.Count == 1 && store.Library.Lines[0].Dinos[0].Level == 369, "");
            Check("store.damaged.note" + i, store.LoadNote != null && store.LoadNote.StartsWith("Your data file was damaged. Started from the backup of 20"), store.LoadNote);
            var kept = Directory.GetFiles(folder, "library.damaged-*.json");
            Check("store.damaged.kept" + i, kept.Length == before + 1 && Array.Exists(kept, f => File.ReadAllText(f) == bad[i]), kept.Length.ToString());
            // Closing without a change must not lose the recovered lines.
            var next = Loaded(folder);
            Check("store.damaged.next" + i, next.LoadNote == null && next.Library.Lines.Count == 1, next.LoadNote);
        }
        // The file gone altogether, but backups there.
        File.Delete(file);
        var found = Loaded(folder);
        Check("store.gone", found.Library.Lines.Count == 1 && found.LoadNote != null && found.LoadNote.StartsWith("Your data file was missing. Started from the backup of 20"), found.LoadNote);
    }

    static void MissingTests(string folder)
    {
        var store = Loaded(folder);
        Check("store.missing", store.Library.Lines.Count == 0 && store.LoadNote == null, store.LoadNote);
        File.WriteAllText(Path.Combine(folder, "library.json"), "");
        store = Loaded(folder);
        Check("store.empty", store.Library.Lines.Count == 0 && store.Library.Settings != null && store.LoadNote != null && store.LoadNote.StartsWith("Your data file was damaged"), store.LoadNote);
        Check("store.empty.kept", Directory.GetFiles(folder, "library.damaged-*.json").Length == 1, "");
    }

    // A store with a Rock Drake line (369 and 366, one with a picture) in a chamber, and a Yutyrannus line.
    static Store TwoLines(string folder)
    {
        var store = Loaded(folder);
        var male = store.AddScan(ScanOf(5), "male");
        using (var seven = Sample("7.png"))
        {
            var scan = PodReader.Read(seven, noSpecies);
            using (scan.Crop) store.AddScan(scan, "female");
        }
        var female = store.Library.Lines[0].Dinos[1];
        var yuty = store.AddScan(ScanOf(1), "male");
        store.Library.Lines[0].Matters = Matter(0, 1, 2, 3);
        store.Library.Chambers.Add(new Chamber { Id = "c1", Name = "Cave 1", Map = "The Island", Kind = "T1", MaleId = male.Id, FemaleIds = { female.Id } });
        store.Library.Chambers.Add(new Chamber { Id = "c2", Name = "Cave 2", Map = "The Island", Kind = "T1", MaleId = yuty.Id });
        store.Library.Maps.Add(new MapFlags { Map = "The Island", Cave = true });
        male.ChamberId = female.ChamberId = "c1";
        yuty.ChamberId = "c2";
        store.Save();
        return store;
    }

    static void ImportTests(string folder)
    {
        var from = TwoLines(Path.Combine(folder, "a"));
        string file = Path.Combine(folder, "both.tbsbreeder"), plain = Path.Combine(folder, "plain.tbsbreeder"), one = Path.Combine(folder, "one.tbsbreeder");
        from.Export(file, new[] { "ROCK DRAKE", "X-YUTYRANNUS" }, true);
        from.Export(plain, new[] { "ROCK DRAKE", "X-YUTYRANNUS" }, false);
        from.Export(one, new[] { "ROCK DRAKE" }, true);
        Check("store.export.pictures", File.ReadAllText(file).Contains("\"Pictures\"") && !File.ReadAllText(plain).Contains("\"Pictures\""), "");
        Check("store.export.private", !File.ReadAllText(file).Contains("Hotkey"), "");
        Check("store.export.one", !File.ReadAllText(one).Contains("YUTYRANNUS") && !File.ReadAllText(one).Contains("Cave 2"), "");

        string home = Path.Combine(folder, "b");
        var to = Loaded(home);
        string said = to.Import(file, false);
        Check("store.import.says", said == "Brought in ROCK DRAKE (2 dinos), X-YUTYRANNUS (1 dino).", said);
        to = Loaded(home);
        var lib = to.Library;
        Check("store.import.lines", lib.Lines.Count == 2 && lib.Lines[0].Species == "ROCK DRAKE" && lib.Lines[0].Dinos.Count == 2 && lib.Lines[1].Dinos.Count == 1, "");
        Dino male = lib.Lines[0].Dinos[0], female = lib.Lines[0].Dinos[1], sent = from.Library.Lines[0].Dinos[0];
        Check("store.import.dinos", Rules.FindSame(ScanOf(5), lib.Lines[0]) == male && Rules.FindSame(ScanOf(7), lib.Lines[0]) == female && male.Id != sent.Id && !lib.Lines[0].Matters[4], "");
        Check("store.import.male", Rules.Male(lib.Lines[0]) == male && Rules.Females(lib.Lines[0])[0] == female && Rules.Male(lib.Lines[1]) == lib.Lines[1].Dinos[0], "");
        var cave = lib.Chambers.Find(c => c.Name == "Cave 1");
        Check("store.import.chambers", lib.Chambers.Count == 2 && cave.Id != "c1" && cave.MaleId == male.Id && cave.FemaleIds.Count == 1 && cave.FemaleIds[0] == female.Id
            && male.ChamberId == cave.Id && female.ChamberId == cave.Id && lib.Maps.Count == 1 && lib.Maps[0].Cave, "");
        Check("store.import.picture", male.Picture == null && female.Picture == female.Id + ".png" && File.Exists(to.PicturePath(female)), female.Picture);

        // Again: a second line beside the first, which stays as it was, chamber and all.
        string before = new JavaScriptSerializer().Serialize(lib.Lines[0]);
        said = to.Import(file, false);
        Check("store.import.again", lib.Lines.Count == 4 && lib.Lines.Exists(l => l.Species == "ROCK DRAKE (imported)") && said.Contains("ROCK DRAKE (imported) (2 dinos)"), said);
        Check("store.import.untouched", new JavaScriptSerializer().Serialize(lib.Lines[0]) == before && lib.Chambers.Count == 2 && cave.MaleId == male.Id && cave.FemaleIds.Count == 1, "");
        Check("store.import.copyloose", lib.Lines.Find(l => l.Species == "ROCK DRAKE (imported)").Dinos.TrueForAll(d => d.ChamberId == null && d.Species == "ROCK DRAKE"), "");
        to.Import(file, false);
        Check("store.import.third", lib.Lines.Exists(l => l.Species == "ROCK DRAKE (imported 2)"), "");
        // A new scan goes to the original line, not the copy.
        to.AddScan(ScanOf(6), "female");
        Check("store.import.scan", lib.Lines[0].Dinos.Count == 3, "");
    }

    static void ReplaceTests(string folder)
    {
        var from = TwoLines(Path.Combine(folder, "a"));
        string file = Path.Combine(folder, "one.tbsbreeder");
        from.Export(file, new[] { "ROCK DRAKE" }, false);
        string home = Path.Combine(folder, "b");
        var to = TwoLines(home);
        to.AddScan(ScanOf(6), "female");
        string said = to.Import(file, true);
        var lib = to.Library;
        Check("store.replace.line", lib.Lines.Count == 2 && lib.Lines[0].Species == "ROCK DRAKE" && lib.Lines[0].Dinos.Count == 2 && said == "Brought in ROCK DRAKE (2 dinos, replacing yours).", said);
        var cave = lib.Chambers.Find(c => c.Name == "Cave 1");
        Check("store.replace.chamber", lib.Chambers.Count == 2 && cave.MaleId == lib.Lines[0].Dinos[0].Id && cave.FemaleIds.Count == 1 && cave.FemaleIds[0] == lib.Lines[0].Dinos[1].Id, "");
        Check("store.replace.other", lib.Chambers.Find(c => c.Name == "Cave 2").MaleId == lib.Lines[1].Dinos[0].Id, "");
        // What was replaced can be had back.
        var backups = Backups(home);
        Check("store.replace.backup", backups.Length > 0 && File.ReadAllText(Path.Combine(home, "backups", backups[backups.Length - 1])).Contains("\"Level\":345"), backups.Length.ToString());
    }

    static void BadImportTests(string folder)
    {
        var store = TwoLines(Path.Combine(folder, "a"));
        string file = Path.Combine(folder, "bad.tbsbreeder");
        foreach (string text in new[] { "", "hello", "{}", "{\"Lines\":[{\"Species\":\"X\",\"Dinos\":[null]}]}", WithLevel("\"abc\"") })
        {
            File.WriteAllText(file, text);
            string said = store.Import(file, true);
            Check("store.import.bad", said == "That file is not a Helix export. Nothing was brought in." && store.Library.Lines.Count == 2, said);
        }
        // An export without lines changes nothing, though it carries the maps.
        var maps = Loaded(Path.Combine(folder, "maps"));
        store.Export(file, new[] { "NO SUCH LINE" }, true);
        string empty = maps.Import(file, false);
        Check("store.import.nolines", empty == "That file holds no lines. Nothing was brought in." && maps.Library.Maps.Count == 0 && maps.Library.Chambers.Count == 0, empty);

        // A picture entry that is no picture is dropped; a picture path in the file is never used.
        File.WriteAllText(file, "{\"Lines\":[{\"Species\":\"X\",\"Dinos\":[{\"Id\":\"q\",\"Species\":\"X\",\"Level\":1,\"Picture\":\"..\\\\..\\\\x.png\",\"Stats\":[{},{},{},{},{},{}]}]}],\"Pictures\":{\"q\":\"bm90IGEgcGljdHVyZQ==\"}}");
        store.Import(file, true);
        Check("store.import.badpicture", store.Library.Lines.Count == 3 && store.Library.Lines[2].Dinos[0].Picture == null, "");

        // Pictures make a file far longer than the serializer takes unless told to.
        var noise = new Bitmap(1100, 1100, PixelFormat.Format24bppRgb);
        var random = new Random(1);
        for (int y = 0; y < noise.Height; y++)
            for (int x = 0; x < noise.Width; x++) noise.SetPixel(x, y, Color.FromArgb(random.Next(256), random.Next(256), random.Next(256)));
        var scan = ScanOf(3);
        scan.Crop = noise;
        using (noise) store.AddScan(scan, "male");
        store.Export(file, new[] { "MANAGARMR" }, true);
        var other = Loaded(Path.Combine(folder, "b"));
        other.Import(file, false);
        Check("store.import.large", new FileInfo(file).Length > 4000000 && File.Exists(other.PicturePath(other.Library.Lines[0].Dinos[0])), new FileInfo(file).Length.ToString());
    }

    static void SummaryTests(string folder)
    {
        var store = TwoLines(folder);
        string want = "ROCK DRAKE\nMale: ROCKDRAKE 369\nBest of each stat that matters:\n"
            + "- health 61 (ROCKDRAKE 366)\n- stamina 57 (ROCKDRAKE 369)\n- weight 72 (ROCKDRAKE 369)\n- melee 57 (ROCKDRAKE 369)\nFemales: 1, to combine: 0";
        string got = store.Summary(store.Library.Lines[0]).Replace("\r\n", "\n");
        Check("store.summary", got == want, got);
        store.Library.Settings.CanChangeGender = true;
        store.SetRole(store.Library.Lines[0], "male", store.Library.Lines[0].Dinos[1]);
        Check("store.summary.cg", store.Summary(store.Library.Lines[0]).Contains("Male: ROCKDRAKE 366 (female, needs /cg)"), "");
        store.Library.Lines[0].Dinos[0].Role = "combine";
        got = store.Summary(store.Library.Lines[0]);
        Check("store.summary.nomale", got.Contains("Male: none") && got.EndsWith("Females: 0, to combine: 1"), got);
    }

    static void HotkeyTests()
    {
        uint m, k;
        Check("hotkey.parse", Hotkey.TryParse("Ctrl+Alt+B", out m, out k) && m == 0x0003 && k == 0x42, m + " " + k);
        Check("hotkey.parse.f9", Hotkey.TryParse("ctrl + shift+f9", out m, out k) && m == 0x0006 && k == 0x78, m + " " + k);
        // Bare keys, and Shift alone (sprint), would be taken from the game.
        foreach (string bad in new[] { "B", "F2", "Shift+B", "Ctrl+Nonsense", "Ctrl+", "Ctrl", "", "+", null, "Ctrl+F25", "Ctrl+F0", "Ctrl+66", "Win+B", "Ctrl+Alt", "Ctrl+B+C" })
            Check("hotkey.refused", !Hotkey.TryParse(bad, out m, out k) && Hotkey.Normal(bad) == null, bad);
        foreach (string good in new[] { "Ctrl+Alt+B", "Ctrl+Shift+F9", "Alt+7", "Ctrl+Alt+Shift+F24", "Ctrl+PageUp" })
            Check("hotkey.normal", Hotkey.Normal(good.ToLowerInvariant().Replace("+", " + ")) == good, good + " / " + Hotkey.Normal(good));

        // Really registered, on a combination no keyboard here can type, and let go again at once.
        const string free = "Ctrl+Alt+Shift+F24";
        using (var first = new Hotkey(free))
        {
            Check("hotkey.registers", first.Registered, "");
            using (var second = new Hotkey(free)) Check("hotkey.taken", !second.Registered, "");
        }
        using (var again = new Hotkey(free)) Check("hotkey.released", again.Registered, "");
        using (var none = new Hotkey("B")) Check("hotkey.bare", !none.Registered, "");
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public short SpecVersion, DriverVersion, Size, DriverExtra;
        public int Fields, PositionX, PositionY, Orientation, FixedOutput;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public short LogPixels;
        public int BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, DisplayFrequency;
        public int IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string device, int mode, ref DevMode settings);
    [DllImport("user32.dll")]
    static extern int GetWindowLong(IntPtr ownWindow, int index);

    static void CaptureTests()
    {
        // Every monitor comes back in the real pixels it is driven at, whatever the display scaling.
        foreach (var screen in Screen.AllScreens)
        {
            var real = new DevMode { Size = (short)Marshal.SizeOf(typeof(DevMode)) };
            bool known = EnumDisplaySettings(screen.DeviceName, -1, ref real);
            using (var b = Capture.Screen(screen))
                Check("capture.size", known && b.Width == real.PelsWidth && b.Height == real.PelsHeight, b.Size + ", really " + real.PelsWidth + " x " + real.PelsHeight);
        }
        using (var b = new Bitmap(1920, 1080))
        {
            Check("capture.black", Capture.IsBlack(b), "");
            using (var g = Graphics.FromImage(b)) g.FillRectangle(Brushes.Navy, 900, 500, 40, 40);
            Check("capture.notblack", !Capture.IsBlack(b), "");
        }
        Check("capture.cardscreen", Capture.CardScreen(1, 2, false) == 1 && Capture.CardScreen(1, 2, true) == 0 && Capture.CardScreen(0, 2, true) == 1 && Capture.CardScreen(0, 1, true) == 0, "");
        Check("capture.screenarg", Program.ScreenIndex(new[] { "--card", "x" }, 2) == 1 && Program.ScreenIndex(new[] { "--card", "x", "--screen", "1" }, 2) == 0
            && Program.ScreenIndex(new[] { "--screen", "7" }, 2) == 1 && Program.ScreenIndex(new[] { "--screen" }, 2) == 1, "");
    }

    static void SaveRoleTests(string folder)
    {
        Action<VerdictKind, string, string> role = delegate(VerdictKind kind, string forMale, string forFemale)
        {
            string m = PodCheck.RoleFor(kind, "M", false), f = PodCheck.RoleFor(kind, "F", false);
            Check("card.role." + kind, (forMale == "-" || m == forMale) && (forFemale == "-" || f == forFemale), m + " / " + f);
        };
        // "-" is a sex the verdict is never given to.
        role(VerdictKind.StartsLine, "male", "female");
        role(VerdictKind.NewMale, "male", "-");
        role(VerdictKind.NewMaleByCg, "-", "female");
        role(VerdictKind.NewTopFemale, "-", "female");
        role(VerdictKind.AddToFemales, "-", "female");
        role(VerdictKind.YourMale, "male", "-");
        role(VerdictKind.YourMaleForNow, "male", "-");
        role(VerdictKind.BreedHer, "-", "female");
        role(VerdictKind.ProjectMale, "combine", "-");
        Check("card.role.ProjectMale.cg", PodCheck.RoleFor(VerdictKind.ProjectMale, "M", true) == "female", "");
        role(VerdictKind.SpareMale, null, "-");
        role(VerdictKind.Cull, null, null);

        // The line's first male takes the slot and the female that started it stays.
        var store = Loaded(folder);
        var female = new PodCheck(ScanOf(7), store.Library).Save(store);
        var male = new PodCheck(ScanOf(5), store.Library).Save(store);
        var line = store.Library.Lines[0];
        Check("card.role.firstmale", male.Role == "male" && female.Role == "female" && Rules.Male(line) == male, male.Role + " / " + female.Role);

        // A spare and a cull are advice: no key is offered and nothing is written.
        foreach (var scan in new[] { Drake("M", 56, 57, 72, 57), Drake("M", 50, 50, 50, 50) })
        {
            string before = File.ReadAllText(Path.Combine(folder, "library.json"));
            scan.Stats[5].W--;
            scan.Level--;
            line.Matters = Matter(0, 1, 2, 3);
            var check = new PodCheck(scan, store.Library);
            bool threw = false;
            try { check.Save(store); }
            catch (InvalidOperationException) { threw = true; }
            string help = CardText.SaveHelp(check, store.Library.Settings, true);
            Check("card.advice", threw && !check.CanSave && line.Dinos.Count == 2 && File.ReadAllText(Path.Combine(folder, "library.json")) == before
                && help == "Not for the line: community fridge" && CardText.Of(check).Help == help, check.Verdict.Headline + " / " + help);
        }
        // One that carries a best: a female breeds, a male waits, or breeds too when he has /cg.
        Action<string, Scan, bool, string, bool> project = delegate(string name, Scan scan, bool cg, string want, bool flag)
        {
            store.Library.Settings.CanChangeGender = cg;
            var dino = new PodCheck(scan, store.Library).Save(store);
            var read = Loaded(folder).Library.Lines[0].Dinos.Find(d => d.Id == dino.Id);
            Check("card.project." + name, read.Role == want && read.Project == flag && Rules.NeedsCg(read) == (flag && scan.Sex == "M"), read.Role + " " + read.Project);
            store.Remove(line, dino);
        };
        project("female", Drake("F", 70, 57, 48, 57), false, "female", true);
        project("female.cg", Drake("F", 70, 57, 48, 57), true, "female", true);
        project("male", Drake("M", 70, 57, 48, 57), false, "combine", false);
        project("male.cg", Drake("M", 70, 57, 48, 57), true, "female", true);
        store.Library.Settings.CanChangeGender = false;
        Check("card.project.not", !female.Project && !male.Project, "");
        // His own male scanned again matches himself; that is no spare.
        var again = new PodCheck(ScanOf(5), store.Library);
        Check("card.advice.same", again.Verdict.Kind == VerdictKind.SpareMale && again.Same == male && !again.CanSave && CardText.Of(again).Help == "Nothing to save", CardText.Of(again).Help);

        // A save that fails leaves the lines and chambers as they were, on disk and in memory.
        var cave = store.PutChamber(null, new Chamber { Name = "Cave 1", Map = "The Island", Kind = "T1", MaleId = male.Id, FemaleIds = { female.Id } });
        store.Library.Settings.CanChangeGender = true;
        string json = File.ReadAllText(Path.Combine(folder, "library.json"));
        using (File.Open(Path.Combine(folder, "library.json.tmp"), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            int refused = 0;
            foreach (int sample in new[] { 6, 1 })
                try { store.AddScan(ScanOf(sample), "male"); }
                catch (IOException) { refused++; }
            try { store.SetRole(line, "male", female); }
            catch (IOException) { refused++; }
            Check("card.save.fails", refused == 3 && store.Library.Lines.Count == 1 && line.Dinos.Count == 2 && line.Dinos[1] == male && Rules.Male(line) == male && female.Role == "female"
                && cave.MaleId == male.Id && cave.FemaleIds.Count == 1 && male.ChamberId == cave.Id && File.ReadAllText(Path.Combine(folder, "library.json")) == json, refused.ToString());
        }
    }

    static void CardTests(string folder)
    {
        var store = Loaded(folder);
        // From a picture file to a saved dino, with the file free at once.
        string file = Path.Combine(folder, "pod.png");
        File.Copy(Path.Combine(SamplesDir, "5.png"), file);
        PodCheck check;
        using (var picture = Capture.FromFile(file)) check = PodCheck.Of(picture, store.Library);
        File.Delete(file);
        var text = CardText.Of(check);
        Check("card.starts", text.Headline == "STARTS THE LINE" && text.HeadlineColor == Theme.Silver && text.Who == "ROCKDRAKE \u00b7 ROCK DRAKE \u00b7 male \u00b7 level 369"
            && Cells(text.Cells) == "56,57,72,57,62,64" && Array.TrueForAll(text.Cells, x => x.Kind == CellKind.Equal) && text.Instruction == "Put him in the male slot." && text.Reason == "First ROCK DRAKE. Pick the stats that matter for this line.", text.Headline + " / " + text.Who);
        Check("card.help", CardText.SaveHelp(check, store.Library.Settings, true) == "Ctrl+Alt+S save", CardText.SaveHelp(check, store.Library.Settings, true));
        var other = new Settings { SaveHotkey = "Ctrl+Shift+F9" };
        Check("card.help.otherkey", CardText.SaveHelp(check, other, true) == "Ctrl+Shift+F9 save" && CardText.SaveHelp(check, other, false).StartsWith("Ctrl+Shift+F9 is taken"), "");
        Check("card.help.taken", CardText.SaveHelp(check, store.Library.Settings, false).StartsWith("Ctrl+Alt+S is taken by another program"), "");
        Check("card.nothingkept", store.Library.Lines.Count == 0 && !File.Exists(Path.Combine(folder, "library.json")), "");
        var saved = check.Save(store);
        Check("card.saved", saved.Role == "male" && File.Exists(store.PicturePath(saved)) && check.Scan.Crop == null, saved.Role);
        using (var kept = Capture.FromFile(store.PicturePath(saved)))
        using (var reread = PodCheck.Of(kept, store.Library))
        {
            Check("card.saved.picture", reread.Scan.Ok && reread.Same == saved, reread.Scan.Problem);
            text = CardText.Of(reread);
            Check("card.same", text.Headline == "ALREADY IN YOUR LINE" && text.Reason == "Saved as: male." && text.Instruction == null, text.Headline + " / " + text.Reason);
        }

        store.Library.Lines[0].Matters = Matter(0, 1, 2, 3);
        store.Library.Settings.CanChangeGender = true;
        var better = new PodCheck(ScanOf(7), store.Library);
        text = CardText.Of(better);
        Check("card.new", text.Headline == "NEW MALE (/cg her and put her in the male slot)" && text.HeadlineColor == Theme.Good, text.Headline);
        // The 366 against the 369: marked where ticked, plain and dim where not.
        Check("card.cells", Cells(text.Cells) == "61 \u25b25,57,72,57,54,64" && Kinds(text.Cells) == "Above,Equal,Equal,Equal,Off,Off", Cells(text.Cells) + " / " + Kinds(text.Cells));
        better.Save(store);
        text = CardText.Of(new PodCheck(ScanOf(7), store.Library));
        Check("card.same.female", text.Reason == "Saved as: female." && CardText.SaveHelp(new PodCheck(ScanOf(7), store.Library), store.Library.Settings, true) == "Ctrl+Alt+S save as another one", text.Reason);
        store.SetRole(store.Library.Lines[0], "combine", store.Library.Lines[0].Dinos[1]);
        Check("card.same.combine", CardText.Of(new PodCheck(ScanOf(7), store.Library)).Reason == "Saved as: to combine.", "");
        text = CardText.Of(new PodCheck(ScanOf(6), store.Library));
        Check("card.cells.below", Cells(text.Cells) == "61 \u25b25,57,48 \u25bc24,57,54,67" && text.Cells[2].Kind == CellKind.Below, Cells(text.Cells));
        Check("card.cells.colors", text.Cells[0].Color == Theme.Good && text.Cells[1].Color == Theme.Silver && text.Cells[2].Color == Theme.Bad && text.Cells[4].Color == Theme.Dim, "");
        var marked = StatCell.Of(ScanOf(3).Stats, ScanOf(4).Stats, Matter(1));
        Check("card.cells.mutation", marked[1].Text == "43+M \u25b22" && marked[0].Text == "59+M", marked[1].Text);
        // The longest value still fits its column.
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
        {
            int column = Theme.Px(CardText.Width - 28) / 6;
            foreach (string value in new[] { "61 \u25b25", "48 \u25bc24", "59+M \u25b212", "100+M \u25bc100" })
            {
                var font = CardText.Fitting(g, value, column);
                int wide = TextRenderer.MeasureText(g, value, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                Check("card.cells.fit", wide <= column, value + " " + wide + " in " + column);
            }
        }
        text = CardText.Of(new PodCheck(Drake("M", 50, 50, 50, 50), store.Library));
        Check("card.cull", text.Headline == "CULL" && text.HeadlineColor == Theme.Bad, text.Headline);
        text = CardText.Of(new PodCheck(ScanOf(3), store.Library));
        Check("card.mutations", Cells(text.Cells) == "59+M,43+M,65,51,42,48+M", Cells(text.Cells));

        // A failed read: its problem and nothing else, and its picture is let go.
        var failed = new PodCheck(new Scan { Problem = "Couldn't read a stat box.", Crop = new Bitmap(4, 4) }, store.Library);
        text = CardText.Of(failed);
        Check("card.failed", text.Headline == "Couldn't read a stat box." && text.HeadlineColor == Theme.Bad && text.Who == null && text.Instruction == null && text.Cells == null && text.Reason == null && text.Help == null
            && failed.Scan.Crop == null && failed.Verdict == null, text.Headline);
        File.WriteAllText(file, "no picture");
        Check("card.badfile", Capture.FromFile(file) == null, "");

        // The card's window, made but never shown.
        const int GWL_EXSTYLE = -20, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 0x8;
        var area = new Rectangle(-1920, 0, 1920, 1080);
        using (var card = new CardForm(CardText.Of(new PodCheck(ScanOf(6), store.Library)), area))
        {
            int style = GetWindowLong(card.Handle, GWL_EXSTYLE);
            Check("card.noactivate", (style & (WS_EX_NOACTIVATE | WS_EX_TOPMOST)) == (WS_EX_NOACTIVATE | WS_EX_TOPMOST), style.ToString("x"));
            Check("card.hidden", !card.Visible && Form.ActiveForm == null, "");
            Check("card.place", area.Contains(card.Bounds) && Math.Abs(card.Left + card.Width / 2 + 960) <= 1 && card.Height > 100 && card.Controls.Count == 0, card.Bounds.ToString());
        }
        using (var icon = Theme.MakeIcon()) Check("card.icon", icon.Width == 32 && icon.Handle != IntPtr.Zero, icon.Size.ToString());
    }

    static string Cells(StatCell[] cells) { return string.Join(",", Array.ConvertAll(cells, x => x.Text)); }

    static string Kinds(StatCell[] cells) { return string.Join(",", Array.ConvertAll(cells, x => x.Kind.ToString())); }

    // Male 369, females 345, 366 and one like the male, and one to combine; not saved in that order.
    static Line DrakeLine()
    {
        var combine = DinoOf(Drake("M", 56, 58, 60, 57), "comb", "combine");
        var twin = DinoOf(Drake("F", 56, 57, 72, 57), "twin", "female");
        return LineOf(Matter(0, 1, 2, 3), combine, DinoOf(ScanOf(6), "345", "female"), twin, DinoOf(ScanOf(7), "366", "female"), DinoOf(ScanOf(5), "369", "male"));
    }

    static string Text(Line line, Settings settings) { return string.Join("\n", LinesForm.Rows(line, settings).ConvertAll(r => string.Join("|", r.Cells))); }

    static void LinesTests()
    {
        var line = DrakeLine();
        string want = "BEST|||61|58|72|57|62|67\n"
            + "Male ROCKDRAKE 369 x 3 females \u00b7 1 matches him in every ticked stat \u00b7 1 beats him (health) \u00b7 1 can pass a worse stat (weight)\n"
            + "Best pairing: ROCKDRAKE 369 x ROCKDRAKE 366 \u00b7 55% for a baby with every best\n"
            + "MALE\nROCKDRAKE|male|369|56|57|72*|57*|62*|64\n"
            + "FEMALES (3)\nDRAKE|female|369|56|57|72*|57*|62*|64\nROCKDRAKE|female|366|61* \u25b25|57|72*|57*|54|64\nROCKDRAKE|female|345|61* \u25b25|57|48 \u25bc24|57*|54|67*\n"
            + "TO COMBINE\nDRAKE|male|358|56|58*|60|57*|62*|64";
        string got = Text(line, withCg);
        Check("lines.rows", got == want, got);
        got = Text(line, withoutCg);
        Check("lines.rows.nocg", got == want.Replace("55% for a baby", "27.5% for a male baby"), got);
        var rows = LinesForm.Rows(line, withCg);
        Check("lines.rows.kinds", rows.FindAll(r => r.Heading).Count == 3 && rows.FindAll(r => r.Dino != null).Count == 5 && rows.FindAll(r => r.Marks != null).Count == 3
            && Kinds(rows[7].Marks) == "Above,Equal,Equal,Equal,Off,Off" && Kinds(rows[8].Marks) == "Above,Equal,Below,Equal,Off,Off", "");
        // A female below him goes last whatever her level.
        line.Dinos.Find(d => d.Id == "345").Level = 999;
        Check("lines.rows.weaklast", LinesForm.Rows(line, withCg)[8].Dino.Id == "345", "");
        line.Dinos.Find(d => d.Id == "345").Level = 345;
        Func<string, Dino> dino = id => line.Dinos.Find(d => d.Id == id);
        Check("lines.weak", LinesForm.Weak(dino("345"), line) == "weak: weight" && LinesForm.Weak(dino("366"), line) == "" && LinesForm.Weak(dino("comb"), line) == "" && LinesForm.Weak(dino("369"), line) == "", "");
        dino("345").Project = dino("366").Project = true;
        // What was true when she was saved no longer decides: the 366 covers the 345, so neither is a project now.
        Check("lines.weak.project", LinesForm.Weak(dino("345"), line) == "weak: weight" && LinesForm.Weak(dino("366"), line) == "", LinesForm.Weak(dino("345"), line) + " / " + LinesForm.Weak(dino("366"), line));
        var him = DinoOf(Drake("M", 61, 57, 48, 57), "him", "female");
        him.Project = true;
        var withHim = LineOf(Matter(0, 1, 2, 3), dino("369"), him);
        got = Text(withHim, withCg);
        Check("lines.rows.projectmale", got.Contains("FEMALES (1)\nDRAKE|male, needs /cg|350|61* \u25b25|") && LinesForm.Weak(him, withHim) == "project, weak: weight" && LinesForm.BabyOdds(him, withHim) == "30.3%", got);
        Check("lines.odds", LinesForm.BabyOdds(dino("366"), line) == "55%" && LinesForm.BabyOdds(dino("345"), line) == "30.3%" && LinesForm.BabyOdds(dino("twin"), line) == "100%"
            && LinesForm.BabyOdds(dino("369"), line) == "" && LinesForm.BabyOdds(dino("comb"), line) == "", LinesForm.BabyOdds(dino("345"), line));
        Check("lines.title", LinesForm.Title(line) == "ROCK DRAKE (5)", LinesForm.Title(line));

        got = Text(LineOf(Matter(0), DinoOf(ScanOf(7), "366", "female")), withCg);
        Check("lines.rows.nomale", got == "BEST|||61|57|72|57|54|64\nNo male yet\nMALE\nNo male yet. Scan a male or pick one below.\nFEMALES (1)\nROCKDRAKE|female|366|61*|57*|72*|57*|54*|64*\nTO COMBINE", got);
        got = Text(LineOf(Matter(0), DinoOf(ScanOf(1), "a", "male")), withCg);
        Check("lines.rows.nofemales", got.Contains("\nNo females yet\nMALE\nYUTYRANNUS|male|350|56+M*|") && got.EndsWith("FEMALES (0)\nTO COMBINE"), got);
        got = Text(LineOf(Matter(0), DinoOf(ScanOf(7), "366", "male")), withCg);
        Check("lines.rows.needscg", got.Contains("MALE\nROCKDRAKE|female, needs /cg|366|"), got);

        Func<Dino[], string> summary = delegate(Dino[] dinos) { return LinesForm.Summary(LineOf(Matter(0, 1, 2, 3), dinos), withoutCg)[0]; };
        Dino male = DinoOf(ScanOf(5), "369", "male"), twin = dino("twin");
        got = summary(new[] { male, twin, twin, twin, DinoOf(Drake("F", 56, 57, 48, 57), "w", "female") });
        Check("lines.summary", got == "Male ROCKDRAKE 369 x 4 females \u00b7 3 match him in every ticked stat \u00b7 1 can pass a worse stat (weight)", got);
        got = summary(new[] { male, DinoOf(Drake("F", 50, 57, 72, 50), "w", "female") });
        Check("lines.summary.one", got == "Male ROCKDRAKE 369 x 1 female \u00b7 1 can pass a worse stat (health, melee)", got);
        got = LinesForm.Summary(LineOf(new bool[6], male, twin), withCg)[0];
        Check("lines.summary.noticks", got == "Male ROCKDRAKE 369 x 1 female \u00b7 no stat is ticked", got);

        // Put in male slot, Add to females, Move to To combine, Fix values, Remove from line.
        Func<Settings, Dino[], string> can = delegate(Settings settings, Dino[] chosen) { return string.Join("", Array.ConvertAll(new[] { 0, 1, 2, 3, 4 }, i => LinesForm.CanAct(i, chosen, settings) ? "1" : "0")); };
        Check("lines.actions", can(withoutCg, new Dino[0]) == "00000" && can(withoutCg, new[] { male }) == "10111" && can(withoutCg, new[] { twin }) == "01111" && can(withCg, new[] { twin }) == "11111"
            && can(withCg, new[] { twin, dino("366") }) == "01101" && can(withCg, new[] { twin, male }) == "01101" && can(withoutCg, new[] { twin, male }) == "00101", "");
        got = LinesForm.RemoveText(line, new[] { dino("345") });
        Check("lines.remove.one", got == "Remove ROCKDRAKE 345 and its picture from the line?", got);
        got = LinesForm.RemoveText(line, line.Dinos.ToArray());
        Check("lines.remove.all", got == "Remove 5 dinos and their pictures from the line? Nothing is left in it then, so the line goes too.", got);

        var values = ScanOf(5);
        Check("lines.fix.ok", FixForm.Problem(values) == null, "");
        values.Level = 370;
        Check("lines.fix.problem", FixForm.Problem(values) == "The numbers don't add up to the level (level 370, points give 369).", FixForm.Problem(values));
    }

    static void EditTests(string folder)
    {
        var store = TwoLines(folder);
        int changes = 0;
        store.Changed += delegate { changes++; };
        var line = store.Library.Lines[0];
        Dino male = line.Dinos[0], female = line.Dinos[1];
        var cave = store.Library.Chambers[0];

        // A female goes in the male slot only with /cg; the male before her leaves the line and his chamber.
        bool refused = false;
        try { store.SetRole(line, "male", female); }
        catch (ArgumentException) { refused = true; }
        try { store.SetRole(line, "female", male); refused = false; }
        catch (ArgumentException) { }
        Check("lines.edit.refused", refused && changes == 0 && Rules.Male(line) == male && female.Role == "female", "");
        store.Library.Settings.CanChangeGender = true;
        store.SetRole(line, "male", female);
        Check("lines.edit.male", Rules.Male(line) == female && female.Sex == "F" && string.IsNullOrEmpty(female.Note) && line.Dinos.Count == 1 && cave.MaleId == null && changes == 1, line.Dinos.Count.ToString());
        store.SetRole(line, "male", female);
        Check("lines.edit.male.again", Rules.Male(line) == female && line.Dinos.Count == 1, "");
        // Several at once, in one save.
        var second = store.AddScan(ScanOf(6), "combine");
        changes = 0;
        store.SetRole(line, "female", female, second);
        Check("lines.edit.several", Rules.Females(line).Count == 2 && Rules.Male(line) == null && changes == 1 && female.ChamberId == "c1", changes.ToString());
        store.SetRole(line, "combine", second);
        Check("lines.edit.combine", second.Role == "combine", second.Role);
        store.Library.Settings.CanChangeGender = false;

        // A wrong sex put right takes the dino out of a place it cannot have.
        var changed = ScanOf(7);
        changed.Sex = "M";
        store.Fix(female, changed);
        Check("lines.edit.fix.male", female.Role == "combine", female.Role);
        store.SetRole(line, "male", female);
        store.Fix(female, ScanOf(7));
        Check("lines.edit.fix.female", female.Role == "female", female.Role);
        male = store.AddScan(ScanOf(5), "male");

        var fixedScan = ScanOf(7);
        fixedScan.Name = "QUEEN";
        fixedScan.Stats[0].W++;
        fixedScan.Level++;
        store.Fix(female, fixedScan);
        var again = Loaded(folder).Library.Lines[0].Dinos[0];
        Check("lines.edit.fix", again.Name == "QUEEN" && again.Level == 367 && again.Stats[0].W == 62 && again.Species == "ROCK DRAKE" && again.Picture != null, again.Name + " " + again.Level);

        // Removing empties the slot she sat in and takes her picture along.
        string picture = store.PicturePath(female);
        Check("lines.edit.haspicture", File.Exists(picture), picture);
        store.Remove(line, female, second);
        Check("lines.edit.remove", line.Dinos.Count == 1 && cave.FemaleIds.Count == 0 && !File.Exists(picture) && store.Library.Lines.Count == 2, "");
        store.Remove(line, male);
        Check("lines.edit.lastone", store.Library.Lines.Count == 1 && Loaded(folder).Library.Lines.Count == 1, "");
        // In the male slot, still sitting there when removed.
        var other = store.Library.Lines[0];
        store.Remove(other, other.Dinos[0]);
        Check("lines.edit.remove.male", store.Library.Chambers[1].MaleId == null, "");
    }

    static T FindControl<T>(Control within, Predicate<T> wanted) where T : Control
    {
        foreach (Control c in within.Controls)
        {
            var hit = c as T;
            if (hit != null && wanted(hit)) return hit;
            hit = FindControl(c, wanted);
            if (hit != null) return hit;
        }
        return null;
    }

    // The windows are made, with their handles, and never shown.
    static void LinesWindowTests(string folder)
    {
        var store = Loaded(folder);
        using (var empty = new LinesForm(store)) Check("lines.window.empty", empty.Handle != IntPtr.Zero && !empty.Visible, "");

        // All seven samples in order, every stat ticked, no /cg.
        Program.FillWithSamples(store);
        var roles = string.Join(" ", store.Library.Lines.ConvertAll(l => l.Species + ":" + string.Join(",", l.Dinos.ConvertAll(d => d.Role))));
        Check("lines.samples", roles == "X-YUTYRANNUS:male MANAGARMR:male ROCK DRAKE:male,female,female", roles);

        using (var form = new LinesForm(store))
        {
            Check("lines.window.hidden", form.Handle != IntPtr.Zero && !form.Visible && Form.ActiveForm == null, "");
            var grid = FindControl<DataGridView>(form, g => true);
            var list = FindControl<ListBox>(form, l => true);
            Check("lines.window.list", list.Items.Count == 3 && (string)list.Items[2] == "ROCK DRAKE (3)", list.Items.Count.ToString());
            Check("lines.window.first", grid.Rows.Count == 6 && (string)grid.Rows[0].Cells[0].Value == "BEST" && (string)grid.Rows[1].HeaderCell.Value == "No females yet" && (string)grid.Rows[2].HeaderCell.Value == "MALE", grid.Rows.Count.ToString());
            list.SelectedIndex = 2;
            var drakes = store.Library.Lines[2];
            Check("lines.window.rows", grid.Rows.Count == 9 && (string)grid.Rows[4].Cells[2].Value == "369" && (string)grid.Rows[6].Cells[2].Value == "366" && (string)grid.Rows[7].Cells[2].Value == "345" && grid.CurrentRow.Index == 4 && grid.SelectedRows.Count == 1, grid.Rows.Count.ToString());

            // Two rows chosen stay chosen when the list is filled again, and only what fits both is open.
            Predicate<string> open = text => FindControl<Button>(form, b => b.Text == text).Enabled;
            Check("lines.window.actions", open("Put in male slot") && !open("Add to females") && open("Remove from line..."), "");
            grid.CurrentCell = grid.Rows[6].Cells[0];
            grid.Rows[7].Selected = true;
            Check("lines.window.actions.two", !open("Put in male slot") && open("Add to females") && !open("Fix values..."), "");
            store.SetRole(drakes, "combine", drakes.Dinos[1], drakes.Dinos[2]);
            Check("lines.window.two.moved", grid.SelectedRows.Count == 2 && grid.Rows[6].Selected && grid.Rows[7].Selected && (string)grid.Rows[5].HeaderCell.Value == "TO COMBINE", grid.SelectedRows.Count.ToString());
            store.SetRole(drakes, "female", drakes.Dinos[1], drakes.Dinos[2]);
            Check("lines.window.two", grid.SelectedRows.Count == 2 && grid.Rows[6].Selected && grid.Rows[7].Selected && !grid.Rows[4].Selected && (string)grid.Rows[5].HeaderCell.Value == "FEMALES (2)", grid.SelectedRows.Count.ToString());
            // All six stats are ticked: the 366 is 5 above the male in health and 8 below him in oxygen.
            Check("lines.window.marks", (string)grid.Rows[6].Cells[3].Value == "61* \u25b25" && grid.Rows[6].Cells[3].Style.ForeColor == Theme.Good && (string)grid.Rows[6].Cells[7].Value == "54 \u25bc8"
                && grid.Rows[6].Cells[7].Style.ForeColor == Theme.Bad && (string)grid.Rows[6].Cells[11].Value == "project, weak: oxygen" && grid.Columns[9].HeaderText == "baby odds" && grid.Columns.Count == 12, (string)grid.Rows[6].Cells[11].Value);
            // A heading is no dino.
            grid.CurrentCell = grid.Rows[5].Cells[0];
            Check("lines.window.heading", !open("Put in male slot") && !open("Remove from line..."), "");

            // Unticking a stat is saved with the line and the window follows.
            FindControl<CheckBox>(form, c => c.Text == "food").Checked = false;
            Check("lines.window.matters", !Loaded(folder).Library.Lines[2].Matters[5] && store.Library.Lines[0].Matters[5] && list.SelectedIndex == 2, "");

            // A picture read into the window: a cull has no Save, and nothing is kept until Save.
            using (var two = Sample("2.png")) form.SetPending(PodCheck.Of(two, store.Library));
            form.SavePending();
            Check("lines.window.cull", store.Library.Lines[0].Dinos.Count == 1 && FindControl<Button>(form, b => b.Text == "Close") != null, "");
            form.SetPending(new PodCheck(Drake("F", 70, 57, 72, 57), store.Library));
            Check("lines.window.pending", drakes.Dinos.Count == 3 && FindControl<Button>(form, b => b.Text == "Discard") != null, "");
            list.SelectedIndex = 0;
            form.SavePending();
            Check("lines.window.saved", drakes.Dinos.Count == 4 && list.SelectedIndex == 2 && grid.CurrentRow.Tag == drakes.Dinos[3] && grid.SelectedRows.Count == 1, grid.Rows.Count.ToString());
            using (var three = Sample("3.png")) form.SetPending(PodCheck.Of(three, store.Library));
            form.SetPending(null);
            form.SavePending();
            Check("lines.window.discard", store.Library.Lines[1].Dinos.Count == 1, "");
        }

        var dino = store.Library.Lines[2].Dinos[0];
        using (var fix = new FixForm(dino, LinesForm.LoadPicture(store, dino)))
        {
            Check("lines.fixform", fix.Handle != IntPtr.Zero && !fix.Visible && fix.CanSave && fix.Values.Level == 369 && fix.Values.Sex == "M" && fix.Values.Stats[2].W == 72, "");
            FindControl<NumericUpDown>(fix, n => n.Value == 72).Value = 73;
            bool refused = !fix.CanSave;
            fix.SetAnyway(true);
            Check("lines.fixform.anyway", refused && fix.CanSave && fix.Values.Stats[2].W == 73 && dino.Stats[2].W == 72, "");
        }
        File.Delete(store.PicturePath(dino));
        Check("lines.nopicture", LinesForm.LoadPicture(store, dino) == null, "");
    }

    // The 369 male with the 366 and the 345 among the females, judged on four stats: his own line.
    static Line PlanDrakes()
    {
        return LineOf(Matter(0, 1, 2, 3), DinoOf(ScanOf(5), "369", "male"), DinoOf(ScanOf(7), "366", "female"), DinoOf(ScanOf(6), "345", "female"));
    }

    static Library LibraryOf(Settings settings, params Line[] lines)
    {
        var lib = new Library { Settings = settings };
        lib.Lines.AddRange(lines);
        return lib;
    }

    static string Moves(ChamberPlan plan)
    {
        return string.Join(",", plan.Females.ConvertAll(r => r.Dino.Level + ":" + r.Place)) + "|" + string.Join(",", plan.Out.ConvertAll(r => r.Dino.Level + ":" + r.Place));
    }

    static void PlanTests()
    {
        // His real calls: the 366 is the one to breed (or /cg), the 345 comes out because the 366 covers her.
        foreach (var settings in new[] { withCg, withoutCg })
        {
            string tag = settings == withCg ? "" : ".nocg";
            var plans = Plan.For(LibraryOf(settings, PlanDrakes()));
            var plan = plans[0];
            Check("plan.real" + tag, plans.Count == 1 && plan.Male.Level == 369 && Moves(plan) == (settings == withCg ? "366:ToMaleSlot|345:TakeOut" : "366:Better|345:TakeOut"), Moves(plan));
            Check("plan.real.reason" + tag, plan.Out[0].Reason == "ROCKDRAKE 366 already has everything she has." && plan.Females[0].Reason.StartsWith("Her health 61 beats your male's 56."), plan.Out[0].Reason + " / " + plan.Females[0].Reason);
            Check("plan.real.stage" + tag, plan.Stage == 1 && plan.HasChamber && plan.Number == 1 && plan.Breeds, plan.Stage + " " + plan.Why);
            var todos = Plan.ToDos(plans);
            Check("plan.todo.takeout" + tag, todos.Exists(t => t.Text == "ROCK DRAKE: take ROCKDRAKE 345 out. ROCKDRAKE 366 already has everything she has." && t.Button == "Took her out" && t.Place == Place.TakeOut), string.Join(" / ", todos.ConvertAll(t => t.Text)));
            Check("plan.todo.count" + tag, todos.Count == (settings == withCg ? 2 : 1), todos.Count.ToString());
        }
        var cgPlan = Plan.For(LibraryOf(withCg, PlanDrakes()))[0];
        Check("plan.cg.ready", cgPlan.Why == "a better male is ready" && cgPlan.Odds == 1 && cgPlan.Goal == "ROCKDRAKE 366 is better than your male: /cg her and put her in the male slot.", cgPlan.Goal);
        var noCg = Plan.For(LibraryOf(withoutCg, PlanDrakes()))[0];
        Check("plan.nocg.goal", noCg.Goal == "Best pairing: ROCKDRAKE 369 x ROCKDRAKE 366 \u00b7 27.5% for a male baby with every best" && noCg.Why == "one baby from a better male, 27.5% a baby", noCg.Goal + " / " + noCg.Why);

        // A project female stays in; a female who only matches him is kept; one below him is kept for now.
        var male = DinoOf(Drake("M", 56, 57, 72, 57), "m", "male");
        var mixed = LineOf(Matter(0, 3), male, DinoOf(Drake("F", 61, 57, 72, 50), "p", "female"), DinoOf(Drake("F", 56, 57, 72, 57), "k", "female"), DinoOf(Drake("F", 50, 57, 72, 57), "w", "female"));
        mixed.Dinos[1].Level = 401; mixed.Dinos[2].Level = 402; mixed.Dinos[3].Level = 403;
        var mixedPlan = Plan.For(LibraryOf(withoutCg, mixed))[0];
        Check("plan.mixed", Moves(mixedPlan) == "402:Keep,401:Project|403:TakeOut", Moves(mixedPlan));
        Check("plan.mixed.words", mixedPlan.Females[1].Action == "in until a baby has both, then pull her" && mixedPlan.Out[0].Reason == "DRAKE 402 already has everything she has.", mixedPlan.Out[0].Reason);
        var alone = LineOf(Matter(0, 3), male, DinoOf(Drake("F", 50, 57, 72, 57), "w", "female"));
        var alonePlan = Plan.For(LibraryOf(withoutCg, alone))[0];
        Check("plan.weak", Moves(alonePlan) == alone.Dinos[1].Level + ":Weak|" && alonePlan.Females[0].Action == "keep for now" && alonePlan.Females[0].Reason == "Below him in health. Swap her for a daughter that matches him."
            && alonePlan.Stage == 2 && alonePlan.Why == "1 female breeding copies" && alonePlan.Goal.Contains("55 in 100") && Plan.ToDos(new List<ChamberPlan> { alonePlan }).Count == 0, Moves(alonePlan) + " / " + alonePlan.Goal);

        // A clean female: she has his wild points and lacks only his mutation. She is one to keep, not a weak one.
        var mutated = DinoOf(Drake("M", 56, 57, 72, 57), "mm", "male");
        mutated.Stats = Points(new[] { 56, 57, 72, 57, 62, 64 }, new[] { 2, 0, 0, 0, 0, 0 });
        var clean = LineOf(Matter(0, 3), mutated, DinoOf(Drake("F", 56, 57, 72, 57), "c", "female"));
        var cleanPlan = Plan.For(LibraryOf(withoutCg, clean))[0];
        Check("plan.clean", cleanPlan.Females.Count == 1 && cleanPlan.Females[0].Place == Place.Clean && cleanPlan.Females[0].Action == "keep" && cleanPlan.Females[0].Reason == "A clean female: below him only by his mutations (health)."
            && Plan.ToDos(new List<ChamberPlan> { cleanPlan }).Count == 0, Moves(cleanPlan) + " / " + cleanPlan.Females[0].Reason);
        var copies = LineOf(Matter(0, 3), male, DinoOf(Drake("F", 56, 57, 72, 57), "a", "female"), DinoOf(Drake("F", 56, 57, 72, 57), "b", "female"));
        var copyPlan = Plan.For(LibraryOf(withoutCg, copies))[0];
        Check("plan.copies", copyPlan.Stage == 2 && copyPlan.Why == "2 females breeding copies" && copyPlan.Goal == "Every baby is a copy of DRAKE " + male.Level + " in the ticked stats. Scan each one for a mutation.", copyPlan.Goal);

        // A male who carries a best: among the females with /cg, a second chamber without it.
        var withProject = LineOf(Matter(0, 3), male, DinoOf(Drake("F", 56, 57, 72, 57), "k", "female"), DinoOf(Drake("M", 61, 57, 72, 50), "pm", "combine"));
        var sidePlans = Plan.For(LibraryOf(withoutCg, withProject));
        Check("plan.side", sidePlans.Count == 2 && !sidePlans[0].Side && sidePlans[1].Side && sidePlans[1].Stage == 3 && sidePlans[1].Male.Id == "pm" && sidePlans[1].Females.Count == 1 && sidePlans[1].Females[0].Dino.Id == "k"
            && sidePlans[1].Title == "ROCK DRAKE: second chamber" && sidePlans[1].Number == 2, sidePlans.Count + " plans");
        Check("plan.side.todo", Plan.ToDos(sidePlans).Exists(t => t.Button == null && t.Text.StartsWith("ROCK DRAKE: pair DRAKE " + withProject.Dinos[2].Level + " with DRAKE " + withProject.Dinos[1].Level + " in a second chamber.")), string.Join(" / ", Plan.ToDos(sidePlans).ConvertAll(t => t.Text)));
        var cgSide = Plan.For(LibraryOf(withCg, withProject));
        Check("plan.side.cg", cgSide.Count == 1 && cgSide[0].Females.Exists(r => r.Dino.Id == "pm" && r.Place == Place.ToFemales && r.Action == "/cg him and add him to the females until a baby has both") && cgSide[0].Stage == 1
            && Plan.ToDos(cgSide).Exists(t => t.Button == "Done" && t.Place == Place.ToFemales), Moves(cgSide[0]));
        // A copy of the male among the dinos to combine is not needed; a better male there goes in the slot.
        var spare = LineOf(Matter(0, 3), male, DinoOf(Drake("M", 56, 57, 72, 57), "s", "combine"), DinoOf(Drake("M", 61, 57, 72, 60), "n", "combine"));
        var sparePlan = Plan.For(LibraryOf(withoutCg, spare))[0];
        Check("plan.combine", sparePlan.Out.Exists(r => r.Dino.Id == "s" && r.Reason == "A copy of your male: the line does not need him.") && sparePlan.Females.Exists(r => r.Dino.Id == "n" && r.Place == Place.ToMaleSlot && r.Action == "put him in the male slot")
            && sparePlan.Why == "a better male is ready", Moves(sparePlan) + " / " + sparePlan.Why);

        // Lines that cannot breed: no male, no females, only dinos to combine, and no lines at all.
        var noMale = Plan.For(LibraryOf(withoutCg, LineOf(Matter(0, 3), DinoOf(Drake("F", 56, 57, 72, 57), "f", "female"))))[0];
        Check("plan.nomale", noMale.Stage == 4 && !noMale.Breeds && !noMale.HasChamber && noMale.Male == null && noMale.Females.Count == 1 && noMale.Goal.StartsWith("No male yet."), noMale.Goal);
        var noFemales = Plan.For(LibraryOf(withoutCg, LineOf(Matter(0, 3), male)));
        Check("plan.nofemales", noFemales[0].Stage == 4 && noFemales[0].Goal == "No females yet. Scan females, or raise a daughter of DRAKE " + male.Level + "."
            && Plan.ToDos(noFemales).Count == 1 && Plan.ToDos(noFemales)[0].Text == "ROCK DRAKE: " + noFemales[0].Goal && Plan.ToDos(noFemales)[0].Button == null, noFemales[0].Goal);
        var onlyCombine = Plan.For(LibraryOf(withoutCg, LineOf(Matter(0, 3), DinoOf(Drake("M", 61, 57, 72, 50), "pm", "combine"))));
        Check("plan.onlycombine", onlyCombine.Count == 1 && onlyCombine[0].Stage == 4 && onlyCombine[0].Why == "no male", onlyCombine[0].Why);
        Check("plan.nolines", Plan.For(new Library()).Count == 0 && Plan.ToDos(Plan.For(new Library())).Count == 0, "");
        // Nothing ticked: every female matches, so the line breeds copies.
        var unticked = Plan.For(LibraryOf(withoutCg, LineOf(new bool[6], male, DinoOf(Drake("F", 50, 50, 50, 50), "f", "female"))))[0];
        Check("plan.nothingticked", unticked.Stage == 2 && unticked.Females[0].Place == Place.Keep && unticked.Females[0].Reason == "No stat is ticked for this line.", Moves(unticked) + " / " + unticked.Females[0].Reason);

        // The order, and how many of them he has room for.
        var yuty = LineOf(Matter(0, 3), DinoOf(ScanOf(1), "y", "male"));
        var mana = LineOf(Matter(0, 3), DinoOf(ScanOf(4), "g", "male"), DinoOf(ScanOf(4), "g2", "female"));
        mana.Dinos[1].Sex = "F";
        Func<int, List<ChamberPlan>> ranked = delegate(int have) { return Plan.For(LibraryOf(new Settings { Chambers = have }, yuty, mana, PlanDrakes())); };
        var order = ranked(0);
        Check("plan.order", string.Join(",", order.ConvertAll(p => p.Line.Species + p.Stage)) == "ROCK DRAKE1,MANAGARMR2,X-YUTYRANNUS4" && order[0].Number == 1 && order[1].Number == 2 && !order[2].HasChamber, string.Join(",", order.ConvertAll(p => p.Line.Species + p.Stage)));
        var one = ranked(1);
        Check("plan.order.room", one[0].HasChamber && !one[1].HasChamber && Plan.ToDos(one).Exists(t => t.Text == "MANAGARMR: waiting for a free chamber (1 female breeding copies)."), string.Join(" / ", Plan.ToDos(one).ConvertAll(t => t.Text)));
        Check("plan.order.words", ChamberCard.Words(one[1]).StartsWith("MANAGARMR | no chamber free: 1 female breeding copies\nMale slot: MANAGARMR 305\nIn: MANAGARMR 305, keep")
            && ChamberCard.Words(one[2]).StartsWith("X-YUTYRANNUS | can't breed yet: no females\nMale slot: YUTYRANNUS 350\nNo females yet."), ChamberCard.Words(one[1]) + " // " + ChamberCard.Words(one[2]));

        // The limit: 4, 8 in a cave, 16 with a Booster.
        Check("plan.limit", Rules.ChamberLimit(false, false) == 4 && Rules.ChamberLimit(true, false) == 8 && Rules.ChamberLimit(true, true) == 16 && Rules.ChamberLimit(false, true) == 16, "");
        Check("plan.limit.words", Rules.ChamberWarning(new Settings { Chambers = 9, Cave = true }) == "You have 9 Tier 1 chambers; the TBS limit reads as 8. Check the TBS post."
            && Rules.ChamberWarning(new Settings { Chambers = 8, Cave = true }) == null && Rules.ChamberWarning(new Settings()) == null && Rules.ChamberWarning(new Settings { Chambers = 5 }) != null, "");
        Check("plan.defaults", new Settings().Chambers == 0 && !new Settings().Cave && !new Settings().Booster, "");
        // The weak column of the lines list says "project" from the same judgement.
        var drakes = PlanDrakes();
        Check("plan.weak.fresh", LinesForm.Weak(drakes.Dinos[2], drakes) == "weak: weight" && LinesForm.Weak(mixed.Dinos[1], mixed) == "project, weak: melee" && Plan.RowOf(drakes.Dinos[0], drakes, withoutCg) == null,
            LinesForm.Weak(drakes.Dinos[2], drakes) + " / " + LinesForm.Weak(mixed.Dinos[1], mixed));
    }

    static void WelcomeTests(string folder)
    {
        // The data folder from before the app was called Helix is copied once and left where it was.
        string old = Path.Combine(folder, "old"), now = Path.Combine(folder, "new");
        Directory.CreateDirectory(Path.Combine(old, "pictures"));
        File.WriteAllText(Path.Combine(old, "library.json"), "{}");
        File.WriteAllText(Path.Combine(old, "pictures", "a.png"), "x");
        Check("welcome.adopt", Program.AdoptFolder(old, now) == now && File.ReadAllText(Path.Combine(now, "library.json")) == "{}" && File.Exists(Path.Combine(now, "pictures", "a.png"))
            && File.Exists(Path.Combine(old, "library.json")) && File.Exists(Path.Combine(old, "pictures", "a.png")) && !Directory.Exists(now + ".copying"), "");
        File.WriteAllText(Path.Combine(old, "library.json"), "changed");
        Check("welcome.adopt.once", Program.AdoptFolder(old, now) == now && File.ReadAllText(Path.Combine(now, "library.json")) == "{}", "");
        string none = Path.Combine(folder, "none");
        Check("welcome.adopt.none", Program.AdoptFolder(Path.Combine(folder, "missing"), none) == none && !Directory.Exists(none), "");
        Check("welcome.folders", Program.DataFolder.EndsWith("\\Helix") && Program.OldDataFolder.EndsWith("\\TbsBreeder"), Program.DataFolder);

        // A first start gets the welcome by itself; someone who was here before is told once where it is.
        string data = Path.Combine(folder, "data");
        var first = new Store(data);
        first.Load();
        Check("welcome.fresh", first.Fresh && !first.Library.Settings.Welcomed && TrayApp.Hello(first) == null && !first.Library.Settings.Welcomed, "");
        first.AddScan(ScanOf(5), "male");
        var store = new Store(data);
        store.Load();
        string hello = TrayApp.Hello(store);
        Check("welcome.before", !store.Fresh && hello == "TBS Breeder is now called Helix. Same app, same lines. Getting started is in this icon's menu." && store.Library.Settings.Welcomed
            && TrayApp.Hello(store) == null && Loaded(data).Library.Settings.Welcomed, hello);

        // The pages name his own keys, and say what the app does to the game.
        var settings = new Settings { Hotkey = "Ctrl+Alt+E", SaveHotkey = "Ctrl+Alt+F" };
        var pages = Welcome.Pages(settings);
        string all = string.Join(" ", pages.ConvertAll(p => p.Title + " " + string.Join(" ", p.Lines)));
        Check("welcome.pages", pages.Count == 5 && Array.IndexOf(pages[0].Lines, Welcome.Safety) >= 0 && Array.IndexOf(pages[0].Lines, Welcome.OnTbs) >= 0 && all.Contains("Press Ctrl+Alt+E.") && all.Contains("Press Ctrl+Alt+F ") && !all.Contains("Ctrl+Alt+B")
            && all.Contains("for " + CardForm.OpenSeconds + " seconds") && pages.TrueForAll(p => p.Lines.Length >= 2 && p.Title.Length > 3), all);
        Check("welcome.safety", Welcome.Safety.Contains("never reads the game's memory") && Welcome.Safety.Contains("never draws inside the game") && Welcome.Safety.Contains("never presses a key"), "");
        var unwanted = new List<string>(PrivateWords) { "ROCKDRAKE", "YUTY" };      // the sample dinos are no example
        foreach (string word in unwanted)
            Check("welcome.private", all.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0, word);

        // The examples are drawn from the rules, not written by hand.
        foreach (var cg in new[] { withCg, withoutCg })
        {
            CardText card = Welcome.ExampleCard(cg, false), gaps = Welcome.ExampleCard(cg, true);
            Check("welcome.card", card.Headline == "NEW MALE" && gaps.Headline == "BREED HER: CARRIES A BEST" && card.Help == cg.SaveHotkey + " save"
                && Array.Exists(gaps.Cells, c => c.Kind == CellKind.Above && c.Text.Contains("+M")) && Array.Exists(gaps.Cells, c => c.Kind == CellKind.Below) && Array.Exists(gaps.Cells, c => c.Kind == CellKind.Off), card.Headline + " / " + gaps.Headline);
            var chamber = Welcome.ExampleChamber(cg);
            Check("welcome.chamber", chamber.Male.Level == 406 && Moves(chamber) == "398:Keep,391:Project|" && chamber.Stage == 1, Moves(chamber));
        }

        // The window: every page, and where he plays is kept.
        string went = null;
        using (var form = new WelcomeForm(store, delegate(string name) { went = name; }))
        {
            Check("welcome.window", form.Handle != IntPtr.Zero && !form.Visible && Form.ActiveForm == null && form.Page == 0 && form.Words.Contains(Welcome.OnTbs) && form.FormBorderStyle == FormBorderStyle.None, form.Words);
            for (int i = 1; i < pages.Count; i++)
            {
                form.Turn(i);
                Check("welcome.window.page", form.Page == i && form.Words.StartsWith(Welcome.Pages(store.Library.Settings)[i].Title), i.ToString());
            }
            Check("welcome.window.chamber", FindControl<ChamberCard>(form, c => true) == null && FindControl<Button>(form, b => b.Text == "Open Guide") != null, "");
            form.Turn(3);
            Check("welcome.window.chamber.shown", FindControl<ChamberCard>(form, c => true) != null, "");
            form.Turn(99);
            Check("welcome.window.last", form.Page == pages.Count - 1 && FindControl<Button>(form, b => b.Text == "Done") != null, form.Page.ToString());
            form.Turn(-5);
            Check("welcome.window.first", form.Page == 0 && FindControl<Button>(form, b => b.Text == "Next") != null, form.Page.ToString());
            using (var picture = new Bitmap(form.Width, form.Height)) form.DrawToBitmap(picture, new Rectangle(0, 0, form.Width, form.Height));
        }
        // It is for TBS and says so; there is no switch for other servers.
        Check("welcome.tbs", Welcome.OnTbs.Contains("built for TBS") && Welcome.OnTbs.Contains("without the TBS mod") && !all.Contains("Where do you play") && typeof(Settings).GetField("Official") == null, Welcome.OnTbs);

        // The guide opens with the same words, with his keys in them.
        var topic = Guide.Topics(settings)[0];
        Check("welcome.guide", topic.Title == "Getting started" && topic.Body.Contains(Welcome.Safety) && topic.Body.Contains("Press Ctrl+Alt+E.") && topic.Body.Contains("press Ctrl+Alt+F while it is up")
            && topic.Body.Contains(Welcome.OnTbs), topic.Body.Substring(0, 200));
    }

    static void PlanWindowTests(string folder)
    {
        var store = Loaded(folder);
        using (var empty = new ChambersForm(store))
            Check("plan.window.empty", empty.Handle != IntPtr.Zero && !empty.Visible && FindControl<Label>(empty, l => l.Text == "No lines yet.") != null && FindControl<ChamberCard>(empty, c => true) == null, "");
        foreach (int n in new[] { 5, 7, 6 }) store.AddScan(ScanOf(n), n == 5 ? "male" : "female");
        store.Library.Lines[0].Matters = Matter(0, 1, 2, 3);
        store.Save();
        var line = store.Library.Lines[0];
        using (var form = new ChambersForm(store))
        {
            var card = FindControl<ChamberCard>(form, c => true);
            Check("plan.window.card", card != null && card.Width > 300 && card.Height > 100 && FindControl<Label>(form, l => l.Text == Plan.Order) != null
                && FindControl<Label>(form, l => l.Text == "ROCK DRAKE: take ROCKDRAKE 345 out. ROCKDRAKE 366 already has everything she has.") != null && Form.ActiveForm == null, card == null ? "no card" : card.Width + " x " + card.Height);
            using (var picture = new Bitmap(card.Width, card.Height)) card.DrawToBitmap(picture, new Rectangle(0, 0, card.Width, card.Height));
            var todo = Plan.ToDos(Plan.For(store.Library)).Find(t => t.Place == Place.TakeOut);
            Check("plan.window.ask", ChambersForm.Ask(todo, line) == "Take ROCKDRAKE 345 off the ROCK DRAKE line? The dino itself goes to the community fridge.", ChambersForm.Ask(todo, line));
            ChambersForm.Apply(store, todo);
            Check("plan.window.applied", line.Dinos.Count == 2 && !line.Dinos.Exists(d => d.Level == 345) && Loaded(folder).Library.Lines[0].Dinos.Count == 2
                && FindControl<Label>(form, l => l.Text.Contains("ROCKDRAKE 345")) == null, line.Dinos.Count.ToString());
        }
        // With /cg the 366 is put in the male slot and the 369 leaves the line.
        store.Library.Settings.CanChangeGender = true;
        var swap = Plan.ToDos(Plan.For(store.Library)).Find(t => t.Place == Place.ToMaleSlot);
        Check("plan.window.ask.male", swap != null && ChambersForm.Ask(swap, line) == "Put ROCKDRAKE 366 in the male slot of the ROCK DRAKE line? ROCKDRAKE 369 leaves the line.", swap == null ? "none" : ChambersForm.Ask(swap, line));
        ChambersForm.Apply(store, swap);
        Check("plan.window.applied.male", line.Dinos.Count == 1 && Rules.Male(line).Level == 366, line.Dinos.Count.ToString());
        // The count, the cave and the booster are kept.
        store.Library.Settings.Chambers = 9;
        store.Library.Settings.Cave = true;
        store.Save();
        var again = Loaded(folder).Library.Settings;
        Check("plan.window.setup", again.Chambers == 9 && again.Cave && !again.Booster, again.Chambers.ToString());
        using (var form = new ChambersForm(store))
            Check("plan.window.warning", FindControl<Label>(form, l => l.Text == "You have 9 Tier 1 chambers; the TBS limit reads as 8. Check the TBS post.") != null, "");
    }

    static void SettingsTests(string folder)
    {
        var store = Loaded(folder);
        Check("settings.defaults", store.Library.Settings.Hotkey == "Ctrl+Alt+B" && store.Library.Settings.SaveHotkey == "Ctrl+Alt+S", "");
        string asked = null;
        Func<string, string, string> free = delegate(string scan, string save) { asked = scan + " " + save; return null; };
        Func<string, string, bool> stored = delegate(string scan, string save)
        {
            var s = Loaded(folder).Library.Settings;
            return s.Hotkey == scan && s.SaveHotkey == save && store.Library.Settings.Hotkey == scan && store.Library.Settings.SaveHotkey == save;
        };
        string said = SettingsForm.SetKeys(store, "ctrl+shift+f9", "alt + k", free);
        Check("settings.hotkey", said == null && asked == "Ctrl+Shift+F9 Alt+K" && stored("Ctrl+Shift+F9", "Alt+K"), said);
        asked = null;
        foreach (string bad in new[] { "B", "F2", "F3", "F4" })
        {
            said = SettingsForm.SetKeys(store, bad, "Alt+K", free);
            Check("settings.hotkey.bare", said != null && said.StartsWith("The scan key needs Ctrl or Alt"), said);
            said = SettingsForm.SetKeys(store, "Ctrl+Shift+F9", bad, free);
            Check("settings.savekey.bare", said != null && said.StartsWith("The save key needs Ctrl or Alt"), said);
        }
        said = SettingsForm.SetKeys(store, "Alt+Ctrl+S", "ctrl+alt+s", free);
        Check("settings.hotkey.equal", said == "The scan key and the save key can't be the same.", said);
        Check("settings.hotkey.kept", asked == null && stored("Ctrl+Shift+F9", "Alt+K"), asked);
        said = SettingsForm.SetKeys(store, "Ctrl+Alt+K", "Ctrl+Alt+L", delegate(string scan, string save) { return save; });
        Check("settings.hotkey.taken", said == "Ctrl+Alt+L is taken by another program." && stored("Ctrl+Shift+F9", "Alt+K"), said);

        // A data file from before there was a save key.
        string file = Path.Combine(folder, "library.json"), json = File.ReadAllText(file);
        File.WriteAllText(file, json.Replace(",\"SaveHotkey\":\"Alt+K\"", ""));
        var old = Loaded(folder);
        Check("settings.oldfile", !File.ReadAllText(file).Contains("SaveHotkey") && old.LoadNote == null && old.Library.Settings.SaveHotkey == "Ctrl+Alt+S" && old.Library.Settings.Hotkey == "Ctrl+Shift+F9", old.LoadNote);
        File.WriteAllText(file, json);

        // The real switch, on keys no keyboard here can type: all or nothing, and the two can trade places.
        const string a = "Ctrl+Alt+Shift+F22", b = "Ctrl+Alt+Shift+F23", other = "Ctrl+Alt+Shift+F24";
        Func<string, bool> held = delegate(string combo) { using (var k = new Hotkey(combo)) return !k.Registered; };
        using (var keys = new ScanKey())
        {
            Check("settings.switch", keys.Use(a, b) == null && held(a) && !held(b), "");
            Check("settings.switch.trade", keys.Use(b, a) == null && held(b) && !held(a), "");
            using (new Hotkey(other))
            {
                Check("settings.switch.savetaken", keys.Use(a, other) == other && held(b) && !held(a), "");
                Check("settings.switch.scantaken", keys.Use(other, a) == other && held(b), "");
            }
        }
        Check("settings.switch.released", !held(a) && !held(b) && !held(other), "");

        Check("settings.keys", Hotkey.FromKeys(Keys.Control | Keys.Shift | Keys.F9) == "Ctrl+Shift+F9" && Hotkey.FromKeys(Keys.Alt | Keys.D7) == "Alt+7" && Hotkey.FromKeys(Keys.Control | Keys.PageUp) == "Ctrl+PageUp"
            && Hotkey.FromKeys(Keys.B) == null && Hotkey.FromKeys(Keys.Control | Keys.ControlKey) == null && Hotkey.FromKeys(Keys.Alt | Keys.Menu) == null && Hotkey.FromKeys(Keys.Control | Keys.Oemplus) == null
            && Hotkey.FromKeys(Keys.Control | Keys.NumPad0) == null && Hotkey.FromKeys(Keys.Control | Keys.NumPad1) == null && Hotkey.FromKeys(Keys.Control | Keys.Alt | Keys.Multiply) == null && Hotkey.FromKeys(Keys.Control | Keys.Divide) == null, "");
        using (var form = new SettingsForm(store, free))
        {
            Check("settings.window", form.Handle != IntPtr.Zero && !form.Visible && Form.ActiveForm == null && FindControl<Label>(form, l => l.Text.Contains(folder)) != null, "");
            FindControl<CheckBox>(form, c => c.Text.Contains("/cg")).Checked = true;
            Check("settings.cg", Loaded(folder).Library.Settings.CanChangeGender, "");
        }
    }

    static void FailedReadTests(string folder)
    {
        var store = Loaded(folder);
        string debug = Path.Combine(folder, "debug"), png = Path.Combine(debug, "last-failed.png"), txt = Path.Combine(debug, "last-failed.txt");
        var good = ScanOf(5);
        var failed = new Scan { Problem = "No pod panel found." };
        using (var small = new Bitmap(64, 48))
        using (var large = new Bitmap(100, 80))
        {
            store.KeepFailedRead(small, good);
            store.Library.Settings.KeepFailedCapture = false;
            store.KeepFailedRead(small, failed);
            Check("failed.off", !Directory.Exists(debug), "");
            store.Library.Settings.KeepFailedCapture = true;
            store.KeepFailedRead(small, failed);
            string said = File.ReadAllText(txt);
            Check("failed.kept", Directory.GetFiles(debug).Length == 2 && File.Exists(png) && said.Contains("Time: 20") && said.Contains("Screen: 64 x 48") && said.Contains("Problem: No pod panel found."), said);
            store.KeepFailedRead(large, new Scan { Problem = "Couldn't read the sex." });
            said = File.ReadAllText(txt);
            using (var kept = Capture.FromFile(png))
                Check("failed.overwritten", Directory.GetFiles(debug).Length == 2 && kept.Width == 100 && said.Contains("100 x 80") && said.Contains("Couldn't read the sex.") && !said.Contains("No pod"), said);
            store.KeepFailedRead(small, good);
            Check("failed.goodread", File.ReadAllText(txt) == said && Directory.GetFiles(debug).Length == 2, "");
        }
        Check("failed.nodino", store.Library.Lines.Count == 0 && !File.Exists(Path.Combine(folder, "library.json")), "");

        store.Library.Settings.KeepFailedCapture = false;
        store.Save();
        string file = Path.Combine(folder, "library.json"), json = File.ReadAllText(file);
        Check("failed.setting", !Loaded(folder).Library.Settings.KeepFailedCapture, "");
        File.WriteAllText(file, json.Replace(",\"KeepFailedCapture\":false", ""));
        Check("failed.oldfile", !File.ReadAllText(file).Contains("KeepFailed") && Loaded(folder).Library.Settings.KeepFailedCapture, "");
    }

    // A sample on a dark 2560 x 1440 screen with its corner at (1370, 410).
    static Bitmap OnCanvas(string file, float scale)
    {
        using (var a = Sample(file))
        {
            var screen = new Bitmap(2560, 1440);
            using (var g = Graphics.FromImage(screen))
            {
                g.Clear(Color.FromArgb(12, 16, 22));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(a, new Rectangle(1370, 410, (int)(a.Width * scale), (int)(a.Height * scale)));
            }
            return screen;
        }
    }

    static Bitmap AsJpeg(Bitmap b, int quality)
    {
        var file = new MemoryStream();      // the bitmap reads from it as long as it lives
        var settings = new EncoderParameters(1);
        settings.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
        b.Save(file, Array.Find(ImageCodecInfo.GetImageEncoders(), c => c.MimeType == "image/jpeg"), settings);
        return new Bitmap(file);
    }

    static Bitmap SideBySide(string left, string right)
    {
        using (var a = Sample(left))
        using (var b = Sample(right))
        {
            var both = new Bitmap(a.Width + b.Width, Math.Max(a.Height, b.Height));
            using (var g = Graphics.FromImage(both))
            {
                g.DrawImage(a, new Rectangle(0, 0, a.Width, a.Height));
                g.DrawImage(b, new Rectangle(a.Width, 0, b.Width, b.Height));
            }
            return both;
        }
    }
}
