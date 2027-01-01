using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>What a dino's place in its chamber is.</summary>
public enum Place
{
    /// <summary>Matches the male: stays.</summary>
    Keep,
    /// <summary>Below the male only by his mutation points: stays.</summary>
    Clean,
    /// <summary>Beats the male: stays, a son of hers replaces him.</summary>
    Better,
    /// <summary>Carries a best the male lacks and is below him elsewhere: in until a baby has both.</summary>
    Project,
    /// <summary>Below the male and nothing else has her covered: stays until a better female comes.</summary>
    Weak,
    /// <summary>Another dino of the line has everything this one has, or it adds nothing: out.</summary>
    TakeOut,
    /// <summary>Belongs in the male slot.</summary>
    ToMaleSlot,
    /// <summary>One of the dinos to combine that belongs among the females.</summary>
    ToFemales,
    /// <summary>The female paired with a project male in a second chamber.</summary>
    Side
}

/// <summary>One dino in a planned chamber, or kept out of it, with what to do and why.</summary>
public class PlanRow
{
    public Dino Dino;
    public Place Place;
    public string Action, Reason;
}

/// <summary>A Tier 1 chamber as it should be loaded, worked out from a line. Advice only.</summary>
public class ChamberPlan
{
    public Line Line;
    /// <summary>A second chamber of the line, for a male who carries a best and cannot breed with the male.</summary>
    public bool Side;
    public Dino Male;
    public List<PlanRow> Females = new List<PlanRow>();
    /// <summary>Dinos of the line that stay out of the chamber.</summary>
    public List<PlanRow> Out = new List<PlanRow>();
    /// <summary>What the chamber is breeding for, or why it cannot breed.</summary>
    public string Goal;
    /// <summary>Why it has its place in the order, a few words.</summary>
    public string Why;
    /// <summary>1 a better male is one baby away, 2 copies, 3 a second chamber, 4 cannot breed.</summary>
    public int Stage;
    public double Odds;
    /// <summary>Among the chambers he has. Number is its place, from 1.</summary>
    public bool HasChamber;
    public int Number;

    public bool Breeds { get { return Stage < 4; } }
    public string Title { get { return Line.Species + (Side ? ": second chamber" : ""); } }
}

/// <summary>Something to go and do in the game. Button is null when the app has nothing to change after it.</summary>
public class ToDo
{
    public string Text, Button;
    public Line Line;
    public Dino Dino;
    public Place Place;
}

/// <summary>His chambers, worked out from his lines: who goes in each, which lines get one first, and what to
/// move. It judges a saved dino the way a scan is judged (Rules.Judge), against its line without it.</summary>
public static class Plan
{
    public const string Order = "The order: a line that is one baby from a better male goes first (best odds first), then lines "
        + "breeding copies (most females first), then second chambers. A line that cannot breed yet gets none.";

    /// <summary>Every chamber the lines call for, in that order, with the ones he has room for marked.</summary>
    public static List<ChamberPlan> For(Library library)
    {
        var all = new List<ChamberPlan>();
        foreach (var line in library.Lines)
            if (line.Dinos.Count > 0) all.AddRange(Of(line, library.Settings));
        var ranked = all.OrderBy(p => p.Stage).ThenByDescending(p => p.Stage == 1 ? p.Odds : 0).ThenByDescending(p => p.Females.Count)
            .ThenBy(p => p.Line.Species, StringComparer.Ordinal).ToList();
        int have = library.Settings.Chambers, placed = 0;
        foreach (var plan in ranked)
            if (plan.Breeds && (have <= 0 || placed < have))
            {
                plan.HasChamber = true;
                plan.Number = ++placed;
            }
        return ranked;
    }

    /// <summary>How a saved dino stands in its line right now, or null for the male and when there is none.</summary>
    public static PlanRow RowOf(Dino dino, Line line, Settings settings)
    {
        foreach (var plan in Of(line, settings))
            foreach (var row in plan.Females.Concat(plan.Out))
                if (row.Dino == dino && row.Place != Place.Side) return row;
        return null;
    }

    static List<ChamberPlan> Of(Line line, Settings settings)
    {
        var main = new ChamberPlan { Line = line, Male = Rules.Male(line) };
        var plans = new List<ChamberPlan> { main };
        var male = main.Male;
        bool cg = settings.CanChangeGender;
        var females = Rules.Females(line).OrderByDescending(d => d.Level).ToList();
        if (male == null)
        {
            foreach (var d in females) main.Females.Add(Row(d, Place.Keep, "keep", ""));
            main.Stage = 4;
            main.Why = "no male";
            main.Goal = "No male yet. Scan a male, or put one in the male slot in the Lines window.";
            return plans;
        }

        foreach (var d in females)
        {
            var verdict = Rules.Judge(AsScan(d, "F"), Without(line, d), settings);
            bool above = Rules.Below(male.Stats, d.Stats, line.Matters).Count > 0;
            var below = Rules.Below(d.Stats, male.Stats, line.Matters);
            var cover = line.Dinos.Where(o => o != d && o != male && Rules.Beats(o.Stats, d.Stats, line.Matters)).OrderByDescending(o => o.Level).FirstOrDefault();
            if (verdict.Kind == VerdictKind.AddToFemales) main.Females.Add(Row(d, Place.Keep, "keep", verdict.Reason));
            else if (verdict.Kind == VerdictKind.NewTopFemale) main.Females.Add(Row(d, Place.Better, "keep in", verdict.Reason));
            else if (verdict.Kind == VerdictKind.NewMaleByCg) main.Females.Add(Row(d, Place.ToMaleSlot, "/cg her and put her in the male slot", verdict.Reason));
            else if (verdict.Kind == VerdictKind.BreedHer) main.Females.Add(Row(d, Place.Project, "in until a baby has both, then pull her", verdict.Reason));
            else if (above || cover != null)
                main.Out.Add(Row(d, Place.TakeOut, "take out", above ? verdict.Reason : cover.Name + " " + cover.Level + " already has everything she has."));
            else if (below.TrueForAll(i => d.Stats[i].Value >= male.Stats[i].W))
                main.Females.Add(Row(d, Place.Clean, "keep", "A clean female: below him only by his mutations (" + Names(below) + ")."));
            else main.Females.Add(Row(d, Place.Weak, "keep for now", "Below him in " + Names(below) + ". Swap her for a daughter that matches him."));
        }

        var projectMales = new List<PlanRow>();
        foreach (var d in line.Dinos.Where(d => d.Role == Role.Combine).OrderByDescending(d => d.Level))
        {
            var verdict = Rules.Judge(AsScan(d, d.Sex), Without(line, d), settings);
            switch (verdict.Kind)
            {
                case VerdictKind.NewMale: main.Females.Add(Row(d, Place.ToMaleSlot, "put him in the male slot", verdict.Reason)); break;
                case VerdictKind.NewMaleByCg: main.Females.Add(Row(d, Place.ToMaleSlot, "/cg her and put her in the male slot", verdict.Reason)); break;
                case VerdictKind.NewTopFemale:
                case VerdictKind.AddToFemales: main.Females.Add(Row(d, Place.ToFemales, "add her to the females", verdict.Reason)); break;
                case VerdictKind.BreedHer: main.Females.Add(Row(d, Place.ToFemales, "add her to the females until a baby has both, then pull her", verdict.Reason)); break;
                case VerdictKind.ProjectMale:
                    if (cg) main.Females.Add(Row(d, Place.ToFemales, "/cg him and add him to the females until a baby has both", verdict.Reason));
                    else projectMales.Add(Row(d, Place.Side, "", verdict.Reason));
                    break;
                case VerdictKind.SpareMale: main.Out.Add(Row(d, Place.TakeOut, "take out", "A copy of your male: the line does not need him.")); break;
                default: main.Out.Add(Row(d, Place.TakeOut, "take out", verdict.Reason)); break;
            }
        }

        // What the main chamber is for.
        var carriers = main.Females.Where(r => r.Place == Place.Better || r.Place == Place.Project || r.Place == Place.ToMaleSlot || r.Place == Place.ToFemales).ToList();
        string name = male.Name + " " + male.Level;
        var ready = carriers.Find(r => r.Place == Place.ToMaleSlot);
        if (main.Females.Count == 0)
        {
            main.Stage = 4;
            main.Why = "no females";
            main.Goal = "No females yet. Scan females, or raise a daughter of " + name + ".";
        }
        else if (ready != null)
        {
            main.Stage = 1;
            main.Odds = 1;
            main.Why = "a better male is ready";
            main.Goal = ready.Dino.Name + " " + ready.Dino.Level + " is better than your male: " + ready.Action + ".";
        }
        else if (carriers.Count > 0)
        {
            var mate = carriers.OrderByDescending(r => Rules.PairOdds(male, r.Dino, line.Matters, !cg)).ThenByDescending(r => r.Dino.Level).First().Dino;
            main.Stage = 1;
            main.Odds = Rules.PairOdds(male, mate, line.Matters, !cg);
            main.Why = "one baby from a better male, " + Percent(main.Odds) + " a baby";
            main.Goal = "Best pairing: " + name + " x " + mate.Name + " " + mate.Level + " \u00b7 " + Percent(main.Odds) + (cg ? " for a baby" : " for a male baby") + " with every best";
        }
        else
        {
            int count = main.Females.Count;
            main.Stage = 2;
            main.Why = count + (count == 1 ? " female" : " females") + " breeding copies";
            main.Goal = main.Females.TrueForAll(r => r.Place == Place.Keep)
                ? "Every baby is a copy of " + name + " in the ticked stats. Scan each one for a mutation."
                : "Babies copy " + name + " where the female matches him. Where she is below, " + Math.Round(100 * Rules.HigherValueChance) + " in 100 take his value.";
        }

        // A male who carries a best cannot breed with the male: he gets a chamber of his own with the female
        // that gives a baby with both the best odds.
        foreach (var row in projectMales)
        {
            var he = row.Dino;
            var partner = main.Females.Where(r => r.Dino.Sex == "F").OrderByDescending(r => Rules.PairOdds(he, r.Dino, line.Matters, false)).ThenByDescending(r => r.Dino.Level).FirstOrDefault();
            if (partner == null)
            {
                main.Out.Add(Row(he, Place.TakeOut, "wait", row.Reason + " There is no female to pair him with yet."));
                continue;
            }
            var side = new ChamberPlan { Line = line, Side = true, Male = he, Stage = 3, Why = "a second chamber for a project male" };
            side.Odds = Rules.PairOdds(he, partner.Dino, line.Matters, false);
            side.Females.Add(Row(partner.Dino, Place.Side, "pair her with him here", "She leaves the main chamber while they breed."));
            side.Goal = row.Reason + " A baby of these two with both goes to the main chamber (" + Percent(side.Odds) + " a baby).";
            plans.Add(side);
        }
        return plans;
    }

    /// <summary>What to go and do, across every line, in the chambers' order.</summary>
    public static List<ToDo> ToDos(List<ChamberPlan> plans)
    {
        var list = new List<ToDo>();
        foreach (var plan in plans)
        {
            string line = plan.Line.Species + ": ";
            if (plan.Side)
            {
                var she = plan.Females[0].Dino;
                list.Add(new ToDo { Line = plan.Line, Dino = plan.Male, Place = Place.Side, Text = line + "pair " + Who(plan.Male) + " with " + Who(she) + " in a second chamber. " + plan.Goal });
                continue;
            }
            if (!plan.Breeds) list.Add(new ToDo { Line = plan.Line, Place = Place.Keep, Text = line + plan.Goal });
            foreach (var row in plan.Females.Concat(plan.Out))
            {
                bool female = row.Dino.Sex == "F";
                if (row.Place == Place.TakeOut && row.Action == "take out")
                    list.Add(new ToDo { Line = plan.Line, Dino = row.Dino, Place = row.Place, Button = female ? "Took her out" : "Took him out", Text = line + "take " + Who(row.Dino) + " out. " + row.Reason });
                else if (row.Place == Place.ToMaleSlot || row.Place == Place.ToFemales)
                    list.Add(new ToDo { Line = plan.Line, Dino = row.Dino, Place = row.Place, Button = "Done", Text = line + Who(row.Dino) + ", " + row.Action + ". " + row.Reason });
            }
            if (plan.Breeds && !plan.HasChamber) list.Add(new ToDo { Line = plan.Line, Place = Place.Keep, Text = line + "waiting for a free chamber (" + plan.Why + ")." });
        }
        return list;
    }

    static string Who(Dino d) { return d.Name + " " + d.Level; }

    static string Names(List<int> stats) { return string.Join(", ", stats.Select(i => Rules.StatNames[i])); }

    static string Percent(double odds) { return (odds * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%"; }

    static PlanRow Row(Dino dino, Place place, string action, string reason) { return new PlanRow { Dino = dino, Place = place, Action = action, Reason = reason }; }

    // The dino as a scan would show it. A dino among the females breeds as one, whatever it was born.
    static Scan AsScan(Dino d, string sex)
    {
        return new Scan { Ok = true, Name = d.Name, Species = d.Species, Level = d.Level, Sex = sex, Stats = d.Stats };
    }

    static Line Without(Line line, Dino dino)
    {
        var rest = new Line { Species = line.Species, Matters = line.Matters };
        rest.Dinos.AddRange(line.Dinos.Where(d => d != dino));
        return rest;
    }
}
