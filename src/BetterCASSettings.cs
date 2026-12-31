// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.SimIFace;

namespace BetterCAS
{
    /*
     * The options that follow the player, saved or not.
     *
     * The switches of "CAS options", the packs hidden by "Hide by pack" and how far the face
     * and body sliders go were saved with the game only: switched on, then the game quit
     * without saving, they were off again (seen in game). A script mod cannot write a file
     * of its own, but the game keeps its own options (graphics, sound...) in its options
     * file, and its scripts keep numbers of their own there (DeviceConfig.GetProperty,
     * SetProperty, SaveOptions: the game's warnings already shown). BetterCAS keeps these
     * there, as numbers, and the size of the catalogs too (a new game started again at 4 x 4):
     *
     *   BetterCASOptions       one bit per switch (slider values: shown unless its bit is set)
     *   BetterCASHiddenPacks   one bit per pack (the game's pack number; Store and custom
     *                          content on bits 22 and 23)
     *   BetterCASSliderRanges  the face sliders' reach (bits 0-3), the body sliders' (4-7)
     *   BetterCASColumns       the items per row chosen in Clothing (bits 0-3), Hair (4-7),
     *                          Makeup (8-11), the face, eyebrow and beard panels (12-15)
     *   BetterCASRows          the rows chosen, the same way
     *
     * Bit 30 tells a number that was written from one never written (the game answers 0).
     * The save keeps its copy as before (old saves and older BetterCAS read it): when a
     * world is loaded, the options file wins; when it has nothing yet (first run of this
     * version, or its options file reset), the save's options are taken and written there.
     * A catalog size is only written once it is not the smallest: 0 means never chosen, and
     * the first save with a bigger catalog on that screen gives its size (the main menu and a
     * new game, always at the smallest, would otherwise have taken it away from that save).
     * Hidden items, favorites and slider names are lists: they stay in the save.
     */
    internal static class BetterCASSettings
    {
        private const string OptionsKey = "BetterCASOptions";
        private const string PacksKey = "BetterCASHiddenPacks";
        private const string RangesKey = "BetterCASSliderRanges";
        private const string ColumnsKey = "BetterCASColumns";
        private const string RowsKey = "BetterCASRows";
        private const int Written = 1 << 30;

        private const int CustomFirstBit = 1 << 0;
        private const int SwatchesOffBit = 1 << 1;
        private const int SwatchesSelectedBit = 1 << 2;
        private const int AllAgesBit = 1 << 3;
        private const int PackIconsHiddenBit = 1 << 4;
        private const int SliderValuesOffBit = 1 << 5;
        private const int HairColorPerStyleBit = 1 << 6;
        private const int AllClothesBit = 1 << 7;
        private const int AllClothesUsedBit = 1 << 8;
        private const int MermaidScalesOffBit = 1 << 9;

        private const int StoreBit = 1 << 22;
        private const int CustomBit = 1 << 23;
        private const int PackBits = (1 << 22) - 1;   // the game's packs: BaseGame (1) .. EP11 (0x100000)

        private const int SizeBits = 0xFFFF;
        private const int ClothingShift = 0;
        private const int HairShift = 4;
        private const int MakeupShift = 8;
        private const int FaceShift = 12;
        private const int Smallest = 4;               // the game's grids: 4 x 4
        private const int SmallestFaceRows = 3;       // and 4 x 3 for the face panels

        // Whether the last Load went through. Until then nothing is written: what the game
        // holds may then be partly the save's, and writing it would replace the options the
        // file keeps. A Load that fails (at start-up the game may not be ready for every
        // step) is tried again at the next world load: it no longer stops the saving for
        // the whole game, nor does a Store that fails (the next change tries again).
        private static bool sLoaded;

        // At start-up (main menu) and when a world is loaded (after the save gave its values).
        internal static void Load()
        {
            sLoaded = false;
            try
            {
                int options = DeviceConfig.GetProperty(OptionsKey, 0);
                int packs = DeviceConfig.GetProperty(PacksKey, 0);
                int ranges = DeviceConfig.GetProperty(RangesKey, 0);
                bool missing = false;
                if ((options & Written) != 0)
                {
                    ApplyOptions(options);
                }
                else
                {
                    missing = true;
                }
                if ((packs & Written) != 0)
                {
                    ApplyPacks(packs);
                }
                else
                {
                    missing = true;
                }
                if ((ranges & Written) != 0)
                {
                    ApplyRanges(ranges);
                }
                else
                {
                    missing = true;
                }
                int columns = DeviceConfig.GetProperty(ColumnsKey, 0);
                int rows = DeviceConfig.GetProperty(RowsKey, 0);
                ApplySizes(columns, rows);
                if (ColumnsNow(columns) != (columns & SizeBits) || RowsNow(rows) != (rows & SizeBits))
                {
                    missing = true;   // this save has a bigger catalog on a screen never chosen yet
                }
                sLoaded = true;
                if (missing)
                {
                    Store();   // what this save has, from now on for every game
                }
            }
            catch (Exception bcError)
            {
                // The options stay with the save until a Load goes through.
                BetterCASLog.Error("BetterCASSettings.Load", bcError);
            }
        }

        // After the player changed one of them (CAS options, Hide by pack, a slider's reach,
        // the size of a catalog).
        internal static void Store()
        {
            if (!sLoaded)
            {
                return;
            }
            try
            {
                bool changed = Write(OptionsKey, OptionsNow());
                changed |= Write(PacksKey, PacksNow());
                changed |= Write(RangesKey, RangesNow());
                changed |= Write(ColumnsKey, ColumnsNow(DeviceConfig.GetProperty(ColumnsKey, 0)));
                changed |= Write(RowsKey, RowsNow(DeviceConfig.GetProperty(RowsKey, 0)));
                if (changed)
                {
                    DeviceConfig.SaveOptions();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSettings.Store", bcError);
            }
        }

        private static bool Write(string key, int value)
        {
            value |= Written;
            if (DeviceConfig.GetProperty(key, 0) == value)
            {
                return false;
            }
            DeviceConfig.SetProperty(key, value);
            return true;
        }

        private static int OptionsNow()
        {
            int bits = 0;
            if (BetterCASCustomFirst.Enabled)
            {
                bits |= CustomFirstBit;
            }
            if (!BetterCASSwatches.Enabled)
            {
                bits |= SwatchesOffBit;
            }
            if (BetterCASSwatches.SelectedOnly)
            {
                bits |= SwatchesSelectedBit;
            }
            if (BetterCASAllAges.Enabled)
            {
                bits |= AllAgesBit;
            }
            if (!BetterCASPackBadges.Shown)
            {
                bits |= PackIconsHiddenBit;
            }
            if (!BetterCASSliderTools.ShowValues)
            {
                bits |= SliderValuesOffBit;
            }
            if (BetterCASHairColors.Enabled)
            {
                bits |= HairColorPerStyleBit;
            }
            if (BetterCASAllClothes.Enabled)
            {
                bits |= AllClothesBit;
            }
            if (BetterCASAllClothes.Used)
            {
                bits |= AllClothesUsedBit;
            }
            if (!BetterCASMermaidOutfits.LegScales)
            {
                bits |= MermaidScalesOffBit;
            }
            return bits;
        }

        private static void ApplyOptions(int bits)
        {
            if (BetterCASCustomFirst.Enabled != ((bits & CustomFirstBit) != 0))
            {
                BetterCASCustomFirst.Toggle();
            }
            if (BetterCASSwatches.Enabled != ((bits & SwatchesOffBit) == 0))
            {
                BetterCASSwatches.Toggle();
            }
            if (BetterCASSwatches.SelectedOnly != ((bits & SwatchesSelectedBit) != 0))
            {
                BetterCASSwatches.ToggleSelectedOnly();
            }
            if (BetterCASAllAges.Enabled != ((bits & AllAgesBit) != 0))
            {
                BetterCASAllAges.Toggle();
            }
            if (BetterCASPackBadges.Shown != ((bits & PackIconsHiddenBit) == 0))
            {
                BetterCASPackBadges.Toggle();
            }
            if (BetterCASSliderTools.ShowValues != ((bits & SliderValuesOffBit) == 0))
            {
                BetterCASSliderTools.ToggleValues();
            }
            if (BetterCASHairColors.Enabled != ((bits & HairColorPerStyleBit) != 0))
            {
                BetterCASHairColors.Toggle();
            }
            if (BetterCASAllClothes.Enabled != ((bits & AllClothesBit) != 0))
            {
                BetterCASAllClothes.Toggle();
            }
            if ((bits & AllClothesUsedBit) != 0)
            {
                BetterCASAllClothes.MarkUsed();
            }
            if (BetterCASMermaidOutfits.LegScales != ((bits & MermaidScalesOffBit) == 0))
            {
                BetterCASMermaidOutfits.ToggleLegScales();
            }
        }

        private static int PacksNow()
        {
            int bits = 0;
            foreach (int pack in BetterCASHideListData.HiddenPacks)
            {
                int bit = BitOf(pack);
                bits |= bit;
            }
            return bits;
        }

        private static void ApplyPacks(int bits)
        {
            // Each pack the options file knows, hidden or shown as it says; a pack number it
            // cannot hold (none today) keeps what the save says.
            List<int> packs = new List<int>();
            for (int bit = 0; bit < 22; bit++)
            {
                packs.Add(1 << bit);
            }
            packs.Add(BetterCASHideListData.PackStore);
            packs.Add(BetterCASHideListData.PackCustom);
            foreach (int pack in packs)
            {
                bool hidden = (bits & BitOf(pack)) != 0;
                if (BetterCASHideListData.IsPackIdHidden(pack) != hidden)
                {
                    BetterCASHideListData.SetPackHidden(pack, hidden);
                }
            }
        }

        private static int BitOf(int pack)
        {
            if (pack == BetterCASHideListData.PackStore)
            {
                return StoreBit;
            }
            if (pack == BetterCASHideListData.PackCustom)
            {
                return CustomBit;
            }
            if (pack > 0 && (pack & PackBits) == pack && (pack & (pack - 1)) == 0)
            {
                return pack;   // one of the game's packs: its number is one bit
            }
            return 0;
        }

        private static int RangesNow()
        {
            return Clamp(BetterCASSliders.Range) | (Clamp(BetterCASBodySliders.Range) << 4);
        }

        private static void ApplyRanges(int bits)
        {
            int face = bits & 0xF;
            int body = (bits >> 4) & 0xF;
            if (face >= 1)
            {
                BetterCASSliders.Range = face;
            }
            if (body >= 1)
            {
                BetterCASBodySliders.Range = body;
            }
        }

        private static int ColumnsNow(int kept)
        {
            return Size(CASClothingCategoryPatch.ChosenColumns, Smallest, kept, ClothingShift)
                | Size(CASHairPatch_Pagination.ChosenColumns, Smallest, kept, HairShift)
                | Size(CASMakeupPatch_Pagination_RemoveAll.ChosenColumns, Smallest, kept, MakeupShift)
                | Size(BetterCASFacePanels.ChosenColumns, Smallest, kept, FaceShift);
        }

        private static int RowsNow(int kept)
        {
            return Size(CASClothingCategoryPatch.ChosenRows, Smallest, kept, ClothingShift)
                | Size(CASHairPatch_Pagination.ChosenRows, Smallest, kept, HairShift)
                | Size(CASMakeupPatch_Pagination_RemoveAll.ChosenRows, Smallest, kept, MakeupShift)
                | Size(BetterCASFacePanels.ChosenRows, SmallestFaceRows, kept, FaceShift);
        }

        // 0 as long as the smallest size was never changed; the smallest chosen again after a
        // bigger one is a choice, and is kept.
        private static int Size(int chosen, int smallest, int kept, int shift)
        {
            if (chosen <= smallest && ((kept >> shift) & 0xF) == 0)
            {
                return 0;
            }
            return Clamp(chosen) << shift;
        }

        // Each screen brings the size back to what fits on the monitor when it shows it.
        private static void ApplySizes(int columns, int rows)
        {
            CASClothingCategoryPatch.ChosenColumns = Kept(columns, ClothingShift, CASClothingCategoryPatch.ChosenColumns);
            CASClothingCategoryPatch.ChosenRows = Kept(rows, ClothingShift, CASClothingCategoryPatch.ChosenRows);
            CASHairPatch_Pagination.ChosenColumns = Kept(columns, HairShift, CASHairPatch_Pagination.ChosenColumns);
            CASHairPatch_Pagination.ChosenRows = Kept(rows, HairShift, CASHairPatch_Pagination.ChosenRows);
            CASMakeupPatch_Pagination_RemoveAll.ChosenColumns =
                Kept(columns, MakeupShift, CASMakeupPatch_Pagination_RemoveAll.ChosenColumns);
            CASMakeupPatch_Pagination_RemoveAll.ChosenRows =
                Kept(rows, MakeupShift, CASMakeupPatch_Pagination_RemoveAll.ChosenRows);
            BetterCASFacePanels.ChosenColumns = Kept(columns, FaceShift, BetterCASFacePanels.ChosenColumns);
            BetterCASFacePanels.ChosenRows = Kept(rows, FaceShift, BetterCASFacePanels.ChosenRows);
        }

        private static int Kept(int bits, int shift, int ofTheSave)
        {
            int size = (bits >> shift) & 0xF;
            return size == 0 ? ofTheSave : size;
        }

        private static int Clamp(int range)
        {
            return range < 1 ? 1 : (range > 15 ? 15 : range);
        }
    }
}
