using System;
using System.Collections.Generic;

public class GuideTopic
{
    public string Title;
    /// <summary>Lines. "# " starts a heading; every other line starts with one of the four labels in Guide.</summary>
    public string Body;
}

/// <summary>The info area: how breeding works, in plain words. Text only; the window is GuideForm.
/// Every line says where it comes from, because he trusts this to be right:
/// GAME is a base-game rule (the ARK wiki's Breeding and Mutations pages, read 2026-12-30),
/// TBS is from TBS's own posts or its pod screen (as they read in late December 2026),
/// UNSURE is something seen that nobody has confirmed, TIP is advice.
/// No player, tribe or base is named here: the app may be shared.</summary>
public static class Guide
{
    public const string Game = "[GAME] ", Tbs = "[TBS] ", Unsure = "[UNSURE] ", Tip = "[TIP] ";

    public static readonly string[] Labels = { Game, Tbs, Unsure, Tip };

    /// <summary>What each label is shown as.</summary>
    public static readonly string[] LabelWords = { "GAME", "TBS", "NOT CONFIRMED", "TIP" };

    public const string Legend = "GAME: a base ARK rule.   TBS: from TBS's own posts, as they read in late December 2026 (staff change these).   "
        + "NOT CONFIRMED: seen, but not a posted rule.   TIP: advice.";

    // The chance, in whole percent, that a baby is high in every one of n stats the parents differ in.
    static string Pct(int n) { return Math.Round(100 * Math.Pow(Rules.HigherValueChance, n)) + "%"; }

    /// <summary>The topics, worded for whether he has /cg.</summary>
    public static List<GuideTopic> Topics(Settings settings)
    {
        bool cg = settings.CanChangeGender;
        return new List<GuideTopic>
        {
            new GuideTopic { Title = "Getting started", Body = Start(settings) },
            new GuideTopic { Title = "Breeding basics", Body = Basics() },
            new GuideTopic { Title = "Mutations", Body = Mutations(cg) },
            new GuideTopic { Title = "Top dinos", Body = TopDinos(cg) },
            new GuideTopic { Title = "TBS breeding tools", Body = TbsTools(cg) },
            new GuideTopic { Title = "What the card says", Body = Card(cg) },
        };
    }

    static string Start(Settings settings)
    {
        return @"# What Helix does
[TIP] Helix reads a cryopod's stats off your screen and tells you what that dino is worth to your breeding line: your new male, one for the females, or one for the fridge.
[TIP] " + Welcome.Safety + @"
[TBS] " + Welcome.OnTbs + @"

# Your first scan
[TIP] 1. In the game, bring up a cryopod's stat panel.
[TIP] 2. Press " + settings.Hotkey + @". A card shows at the top of your screen for " + CardForm.OpenSeconds + @" seconds: the call, what to do, and the six stats.
[TIP] 3. If the card has a dino for your line, press " + settings.SaveHotkey + @" while it is up. That saves the dino with a picture of its pod.
[TIP] 4. The first dino of a species starts its line. Open Lines and tick the stats that matter for it; until you do, all six count.
[TIP] 5. Scan the next one. From now on the card compares every scan with your male.

# Every day
[TIP] Scan every baby before you decide. A cull or a spare is never saved: those go to the fridge.
[TIP] Lines shows each species with its male, its females and the dinos still to combine. Right-click a dino to move it, fix its numbers or take it off the line.
[TIP] Chambers shows how each Tier 1 chamber should be loaded and lists what to move. Press the button beside a job once you have done it in the game.
[TIP] The other topics in this guide explain the rules behind the calls. What the card says lists every headline.

# When something is off
[TIP] The card says a pod could not be read: the stat panel has to be fully on screen, with nothing over it.
[TIP] The card says the screen read as black: the game is in exclusive fullscreen. Run it borderless or windowed.
[TIP] A number was read wrong: in Lines, pick the dino and use Fix values. Helix keeps the picture of the last failed read so the reader can be fixed (you can turn that off in Settings).
[TIP] The scan key does nothing: another program has that key. Pick another in Settings.

# Make it yours
[TIP] Settings holds both keys and the /cg box. Tick /cg only if you have the command: the advice changes with it.
[TIP] Export your lines from the Lines window now and then. The file is your backup, and a tribe mate can import it.";
    }

    static string Basics()
    {
        return @"# What a baby gets
[TBS] A pod shows three boxes for each stat. W is the points the dino was born or tamed with. T is the points someone added by levelling it. M is mutation points.
[GAME] A baby takes each stat from one of its parents. Every stat is its own roll, and " + Math.Round(100 * Rules.HigherValueChance) + @" times in 100 the baby gets the better parent's value.
[GAME] The W and the M of a stat come from the same parent, as a pair.
[GAME] T never passes on. A dino you pumped melee into breeds exactly as it did the day you got it.
[TIP] So what a dino is worth for breeding, per stat, is W + M. That is the number this app shows and compares.

# Why the level lies
[GAME] A dino's level is all its stat points added up, plus 1.
[TIP] A higher level can be the worse breeder. Its extra points can sit in a stat you never use, or be T points that don't pass on. Compare the stats you ticked, never the level.

# The odds
[GAME] Where both parents have the same value in a stat, the baby gets that value for sure.
[GAME] Where they differ, the baby is high in that stat " + Pct(1) + @" of the time. Two stats that differ: about " + Pct(2) + @" for a baby that is high in both. Three: about " + Pct(3) + @". Four: about " + Pct(4) + @".
[TIP] That is why the goal is a male and females with the same values: every baby is a copy, and the only thing left to roll for is a mutation.
[TIP] While you are still combining stats, every stat you tick for a line roughly halves your odds. Tick what the dino is for and nothing else.

# The Tier 1 chamber
[TBS] A Tier 1 Breed Chamber has one male slot, and the females go in its inventory. The male breeds with every female in it.
[TIP] One good male with many females beats many pairs. Every female gives a baby per cooldown, and every baby has the same father.
[TIP] The male is the line. Put your best values into him first, then build females that match him.";
    }

    static string Mutations(bool cg)
    {
        return @"# What a mutation is
[GAME] Every baby gets three mutation rolls of 2.5% each. About 1 baby in 14 gets at least one (7.3%). Two on one baby is about 1 in 540.
[GAME] A mutation adds 2 points to one stat, picked at random from the stats that species can level. It also changes one colour region, and that change is not always visible.
[TBS] The points show in that stat's M box on the pod.
[TIP] Hunt with the numbers, not the colour and not the level. Once your females match the male, a baby whose W + M in a ticked stat is above his has a new mutation you want, and the card says so.
[TIP] A mutation only helps in a stat you ticked. For one named stat that is roughly 1 baby in 80, for two ticked stats 1 in 40 (my arithmetic, if every stat is equally likely). So it is a numbers game: more matching females, more babies, more rolls.
[TIP] A mutation in a stat you did not tick changes nothing. It raises the level and that is all.

# The mutation counter
[GAME] Every dino has two counters: mother's side and father's side. A baby's mother-side counter is its mother's two counters added together, and its father-side counter is its father's two added together. A new mutation adds 1 on the side it came from.
[GAME] A parent can be the source of a new mutation only while its two counters together are under 20. With one parent past the limit the chance per baby drops to about half (3.3% to 4.1%). With both past it there are no new mutations at all.
[GAME] Passing the limit never takes away mutations the line already has. It only stops new ones.
[GAME] The standard way round the limit: the females stay clean (both counters at 0) and only the male carries the mutations. His counters go past 20 and it does not matter, because the clean females keep the rolls alive.
[UNSURE] On TBS, dinos bred in a Breed Chamber have been seen with M points and both counters still at 0. If that holds, the limit never stops a chamber line. Staff have not posted it as a rule, so look at your own male's ancestry screen before you rely on it.
[GAME] A single stat stops taking mutations at 255 mutation points. You will not get near it.

# Stacking, step by step
[TIP] 1. Start with a male that has every best value in the ticked stats, and females that match him.
[TIP] 2. Breed, and scan every baby.
[TIP] 3. A son with a new mutation in a ticked stat and everything else the male has reads NEW MALE. He goes in the male slot. Keep the old male as your backup.
" + (cg
    ? "[TIP] 4. A daughter with it is just as good: /cg her and put her in the male slot."
    : "[TIP] 4. A daughter with it reads NEW TOP FEMALE. Add her to the females and breed for a son who has it. He is the new male.") + @"
[TIP] 5. Repeat. Each new male is 2 points better in one stat.
[TIP] 6. Daughters of a mutated male carry his counters on their father's side. Swapping them in for weaker females gets you copies faster, and the card tells you when. But keep a few females with both counters at 0 in the line for good. Under the base-game rule they are what keeps new mutations possible once the male is past 20.

# Mutation Candies
[TBS] Mutation Candies come from events or the store. One adds 1 to 3 mutations to a stat you choose. There is a candy limit per species.
[UNSURE] Whether candy points pass to babies the way bred mutations do is not posted. Use one candy, breed, and scan a baby before you spend a second.
[TIP] If the baby shows the points, the dino in your male slot is where a candy is worth the most, in a ticked stat: it carries to the whole line. If it does not, put candies on the dinos you fight with.";
    }

    static string TopDinos(bool cg)
    {
        return @"# What top means
[TIP] A top dino is not the highest level. It has the best value you can find in every stat that matters for its job, all in one animal, with mutations stacked on top.

# Step 1: find the best values
[TIP] Every dino you get may carry one best value. Scan it before you decide. The card says whether it beats your line in anything.
[TBS] The posted difficulty puts wild dinos at up to level 150, and TBS boosts wild levels on top of that, so higher tames turn up. Shiny dinos are rare and go up to 200.
[TBS] Boxes give higher ones: level 350 from the Event Box, 400 from Premium boxes, 500 from Legendary boxes.
[TIP] A box dino's level is spread over all its stats. It can beat your line in one stat and lose in the rest, so scan it like any other.

# Step 2: combine them into one male
[TIP] A dino that is better than your male in one ticked stat and worse in another reads CARRIES A BEST. Breed it with your line until one baby has both. The Lines window names the best pair and its odds.
" + (cg
    ? "[TIP] With /cg the baby's sex does not matter. Whichever one has everything can go in the male slot."
    : "[TIP] Without /cg the baby has to be a male to take the slot, which halves the odds. A daughter with everything is still a step forward: breed her for a son.") + @"
[TIP] Take one new stat at a time. Waiting for one baby that has everything at once takes far longer.

# Step 3: build the females
[TIP] Once the male has everything, his daughters that match him read ADD TO FEMALES. When a better one turns up, the card names the female to swap out.
[TIP] More matching females means more copies of the male per cooldown.

# Step 4: mutate
[TIP] Now every baby is a copy and the only roll left is a mutation. See Mutations.

# Step 5: make the fighters
[TIP] Breeders never leave the base. The dinos you ride into a fight are copies of the male.
[TBS] A Tier 2 chamber grows babies on Breeding Chamber Food (Chembench: meat and any berry).
[TBS] The TBS Central HUB feeds babies and gives 100% imprint through its linked trough.
[TIP] Spend a fighter's level-ups freely on its job. Those are T points: they change nothing for breeding.

# Protect the line
[TIP] Keep one spare copy of your male in a cryofridge of your own, away from the chamber. Other spares can go to the community fridge. If the male dies and there is no copy, every mutation in the line dies with him.
[TIP] Export your lines from the Lines window now and then. The file is your record if the PC or the base is lost.

# Which stats to tick
[TIP] This is general ARK practice, not a TBS rule. TBS changes some dinos, so go by what your tribe uses the dino for.
[TIP] Fighters and boss dinos: health and melee.
[TIP] Soakers that stand in turret fire: health.
[TIP] Flyers and travel mounts: stamina and weight, and health if it has to live through bullets.
[TIP] Farmers and carriers: weight and melee.
[TIP] Oxygen and food: almost never. Tick them only when you have a reason.";
    }

    static string TbsTools(bool cg)
    {
        return @"# Rates
[TBS] Breeding and incubation run at x10 on weekdays and x15 on weekends.

# Breed Chambers
[TBS] Tier 1 breeds inside itself, mammals and egg layers. Limits: 4 per tribe per map, 8 in a cave, up to 16 with a Booster from the store.
[TBS] Tier 2 grows babies inside it on Breeding Chamber Food (Chembench: meat and any berry).
[TIP] The Chambers window in this app works out from your lines how each chamber should be loaded, which lines get a chamber first, and what to move. It warns when you have more chambers than the limit.

# Chat commands for breeding
[TBS] On a timer for everyone: /mate, /mateaoe, /mateoffaoe, /imprint, /imprintaoe, /neuter, /neuteraoe, /killbaby, /cryo.
[TBS] VIP only: /claimbaby, /cryobaby and /gesta (Gamma); /hatch and /grow (Beta); /cg, /reset and /growaoe (Founder). /reset clears the breeding cooldown once per 48 hours. /grow adds 30% growth once per 24 hours.
[TBS] /mate, /imprint, /neuter and /cg act on the dino you are looking at. Anything ending in aoe acts on every dino around you, and so do /cryo and /reset. /killbaby, /cryobaby and /claimbaby act on every baby around you. /hatch acts on every egg around you.
[TIP] Be careful with /neuteraoe and /killbaby near your breeders. Both hit everything around you, and a neutered dino is out of the line for good.
" + (cg
    ? "[TIP] /cg is ticked in Settings, so this guide and the cards take it that you can change a dino's sex."
    : "[TIP] /cg is not ticked in Settings, so this guide and the cards take it that sex matters. If you get VIP Founder, tick it there and the advice changes.") + @"

# Cryopods and babies
[TBS] Pods show a dino's stats and its mutation points, which is what this app reads.
[UNSURE] The posted rules say babies get no cryosickness and a cryofridge heals a dino fully in 6 hours. Patches change things like these, so test with a dino you can afford to lose before you rely on either.

# Traits and candies
[TBS] Dino Traits come from events or the store and work on any dino. The Tier 1 chamber works with traits.
[TBS] Mutation Candies add 1 to 3 mutations to a stat you choose, with a limit per species. See Mutations.
[TIP] This app does not track traits or candies. Put them in a dino's note in the Lines window.";
    }

    static string Card(bool cg)
    {
        return @"# How the card decides
[TIP] The card compares the scanned dino with your male, over the stats you ticked for that line. While the male slot is empty it compares with your best female.
[TIP] Only W + M counts. T points and the level are ignored.

# The headlines
[TIP] STARTS THE LINE: the first of its species. Tick the stats that matter for the line.
[TIP] YOUR MALE: the male slot is empty and this male is at least as good as anything in the line. He goes in the slot.
[TIP] YOUR MALE FOR NOW: the slot is empty, so he goes in, but your best female beats him somewhere. Breed for a better son.
[TIP] NEW MALE: at least equal to your male in every ticked stat and better in one. Replace your male with him.
" + (cg
    ? "[TIP] NEW MALE (/cg her and put her in the male slot): the same, but she is a female. /cg her and she is your male."
    : "[TIP] NEW TOP FEMALE: a female who beats your male. Add her to the females and breed her with him for a son with her stats.") + @"
[TIP] ADD TO FEMALES: a female equal to your male in every ticked stat. When she is better than one of your females, the card names the one to swap out.
[TIP] SPARE MALE: a copy of your male. The line does not need him. Keep one copy yourself as a backup; the rest go to the community fridge.
[TIP] BREED HER: CARRIES A BEST: better than your male in one ticked stat and worse in another. Add her to the females until a baby has both, then pull her.
" + (cg
    ? "[TIP] PROJECT MALE: CARRIES A BEST: the same, but he is a male. /cg him and add him to the females until a baby has both."
    : "[TIP] PROJECT MALE: CARRIES A BEST: the same, but he is a male, so he can't breed with your male. Pair him with your best female in a second chamber, or fridge him.") + @"
[TIP] CULL: nothing in the ticked stats beats your male, or another dino in the line already has everything this one has. Community fridge.";
    }
}
