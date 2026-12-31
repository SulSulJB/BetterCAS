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
     * "All clothes in every category" (CAS options): the Clothing catalog of an outfit
     * category (swimwear...) also lists the clothes and accessories of the other usual
     * categories. Off until the player switches it on.
     *
     *   1. The catalog. BetterCASWorkClothes already did it for the work outfit: its Mask()
     *      answers the same wider categories for every usual category while this option is on.
     *      The game's own clothes of the category come first, the added ones after them.
     *   2. The tabs (Tops, Bottoms, Outfits, Shoes, Accessories). The game hides a tab with
     *      nothing in the category, and leaves it at once when it is opened: see
     *      BetterCASClothingTabs below.
     *   3. The clothes stay on the Sim. Each time an outfit is left, the game's
     *      CASLogic.PropagatePhysicalProperties rebuilds the Sim's other outfits and passes
     *      them through OutfitUtils.MakePartsCategoryAppropriate, which takes off every part
     *      that is not marked for the category and puts a random one on: everyday trousers
     *      in the swimwear would become a random swimsuit. Keeps() says which parts stay. It is
     *      asked by BetterCASAllAgesKeep, which already replaces that function.
     *      The game uses the same function to MAKE the outfit of a category from the one on
     *      screen or from the everyday one: nothing is kept there, or a new swimwear would be
     *      the everyday clothes. The two are told apart by the step on the call stack, as
     *      BetterCASHairColors does (Ts3Fixes's version of the step is recognised too).
     *
     * The work outfit needed the third point as well: its catalog has always listed the other
     * categories, and those clothes were replaced when another outfit was left afterwards.
     *
     * Switched off again: the catalog is the game's, and the clothes already chosen this way
     * still stay on the Sims (sUsed), instead of being replaced at the next visit.
     *
     * Not changed: the special categories (naked, singed, towel, martial arts...), babies,
     * Create-a-Pet, hair, makeup.
     */
    internal static class BetterCASAllClothes
    {
        [PersistableStatic]
        private static bool sEnabled;
        [PersistableStatic]
        private static bool sUsed;      // switched on at least once

        internal static bool Enabled
        {
            get { return sEnabled; }
        }

        internal static bool Used
        {
            get { return sUsed || sEnabled; }
        }

        internal static void Toggle()
        {
            sEnabled = !sEnabled;
            sUsed = true;
        }

        // From the options file: once used in a game, used in all of them.
        internal static void MarkUsed()
        {
            sUsed = true;
        }

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo BuilderField = typeof(CASLogic).GetField("mBuilder", InstanceFlags);

        // What Keeps() found out about the step under way, once for a whole outfit.
        internal enum Step
        {
            NotAsked,
            Rebuilding,
            Other
        }

        // true: a part of another usual category, on an outfit the game is only rebuilding.
        internal static bool Keeps(SimBuilder builder, OutfitCategories category, CASPart part, ref Step step)
        {
            try
            {
                if (step == Step.Other)
                {
                    return false;
                }
                bool work = category == OutfitCategories.Career;
                if (!work && !(Used && BetterCASWorkClothes.IsUsual((uint)category)))
                {
                    return false;
                }
                if (!BetterCASWorkClothes.IsClothes(part.BodyType)
                    && !(Used && BodyTypeCategoryUtils.IsTypeAccessory(part.BodyType)))
                {
                    return false;
                }
                if (builder.Species != CASAgeGenderFlags.Human
                    || OutfitUtils.PartMatchesSim(builder, (uint)category, part, false))
                {
                    return false;   // a part of the category: the game keeps it itself
                }
                if (step == Step.NotAsked)
                {
                    step = IsRebuilding(builder) ? Step.Rebuilding : Step.Other;
                    if (step == Step.Other)
                    {
                        return false;
                    }
                }
                // The game's question for the wider categories; with "Clothes of all ages", for
                // the Sim's age too (the builder is the one of the Sim on screen here).
                return OutfitUtils.PartMatchesSim(builder, BetterCASWorkClothes.Every, BetterCASAllAges.ForSim(part));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASAllClothes.Keeps", bcError);
                return false;   // the game's way
            }
        }

        private static bool IsRebuilding(SimBuilder builder)
        {
            CASLogic logic = CASLogic.GetSingleton();
            return logic != null && (object)BuilderField != null
                && object.ReferenceEquals(BuilderField.GetValue(logic), builder)
                && BetterCASHairColors.FromPropagation();
        }
    }

    /*
     * The tabs of the Clothing catalog: EA's CASClothingCategory.HideUnusedIcons, step for step
     * (UI.dll, the same in games 1.67 and 1.69 and in CmarNYC's), with two changes:
     *   - a tab shows when the catalog has something to list in it: the categories asked for
     *     are BetterCASWorkClothes.Mask()'s, the game's own when nothing is widened;
     *   - the parts are looked at once for all the tabs, up to the first of each. The game makes
     *     the whole list of every tab, each time a tab is opened, only to see whether it is empty.
     *     A tab with nothing found is still asked to the game: another mod may answer for it.
     */
    internal static class BetterCASClothingTabs
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo HolderField = typeof(CASClothingCategory).GetField("mCategoryButtonHolder", InstanceFlags);
        private static readonly FieldInfo HumanField = typeof(CASClothingCategory).GetField("mbIsHuman", InstanceFlags);
        private static readonly FieldInfo ModelField = typeof(CASClothingCategory).GetField("mModel", InstanceFlags);
        private static readonly FieldInfo StyleCategoryField = typeof(CASClothingCategory).GetField("mCurrentStyleCategory", InstanceFlags);
        private static readonly FieldInfo CasPartsField = typeof(CASLogic).GetField("mCasParts", InstanceFlags);
        private static readonly FieldInfo BuilderField = typeof(CASLogic).GetField("mBuilder", InstanceFlags);

        // In the order of CASClothingCategory.Category.
        private static readonly FieldInfo[] ButtonFields = new FieldInfo[]
        {
            typeof(CASClothingCategory).GetField("mTopsButton", InstanceFlags),
            typeof(CASClothingCategory).GetField("mBottomsButton", InstanceFlags),
            typeof(CASClothingCategory).GetField("mOutfitsButton", InstanceFlags),
            typeof(CASClothingCategory).GetField("mShoesButton", InstanceFlags),
            typeof(CASClothingCategory).GetField("mHorseBridlesButton", InstanceFlags),
            typeof(CASClothingCategory).GetField("mHorseSaddleButton", InstanceFlags),
            typeof(CASClothingCategory).GetField("mAccessoriesButton", InstanceFlags)
        };

        private const int Bridles = 4;
        private const int Saddle = 5;
        private const int Accessories = 6;

        // EA: CASClothingCategory.GetBodyTypeFromCategory.
        private static readonly BodyTypes[] TabTypes = new BodyTypes[]
        {
            BodyTypes.UpperBody, BodyTypes.LowerBody, BodyTypes.FullBody, BodyTypes.Shoes,
            (BodyTypes)51, (BodyTypes)52, BodyTypes.Accessories
        };

        // EA's numbers: the middle of the row, the width of a tab, the overlap of two tabs
        // (layout pixels: scaled in Refresh, see BCScale).
        private const float Middle = 159f;
        private const float TabWidth = 42f;
        private const float Gap = -3f;

        internal static void Refresh(CASClothingCategory controller)
        {
            Window holder = HolderField.GetValue(controller) as Window;
            holder.Visible = false;
            bool human = (bool)HumanField.GetValue(controller);
            bool[] found = Find(controller, human);

            List<Button> shown = new List<Button>();
            Button left = null;   // the tab open now, when it has to go
            for (int tab = 0; tab < ButtonFields.Length; tab++)
            {
                Button button = ButtonFields[tab].GetValue(controller) as Button;
                if (found[tab])
                {
                    button.Visible = true;
                    shown.Add(button);
                    continue;
                }
                button.Visible = false;
                if (button.Selected)
                {
                    left = button;
                }
            }

            // Scaled as the tabs are: at 1 under a scaled interface (4K), the tabs were big
            // and their row small, one over the other (a player's report, 2.2).
            float x = BCScale.S(Middle - shown.Count * 0.5f * TabWidth - (shown.Count - 1f) * 0.5f * Gap);
            foreach (Button button in shown)
            {
                button.Position = new Vector2(x, button.Position.y);
                x += BCScale.S(TabWidth + Gap);
            }

            if (left != null && !left.Visible)
            {
                // EA goes to the Tops (to the bridles for an animal). Already there: nothing
                // else to open (EA's own code would call itself without end).
                CASClothingCategory.Category first = human
                    ? CASClothingCategory.Category.Tops : (CASClothingCategory.Category)Bridles;
                if (CASClothingCategory.CurrentTypeCategory != first)
                {
                    controller.SetTypeCategory(first);
                }
            }
            holder.Visible = shown.Count > 1;
        }

        // EA: CASClothingCategory.IsValidClothingCategory.
        private static bool IsFor(int tab, bool human)
        {
            return tab == Accessories || (tab == Bridles || tab == Saddle) != human;
        }

        private static bool[] Find(CASClothingCategory controller, bool human)
        {
            bool[] found = new bool[ButtonFields.Length];
            CASController casController = CASController.Singleton;
            uint category = casController != null && casController.DisableClothingFilter
                ? uint.MaxValue : (uint)(OutfitCategories)StyleCategoryField.GetValue(controller);
            ArrayList accessoryTypes = BetterCASWorkClothes.AccessoryTypes(controller);
            if (human)
            {
                try
                {
                    Look(found, category, accessoryTypes);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASClothingTabs.Look", bcError);   // the game is asked below
                }
            }

            ICASModel model = ModelField.GetValue(controller) as ICASModel;
            for (int tab = 0; tab < found.Length; tab++)
            {
                if (found[tab] || !IsFor(tab, human))
                {
                    continue;
                }
                if (tab != Accessories)
                {
                    found[tab] = model.GetVisibleCASParts(TabTypes[tab], category).Count > 0;
                    continue;
                }
                for (int i = 0; accessoryTypes != null && i < accessoryTypes.Count && !found[tab]; i++)
                {
                    found[tab] = model.GetVisibleCASParts((BodyTypes)accessoryTypes[i], category).Count > 0;
                }
            }
            return found;
        }

        // One look at the game's parts for all the tabs of a human Sim, up to the first of each.
        private static void Look(bool[] found, uint category, ArrayList accessoryTypes)
        {
            CASLogic logic = CASLogic.GetSingleton();
            SimBuilder builder = logic != null ? BuilderField.GetValue(logic) as SimBuilder : null;
            ArrayList everything = logic != null ? CasPartsField.GetValue(logic) as ArrayList : null;
            if (builder == null || everything == null)
            {
                return;
            }
            uint clothes = category == uint.MaxValue ? category : BetterCASWorkClothes.MaskFor(builder, category);
            uint accessories = category == uint.MaxValue || !BetterCASAllClothes.Enabled ? category : clothes;
            logic.AdjustAvailableCategoriesForCASMode(ref clothes);
            logic.AdjustAvailableCategoriesForCASMode(ref accessories);

            int[] tabOf = new int[BetterCASWorkClothes.MostTypes];   // tab + 1; 0: no tab
            int missing = 0;
            for (int tab = 0; tab < Bridles; tab++)
            {
                tabOf[(int)TabTypes[tab]] = tab + 1;
                missing++;
            }
            bool anyAccessory = false;
            for (int i = 0; accessoryTypes != null && i < accessoryTypes.Count; i++)
            {
                int type = (int)(BodyTypes)accessoryTypes[i];
                if (type >= 0 && type < tabOf.Length && tabOf[type] == 0)
                {
                    tabOf[type] = Accessories + 1;
                    anyAccessory = true;
                }
            }
            if (anyAccessory)
            {
                missing++;
            }

            for (int i = 0; i < everything.Count && missing > 0; i++)
            {
                if (!(everything[i] is CASPart))
                {
                    continue;
                }
                CASPart part = (CASPart)everything[i];
                int type = (int)part.BodyType;
                int tab = type >= 0 && type < tabOf.Length ? tabOf[type] - 1 : -1;
                if (tab < 0 || found[tab])
                {
                    continue;
                }
                if (OutfitUtils.PartMatchesSim(builder, tab == Accessories ? accessories : clothes, part))
                {
                    found[tab] = true;
                    missing--;
                }
            }
        }
    }
}
