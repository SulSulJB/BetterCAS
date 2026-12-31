// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * "Clothes of all ages": the Clothing catalog also lists the clothes made for the
     * other ages from Teen to Elder (a Teen sees Young Adult / Adult / Elder clothes, an
     * Adult sees Teen clothes...).
     *
     * EA lists only the clothes of the Sim's own age. It does that in OutfitUtils.PartMatchesSim,
     * which compares the age of the part with the age of the Sim (and also checks the gender,
     * the species and the outfit category). Here the same EA method is asked again for the
     * parts that EA left out, with ONE change: the part is given the Sim's age before the
     * question. Gender, species and category are still checked by EA, so a male Sim does not
     * get female clothes.
     *
     * What is added, and what is not:
     *   - Tops, Bottoms, Shoes and Outfits only. Accessories, Hair, Makeup and Tattoos are not changed.
     *   - Humans from Teen to Elder. Babies, toddlers and children keep EA's list. Create-a-Pet is not changed.
     *   - Parts made only for babies, toddlers or children are never added.
     *   - The EA list is never changed: a new list is made (EA's list can belong to the game).
     *
     * Switched in the "Hide by pack" window (second row), saved with the game, like
     * "Custom content first". It is OFF until the player switches it on, and while it is off
     * nothing here runs (Extend gives back EA's own list).
     *
     * The Sim can wear the clothes of another age: the game itself does not stop it (it only
     * changes the clothes when the Sim ages). The body and the clothes are made for the same
     * shape of body, so a few clothes may not fit a Teen body well. Nothing is deleted or changed
     * in the Sim by this option.
     */
    internal static class BetterCASAllAges
    {
        [PersistableStatic]
        private static bool sEnabled;

        internal static bool Enabled
        {
            get { return sEnabled; }
        }

        internal static void Toggle()
        {
            sEnabled = !sEnabled;
        }

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo CurrentPartField = typeof(CASClothingCategory).GetField("mCurrentPart", InstanceFlags);
        private static readonly FieldInfo StyleCategoryField = typeof(CASClothingCategory).GetField("mCurrentStyleCategory", InstanceFlags);
        private static readonly FieldInfo CasPartsField = typeof(CASLogic).GetField("mCasParts", InstanceFlags);
        private static readonly FieldInfo BuilderField = typeof(CASLogic).GetField("mBuilder", InstanceFlags);

        // The ages that can be added and that make a Sim eligible.
        private const CASAgeGenderFlags GrownUpAges =
            CASAgeGenderFlags.Teen | CASAgeGenderFlags.YoungAdult | CASAgeGenderFlags.Adult | CASAgeGenderFlags.Elder;

        // The part as it is given to the game when the player clicks it. A part made for
        // another age gets the Sim's age added (a copy: CASPart is a struct), so that the
        // game's own "add part" step is asked for a part that includes this Sim's age.
        // Any other part (and everything while the option is off) is given back unchanged.
        internal static CASPart ForSim(CASPart part)
        {
            if (!sEnabled)
            {
                return part;
            }
            try
            {
                if (BetterCASPetCatalog.IsPetSession() || BuilderField == null)
                {
                    return part;
                }
                if (part.BodyType != BodyTypes.UpperBody && part.BodyType != BodyTypes.LowerBody
                    && part.BodyType != BodyTypes.FullBody && part.BodyType != BodyTypes.Shoes)
                {
                    return part;
                }
                CASLogic logic = CASLogic.GetSingleton();
                SimBuilder builder = logic != null ? BuilderField.GetValue(logic) as SimBuilder : null;
                if (builder == null)
                {
                    return part;
                }
                CASAgeGenderFlags age = builder.Age & CASAgeGenderFlags.AgeMask;
                if ((age & GrownUpAges) == CASAgeGenderFlags.None
                    || (part.AgeGenderSpecies & age) != CASAgeGenderFlags.None
                    || (part.AgeGenderSpecies & GrownUpAges) == CASAgeGenderFlags.None)
                {
                    return part;   // not a part of another age
                }
                part.AgeGenderSpecies = part.AgeGenderSpecies | age;
                return part;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASAllAges.ForSim", bcError);
                return part;
            }
        }

        // A note for the bug report (once per result): a moment after a part of another age
        // was clicked, is it worn, and is it still in the game's list of parts?
        // Developer information only: written while the timing measures are on
        // ("bettercas_timing"). In a normal game the error log holds errors and nothing else.
        internal static void NoteResultSoon(CASPart part)
        {
            if (!BetterCASTiming.Enabled)
            {
                return;
            }
            try
            {
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    Simulator.AddObject(new OneShotFunctionTask(delegate
                    {
                        NoteResult(part);
                    }));
                }));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASAllAges.NoteResultSoon", bcError);
            }
        }

        private static void NoteResult(CASPart part)
        {
            try
            {
                bool worn = false;
                List<CASPart> wornParts = Responder.Instance.CASModel.GetWornParts(part.BodyType);
                if (wornParts != null)
                {
                    foreach (CASPart wornPart in wornParts)
                    {
                        if (wornPart.Key == part.Key)
                        {
                            worn = true;
                        }
                    }
                }
                bool inList = false;
                CASLogic logic = CASLogic.GetSingleton();
                ArrayList everything = logic != null && CasPartsField != null ? CasPartsField.GetValue(logic) as ArrayList : null;
                if (everything != null)
                {
                    foreach (object item in everything)
                    {
                        if (item is CASPart && ((CASPart)item).Key == part.Key)
                        {
                            inList = true;
                            break;
                        }
                    }
                }
                BetterCASLog.Note("BetterCASAllAges click: worn " + (worn ? "yes" : "no") + ", in the game's parts list " + (inList ? "yes" : "no"),
                    "Information, not an error. Part ages " + part.AgeGenderSpecies + ".");
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASAllAges.NoteResult", bcError);
            }
        }

        // EA's parts of the catalog, plus the parts of the other ages. Gives back the SAME list
        // (nothing allocated) when the option is off or does not apply.
        internal static ArrayList Extend(CASClothingCategory controller, ArrayList parts)
        {
            if (!sEnabled || controller == null || parts == null)
            {
                return parts;
            }
            try
            {
                if (BetterCASPetCatalog.IsPetSession())
                {
                    return parts;
                }
                CASClothingCategory.Category type = CASClothingCategory.CurrentTypeCategory;
                if (type != CASClothingCategory.Category.Tops
                    && type != CASClothingCategory.Category.Bottoms
                    && type != CASClothingCategory.Category.Shoes
                    && type != CASClothingCategory.Category.Outfits)
                {
                    return parts;
                }
                if (CurrentPartField == null || StyleCategoryField == null || CasPartsField == null || BuilderField == null)
                {
                    return parts;
                }

                CASLogic logic = CASLogic.GetSingleton();
                if (logic == null)
                {
                    return parts;
                }
                SimBuilder builder = BuilderField.GetValue(logic) as SimBuilder;
                ArrayList everything = CasPartsField.GetValue(logic) as ArrayList;
                if (builder == null || everything == null)
                {
                    return parts;
                }
                CASAgeGenderFlags age = builder.Age & CASAgeGenderFlags.AgeMask;   // the age bits only
                if ((age & GrownUpAges) == CASAgeGenderFlags.None)
                {
                    return parts;   // baby, toddler, child: EA's list
                }

                BodyTypes bodyType = (BodyTypes)CurrentPartField.GetValue(controller);
                uint category;
                CASController casController = CASController.Singleton;
                if (casController != null && casController.DisableClothingFilter)
                {
                    // EA's catalog asks for every outfit category in this case (-1, same as EA).
                    category = uint.MaxValue;
                }
                else
                {
                    // For the work outfit: the usual categories too (BetterCASWorkClothes.cs).
                    category = BetterCASWorkClothes.Mask((uint)(OutfitCategories)StyleCategoryField.GetValue(controller));
                }
                logic.AdjustAvailableCategoriesForCASMode(ref category);

                Dictionary<ResourceKey, bool> listed = new Dictionary<ResourceKey, bool>();
                foreach (object item in parts)
                {
                    if (item is CASPart)
                    {
                        listed[((CASPart)item).Key] = true;
                    }
                }

                ArrayList added = null;
                for (int i = 0; i < everything.Count; i++)
                {
                    if (!(everything[i] is CASPart))
                    {
                        continue;
                    }
                    CASPart part = (CASPart)everything[i];
                    if (part.BodyType != bodyType || listed.ContainsKey(part.Key))
                    {
                        continue;
                    }
                    if ((part.AgeGenderSpecies & GrownUpAges) == CASAgeGenderFlags.None)
                    {
                        continue;   // made for babies, toddlers or children only
                    }

                    // The same question EA asks, with the Sim's age added to the part (a copy:
                    // CASPart is a struct, the part of the game is not changed).
                    CASPart asked = part;
                    asked.AgeGenderSpecies = asked.AgeGenderSpecies | age;
                    if (!OutfitUtils.PartMatchesSim(builder, category, asked))
                    {
                        continue;
                    }
                    if (added == null)
                    {
                        added = new ArrayList();
                    }
                    added.Add(part);
                    listed[part.Key] = true;
                }

                if (added == null)
                {
                    return parts;
                }
                ArrayList result = new ArrayList(parts.Count + added.Count);
                result.AddRange(parts);
                result.AddRange(added);
                return result;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASAllAges.Extend", bcError);
                return parts;   // never break the catalog: EA's list
            }
        }
    }
}
