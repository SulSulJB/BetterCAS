// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * HideList, "Hide by pack": hides every item of a base game / expansion / stuff
     * pack, of the Store, or of custom content, in one go.
     *
     * "Hide by pack" in the BetterCAS menu (bottom-right corner of the CAS) opens EA's
     * own list window: one row per pack (icon, name, state). The player checks the packs to switch
     * (hidden <-> shown) and confirms.
     *
     * The choice is saved with the game (BetterCASHideListData.HiddenPacks) and the
     * Hair / Clothing / Makeup / Tattoo catalogs skip the items of hidden packs
     * (BetterCASHideListData.IsHiddenInCatalog). These items never enter the
     * single-item HideList gallery: restoring a pack is done here.
     *
     * This window only lists packs. The switches of BetterCAS (custom content first,
     * clothes of all ages, color swatches) are in "CAS options" (BetterCASOptions.cs).
     */
    internal static class BetterCASHidePacks
    {
        private const string Prefix = "BetterCAS/HidePacks:";

        private static bool sQueued;
        private static bool sOpen;
        private static bool sIntroShownThisSession;

        private static string Text(string name, string fallback)
        {
            return BetterCASText.Get(Prefix + name, fallback);
        }

        private static string Text(string name, string fallback, params object[] values)
        {
            return BetterCASText.Format(Prefix + name, fallback, values);
        }

        // ================================================================ entry point

        // Called by the BetterCAS menu. The dialog is modal: never open it inside the click.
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
                BetterCASLog.Error("BetterCASHidePacks.RequestOpen", bcError);
                sQueued = false;
            }
        }

        // ================================================================ packs

        private sealed class PackInfo
        {
            public readonly int Id;
            public readonly string Name;
            public readonly string IconName;

            public PackInfo(int id, string name, string iconName)
            {
                Id = id;
                Name = name;
                IconName = iconName;
            }
        }

        // English names, used only when the game has no text for a pack.
        private static string FallbackName(ProductVersion version)
        {
            switch (version)
            {
                case ProductVersion.BaseGame: return "Base Game";
                case ProductVersion.EP1: return "World Adventures";
                case ProductVersion.SP1: return "High-End Loft Stuff";
                case ProductVersion.EP2: return "Ambitions";
                case ProductVersion.SP2: return "Fast Lane Stuff";
                case ProductVersion.EP3: return "Late Night";
                case ProductVersion.SP3: return "Outdoor Living Stuff";
                case ProductVersion.EP4: return "Generations";
                case ProductVersion.SP4: return "Town Life Stuff";
                case ProductVersion.EP5: return "Pets";
                case ProductVersion.SP5: return "Master Suite Stuff";
                case ProductVersion.EP6: return "Showtime";
                case ProductVersion.SP6: return "Katy Perry's Sweet Treats";
                case ProductVersion.SP7: return "Diesel Stuff";
                case ProductVersion.EP7: return "Supernatural";
                case ProductVersion.EP8: return "Seasons";
                case ProductVersion.SP8: return "70s, 80s & 90s Stuff";
                case ProductVersion.EP9: return "University Life";
                case ProductVersion.EP10: return "Island Paradise";
                case ProductVersion.SP9: return "Movie Stuff";
                case ProductVersion.EP11: return "Into the Future";
                default: return version.ToString();
            }
        }

        // BaseGame, EP1..EPn, SP1..SPn only (the enum also holds flags like Undefined or Store).
        private static bool IsPackCode(string code)
        {
            if (code == "BaseGame")
            {
                return true;
            }
            if (code.Length < 3 || (!code.StartsWith("EP") && !code.StartsWith("SP")))
            {
                return false;
            }
            for (int i = 2; i < code.Length; i++)
            {
                if (code[i] < '0' || code[i] > '9')
                {
                    return false;
                }
            }
            return true;
        }

        // The same text EA shows in its own content filter.
        private static string PackName(ProductVersion version)
        {
            string key;
            if (version == ProductVersion.BaseGame)
            {
                key = "Ui/Caption/BuildBuy/CatalogProductFilter:BaseGame";
            }
            else
            {
                string code = version.ToString();
                if (code.Length == 3)
                {
                    code = code.Replace("P", "P0");   // EP1 -> EP01
                }
                key = "Engine:Caption" + code;
            }
            return LocalizedOr(key, FallbackName(version), true);
        }

        private static string LocalizedOr(string key, string fallback, bool trimEaSuffix)
        {
            try
            {
                string text = Responder.Instance.LocalizationModel.LocalizeString(key);
                if (!string.IsNullOrEmpty(text) && text != key)
                {
                    if (trimEaSuffix)
                    {
                        string remove = Responder.Instance.LocalizationModel.LocalizeString(
                            "Ui/Caption/BuildBuy/CatalogProductFilter:StringToRemoveFromCaptions");
                        if (!string.IsNullOrEmpty(remove) && remove != "Ui/Caption/BuildBuy/CatalogProductFilter:StringToRemoveFromCaptions")
                        {
                            text = text.Replace(remove, string.Empty).Trim();
                        }
                    }
                    if (!string.IsNullOrEmpty(text))
                    {
                        return text;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHidePacks.LocalizedOr", bcError);
            }
            return fallback;
        }

        // Installed packs, then Store, then custom content. A pack that is hidden stays
        // in the list even if it is no longer installed, so it can be shown again.
        private static List<PackInfo> BuildPackList()
        {
            List<PackInfo> packs = new List<PackInfo>();
            // Packs only. The switches that used to be the first rows (custom content
            // first, clothes of all ages, color swatches) are in "CAS options" now
            // (BetterCASOptions.cs).
            foreach (ProductVersion version in Enum.GetValues(typeof(ProductVersion)))
            {
                if (!IsPackCode(version.ToString()))
                {
                    continue;
                }
                bool installed = false;
                try
                {
                    installed = GameUtils.IsInstalled(version);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASHidePacks.BuildPackList", bcError);
                }
                if (!installed && !BetterCASHideListData.IsPackIdHidden((int)version))
                {
                    continue;
                }
                packs.Add(new PackInfo((int)version, PackName(version), "glb_i_cc_" + version));
            }
            packs.Add(new PackInfo(BetterCASHideListData.PackStore,
                LocalizedOr("Ui/Caption/BuildBuy/CatalogProductFilter:Store", "Store content", false), "glb_i_cc_store"));
            packs.Add(new PackInfo(BetterCASHideListData.PackCustom,
                LocalizedOr("Ui/Caption/BuildBuy/CatalogProductFilter:CustomContent", "Custom content", false), "glb_i_cc"));
            return packs;
        }

        // ================================================================ the window

        private static void ShowPicker()
        {
            if (sOpen)
            {
                return;
            }
            sOpen = true;
            string title = Text("Title", "Hide by pack");
            try
            {
                if (!sIntroShownThisSession)
                {
                    SimpleMessageDialog.Show(title, Text("Intro",
                        "Check the packs to hide, or to show again, then confirm.\n\n" +
                        "The content of a hidden pack disappears from the Hair, Clothing, Makeup and Tattoos lists. " +
                        "Open this window again to show it back. Nothing is deleted."));
                    sIntroShownThisSession = true;
                }

                List<PackInfo> packs = BuildPackList();
                string hiddenText = Text("Hidden", "Hidden");
                string shownText = Text("Shown", "Shown");

                List<ObjectPicker.RowInfo> rows = new List<ObjectPicker.RowInfo>();
                foreach (PackInfo pack in packs)
                {
                    List<ObjectPicker.ColumnInfo> columns = new List<ObjectPicker.ColumnInfo>();
                    columns.Add(new ObjectPicker.ImageAndTextColumn(pack.IconName, pack.Name, 36f));
                    columns.Add(new ObjectPicker.TextColumn(BetterCASHideListData.IsPackIdHidden(pack.Id) ? hiddenText : shownText));
                    rows.Add(new ObjectPicker.RowInfo(pack, columns));
                }

                ObjectPicker.TabInfo tab = new ObjectPicker.TabInfo(string.Empty, title, rows);
                tab.MinRowHeight = 44U;
                List<ObjectPicker.TabInfo> tabs = new List<ObjectPicker.TabInfo>();
                tabs.Add(tab);

                List<ObjectPicker.HeaderInfo> headers = new List<ObjectPicker.HeaderInfo>();
                headers.Add(new ObjectPicker.HeaderInfo(string.Empty, Text("ColumnPack", "Pack"), 330));
                headers.Add(new ObjectPicker.HeaderInfo(string.Empty, Text("ColumnState", "Status"), 110));

                List<ObjectPicker.RowInfo> chosen = BetterCASPackPicker.Run(title,
                    Text("OkTooltip", "Hide / show the checked packs"), HideListText.Get("Cancel", "Cancel"),
                    tabs, headers, Math.Max(2, packs.Count));
                if (chosen == null || chosen.Count == 0)
                {
                    return;
                }

                List<int> toggled = new List<int>();
                foreach (ObjectPicker.RowInfo row in chosen)
                {
                    PackInfo pack = row != null ? row.Item as PackInfo : null;
                    if (pack != null && !toggled.Contains(pack.Id))
                    {
                        toggled.Add(pack.Id);
                    }
                }

                if (toggled.Count == 0)
                {
                    return;
                }

                if (!TwoButtonDialog.Show(
                    Text("Confirm", "Switch the state of [0] pack(s)? (hidden becomes shown, shown becomes hidden)", toggled.Count),
                    HideListText.Get("Yes", "Yes"), HideListText.Get("No", "No")))
                {
                    return;
                }

                foreach (int id in toggled)
                {
                    BetterCASHideListData.SetPackHidden(id, !BetterCASHideListData.IsPackIdHidden(id));
                }
                BetterCASSettings.Store();   // they follow the player, saved or not

                // Never force a CAS category reset during a modal transition (freezes).
                SimpleMessageDialog.Show(title,
                    Text("Done", "[0] pack(s) updated.\nChange CAS category if the lists do not refresh right away.", toggled.Count));
            }
            catch (Exception ex)
            {
                SimpleMessageDialog.Show(title,
                    Text("OpenError", "The Hide by pack window could not open. Nothing was changed.") + " (" + ex.GetType().Name + ")");
            }
            finally
            {
                sOpen = false;
            }
        }
    }

    /*
     * "Custom content first": the Clothing, Hair and Makeup lists show the player's custom
     * content before EA's, each group keeping its own order. Switched in "CAS options"
     * (BetterCASOptions.cs). Saved with the game, like the HideList.
     *
     * "Custom content" is what EA's own content filter calls so (not Store content).
     */
    internal static class BetterCASCustomFirst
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

        internal static bool IsCustom(ResourceKey key)
        {
            return key != ResourceKey.kInvalidResourceKey
                && BetterCASHideListData.PackOf(key) == BetterCASHideListData.PackCustom;
        }

        // A new list: the custom parts, then everything else (Store rows included) in its
        // own order. The given list is never changed (it can belong to the game).
        internal static ArrayList MoveCustomFirst(ArrayList list)
        {
            if (!sEnabled || list == null || list.Count < 2)
            {
                return list;
            }
            ArrayList custom = new ArrayList();
            ArrayList rest = new ArrayList();
            foreach (object item in list)
            {
                if (item is CASPart && IsCustom(((CASPart)item).Key))
                {
                    custom.Add(item);
                }
                else
                {
                    rest.Add(item);
                }
            }
            if (custom.Count == 0 || rest.Count == 0)
            {
                return list;
            }
            custom.AddRange(rest);
            return custom;
        }

        // In place; the first "start" items (EA's "None" tile) stay where they are.
        internal static void MoveCustomFirst(List<CASPart> list, int start)
        {
            if (!sEnabled || list == null || list.Count - start < 2)
            {
                return;
            }
            List<CASPart> custom = new List<CASPart>();
            List<CASPart> rest = new List<CASPart>();
            for (int i = start; i < list.Count; i++)
            {
                if (IsCustom(list[i].Key))
                {
                    custom.Add(list[i]);
                }
                else
                {
                    rest.Add(list[i]);
                }
            }
            if (custom.Count == 0 || rest.Count == 0)
            {
                return;
            }
            list.RemoveRange(start, list.Count - start);
            list.AddRange(custom);
            list.AddRange(rest);
        }
    }

    // EA's picker dialog; a subclass because StartModal is protected.
    internal sealed class BetterCASPackPicker : ObjectPickerDialog
    {
        private BetterCASPackPicker(string title, string okText, string cancelText, List<ObjectPicker.TabInfo> tabs,
            List<ObjectPicker.HeaderInfo> headers, int maxSelections)
            : base(true, ModalDialog.PauseMode.PauseSimulator, title, okText, cancelText,
                tabs, headers, maxSelections, new Vector2(-1f, -1f), true, null, true, false)
        {
        }

        internal static List<ObjectPicker.RowInfo> Run(string title, string okText, string cancelText,
            List<ObjectPicker.TabInfo> tabs, List<ObjectPicker.HeaderInfo> headers, int maxSelections)
        {
            BetterCASPackPicker dialog = new BetterCASPackPicker(title, okText, cancelText, tabs, headers, maxSelections);
            try
            {
                // EA's title glow does not follow the dialog width: center it again.
                BetterCASNativeRadioPicker.FixTitleGlow(dialog);
                dialog.StartModal();
                return dialog.Result;
            }
            finally
            {
                BetterCASNativeRadioPicker.StopLateNativeFixes();
                dialog.Dispose();
            }
        }
    }
}
