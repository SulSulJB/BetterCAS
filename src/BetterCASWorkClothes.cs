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
     * The work outfit can be made of any clothes.
     *
     * Every garment says which outfit categories it is for (everyday, formal, sleepwear...).
     * For the work outfit EA lists only the clothes marked "career", which few clothes
     * are: the catalog of the work outfit was much shorter than the others.
     *
     * Here, while the catalog shows the work outfit, the clothes of the everyday, formal,
     * sleepwear, swimwear, athletic and outerwear categories are added to EA's list. The
     * question asked for each garment is EA's own (OutfitUtils.PartMatchesSim, which also
     * checks the age, the gender and the species); only the categories asked for are
     * wider. EA has the same idea as a switch of its own that lists every category
     * (CASController.DisableClothingFilter); this file is narrower: the work outfit only,
     * and no special category (naked, singed, towel...).
     *
     * "All clothes in every category" (BetterCASAllClothes.cs, CAS options) does the same for
     * every usual category while it is on, for the accessories too.
     *
     *   - Tops, Bottoms, Shoes and Outfits only, like "Clothes of all ages" (and the
     *     accessories with that option).
     *   - Create-a-Pet is not changed.
     *   - EA's list is never changed: a new list is made.
     *
     * "Clothes of all ages" (BetterCASAllAges.cs) asks Mask() for the categories, so the
     * two work together.
     */
    internal static class BetterCASWorkClothes
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo CurrentPartField = typeof(CASClothingCategory).GetField("mCurrentPart", InstanceFlags);
        private static readonly FieldInfo StyleCategoryField = typeof(CASClothingCategory).GetField("mCurrentStyleCategory", InstanceFlags);
        private static readonly FieldInfo CasPartsField = typeof(CASLogic).GetField("mCasParts", InstanceFlags);
        private static readonly FieldInfo BuilderField = typeof(CASLogic).GetField("mBuilder", InstanceFlags);

        private const OutfitCategories EveryCategory =
            OutfitCategories.Everyday | OutfitCategories.Formalwear | OutfitCategories.Sleepwear
            | OutfitCategories.Swimwear | OutfitCategories.Athletic | OutfitCategories.Outerwear
            | OutfitCategories.Career;

        internal const uint Every = (uint)EveryCategory;

        // More than the game's body types (BodyTypes.Last: 60).
        internal const int MostTypes = 128;

        private static readonly FieldInfo AccessoryTypesField = typeof(CASClothingCategory).GetField("mAccessoryCategories", InstanceFlags);

        // One or more of the usual categories, and nothing else.
        internal static bool IsUsual(uint category)
        {
            return category != 0U && (category & ~Every) == 0U;
        }

        internal static bool IsClothes(BodyTypes type)
        {
            return type == BodyTypes.UpperBody || type == BodyTypes.LowerBody
                || type == BodyTypes.FullBody || type == BodyTypes.Shoes;
        }

        // The body types of the Accessories tab, in the game's order (null: not found).
        internal static ArrayList AccessoryTypes(CASClothingCategory controller)
        {
            return (object)AccessoryTypesField != null ? AccessoryTypesField.GetValue(controller) as ArrayList : null;
        }

        // The categories whose clothes are listed for an outfit of "category": the usual ones
        // too for the work outfit, and for any usual category with "All clothes in every
        // category"; otherwise "category" itself.
        internal static uint Mask(uint category)
        {
            return category == (uint)OutfitCategories.Career || (BetterCASAllClothes.Enabled && IsUsual(category))
                ? Every : category;
        }

        // The same for the Sim on screen: the option leaves a baby the game's list.
        internal static uint MaskFor(SimBuilder builder, uint category)
        {
            bool baby = (builder.Age & CASAgeGenderFlags.AgeMask) == CASAgeGenderFlags.Baby;
            return baby && category != (uint)OutfitCategories.Career ? category : Mask(category);
        }

        // EA's parts of the catalog plus the clothes of the usual categories (work outfit,
        // "All clothes in every category"). Gives back the SAME list when there is nothing to
        // add.
        internal static ArrayList Extend(CASClothingCategory controller, ArrayList parts)
        {
            if (controller == null || parts == null)
            {
                return parts;
            }
            try
            {
                if (CurrentPartField == null || StyleCategoryField == null || CasPartsField == null || BuilderField == null)
                {
                    return parts;
                }
                uint category = (uint)(OutfitCategories)StyleCategoryField.GetValue(controller);
                uint wide = Mask(category);
                if (wide == category || BetterCASPetCatalog.IsPetSession())
                {
                    return parts;
                }
                CASClothingCategory.Category type = CASClothingCategory.CurrentTypeCategory;
                bool accessories = type == CASClothingCategory.Category.Accessories && BetterCASAllClothes.Enabled;
                if (!accessories
                    && type != CASClothingCategory.Category.Tops
                    && type != CASClothingCategory.Category.Bottoms
                    && type != CASClothingCategory.Category.Shoes
                    && type != CASClothingCategory.Category.Outfits)
                {
                    return parts;
                }
                CASController casController = CASController.Singleton;
                if (casController != null && casController.DisableClothingFilter)
                {
                    return parts;   // EA already listed every category
                }
                CASLogic logic = CASLogic.GetSingleton();
                if (logic == null)
                {
                    return parts;
                }
                SimBuilder builder = BuilderField.GetValue(logic) as SimBuilder;
                ArrayList everything = CasPartsField.GetValue(logic) as ArrayList;
                if (builder == null || everything == null || MaskFor(builder, category) == category)
                {
                    return parts;
                }
                logic.AdjustAvailableCategoriesForCASMode(ref wide);
                ArrayList types = new ArrayList();
                if (accessories)
                {
                    ArrayList accessoryTypes = AccessoryTypes(controller);
                    if (accessoryTypes == null)
                    {
                        return parts;
                    }
                    types.AddRange(accessoryTypes);
                }
                else
                {
                    types.Add((BodyTypes)CurrentPartField.GetValue(controller));
                }
                bool[] wanted = new bool[MostTypes];
                foreach (object item in types)
                {
                    wanted[(int)(BodyTypes)item & (MostTypes - 1)] = true;
                }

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
                    if (!wanted[(int)part.BodyType & (MostTypes - 1)] || listed.ContainsKey(part.Key))
                    {
                        continue;
                    }
                    if (!OutfitUtils.PartMatchesSim(builder, wide, part))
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
                return accessories ? ByType(parts, added, types) : Joined(parts, added);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASWorkClothes.Extend", bcError);
                return parts;   // never break the catalog: EA's list
            }
        }

        private static ArrayList Joined(ArrayList parts, ArrayList added)
        {
            ArrayList result = new ArrayList(parts.Count + added.Count);
            result.AddRange(parts);
            result.AddRange(added);
            return result;
        }

        // The Accessories tab lists one type after the other (glasses, earrings...): the parts
        // added go after the game's own of their type.
        private static ArrayList ByType(ArrayList parts, ArrayList added, ArrayList types)
        {
            ArrayList[] groups = new ArrayList[MostTypes];
            foreach (object item in types)
            {
                groups[(int)(BodyTypes)item & (MostTypes - 1)] = new ArrayList();
            }
            ArrayList result = new ArrayList(parts.Count + added.Count);
            ArrayList[] sources = new ArrayList[] { parts, added };
            foreach (ArrayList source in sources)
            {
                foreach (object item in source)
                {
                    ArrayList group = item is CASPart ? groups[(int)((CASPart)item).BodyType & (MostTypes - 1)] : null;
                    (group ?? result).Add(item);   // a store row, an unknown type: first, as they came
                }
            }
            foreach (object item in types)
            {
                int type = (int)(BodyTypes)item & (MostTypes - 1);
                if (groups[type] != null)
                {
                    result.AddRange(groups[type]);
                    groups[type] = null;   // a type named twice is listed once
                }
            }
            return result;
        }
    }
}
