// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace BetterCAS
{
    /*
     * A mermaid's scales on her outfits, and the colour of her tail, once back in the world.
     *
     * The scales on land are a Socks part ("MermaidLegs") on each outfit, the tail is a special
     * outfit: both are made once, in the colours kept in the Sim's mermaid data
     * (CASMermaidData). The game makes them when a Sim becomes a mermaid in the world
     * (OccultMermaid.OnAddition, AddOutfits) and again when its mirror closes
     * (CASLogic.SaveSimToWorld in CASMode.Mermaid). Two cases were left out:
     *  - a mermaid restored by the game (a new family moved in: Sim.Startup,
     *    OccultManager.RestoreOccults) is added WITHOUT her outfits. Better CAS made her tail
     *    and forgot the scales: tail in the water, bare legs on land;
     *  - the "Scales" button changed the colours of the data only: a mermaid who had her scales
     *    and her tail already kept the old colours on both.
     * Both now go through the game's own functions, as its mirror does.
     *
     * Scales are never put back on a mermaid whose player took them off: they are given when
     * no outfit has them and the game never gave them (no tail, or no colours kept: the game
     * keeps them as it gives the scales), or when the "Scales" button was just used.
     *
     * Create-a-Sim's copy and the Sim of the world share ONE mermaid data
     * (SimDescriptionCore.Set copies the reference): colours chosen in a Create-a-Sim left
     * with its X are put back as they were.
     *
     * CAS option "Mermaids: scales on the legs on land" (on: the game's way). Off, only the tail
     * shows, in the water: the scales are taken off the outfits of every mermaid in the world, by
     * the same step (option changed, world loaded, mermaid arriving). Only the scales go: other
     * socks stay. Those mermaids are remembered with the saved game, so that the option switched
     * on again gives the scales back to them, and not to one whose player took hers off.
     */
    internal static class BetterCASMermaidOutfits
    {
        private const string TailOutfitName = "MermaidTail";      // EA: OccultMermaid
        private const string ScalesOutfitName = "{0}{1}MermaidLegs";
        private const int ColorTolerance = 2;                     // the game's own rounding

        private static readonly MethodInfo AddScalesMethod = typeof(OccultMermaid).GetMethod("AddScalesToOutfits",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[] { typeof(SimDescription) }, null);

        // The outfits the game gives scales to, but swimwear: the "Scales" panel is shown on it
        // and may leave them there.
        private static readonly OutfitCategories[] Categories = new OutfitCategories[]
        {
            OutfitCategories.Everyday, OutfitCategories.Formalwear, OutfitCategories.Sleepwear,
            OutfitCategories.Athletic, OutfitCategories.Outerwear, OutfitCategories.Career, OutfitCategories.Naked
        };

        private sealed class Choice
        {
            internal SimDescription World;
            internal CASMermaidData Data;
            internal Color[] ScalesBefore;
            internal Color[] TopBefore;
            internal bool ScalesChanged;
            internal bool TopChanged;
        }
        private static readonly List<Choice> sChosen = new List<Choice>();     // in this Create-a-Sim
        private static readonly List<Choice> sAccepted = new List<Choice>();   // waiting for the world
        private static List<ResourceKey> sScaleParts;

        [PersistableStatic]
        private static bool sBareLegs;                                         // the option, off
        [PersistableStatic]
        private static Dictionary<ulong, bool> sTakenOff;                      // mermaids whose scales Better CAS took off (or did not give)

        internal static bool LegScales
        {
            get { return !sBareLegs; }
        }

        internal static void ToggleLegScales()
        {
            sBareLegs = !sBareLegs;
        }

        // ============================================================ in Create-a-Sim

        // The "Scales" panel closed: its colours (null: that part was not shown) go to the
        // mermaid data, and the Sim of the world is painted once back there.
        internal static void Save(SimDescription world, CASMermaidData data, Color[] scales, Color[] top)
        {
            Choice choice = Find(sChosen, world);
            if (choice != null && !ReferenceEquals(choice.Data, data))
            {
                sChosen.Remove(choice);   // another type meanwhile: new data
                choice = null;
            }
            if (choice == null)
            {
                choice = new Choice();
                choice.World = world;
                choice.Data = data;
                choice.ScalesBefore = data.ScalesColors;
                choice.TopBefore = data.BraTopColors;
                sChosen.Add(choice);
            }
            if (scales != null)
            {
                data.ScalesColors = scales;
            }
            if (top != null)
            {
                data.BraTopColors = top;
            }
            choice.ScalesChanged = !Same(choice.ScalesBefore, data.ScalesColors);
            choice.TopChanged = !Same(choice.TopBefore, data.BraTopColors);
        }

        // Create-a-Sim closing: accepted, the choices wait for the world; left with its X, the
        // colours from before come back.
        internal static void Closing(bool cancelled)
        {
            foreach (Choice choice in sChosen)
            {
                if (cancelled)
                {
                    choice.Data.ScalesColors = choice.ScalesBefore;
                    choice.Data.BraTopColors = choice.TopBefore;
                    continue;
                }
                Choice waiting = Find(sAccepted, choice.World);
                if (waiting != null)
                {
                    choice.ScalesChanged |= waiting.ScalesChanged;
                    choice.TopChanged |= waiting.TopChanged;
                    sAccepted.Remove(waiting);
                }
                sAccepted.Add(choice);
            }
            sChosen.Clear();
        }

        // The game itself just made her outfits: nothing waits for her any more.
        internal static void Done(SimDescription world)
        {
            Choice choice = Find(sAccepted, world);
            if (choice != null)
            {
                sAccepted.Remove(choice);
            }
        }

        internal static void Clear()
        {
            sChosen.Clear();
            sAccepted.Clear();
        }

        // ============================================================ in the world

        // A mermaid (teen or older) with something to make: no tail, scales never given, or
        // colours chosen in Create-a-Sim.
        internal static bool HasWork(SimDescription desc)
        {
            if (!desc.HasSpecialOutfit(TailOutfitName) || Find(sAccepted, desc) != null)
            {
                return true;
            }
            if (sBareLegs)
            {
                return !desc.IsUsingMaternityOutfits && HasScalesToTake(desc);
            }
            return (NeverGiven(desc) || IsTakenOff(desc)) && !WearsScales(desc);
        }

        // Makes it, with the game's own functions. In a task: the outfits take several frames.
        // False: nothing to do.
        internal static bool Make(SimDescription desc, string name)
        {
            Choice choice = Find(sAccepted, desc);
            if (choice != null)
            {
                sAccepted.Remove(choice);
            }
            bool noTail = !desc.HasSpecialOutfit(TailOutfitName);
            bool scales = (choice != null && choice.ScalesChanged)
                || ((choice != null || noTail || NeverGiven(desc) || IsTakenOff(desc)) && !WearsScales(desc));
            Sim sim = desc.CreatedSim;
            bool paint = choice != null && (choice.ScalesChanged || choice.TopChanged);
            int taken = 0;
            if (sBareLegs)
            {
                if (scales)
                {
                    Remember(desc);   // the option switched on again gives them
                    scales = false;
                }
                // Visibly pregnant, she wears a second set of outfits: later.
                taken = desc.IsUsingMaternityOutfits ? 0 : TakeOff(desc, sim, name);
            }
            if (!noTail && !scales && !paint)
            {
                return taken > 0;
            }
            bool inTail = OccultMermaid.IsCurrentlyWearingTailOutfit(sim);
            bool given = false;
            if (scales)
            {
                if (sim.CurrentOutfitCategory == OutfitCategories.Special)
                {
                    // AddOutfits then dresses her in the FIRST special outfit, whichever it is.
                    object done = BetterCASCall.Invoke(AddScalesMethod, null, new object[] { desc });
                    given = done is bool && (bool)done;
                }
                else
                {
                    given = OccultMermaid.AddOutfits(desc, null);
                }
                if (given && sTakenOff != null)
                {
                    sTakenOff.Remove(desc.SimDescriptionId);
                }
            }
            if (!noTail || !desc.HasSpecialOutfit(TailOutfitName))
            {
                OccultMermaid.CreateTailOutfit(desc);
            }
            bool tail = desc.HasSpecialOutfit(TailOutfitName);
            if (inTail && tail)
            {
                // In the water: the new tail, as the game puts it on (TailSwapHelper.DoSwap).
                int index = desc.GetSpecialOutfitIndexFromKey(ResourceUtils.HashString32(TailOutfitName));
                if (index >= 0)
                {
                    sim.SwitchToOutfitWithoutSpin(OutfitCategories.Special, index);
                    OccultMermaid mermaid = desc.OccultManager.GetOccultType(Sims3.UI.Hud.OccultTypes.Mermaid) as OccultMermaid;
                    if (mermaid != null)
                    {
                        mermaid.mIsWearingTail = true;
                    }
                }
            }
            string what = (noTail ? "had no tail" : "had her tail")
                + (choice != null ? ", colors chosen in Create-a-Sim" : "")
                + ": tail " + (tail ? "made" : "NOT made")
                + (scales ? ", scales on her outfits " + (given ? "given" : "NOT given") : "");
            if (tail && (given || !scales))
            {
                BetterCASLog.Info("BetterCASMermaidOutfits: " + name, what);
            }
            else
            {
                BetterCASLog.Note("BetterCASMermaidOutfits: " + name, what);
            }
            return true;
        }

        // ============================================================ no scales on land

        private static bool IsTakenOff(SimDescription desc)
        {
            return sTakenOff != null && sTakenOff.ContainsKey(desc.SimDescriptionId);
        }

        private static void Remember(SimDescription desc)
        {
            if (sTakenOff == null)
            {
                sTakenOff = new Dictionary<ulong, bool>();
            }
            sTakenOff[desc.SimDescriptionId] = true;
        }

        // The outfits the game puts scales on (OccultMermaid.AddScalesToOutfits): all but these
        // two. A list of its own: the Sim's changes while her outfits are replaced.
        private static List<OutfitCategories> ScaledCategories(SimDescription desc)
        {
            List<OutfitCategories> found = new List<OutfitCategories>();
            foreach (object key in desc.GetCurrentOutfits().Keys)
            {
                OutfitCategories category = (OutfitCategories)key;
                if (category != OutfitCategories.Special && category != OutfitCategories.Supernatural)
                {
                    found.Add(category);
                }
            }
            return found;
        }

        private static bool HasScalesToTake(SimDescription desc)
        {
            int with = 0;
            int all = 0;
            foreach (OutfitCategories category in ScaledCategories(desc))
            {
                Count(desc, category, ref with, ref all);
                if (with > 0)
                {
                    return true;
                }
            }
            return false;
        }

        // Each outfit with scales, made again without them and put in the same place, as the
        // game's ApplyBodyTypeToAllOutfits does. The number of outfits changed.
        private static int TakeOff(SimDescription desc, Sim sim, string name)
        {
            List<ResourceKey> scales = ScaleParts();
            int taken = 0;
            bool worn = false;
            foreach (OutfitCategories category in ScaledCategories(desc))
            {
                int count = desc.GetOutfitCount(category);
                for (int i = 0; i < count; i++)
                {
                    SimOutfit bare = WithoutScales(desc.GetOutfit(category, i), scales, category, i);
                    if (bare == null)
                    {
                        continue;
                    }
                    desc.RemoveOutfit(category, i, true);
                    desc.AddOutfit(bare, category, i);
                    taken++;
                    worn |= sim.CurrentOutfitCategory == category && sim.CurrentOutfitIndex == i;
                }
            }
            if (taken > 0)
            {
                Remember(desc);
                if (worn)
                {
                    sim.SwitchToOutfitWithoutSpin(sim.CurrentOutfitCategory, sim.CurrentOutfitIndex);
                }
                BetterCASLog.Info("BetterCASMermaidOutfits: " + name, "scales taken off " + taken + " outfits (CAS option)");
            }
            return taken;
        }

        // Null: no scales on it, or the game could not make it (the outfit stays as it is).
        private static SimOutfit WithoutScales(SimOutfit outfit, List<ResourceKey> scales, OutfitCategories category, int index)
        {
            if (outfit == null || !outfit.IsValid)
            {
                return null;
            }
            SimBuilder builder = null;
            foreach (CASPart part in outfit.Parts)
            {
                if (part.BodyType != BodyTypes.Socks || !scales.Contains(part.Key))
                {
                    continue;
                }
                if (builder == null)
                {
                    builder = new SimBuilder();
                    builder.UseCompression = true;
                    OutfitUtils.SetOutfit(builder, outfit, null);
                }
                builder.RemovePart(part);
            }
            if (builder == null)
            {
                return null;
            }
            SimOutfit bare = new SimOutfit(builder.CacheOutfit("BetterCAS_NoScales_" + category + "_" + index));
            return bare.IsValid ? bare : null;
        }

        // For the cheat bettercas_occult: how many of her outfits (swimwear too) have scales.
        internal static string Describe(SimDescription desc)
        {
            int with = 0;
            int all = 0;
            foreach (OutfitCategories category in Categories)
            {
                Count(desc, category, ref with, ref all);
            }
            Count(desc, OutfitCategories.Swimwear, ref with, ref all);
            return "scales on " + with + " of " + all + " outfits" + (sBareLegs ? " (option: no scales on land)" : "");
        }

        // The game keeps the colours of the scales as it gives them: none kept, never given.
        private static bool NeverGiven(SimDescription desc)
        {
            CASMermaidData data = desc.SupernaturalData as CASMermaidData;
            return data != null && (data.ScalesColors == null || data.ScalesColors.Length == 0);
        }

        // One outfit with scales is enough (true too when the game's scales are not found:
        // nothing is changed then).
        private static bool WearsScales(SimDescription desc)
        {
            if (ScaleParts().Count == 0)
            {
                return true;
            }
            int with = 0;
            int all = 0;
            foreach (OutfitCategories category in Categories)
            {
                Count(desc, category, ref with, ref all);
                if (with > 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void Count(SimDescription desc, OutfitCategories category, ref int with, ref int all)
        {
            List<ResourceKey> scales = ScaleParts();
            int count = desc.GetOutfitCount(category);
            for (int i = 0; i < count; i++)
            {
                SimOutfit outfit = desc.GetOutfit(category, i);
                if (outfit == null || !outfit.IsValid)
                {
                    continue;
                }
                all++;
                foreach (CASPart part in outfit.Parts)
                {
                    if (part.BodyType == BodyTypes.Socks && scales.Contains(part.Key))
                    {
                        with++;
                        break;
                    }
                }
            }
        }

        // The game's scales, all ages and genders (a Sim's age may have changed since).
        private static List<ResourceKey> ScaleParts()
        {
            if (sScaleParts != null && sScaleParts.Count > 0)
            {
                return sScaleParts;
            }
            sScaleParts = new List<ResourceKey>();
            CASAgeGenderFlags[] ages = new CASAgeGenderFlags[] { CASAgeGenderFlags.Teen, CASAgeGenderFlags.YoungAdult,
                CASAgeGenderFlags.Adult, CASAgeGenderFlags.Elder };
            CASAgeGenderFlags[] genders = new CASAgeGenderFlags[] { CASAgeGenderFlags.Female, CASAgeGenderFlags.Male };
            foreach (CASAgeGenderFlags age in ages)
            {
                foreach (CASAgeGenderFlags gender in genders)
                {
                    string name = string.Format(ScalesOutfitName, OutfitUtils.GetAgePrefix(age, true), OutfitUtils.GetGenderPrefix(gender));
                    SimOutfit outfit = new SimOutfit(ResourceKey.CreateOutfitKeyFromProductVersion(name, ProductVersion.EP10));
                    if (!outfit.IsValid)
                    {
                        continue;
                    }
                    foreach (CASPart part in outfit.Parts)
                    {
                        if (part.BodyType == BodyTypes.Socks && !sScaleParts.Contains(part.Key))
                        {
                            sScaleParts.Add(part.Key);
                        }
                    }
                }
            }
            return sScaleParts;
        }

        private static Choice Find(List<Choice> choices, SimDescription world)
        {
            foreach (Choice choice in choices)
            {
                if (ReferenceEquals(choice.World, world))
                {
                    return choice;
                }
            }
            return null;
        }

        private static bool Same(Color[] one, Color[] other)
        {
            int count = one != null ? one.Length : 0;
            if (count != (other != null ? other.Length : 0))
            {
                return false;
            }
            for (int i = 0; i < count; i++)
            {
                if (Math.Abs(one[i].Red - other[i].Red) > ColorTolerance || Math.Abs(one[i].Green - other[i].Green) > ColorTolerance
                    || Math.Abs(one[i].Blue - other[i].Blue) > ColorTolerance)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
