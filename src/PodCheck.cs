using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

/// <summary>
/// A scan held against his lines: what the card shows and what a save would do. It owns the scan's
/// picture until it is disposed. Nothing is stored until Save.
/// </summary>
public class PodCheck : IDisposable
{
    public readonly Scan Scan;
    /// <summary>Null when the read failed.</summary>
    public readonly Verdict Verdict;
    /// <summary>The dino he already saved with these numbers, or null.</summary>
    public readonly Dino Same;
    /// <summary>What to do with the dino, in plain words.</summary>
    public readonly string Instruction;
    /// <summary>The role a save gives it, or null for a dino that has no place in the line.</summary>
    public readonly string SaveRole;
    /// <summary>The stats that matter for the line it belongs to.</summary>
    public readonly bool[] Matters;
    /// <summary>The dino it was held against, or null when the line has none.</summary>
    public readonly Dino Standard;

    public PodCheck(Scan scan, Library library)
    {
        Scan = scan;
        if (!scan.Ok)
        {
            Dispose();
            return;
        }
        var line = library.Lines.Find(l => l.Species == scan.Species);
        Matters = (line ?? new Line()).Matters;
        Standard = line == null ? null : Rules.Standard(line);
        Verdict = Rules.Judge(scan, line, library.Settings);
        Instruction = Rules.Instruction(Verdict, scan, line, library.Settings);
        SaveRole = RoleFor(Verdict.Kind, scan.Sex, library.Settings.CanChangeGender);
        Same = Rules.FindSame(scan, line);
    }

    /// <summary>Reads a picture and checks it, in one go.</summary>
    public static PodCheck Of(Bitmap picture, Library library)
    {
        return new PodCheck(PodReader.Read(picture, KnownSpecies(library)), library);
    }

    /// <summary>The species as the game writes them. A copy, so a read on another thread can use it.</summary>
    public static string[] KnownSpecies(Library library)
    {
        return library.Lines.SelectMany(l => l.Dinos).Select(d => d.Species).Where(s => !string.IsNullOrEmpty(s)).Distinct().ToArray();
    }

    /// <summary>The role a saved scan gets, or null for a dino that has no place in the line.</summary>
    public static string RoleFor(VerdictKind kind, string sex, bool cg)
    {
        switch (kind)
        {
            case VerdictKind.StartsLine: return sex == "F" ? Role.Female : Role.Male;
            case VerdictKind.NewMale:
            case VerdictKind.YourMale:
            case VerdictKind.YourMaleForNow: return Role.Male;
            // She breeds as a female until he has used /cg on her and puts her in the slot himself.
            case VerdictKind.NewMaleByCg:
            case VerdictKind.NewTopFemale:
            case VerdictKind.BreedHer:
            case VerdictKind.AddToFemales: return Role.Female;
            case VerdictKind.ProjectMale: return cg ? Role.Female : Role.Combine;
            default: return null;
        }
    }

    /// <summary>False for a failed read, and for a spare or a cull: those are advice and never saved.</summary>
    public bool CanSave { get { return SaveRole != null; } }

    /// <summary>Adds the dino to its line and lets go of the picture.</summary>
    public Dino Save(Store store)
    {
        if (!CanSave) throw new InvalidOperationException("This dino is not for the line.");
        var dino = store.AddScan(Scan, SaveRole, SaveRole == Role.Female && (Verdict.Kind == VerdictKind.BreedHer || Verdict.Kind == VerdictKind.ProjectMale));
        Dispose();
        return dino;
    }

    public void Dispose()
    {
        if (Scan.Crop != null) Scan.Crop.Dispose();
        Scan.Crop = null;
    }
}
