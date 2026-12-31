// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * "CAS options" in the BetterCAS menu: the switches of BetterCAS, in a window of
     * their own. They used to be the first rows of "Hide by pack", which now only lists
     * packs.
     *
     *   - Custom content first    (BetterCASCustomFirst)
     *   - Show custom content     (the "custom content" pack of the HideList: shown / hidden)
     *   - Color swatches          (BetterCASSwatches)
     *   - Color swatches: selected garment only (BetterCASSwatches.SelectedOnly)
     *   - Clothes of all ages     (BetterCASAllAges)
     *   - All clothes in every category (BetterCASAllClothes)
     *   - Mermaids: scales on the legs on land (BetterCASMermaidOutfits.LegScales)
     *   - Pack icons on the pictures (BetterCASPackBadges)
     *   - Face slider values next to their names (BetterCASSliderTools.ShowValues)
     *
     * Same window as "Hide by pack" (EA's own list window): one row per option with its
     * state, the player checks the options to switch and confirms. Each option keeps its
     * own storage, saved with the game as before, and the game's options file keeps them
     * too, so that they stay as chosen whether the game is saved or not (BetterCASSettings).
     *
     * To add an option: one line in Build() and one case in Switch().
     */
    internal static class BetterCASOptions
    {
        private const string Prefix = "BetterCAS/Options:";

        private const int CustomFirstId = 1;
        private const int ShowCustomId = 2;
        private const int SwatchesId = 3;
        private const int AllAgesId = 4;
        private const int PackIconsId = 5;
        private const int SwatchesSelectedId = 6;
        private const int SliderValuesId = 7;
        private const int AllClothesId = 8;
        private const int MermaidScalesId = 9;

        private static bool sQueued;
        private static bool sOpen;

        private sealed class Option
        {
            public readonly int Id;
            public readonly string Name;
            public readonly bool On;

            public Option(int id, string name, bool on)
            {
                Id = id;
                Name = name;
                On = on;
            }
        }

        // Called by the BetterCAS menu. The window is modal: never open it inside the click.
        internal static void RequestOpen()
        {
            if (sQueued || sOpen)
            {
                return;
            }
            sQueued = true;
            try
            {
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    sQueued = false;
                    ShowPicker();
                }));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOptions.RequestOpen", bcError);
                sQueued = false;
            }
        }

        // The options and their state now. The names are the ones the rows had in
        // "Hide by pack" (already translated).
        private static List<Option> Build()
        {
            List<Option> options = new List<Option>();
            options.Add(new Option(CustomFirstId,
                BetterCASText.Get("BetterCAS/HidePacks:CustomFirst", "Custom content first"),
                BetterCASCustomFirst.Enabled));
            options.Add(new Option(ShowCustomId,
                BetterCASText.Get(Prefix + "ShowCustom", "Show custom content"),
                !BetterCASHideListData.IsPackIdHidden(BetterCASHideListData.PackCustom)));
            options.Add(new Option(SwatchesId,
                BetterCASText.Get("BetterCAS/HidePacks:Swatches", "Color swatches when hovering a garment"),
                BetterCASSwatches.Enabled));
            options.Add(new Option(SwatchesSelectedId,
                BetterCASText.Get(Prefix + "SwatchesSelected", "Color swatches: selected garment only"),
                BetterCASSwatches.SelectedOnly));
            options.Add(new Option(AllAgesId,
                BetterCASText.Get("BetterCAS/HidePacks:AllAges", "Clothes of all ages (teen to elder)"),
                BetterCASAllAges.Enabled));
            options.Add(new Option(AllClothesId,
                BetterCASText.Get(Prefix + "AllClothes", "All clothes in every category"),
                BetterCASAllClothes.Enabled));
            if (GameUtils.IsInstalled(ProductVersion.EP10))
            {
                options.Add(new Option(MermaidScalesId,
                    BetterCASText.Get(Prefix + "MermaidScales", "Mermaids: scales on the legs on land"),
                    BetterCASMermaidOutfits.LegScales));
            }
            options.Add(new Option(PackIconsId,
                BetterCASText.Get(Prefix + "PackIcons", "Pack icons on the pictures"),
                BetterCASPackBadges.Shown));
            options.Add(new Option(SliderValuesId,
                BetterCASText.Get(Prefix + "SliderValues", "Face slider values next to their names"),
                BetterCASSliderTools.ShowValues));
            return options;
        }

        private static void Switch(int id)
        {
            switch (id)
            {
                case CustomFirstId:
                    BetterCASCustomFirst.Toggle();
                    break;
                case ShowCustomId:
                    BetterCASHideListData.SetPackHidden(BetterCASHideListData.PackCustom,
                        !BetterCASHideListData.IsPackIdHidden(BetterCASHideListData.PackCustom));
                    break;
                case SwatchesId:
                    BetterCASSwatches.Toggle();
                    break;
                case SwatchesSelectedId:
                    BetterCASSwatches.ToggleSelectedOnly();
                    break;
                case AllAgesId:
                    BetterCASAllAges.Toggle();
                    break;
                case AllClothesId:
                    BetterCASAllClothes.Toggle();
                    break;
                case MermaidScalesId:
                    BetterCASMermaidOutfits.ToggleLegScales();
                    BetterCASOccultExtras.LookAgain();
                    break;
                case PackIconsId:
                    BetterCASPackBadges.Toggle();
                    break;
                case SliderValuesId:
                    BetterCASSliderTools.ToggleValues();
                    break;
            }
        }

        private static void ShowPicker()
        {
            if (sOpen)
            {
                return;
            }
            sOpen = true;
            string title = BetterCASText.Get("BetterCAS/Menu:Options", "CAS options");
            try
            {
                List<Option> options = Build();
                string yesText = BetterCASText.Get("BetterCAS/Caption/Basics:Yes", "Yes");
                string noText = BetterCASText.Get("BetterCAS/Caption/Basics:No", "No");

                List<ObjectPicker.RowInfo> rows = new List<ObjectPicker.RowInfo>();
                foreach (Option option in options)
                {
                    List<ObjectPicker.ColumnInfo> columns = new List<ObjectPicker.ColumnInfo>();
                    columns.Add(new ObjectPicker.ImageAndTextColumn("glb_i_cc", option.Name, 36f));
                    columns.Add(new ObjectPicker.TextColumn(option.On ? yesText : noText));
                    rows.Add(new ObjectPicker.RowInfo(option, columns));
                }

                ObjectPicker.TabInfo tab = new ObjectPicker.TabInfo(string.Empty, title, rows);
                tab.MinRowHeight = 44U;
                List<ObjectPicker.TabInfo> tabs = new List<ObjectPicker.TabInfo>();
                tabs.Add(tab);

                List<ObjectPicker.HeaderInfo> headers = new List<ObjectPicker.HeaderInfo>();
                headers.Add(new ObjectPicker.HeaderInfo(string.Empty, BetterCASText.Get(Prefix + "Column", "Option"), 330));
                headers.Add(new ObjectPicker.HeaderInfo(string.Empty,
                    BetterCASText.Get("BetterCAS/HidePacks:ColumnState", "Status"), 110));

                List<ObjectPicker.RowInfo> chosen = BetterCASPackPicker.Run(title,
                    BetterCASText.Get(Prefix + "OkTooltip", "Switch the checked options"),
                    HideListText.Get("Cancel", "Cancel"), tabs, headers, Math.Max(2, options.Count));
                if (chosen == null || chosen.Count == 0)
                {
                    return;
                }

                List<int> switched = new List<int>();
                foreach (ObjectPicker.RowInfo row in chosen)
                {
                    Option option = row != null ? row.Item as Option : null;
                    if (option != null && !switched.Contains(option.Id))
                    {
                        switched.Add(option.Id);
                    }
                }
                if (switched.Count == 0)
                {
                    return;
                }
                foreach (int id in switched)
                {
                    Switch(id);
                }
                BetterCASSettings.Store();   // they follow the player, saved or not

                // The new states, then the note about the lists (a CAS category is never
                // reset during a modal window: it freezes).
                string done = string.Empty;
                foreach (Option option in Build())
                {
                    if (switched.Contains(option.Id))
                    {
                        done += option.Name + ": " + (option.On ? yesText : noText) + "\n";
                    }
                }
                done += "\n" + BetterCASText.Get(Prefix + "Done",
                    "Options updated.\nChange CAS category if the lists do not refresh right away.");
                SimpleMessageDialog.Show(title, done);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOptions.ShowPicker", bcError);
            }
            finally
            {
                sOpen = false;
            }
        }
    }
}
