using System;
using System.Collections.Generic;
using System.Linq;

public enum VerdictKind { StartsLine, NewMale, NewMaleByCg, NewTopFemale, AddToFemales, YourMale, YourMaleForNow, SpareMale, BreedHer, ProjectMale, Cull }

public class Verdict
{
    public VerdictKind Kind;
    public string Headline;
    public string Reason;
}

/// <summary>What a dino is worth to a line. Advice only: nothing here changes the line.</summary>
public static class Rules
{
    public static readonly string[] StatNames = { "health", "stamina", "weight", "melee", "oxygen", "food" };

    /// <summary>The chance a baby takes the better parent's value in a stat where the parents differ.</summary>
    public const double HigherValueChance = 0.55;

    /// <summary>What to do with the scanned dino, in plain words for its sex. A female who goes to the females
    /// and beats one of them is swapped in for her.</summary>
    public static string Instruction(Verdict verdict, Scan scan, Line line, Settings settings)
    {
        bool female = scan.Sex == "F";
        switch (verdict.Kind)
        {
            case VerdictKind.BreedHer: return "Add her to the females until a baby has both, then pull her.";
            case VerdictKind.ProjectMale:
                return settings.CanChangeGender ? "/cg him and add him to the females until a baby has both."
                    : "He can't breed with your male. Pair him with your best female in a second chamber, or fridge him.";
            case VerdictKind.SpareMale: return "Not needed in the line. Community fridge.";
            case VerdictKind.Cull: return (female ? "Don't add her." : "Don't use him.") + " Community fridge.";
        }
        if (!female) return "Put him in the male slot.";
        string text = verdict.Kind == VerdictKind.NewMaleByCg ? "/cg her and put her in the male slot." : "Add her to the females.";
        var weak = SwapOut(scan, line, settings);
        return weak == null ? text : text + " Swap her in for " + weak.Name + " " + weak.Level + " ("
            + string.Join(", ", Below(weak.Stats, scan.Stats, line.Matters).Select((i, n) =>
                StatNames[i] + " " + weak.Stats[i].Value + " against " + (n == 0 ? "her " : "") + scan.Stats[i].Value)) + ").";
    }

    /// <summary>Compares a scan with the line's standard over the stats that matter. The line may be null.</summary>
    public static Verdict Judge(Scan scan, Line line, Settings settings)
    {
        if (line == null || line.Dinos.Count == 0)
            return Say(VerdictKind.StartsLine, "STARTS THE LINE", "First " + scan.Species + ". Pick the stats that matter for this line.");
        bool female = scan.Sex == "F", openSlot = Male(line) == null;
        var standard = Standard(line);
        if (standard == null)
            return female ? Say(VerdictKind.StartsLine, "STARTS THE LINE", "This line has no male and no females right now.")
                : Say(VerdictKind.YourMale, "YOUR MALE", "Your line has no male right now.");

        string whose = openSlot ? "your best female" : "your male";
        var above = Below(standard.Stats, scan.Stats, line.Matters);
        var below = Below(scan.Stats, standard.Stats, line.Matters);
        string beats = (female ? "Her " : "His ") + string.Join(", ", above.Select((i, n) =>
            StatNames[i] + " " + scan.Stats[i].Value + " beats " + (n == 0 ? whose + "'s " : "") + standard.Stats[i].Value));
        string matches = !line.Matters.Contains(true) ? "No stat is ticked for this line."
            : "Matches " + whose + ": " + string.Join(", ", Where(line.Matters, i => true).Select(i => StatNames[i] + " " + scan.Stats[i].Value)) + ".";
        var covers = line.Dinos.Where(d => Beats(d.Stats, scan.Stats, line.Matters)).OrderByDescending(d => d.Level).ToList();

        // The slot is open: a male goes in whatever his stats, unless a better male is already in the line.
        if (openSlot && !female)
        {
            if (below.Count == 0) return Say(VerdictKind.YourMale, "YOUR MALE", above.Count == 0 ? matches : beats + ".");
            var better = covers.Find(d => d.Sex == "M");
            if (better != null) return Covered(better, false);
            return Say(VerdictKind.YourMaleForNow, "YOUR MALE FOR NOW", "Your line has no male yet, but your best female's " + string.Join(", ", below.Select((i, n) =>
                StatNames[i] + " " + standard.Stats[i].Value + " beats " + (n == 0 ? "his " : "") + scan.Stats[i].Value)) + ".");
        }

        if (above.Count == 0 && below.Count == 0)
            return female ? Say(VerdictKind.AddToFemales, "ADD TO FEMALES", matches) : Say(VerdictKind.SpareMale, "SPARE MALE", matches);
        if (above.Count == 0) return Say(VerdictKind.Cull, "CULL", "Nothing here beats " + whose + ".");
        if (below.Count == 0)
        {
            if (!female) return Say(VerdictKind.NewMale, "NEW MALE", beats + ". Replace your male with him.");
            if (settings.CanChangeGender) return Say(VerdictKind.NewMaleByCg, "NEW MALE (/cg her and put her in the male slot)", beats + ".");
            return Say(VerdictKind.NewTopFemale, "NEW TOP FEMALE", beats + ". Breed her with " + (openSlot ? "a" : "your") + " male for a son with these stats.");
        }
        if (covers.Count > 0) return Covered(covers[0], female);
        return Say(female ? VerdictKind.BreedHer : VerdictKind.ProjectMale, (female ? "BREED HER" : "PROJECT MALE") + ": CARRIES A BEST", beats + ", but " + string.Join(", ", below.Select(i =>
            StatNames[i] + " " + scan.Stats[i].Value + " is below " + standard.Stats[i].Value)) + ".");
    }

    static Verdict Covered(Dino by, bool female)
    {
        return Say(VerdictKind.Cull, "CULL", by.Name + " " + by.Level + " already has everything " + (female ? "she" : "he") + " has.");
    }

    /// <summary>The breeding female to take out when the scanned one joins the females: of those she beats,
    /// the one with the lowest odds with the male, then the lowest level. Null when she beats none or does
    /// not belong among the females. Advice only.</summary>
    public static Dino SwapOut(Scan scan, Line line, Settings settings)
    {
        if (line == null || scan.Sex != "F") return null;
        var kind = Judge(scan, line, settings).Kind;
        if (kind != VerdictKind.AddToFemales && kind != VerdictKind.NewTopFemale && kind != VerdictKind.NewMaleByCg) return null;
        var male = Male(line);
        return Females(line).Where(f => Beats(scan.Stats, f.Stats, line.Matters))
            .OrderBy(f => male == null ? 0 : PairOdds(male, f, line.Matters, false)).ThenBy(f => f.Level).FirstOrDefault();
    }

    /// <summary>The dino in the line's male slot, or null when it is empty.</summary>
    public static Dino Male(Line line) { return line.Dinos.Find(d => d.Role == Role.Male); }

    /// <summary>The line's breeding females.</summary>
    public static List<Dino> Females(Line line) { return line.Dinos.FindAll(d => d.Role == Role.Female); }

    /// <summary>What a scan has to beat: the male, or while his slot is empty the best breeding female (one
    /// no other beats; of several the highest level). Null when the line has neither.</summary>
    public static Dino Standard(Line line)
    {
        var females = Females(line);
        return Male(line) ?? females.Where(f => !females.Exists(o => Beats(o.Stats, f.Stats, line.Matters))).OrderByDescending(f => f.Level).FirstOrDefault();
    }

    /// <summary>Whether a role can be given to a dino: the other sex stands in the male slot or among the
    /// females only when he has /cg.</summary>
    public static bool CanBe(Dino dino, string role, Settings settings)
    {
        return settings.CanChangeGender || role == Role.Combine || dino.Sex == (role == Role.Male ? "M" : "F");
    }

    /// <summary>Whether a dino has a place only the other sex can breed in.</summary>
    public static bool NeedsCg(Dino dino) { return dino.Role == Role.Male && dino.Sex == "F" || dino.Role == Role.Female && dino.Sex == "M"; }

    /// <summary>The stats that matter in which a is below b.</summary>
    public static List<int> Below(StatPoints[] a, StatPoints[] b, bool[] matters) { return Where(matters, i => a[i].Value < b[i].Value); }

    /// <summary>At or above in every stat that matters, and above in one.</summary>
    public static bool Beats(StatPoints[] a, StatPoints[] b, bool[] matters)
    {
        return Below(a, b, matters).Count == 0 && Below(b, a, matters).Count > 0;
    }

    /// <summary>The saved dino with the scan's species, sex, level and all 18 numbers, or null.
    /// The name is left out: a compressed picture can misread it while every number is right.
    /// One in a place for the other sex is also found after /cg.</summary>
    public static Dino FindSame(Scan scan, Line line)
    {
        if (line == null) return null;
        return line.Dinos.Find(d => d.Species == scan.Species && (d.Sex == scan.Sex || NeedsCg(d)) && d.Level == scan.Level
            && Enumerable.Range(0, 6).All(i => d.Stats[i].W == scan.Stats[i].W && d.Stats[i].T == scan.Stats[i].T && d.Stats[i].M == scan.Stats[i].M));
    }

    /// <summary>The chance (0 to 1) that a baby gets the higher parent's value in every stat that matters,
    /// and is a male when it must be.</summary>
    public static double PairOdds(Dino a, Dino b, bool[] matters, bool needMale)
    {
        double odds = needMale ? 0.5 : 1;
        foreach (int i in Where(matters, i => a.Stats[i].Value != b.Stats[i].Value)) odds *= HigherValueChance;
        return odds;
    }

    /// <summary>The breeding female to pair the male with, or null when there is no pair. One that is above him
    /// in a stat that matters goes first: a copy of him has better odds, but only of the same dino again.
    /// Then the odds, then the level. Without /cg the baby must be a male to take his place.</summary>
    public static Dino BestMate(Line line, Settings settings, out double odds)
    {
        odds = 0;
        var male = Male(line);
        if (male == null) return null;
        bool cg = settings.CanChangeGender;
        var best = Females(line)
            .OrderByDescending(d => Below(male.Stats, d.Stats, line.Matters).Count > 0)
            .ThenByDescending(d => PairOdds(male, d, line.Matters, !cg))
            .ThenByDescending(d => d.Level).FirstOrDefault();
        if (best != null) odds = PairOdds(male, best, line.Matters, !cg);
        return best;
    }

    /// <summary>The highest value of each of the six stats in the line; 0 when it is empty.</summary>
    public static int[] Best(Line line)
    {
        return Enumerable.Range(0, 6).Select(i => line.Dinos.Select(d => d.Stats[i].Value).DefaultIfEmpty(0).Max()).ToArray();
    }

    /// <summary>A sentence when the map holds more Tier 1 chambers than TBS allows, else null.</summary>
    public static string ChamberWarning(Library lib, string map)
    {
        int count = lib.Chambers.Count(c => c.Kind == "T1" && c.Map == map);
        var flags = lib.Maps.Find(m => m.Map == map) ?? new MapFlags();
        int limit = ChamberLimit(flags.Cave, flags.Booster);
        if (count <= limit) return null;
        return map + " has " + count + " Tier 1 chambers; the TBS limit reads as " + limit + ". Check the TBS post.";
    }

    /// <summary>How many Tier 1 chambers TBS allows a tribe on one map: 4, 8 in a cave, 16 with a Booster.</summary>
    public static int ChamberLimit(bool cave, bool booster) { return booster ? 16 : cave ? 8 : 4; }

    /// <summary>A sentence when the count he gave is over that limit, else null.</summary>
    public static string ChamberWarning(Settings settings)
    {
        int limit = ChamberLimit(settings.Cave, settings.Booster);
        if (settings.Chambers <= limit) return null;
        return "You have " + settings.Chambers + " Tier 1 chambers; the TBS limit reads as " + limit + ". Check the TBS post.";
    }

    /// <summary>The dino with this id in any line, or null.</summary>
    public static Dino FindDino(Library library, string id)
    {
        return id == null ? null : library.Lines.SelectMany(l => l.Dinos).FirstOrDefault(d => d.Id == id);
    }

    // The stats that matter for which the test holds.
    static List<int> Where(bool[] matters, Func<int, bool> test)
    {
        return Enumerable.Range(0, 6).Where(i => matters[i] && test(i)).ToList();
    }

    static Verdict Say(VerdictKind kind, string headline, string reason)
    {
        return new Verdict { Kind = kind, Headline = headline, Reason = reason };
    }
}
