// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace BetterCAS
{
    /*
     * "Clothes of all ages": the clothes of another age stay on the Sim.
     *
     * The bug: a Teen was given Adult clothes (BetterCASAllAges). When the player left the
     * outfit category, the Adult clothes of the Sim's OTHER outfits became random Teen
     * clothes.
     *
     * Why: each time an outfit is left, EA's CASLogic.CommitBuilder calls
     * PropagatePhysicalProperties. It copies the hair, the face and the makeup to all the
     * other outfits of the Sim, and passes each of them through
     * OutfitUtils.MakeCategoryAppropriate -> MakePartsCategoryAppropriate. That function asks,
     * for every part of the outfit, FindReplacementPartForCategory: a part that
     * OutfitUtils.PartMatchesSim refuses (here: the age of the part is not the age of the Sim)
     * is taken off and a random part that matches is put on.
     *
     * The fix: MakePartsCategoryAppropriate is replaced by the same steps (EA's own, in the
     * same order, read in Sims3GameplaySystems.dll of game 1.67), with ONE change: a part
     * that the option let the player put on is kept. Such a part is:
     *   - a Top, a Bottom, an Outfit or Shoes (the body types of BetterCASAllAges);
     *   - made for Teen to Elder, worn by a human Sim from Teen to Elder of another age;
     *   - accepted by EA's own PartMatchesSim once it is given the Sim's age (gender, species
     *     and outfit category are still checked by EA).
     * Every other part goes through EA's steps unchanged. While the option is off, nothing
     * is kept: the function does what EA's does.
     *
     * The function belongs to the whole game, not only to the CAS (the game also uses it
     * when it makes an outfit for a category from the everyday outfit). The rule is the
     * same there: clothes of another age that the Sim already wears are kept. The game never
     * picks clothes of another age by itself: only the "keep" question is changed, not
     * the search for a replacement.
     *
     * "All clothes in every category" and the work outfit have the same need for the parts
     * of another category: BetterCASAllClothes.Keeps is asked here too.
     *
     * Kept in its own file. BetterCASAllAges is only asked whether the option is on.
     */
    internal static class BetterCASAllAgesKeep
    {
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // EA's own search (private): the part itself when it matches, or its replacement.
        private static readonly MethodInfo FindReplacementMethod = typeof(OutfitUtils).GetMethod(
            "FindReplacementPartForCategory", AnyStatic, null,
            new Type[] { typeof(SimBuilder), typeof(OutfitCategories), typeof(CASPart), typeof(SimDescriptionCore) }, null);

        private const CASAgeGenderFlags GrownUpAges =
            CASAgeGenderFlags.Teen | CASAgeGenderFlags.YoungAdult | CASAgeGenderFlags.Adult | CASAgeGenderFlags.Elder;

        // EA: the flag added to the category for the "missing parts" step.
        private const OutfitCategories MissingPartsFlag = (OutfitCategories)0x200000;

        // EA's OutfitUtils.MakePartsCategoryAppropriate, step for step, plus the two Keeps().
        internal static void MakePartsCategoryAppropriate(SimBuilder builder, OutfitCategories category, SimDescriptionCore simDescription)
        {
            List<CASPart> removed = new List<CASPart>();
            List<CASPart> added = new List<CASPart>();
            BetterCASAllClothes.Step step = BetterCASAllClothes.Step.NotAsked;
            foreach (CASPart part in builder.Parts)
            {
                if (Keeps(builder, category, part) || BetterCASAllClothes.Keeps(builder, category, part, ref step))
                {
                    continue;
                }
                CASPart replacement = FindReplacement(builder, category, part, simDescription);
                if (replacement.Key == part.Key)
                {
                    continue;
                }
                removed.Add(part);
                if (replacement.Key.TypeId != 0U)
                {
                    added.Add(replacement);
                }
            }
            foreach (CASPart part in removed)
            {
                builder.RemovePart(part);
            }
            foreach (CASPart part in added)
            {
                OutfitUtils.AddPartAndPreset(builder, part, true);
                OutfitUtils.AdjustPresetForHairColor(builder, part, simDescription);
            }
            OutfitUtils.AddMissingParts(builder, category | MissingPartsFlag, true, simDescription, false);
        }

        private static CASPart FindReplacement(SimBuilder builder, OutfitCategories category, CASPart part, SimDescriptionCore simDescription)
        {
            if ((object)FindReplacementMethod == null)
            {
                return part;   // EA's search was not found: the part stays
            }
            try
            {
                object found = BetterCASCall.Invoke(FindReplacementMethod, null, new object[] { builder, category, part, simDescription });
                return found is CASPart ? (CASPart)found : part;   // refused: the part stays
            }
            catch (TargetInvocationException wrapped)
            {
                // The error of EA's function itself, as its callers would get it.
                if (wrapped.InnerException != null)
                {
                    throw wrapped.InnerException;
                }
                throw;
            }
        }

        // true: a part of another age that the option let the player put on.
        private static bool Keeps(SimBuilder builder, OutfitCategories category, CASPart part)
        {
            try
            {
                if (!BetterCASAllAges.Enabled)
                {
                    return false;
                }
                if (part.BodyType != BodyTypes.UpperBody && part.BodyType != BodyTypes.LowerBody
                    && part.BodyType != BodyTypes.FullBody && part.BodyType != BodyTypes.Shoes)
                {
                    return false;
                }
                if (builder.Species != CASAgeGenderFlags.Human)
                {
                    return false;
                }
                CASAgeGenderFlags age = builder.Age & CASAgeGenderFlags.AgeMask;
                if ((age & GrownUpAges) == CASAgeGenderFlags.None
                    || (part.AgeGenderSpecies & age) != CASAgeGenderFlags.None
                    || (part.AgeGenderSpecies & GrownUpAges) == CASAgeGenderFlags.None)
                {
                    return false;   // not a part of another age
                }

                // EA's own question (the same call as in FindReplacementPartForCategory), with
                // the Sim's age added to the part (a copy: CASPart is a struct).
                CASPart asked = part;
                asked.AgeGenderSpecies = asked.AgeGenderSpecies | age;
                return OutfitUtils.PartMatchesSim(builder, (uint)category, asked, false);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASAllAgesKeep.Keeps", bcError);
                return false;
            }
        }
    }

    // Replaces EA's OutfitUtils.MakePartsCategoryAppropriate (static, like the patch of
    // Localization.LocalizeString).
    [TypePatch(typeof(OutfitUtils))]
    public class OutfitUtilsKeepOtherAgesPatch
    {
        public static void MakePartsCategoryAppropriate(SimBuilder builder, OutfitCategories category, SimDescriptionCore simDescription)
        {
            BetterCASAllAgesKeep.MakePartsCategoryAppropriate(builder, category, simDescription);
        }
    }
}
