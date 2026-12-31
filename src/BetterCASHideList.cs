// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * HideList gallery: shows the items hidden with a right-click and lets the
     * player restore them.
     *
     * The hidden items are shown in the window of the favorites
     * (BetterCASFavoritesDialog.RunHidden). The window below is kept as a safety net,
     * shown only when that one cannot open (a package without its layout, or a UI mod
     * in the way). It is built on EA's own ObjectPickerDialog (the modal list window).
     * BetterCAS enlarges it and covers EA's list with its own paged grid:
     *   - five category tabs (All, Hair, Clothing, Makeup, Tattoos);
     *   - 4 x 3 square tiles per page, pager "< 1 / 3 >" like Hair, mouse wheel;
     *   - click a tile to select it (blue tint + check mark), "Select all";
     *   - EA's round check button restores the selection.
     * If anything is missing (LAYO, UI API), EA's own list stays usable.
     *
     * It is opened from the BetterCAS menu (BetterCASHideListCornerButton), including
     * in the stylist career's CAS.
     * Hidden items are stored by BetterCASHideListData.
     */
    [TypePatch(typeof(CASCharacterSheet))]
    public class CASCharacterSheetPatch_HideList
    {
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        // Replaces EA CASCharacterSheet.Load: same loading, then binds the corner button.
        private static void Load()
        {
            Layout layout = UIManager.LoadLayoutAndAddToWindow(ResourceKey.CreateUILayoutKey("CASCharacterSheet", 0U), UICategory.CAS);
            FieldInfo layoutField = typeof(CASCharacterSheet).GetField("sCharacterSheetLayout", StaticFlags);
            FieldInfo singletonField = typeof(CASCharacterSheet).GetField("gSingleton", StaticFlags);
            if (layoutField != null)
            {
                layoutField.SetValue(null, layout);
            }

            CASCharacterSheet sheet = layout != null ? layout.GetWindowByExportID(1) as CASCharacterSheet : null;
            if (singletonField != null)
            {
                singletonField.SetValue(null, sheet);
            }
            // EA's own loading is done. The menu is an extra: an error in it must never
            // stop Create-a-Sim from opening.
            try
            {
                BetterCASHideListCornerButton.Attach(sheet);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASCharacterSheet.Load (menu)", bcError);
            }
        }
    }

    // Stylist career CAS: same corner button (the stylist has its own side panel).
    [TypePatch(typeof(CASStylistSheet))]
    public class CASStylistSheetPatch_HideList
    {
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        // Replaces EA CASStylistSheet.Load: same loading, then binds the corner button.
        private static void Load()
        {
            Layout layout = UIManager.LoadLayoutAndAddToWindow(ResourceKey.CreateUILayoutKey("CASStylistSheet", 0U), UICategory.CAS);
            FieldInfo layoutField = typeof(CASStylistSheet).GetField("sStylistSheetLayout", StaticFlags);
            FieldInfo singletonField = typeof(CASStylistSheet).GetField("gSingleton", StaticFlags);
            if (layoutField != null)
            {
                layoutField.SetValue(null, layout);
            }

            CASStylistSheet sheet = layout != null ? layout.GetWindowByExportID(1) as CASStylistSheet : null;
            if (singletonField != null)
            {
                singletonField.SetValue(null, sheet);
            }
            // EA's own loading is done. The menu is an extra: an error in it must never stop
            // the stylist's Create-a-Sim from opening.
            try
            {
                BetterCASHideListCornerButton.Attach(sheet);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASStylistSheet.Load (menu)", bcError);
            }
        }
    }

    // The dresser's Create-a-Sim ("Plan Outfit": BetterCAS's Maternity clothes and Edit
    // uniform, EA's dresser): same corner button (the dresser has its own side panel).
    [TypePatch(typeof(CASDresserSheet))]
    public class CASDresserSheetPatch_HideList
    {
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        // Replaces EA CASDresserSheet.Load: same loading, then binds the corner button.
        private static void Load()
        {
            Layout layout = UIManager.LoadLayoutAndAddToWindow(ResourceKey.CreateUILayoutKey("CASDresserSheet", 0U), UICategory.CAS);
            FieldInfo layoutField = typeof(CASDresserSheet).GetField("sLayout", StaticFlags);
            FieldInfo singletonField = typeof(CASDresserSheet).GetField("gSingleton", StaticFlags);
            if (layoutField != null)
            {
                layoutField.SetValue(null, layout);
            }

            CASDresserSheet sheet = layout != null ? layout.GetWindowByExportID(1) as CASDresserSheet : null;
            if (singletonField != null)
            {
                singletonField.SetValue(null, sheet);
            }
            // EA's own loading is done. The menu is an extra: an error in it must never stop
            // the dresser's Create-a-Sim from opening.
            try
            {
                BetterCASHideListCornerButton.Attach(sheet);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASDresserSheet.Load (menu)", bcError);
            }
        }
    }

    // ==================================================================== texts

    internal static class HideListText
    {
        private const string Prefix = "BetterCAS/HideList:";

        public static string Get(string name, string fallback)
        {
            return BetterCASText.Get(Prefix + name, fallback);
        }

        public static string Format(string name, string fallback, params object[] values)
        {
            return BetterCASText.Format(Prefix + name, fallback, values);
        }

        private static readonly string[] TabKeys = new string[] { "TabAll", "TabHair", "TabClothing", "TabMakeup", "TabTattoos" };
        private static readonly string[] TabFallbacks = new string[] { "All", "Hair", "Clothing", "Makeup", "Tattoos" };

        public static string TabName(int tab)
        {
            return Get(TabKeys[tab], TabFallbacks[tab]);
        }

        // "1 item" / "3 items"
        public static string Count(int count, string oneName, string oneFallback, string manyName, string manyFallback)
        {
            return count > 1 ? Format(manyName, manyFallback, count) : Format(oneName, oneFallback, count);
        }
    }

    // ==================================================================== CAS button + flow

    internal static class BetterCASHideListWindow
    {
        private static bool sPickerQueued;
        private static bool sPickerOpen;
        private static bool sTutorialShownThisSession;

        // Called by the "Hidden items" row of the BetterCAS menu (BetterCASHideListCornerButton).
        internal static void OnOpenClicked(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (args != null)
            {
                args.Handled = true;
            }
            if (sPickerQueued || sPickerOpen)
            {
                return;
            }
            sPickerQueued = true;
            try
            {
                // The dialog is modal: never open it inside the click dispatch.
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    sPickerQueued = false;
                    ShowPicker();
                }));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.OnOpenClicked", bcError);
                sPickerQueued = false;
            }
        }

        // Gives back the hidden items among 'keys' (each one once), all in one go; the
        // number given back. Both Hidden items windows use it.
        internal static int RestoreAll(List<ResourceKey> keys)
        {
            List<ResourceKey> asked = new List<ResourceKey>();
            Dictionary<ResourceKey, bool> seen = new Dictionary<ResourceKey, bool>();
            foreach (ResourceKey key in keys)
            {
                if (!seen.ContainsKey(key) && BetterCASHideListData.IsHidden(key))
                {
                    seen[key] = true;
                    asked.Add(key);
                }
            }
            BetterCASHideListData.Restore(asked);
            int restored = 0;
            foreach (ResourceKey key in asked)
            {
                if (!BetterCASHideListData.IsHidden(key))
                {
                    restored++;
                }
            }
            return restored;
        }

        // Shown the first time Hidden items opens in a session, and by the "?" button:
        // the BetterCAS guide, on its Hidden items topic.
        internal static void ShowTutorial()
        {
            sTutorialShownThisSession = true;
            BetterCASGuide.Show(BetterCASGuide.TopicHiddenItems);
        }

        // EA list row (used only if the BetterCAS grid cannot load): thumbnail only.
        private static ObjectPicker.RowInfo CreateRow(CASPart part)
        {
            ThumbnailKey thumb = new ThumbnailKey(part.Key, -1, (uint)part.BodyType, (uint)part.AgeGenderSpecies, ThumbnailSize.Large);
            ObjectPicker.ThumbColumn photo = new ObjectPicker.ThumbColumn(thumb);
            photo.ImageSize = 96f;
            List<ObjectPicker.ColumnInfo> columns = new List<ObjectPicker.ColumnInfo>();
            columns.Add(photo);
            return new ObjectPicker.RowInfo(part, columns);
        }

        // One EA tab per category (kept even when empty).
        private static void AddTab(List<ObjectPicker.TabInfo> tabs, int tab)
        {
            List<ObjectPicker.RowInfo> rows = new List<ObjectPicker.RowInfo>();
            foreach (CASPart part in BetterCASHideListData.GetPartsForTab(tab))
            {
                if (part.Key != ResourceKey.kInvalidResourceKey && BetterCASHideListData.IsHidden(part.Key))
                {
                    rows.Add(CreateRow(part));
                }
            }
            ObjectPicker.TabInfo info = new ObjectPicker.TabInfo(string.Empty, HideListText.TabName(tab), rows);
            info.MinRowHeight = 110U;
            tabs.Add(info);
        }

        private static void ShowPicker()
        {
            if (sPickerOpen)
            {
                return;
            }
            sPickerOpen = true;
            try
            {
                if (!sTutorialShownThisSession)
                {
                    ShowTutorial();
                }

                List<CASPart> all = BetterCASHideListData.GetPartsForTab(BetterCASHideListData.TabAll);
                if (all.Count == 0)
                {
                    int waiting = BetterCASHideListData.HiddenKeys.Count;
                    SimpleMessageDialog.Show(HideListText.Get("Title", "Hidden items"), waiting == 0
                        ? HideListText.Get("Empty", "No hidden items yet.")
                        : HideListText.Format("NoThumbnails",
                            "[0] hidden item(s) are saved, but their thumbnails are not found yet. " +
                            "Visit their CAS categories, then open Hidden items again. Nothing was changed.", waiting));
                    return;
                }

                // Each window starts with an "XML" button that asks first.
                BetterCASHideListExport.Disarm();

                // The hidden items in the window of the favorites (BetterCASFavoritesWindow.cs):
                // same look, same use. When it cannot be made (a package without its
                // layout), the window below is shown, as before.
                if (BetterCASFavoritesDialog.RunHidden())
                {
                    return;
                }

                List<ObjectPicker.TabInfo> tabs = new List<ObjectPicker.TabInfo>();
                for (int tab = 0; tab < BetterCASNativeRadioPicker.CategoryCount; tab++)
                {
                    AddTab(tabs, tab);
                }
                List<ObjectPicker.HeaderInfo> headers = new List<ObjectPicker.HeaderInfo>();
                headers.Add(new ObjectPicker.HeaderInfo(string.Empty, string.Empty, 400));

                // Max selections = number of UNIQUE hidden items (the All tab repeats them).
                List<ObjectPicker.RowInfo> chosen = BetterCASNativeRadioPicker.ShowHideList(
                    HideListText.Get("Title", "Hidden items"), tabs, headers, Math.Max(2, all.Count));
                if (chosen == null || chosen.Count == 0)
                {
                    return;
                }

                List<ResourceKey> keys = new List<ResourceKey>();
                Dictionary<ResourceKey, bool> listed = new Dictionary<ResourceKey, bool>();   // no walk of 'keys' per row
                foreach (ObjectPicker.RowInfo row in chosen)
                {
                    if (row == null || !(row.Item is CASPart))
                    {
                        continue;
                    }
                    ResourceKey key = ((CASPart)row.Item).Key;
                    if (key != ResourceKey.kInvalidResourceKey && BetterCASHideListData.IsHidden(key) && !listed.ContainsKey(key))
                    {
                        listed[key] = true;
                        keys.Add(key);
                    }
                }
                if (keys.Count == 0)
                {
                    return;
                }

                string prompt = keys.Count == 1
                    ? HideListText.Get("RestorePromptOne", "Restore this item to the CAS catalog?")
                    : HideListText.Format("RestorePromptMany", "Restore these [0] items to the CAS catalog?", keys.Count);
                if (!TwoButtonDialog.Show(prompt, HideListText.Get("Yes", "Yes"), HideListText.Get("No", "No")))
                {
                    return;
                }

                int restored = RestoreAll(keys);

                // Never force a CAS category reset during a modal transition (freezes).
                SimpleMessageDialog.Show(HideListText.Get("Title", "Hidden items"),
                    HideListText.Format("Restored",
                        "[0] item(s) restored.\nChange CAS category if the thumbnails do not refresh right away.", restored));
            }
            catch (Exception ex)
            {
                SimpleMessageDialog.Show(HideListText.Get("Title", "Hidden items"),
                    HideListText.Get("OpenError", "The Hidden items window could not open. Your hidden items were not changed.")
                    + " (" + ex.GetType().Name + ")");
            }
            finally
            {
                sPickerOpen = false;
            }
        }
    }

    // ==================================================================== the dialog

    /*
     * EA's ObjectPickerDialog, enlarged, with the BetterCAS grid on top
     * (LAYO "BetterCASHideListGridEA"; tiles from "BetterCASGridSelectableTile").
     * Selections are kept as ResourceKeys only and never saved.
     */
    internal sealed class BetterCASNativeRadioPicker : ObjectPickerDialog
    {
        internal const int CategoryCount = 5;

        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        // EA UiObjectPicker ids.
        private const uint PickerId = 99576784U;            // 0x05EF6BD0
        private const uint NativeOkayButtonId = 0x05EF6BD1U;

        // BetterCAS grid LAYO ids.
        private const uint GridRootId = 0x0BCA7000U;
        private const uint GridId = 0x0BCA7010U;
        private const uint PageFirstId = 0x0BCA7002U;
        private const uint PagePreviousId = 0x0BCA7003U;
        private const uint PageNextId = 0x0BCA7004U;
        private const uint PageLastId = 0x0BCA7005U;
        private const uint PageTextId = 0x0BCA7006U;
        private const uint SelectionTextId = 0x0BCA7007U;
        private const uint GridRestoreId = 0x0BCA7018U;
        private const uint HelpButtonId = 0x0BCA7019U;
        private const uint CategoryTitleTextId = 0x0BCA7020U;
        private const uint CategoryNextId = 0x0BCA7021U;
        private const uint CategoryPreviousId = 0x0BCA7022U;
        private const uint SelectAllButtonId = 0x0BCA7406U;
        private static readonly uint[] TabButtonIds = new uint[] { 0x0BCA7401U, 0x0BCA7402U, 0x0BCA7403U, 0x0BCA7404U, 0x0BCA7405U };
        private static readonly uint[] WhiteBoxIds = new uint[] { 0x0BCA7030U, 0x0BCA7031U, 0x0BCA7032U, 0x0BCA7033U, 0x0BCA7034U };
        private const uint TileImageId = 0x0BCA7111U;
        private const uint TileMarkId = 0x0BCA7112U;
        // Optional, never shown: a layout can carry the tint of a selected tile in the
        // ShadeColor of this window, so that interface recolors can change it.
        private const uint SelectedTintId = 0x0BCA7113U;
        private const uint DefaultSelectedTint = 0xff9dccffU;

        // 4 columns x 3 rows.
        private const int GridPageSize = 12;

        // Space above the grid for the category tabs (the panel grows upward;
        // the grid itself keeps its place).
        private const float CategoryBandReserve = 50f;
        private const float TabTop = 8f;
        private const float TabHeight = 34f;
        private const float TabGap = 4f;

        // Extra size given to EA's dialog for the 4 x 3 grid.
        private const float ExtraCatalogWidth = 80f;
        private const float ExtraCatalogHeight = 90f;

        private WindowBase mGridRoot;
        private Grid mGrid;
        private WindowBase mNativeTable;
        private Button mNativeOkayButton;
        private bool mNativeOkayWasVisible;
        private bool mOriginalTableVisible;
        private float mGridCellSide;
        private float mWhitePanelCenter = -1f;

        private Button mHelpButton;
        private Button[] mPagerButtons;
        private Button[] mCategoryButtons;     // EA's own (hidden) tabs
        private Button[] mTabButtons;          // BetterCAS tabs
        private Button mSelectAllButton;
        private Button mExportButton;          // "XML": saves the list of hidden items to a file
        private Button mCategoryNextButton;    // fallback when the LAYO has no tabs
        private Button mCategoryPreviousButton;
        private Text mPageText;
        private Text mSelectionText;
        private Color mSelectedTint = new Color(DefaultSelectedTint);
        private Text mCategoryTitle;
        private Text mOriginalNativeTitle;
        private bool mCategoriesReplaced;
        private bool mUseTabs;

        private readonly List<ResourceKey> mCheckedKeys = new List<ResourceKey>();
        private readonly Dictionary<Button, ResourceKey> mGridCellKeys = new Dictionary<Button, ResourceKey>();
        private readonly Dictionary<Button, WindowBase> mGridCellMarks = new Dictionary<Button, WindowBase>();
        private readonly List<Layout> mPageCellLayouts = new List<Layout>();
        private int mGridCategory;
        private int mGridPage;
        private bool mGridActive;
        private bool mGridAccepted;
        private bool mGridClosing;

        private BetterCASNativeRadioPicker(string title, List<ObjectPicker.TabInfo> tabs, List<ObjectPicker.HeaderInfo> headers, int maxSelections)
            : base(true, ModalDialog.PauseMode.PauseSimulator, title,
                HideListText.Get("Restore", "Restore"), HideListText.Get("Cancel", "Cancel"),
                tabs, headers, maxSelections, new Vector2(-1f, -1f), true, null, true, false)
        {
        }

        internal static List<ObjectPicker.RowInfo> ShowHideList(string title, List<ObjectPicker.TabInfo> tabs,
            List<ObjectPicker.HeaderInfo> headers, int maxSelections)
        {
            BetterCASNativeRadioPicker dialog = null;
            try
            {
                dialog = new BetterCASNativeRadioPicker(title, tabs, headers, maxSelections);
                // If the grid cannot load, EA's list stays (mGridActive stays false).
                dialog.TryEnlargeCatalog();
                dialog.TryAttachSelectableGrid();
                dialog.StartModal();
                List<ObjectPicker.RowInfo> result = dialog.mGridActive ? dialog.BuildPickedRowsFromGrid() : dialog.Result;
                return result == null || result.Count == 0 ? null : result;
            }
            finally
            {
                if (dialog != null)
                {
                    // EA's modal owns our appended layouts: never shut them down before it.
                    dialog.CleanupGridBindings();
                    StopLateNativeFixes();
                    dialog.Dispose();
                }
            }
        }

        // ================================================================ enlarging EA's dialog

        // Only the Dialog and the ObjectPicker are resized: every other EA control
        // is anchored (SimpleLayout) and follows by itself. On any problem, both
        // go back to EA's size.
        private void TryEnlargeCatalog()
        {
            Dialog dialog = ModalDialogWindow;
            ObjectPicker picker = dialog != null ? dialog.GetChildByID(PickerId, true) as ObjectPicker : null;
            if (picker == null || picker.ObjectTable == null)
            {
                return;
            }

            Rect beforeDialog = dialog.Area;
            Rect beforePicker = picker.Area;
            if (beforeDialog.Width < 280f || beforeDialog.Height < 150f || beforeDialog.Width > 1200f
                || beforeDialog.Height > 1000f || beforePicker.Width < 150f || beforePicker.Height < 100f)
            {
                return;
            }

            // With one item EA makes a shorter dialog: always give the full grid height
            // (EA dialog 472 + 90 = 562; picker 361 + 90 = 451).
            float dx = ExtraCatalogWidth;
            float dy = Math.Max(ExtraCatalogHeight, Math.Max(562f - beforeDialog.Height, 451f - beforePicker.Height));
            WindowBase screen = dialog.Parent;
            if (screen != null && screen.Area.Width > beforeDialog.Width && screen.Area.Height > beforeDialog.Height)
            {
                dx = Math.Min(dx, screen.Area.Width * 0.90f - beforeDialog.Width);
                dy = Math.Min(dy, screen.Area.Height * 0.90f - beforeDialog.Height);
            }
            if (dx < 20f || dy < 20f)
            {
                return;
            }

            try
            {
                Rect expandedDialog = beforeDialog;
                expandedDialog.Width = beforeDialog.Width + dx;
                expandedDialog.Height = beforeDialog.Height + dy;
                dialog.Area = expandedDialog;

                // Size only, never Position: keeps EA's native margins.
                Rect expandedPicker = picker.Area;
                expandedPicker.Width = beforePicker.Width + dx;
                expandedPicker.Height = beforePicker.Height + dy;
                picker.Area = expandedPicker;

                dialog.CenterInParent();
                RecenterTitleGlow(dialog, picker);
                picker.Invalidate();
                dialog.Invalidate();

                if (dialog.Area.Width < expandedDialog.Width - 2f || dialog.Area.Height < expandedDialog.Height - 2f
                    || picker.Area.Width < expandedPicker.Width - 2f || picker.Area.Height < expandedPicker.Height - 2f)
                {
                    throw new InvalidOperationException("The UI refused the new size.");
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.TryEnlargeCatalog", bcError);
                try
                {
                    picker.Area = beforePicker;
                    dialog.Area = beforeDialog;
                    dialog.CenterInParent();
                }
                catch (Exception bcError2)
                {
                    BetterCASLog.Error("BetterCASHideList.TryEnlargeCatalog (put back)", bcError2);
                }
            }
        }

        // For other BetterCAS pickers (Hide by pack): center the title glow of EA's dialog
        // on its picker, now and again on the dialog's first frames.
        internal static void FixTitleGlow(ObjectPickerDialog picker)
        {
            try
            {
                Dialog modal = picker != null ? picker.ModalDialogWindow : null;
                ObjectPicker objectPicker = modal != null ? modal.GetChildByID(PickerId, true) as ObjectPicker : null;
                if (objectPicker != null)
                {
                    ScheduleLateNativeFixes(modal, objectPicker);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.FixTitleGlow", bcError);
            }
        }

        // The glow behind EA's dialog title is not anchored: it stays centered on
        // the old width. Find it near the top (an id-less 150..420 x 20..80 window)
        // and center it on the picker, like the title.
        private static void RecenterTitleGlow(Dialog dialog, WindowBase picker)
        {
            try
            {
                Vector2 pickerPos;
                if (!GetPositionInAncestor(picker, dialog, out pickerPos))
                {
                    return;
                }
                float target = pickerPos.x + picker.Area.Width * 0.5f;
                List<WindowBase> candidates = new List<WindowBase>();
                CollectChildren(dialog, picker, 0, candidates);
                foreach (WindowBase child in candidates)
                {
                    if (child == null || child.ID != 0U || child is Text || child is Button)
                    {
                        continue;
                    }
                    Vector2 p;
                    if (!GetPositionInAncestor(child, dialog, out p))
                    {
                        continue;
                    }
                    Rect a = child.Area;
                    if (p.y > 40f || a.Height < 20f || a.Height > 80f || a.Width < 150f || a.Width > 420f)
                    {
                        continue;
                    }
                    float delta = target - (p.x + a.Width * 0.5f);
                    if (Math.Abs(delta) > 1f && Math.Abs(delta) < 200f)
                    {
                        child.Position = new Vector2(child.Position.x + delta, child.Position.y);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.RecenterTitleGlow", bcError);
            }
        }

        // The picker itself (tabs, table, our grid) is skipped.
        private static void CollectChildren(WindowBase parent, WindowBase skip, int depth, List<WindowBase> list)
        {
            if (parent == null || depth > 4)
            {
                return;
            }
            for (uint i = 0; i < 64; i++)
            {
                WindowBase child = null;
                try
                {
                    child = parent.GetChildByIndex(i);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASHideList.CollectChildren", bcError);
                }
                if (child == null)
                {
                    break;
                }
                if (ReferenceEquals(child, skip))
                {
                    continue;
                }
                list.Add(child);
                CollectChildren(child, skip, depth + 1, list);
            }
        }

        // EA moves its decorations again AFTER we do, when the modal opens (the
        // simulator is paused, so a Simulator task would not run). Fix the title
        // glow again on the dialog's first frames and when the mouse moves on it.
        private static Dialog sFixModal;
        private static ObjectPicker sFixPicker;
        private static int sFixPasses;

        private static void ScheduleLateNativeFixes(Dialog modal, ObjectPicker picker)
        {
            try
            {
                sFixModal = modal;
                sFixPicker = picker;
                sFixPasses = 0;
                modal.Tick -= OnLateFixTick;
                modal.Tick += OnLateFixTick;
                modal.MouseMove -= OnLateFixMouse;
                modal.MouseMove += OnLateFixMouse;
                WindowBase help = modal.GetChildByID(HelpButtonId, true);
                if (help != null)
                {
                    help.MouseMove -= OnLateFixMouse;
                    help.MouseMove += OnLateFixMouse;
                }
                RecenterTitleGlow(modal, picker);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.ScheduleLateNativeFixes", bcError);
            }
        }

        // Called once the dialog has ended, before it is disposed (this picker and the Hide
        // by pack one): its handlers are taken off, and these statics no longer keep the
        // closed dialog in memory until the next one opens.
        internal static void StopLateNativeFixes()
        {
            Dialog modal = sFixModal;
            sFixModal = null;
            sFixPicker = null;
            if (modal == null)
            {
                return;
            }
            try
            {
                modal.Tick -= OnLateFixTick;
                modal.MouseMove -= OnLateFixMouse;
                WindowBase help = modal.GetChildByID(HelpButtonId, true);
                if (help != null)
                {
                    help.MouseMove -= OnLateFixMouse;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.StopLateNativeFixes", bcError);
            }
        }

        private static void RunLateNativeFixes()
        {
            if (sFixModal != null && sFixPicker != null)
            {
                RecenterTitleGlow(sFixModal, sFixPicker);
            }
        }

        private static void OnLateFixTick(WindowBase sender, UIEventArgs args)
        {
            if (sFixPasses++ > 30)
            {
                try
                {
                    sender.Tick -= OnLateFixTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASHideList.OnLateFixTick", bcError);
                }
                return;
            }
            RunLateNativeFixes();
        }

        private static void OnLateFixMouse(WindowBase sender, UIMouseEventArgs args)
        {
            RunLateNativeFixes();
        }

        // ================================================================ BetterCAS grid

        private void TryAttachSelectableGrid()
        {
            try
            {
                Dialog modal = ModalDialogWindow;
                ObjectPicker picker = modal != null ? modal.GetChildByID(PickerId, true) as ObjectPicker : null;
                WindowBase nativeTable = picker != null ? picker.ObjectTable as WindowBase : null;
                if (nativeTable == null)
                {
                    return;
                }

                Vector2 tablePosition;
                Vector2 pickerPosition;
                if (!GetPositionInAncestor(nativeTable, picker, out tablePosition)
                    || !GetPositionInAncestor(picker, modal, out pickerPosition))
                {
                    return;
                }

                // The grid stays under EA's tabs and inside the picker.
                float innerX = Math.Max(2f, tablePosition.x);
                float innerY = Math.Max(58f, tablePosition.y);
                float availableWidth = picker.Area.Width - innerX - 5f;
                float availableHeight = picker.Area.Height - innerY - 17f;
                float panelCenter = modal.Area.Width * 0.5f;

                // The dialog has a shadow margin on the right, so its middle is off:
                // the pale frame and the title are centered on the picker. That is our axis.
                if (picker.Area.Width > 336f)
                {
                    panelCenter = pickerPosition.x + picker.Area.Width * 0.5f;
                    availableWidth = picker.Area.Width - 16f;
                }
                mWhitePanelCenter = panelCenter;
                ScheduleLateNativeFixes(modal, picker);

                float x = panelCenter - availableWidth * 0.5f;
                float y = pickerPosition.y + innerY + 9f;
                if (availableWidth < 320f || availableHeight < 285f)
                {
                    return;
                }

                Layout layout = UIManager.LoadLayoutAndAddToWindow(ResourceKey.CreateUILayoutKey("BetterCASHideListGridEA", 0U), modal);
                if (layout == null)
                {
                    return;
                }
                WindowBase root = layout.GetWindowByExportID(1) ?? picker.GetChildByID(GridRootId, true);
                if (root == null)
                {
                    return;
                }
                mGridRoot = root;
                BetterCASThemeText.Apply(root);
                root.Visible = false;   // stays hidden unless everything below loads

                WindowBase tintHolder = root.GetChildByID(SelectedTintId, true);
                mSelectedTint = tintHolder != null ? tintHolder.ShadeColor : new Color(DefaultSelectedTint);

                Grid grid = root.GetChildByID(GridId, true) as Grid;
                Button apply = root.GetChildByID(GridRestoreId, true) as Button;
                Text page = root.GetChildByID(PageTextId, true) as Text;
                Text selected = root.GetChildByID(SelectionTextId, true) as Text;
                Button help = root.GetChildByID(HelpButtonId, true) as Button;
                Button categoryNext = root.GetChildByID(CategoryNextId, true) as Button;
                Button categoryPrevious = root.GetChildByID(CategoryPreviousId, true) as Button;
                if (grid == null || apply == null || page == null || selected == null || categoryNext == null || categoryPrevious == null)
                {
                    return;
                }

                uint[] pagerIds = new uint[] { PageFirstId, PagePreviousId, PageNextId, PageLastId };
                Button[] pagers = new Button[pagerIds.Length];
                for (int i = 0; i < pagers.Length; i++)
                {
                    pagers[i] = root.GetChildByID(pagerIds[i], true) as Button;
                    if (pagers[i] == null)
                    {
                        return;
                    }
                }

                // One coordinate system: the private panel. It starts higher to hold
                // the tabs; the grid itself keeps its place.
                root.Position = new Vector2(x, y - CategoryBandReserve);
                Rect rootArea = root.Area;
                rootArea.Width = availableWidth;
                rootArea.Height = availableHeight + CategoryBandReserve;
                root.Area = rootArea;
                CenterOn(root, modal, panelCenter);
                PlaceWhiteBox(root);

                // Square tiles. LAYO gutters: left/right 10 + 10, top/bottom 4 + 4.
                const float gridTop = 8f;
                const float footerReserve = 48f;
                const float horizontalGutters = 20f;
                const float verticalGutters = 8f;
                float byWidth = (availableWidth - 12f) / 4f - horizontalGutters;
                float byHeight = (availableHeight - gridTop - footerReserve) / 3f - verticalGutters;
                float tileSide = (float)Math.Floor(Math.Min(94f, Math.Min(byWidth, byHeight)));
                if (tileSide < 58f)
                {
                    return;
                }
                float columnStep = tileSide + horizontalGutters;
                float rowStep = tileSide + verticalGutters;
                float gridW = 4f * columnStep;
                float gridH = 3f * rowStep;
                float footerY = availableHeight - 36f + CategoryBandReserve;

                Rect gridArea = grid.Area;
                gridArea.Width = gridW;
                gridArea.Height = gridH;
                grid.Area = gridArea;
                float verticalSlack = Math.Max(0f, footerY - CategoryBandReserve - 7f - gridTop - gridH);
                grid.Position = new Vector2((availableWidth - gridW) * 0.5f, gridTop + verticalSlack * 0.5f + CategoryBandReserve);
                grid.ColumnCount = 4;
                grid.RowCount = 3;
                grid.DefaultColumnWidth = columnStep;
                grid.DefaultRowHeight = rowStep;
                mGridCellSide = tileSide;

                // Footer on one line:  [Select all]   « ‹ 1 / 3 › »   [3 selected]
                const float buttonSide = 32f;
                const float buttonGap = 5f;
                const float pageWidth = 56f;
                float groupWidth = 4f * buttonSide + pageWidth + 4f * buttonGap;
                float navX = (availableWidth - groupWidth) * 0.5f;
                float[] pagerXs = new float[]
                {
                    navX,
                    navX + buttonSide + buttonGap,
                    navX + 2f * (buttonSide + buttonGap) + pageWidth + buttonGap,
                    navX + 3f * (buttonSide + buttonGap) + pageWidth + buttonGap
                };
                for (int i = 0; i < pagers.Length; i++)
                {
                    pagers[i].Position = new Vector2(pagerXs[i], footerY);
                    SetSize(pagers[i], buttonSide, buttonSide);
                }
                page.Position = new Vector2(navX + 2f * (buttonSide + buttonGap), footerY + 4f);
                SetSize(page, pageWidth, 24f);

                float rightX = navX + groupWidth + 8f;
                selected.Position = new Vector2(rightX, footerY + 4f);
                SetSize(selected, Math.Max(60f, availableWidth - rightX - 2f), 24f);

                // "Select all" on the left, only if it fits.
                Button selectAll = root.GetChildByID(SelectAllButtonId, true) as Button;
                if (selectAll != null)
                {
                    float selectAllWidth = Math.Min(120f, navX - 10f);
                    bool fits = selectAllWidth >= 84f;
                    selectAll.Visible = fits;
                    if (fits)
                    {
                        selectAll.Position = new Vector2(2f, footerY);
                        SetSize(selectAll, selectAllWidth, buttonSide);
                        mSelectAllButton = selectAll;
                    }
                }
                apply.Visible = false;   // EA's own check button restores

                // "?" at the top right of the dialog.
                Vector2 rootInModal;
                if (help != null && GetPositionInAncestor(root, modal, out rootInModal))
                {
                    const float helpSize = 25f;
                    SetSize(help, helpSize, helpSize);
                    help.Position = new Vector2(modal.Area.Width - helpSize - 36f - rootInModal.x, 17f - rootInModal.y);
                    help.TooltipText = HideListText.Get("HelpTooltip", "Show the Hidden items guide again");
                    help.Visible = true;
                    help.MoveToFront();
                }

                mGrid = grid;
                mNativeTable = nativeTable;
                mOriginalTableVisible = nativeTable.Visible;
                mHelpButton = help;
                mCategoryNextButton = categoryNext;
                mCategoryPreviousButton = categoryPrevious;
                mPagerButtons = pagers;
                mPageText = page;
                mSelectionText = selected;
                mGridCategory = 0;
                mGridPage = 0;

                foreach (Button pager in pagers)
                {
                    pager.Click += OnGridPageClick;
                }
                BetterCASWheelPaging.Attach(grid, OnGridWheelStep);
                if (mHelpButton != null)
                {
                    mHelpButton.Click += OnGridHelpClicked;
                }
                mCategoryPreviousButton.Click += OnCategoryNavigationClicked;
                mCategoryNextButton.Click += OnCategoryNavigationClicked;
                if (mSelectAllButton != null)
                {
                    mSelectAllButton.Click += OnSelectAllClicked;
                }

                // EA's own tab buttons keep their behavior; we also follow them.
                mCategoryButtons = new Button[CategoryCount];
                IList nativeTabs = GetNativeTabList(picker);
                if (nativeTabs != null && nativeTabs.Count == CategoryCount)
                {
                    for (int i = 0; i < CategoryCount; i++)
                    {
                        TabControl tab = nativeTabs[i] as TabControl;
                        if (tab != null && tab.Button != null)
                        {
                            mCategoryButtons[i] = tab.Button;
                            tab.Button.Click += OnNativeGridCategoryClick;
                        }
                    }
                }

                // EA's round check button: its Click goes through OnEnd() (overridden below).
                Button nativeOkay = modal.GetChildByID(NativeOkayButtonId, true) as Button;
                if (nativeOkay == null)
                {
                    throw new InvalidOperationException("EA check button not found.");
                }
                mNativeOkayButton = nativeOkay;
                mNativeOkayWasVisible = nativeOkay.Visible;

                mGridActive = true;
                RenderGridPage();
                nativeTable.Visible = false;
                nativeOkay.Visible = true;
                nativeOkay.Enabled = mCheckedKeys.Count > 0;
                root.Visible = true;
                picker.ShowToggle = false;   // EA's list / grid view button is not needed
                root.MoveToFront();

                // Cosmetic: an unusual UI theme must never remove the grid that just loaded.
                try
                {
                    TryReplaceCategories(root, picker);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASHideList.TryAttachSelectableGrid", bcError);
                    mCategoriesReplaced = false;
                }

                // Now, and once more after EA's StartModal layout.
                AlignVisiblePickerContent();
                QueueFinalPickerAlignment();

                foreach (Button pager in pagers)
                {
                    pager.MoveToFront();
                }
                page.MoveToFront();
                selected.MoveToFront();
                if (mSelectAllButton != null)
                {
                    mSelectAllButton.MoveToFront();
                }

                // LAST: this adds a second copy of the LAYO windows (same ids), so every lookup by
                // id above has to be done before. If it fails, there is simply no XML button.
                mExportButton = CreateExportButton(root, help);
                if (mExportButton != null)
                {
                    mExportButton.Click += OnExportClicked;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.TryAttachSelectableGrid", bcError);
                // EA's list stays available.
                if (mNativeTable != null)
                {
                    mNativeTable.Visible = mOriginalTableVisible;
                }
                if (mNativeOkayButton != null)
                {
                    mNativeOkayButton.Visible = mNativeOkayWasVisible;
                }
                if (mGridRoot != null)
                {
                    mGridRoot.Visible = false;
                }
                mGridActive = false;
            }
        }

        private static IList GetNativeTabList(ObjectPicker picker)
        {
            FieldInfo field = typeof(ObjectPicker).GetField("mTabs", Flags);
            object holder = field != null ? field.GetValue(picker) : null;
            PropertyInfo property = holder != null ? holder.GetType().GetProperty("TabList", Flags) : null;
            return property != null ? property.GetValue(holder, null) as IList : null;
        }

        // BetterCAS white frame (background + 4 borders, first children of the LAYO, under
        // the grid). It covers EA's white background, which keeps room on the right for a
        // scrollbar we never show, with a symmetric frame. It overflows by 1-2 px to hide EA's.
        private static void PlaceWhiteBox(WindowBase root)
        {
            try
            {
                float w = root.Area.Width;
                float h = root.Area.Height;
                float left = -9f;
                float right = w + 9f;
                float top = CategoryBandReserve + 4f;
                float bottom = h + 3f;
                SetBox(root, WhiteBoxIds[0], left, top, right, bottom);
                SetBox(root, WhiteBoxIds[1], left, top, right, top + 1f);
                SetBox(root, WhiteBoxIds[2], left, bottom - 1f, right, bottom);
                SetBox(root, WhiteBoxIds[3], left, top, left + 1f, bottom);
                SetBox(root, WhiteBoxIds[4], right - 1f, top, right, bottom);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.PlaceWhiteBox", bcError);
            }
        }

        private static void SetBox(WindowBase root, uint id, float x1, float y1, float x2, float y2)
        {
            WindowBase w = root.GetChildByID(id, false);
            if (w != null)
            {
                w.Area = new Rect(x1, y1, x2, y2);
                w.Visible = true;
            }
        }

        // ================================================================ categories

        // Five BetterCAS tabs replace EA's tabs and title. If the LAYO has no tabs,
        // a title with two arrows is used instead.
        private void TryReplaceCategories(WindowBase root, ObjectPicker picker)
        {
            if (mGrid == null || mCategoryPreviousButton == null || mCategoryNextButton == null)
            {
                return;
            }
            Text localTitle = root.GetChildByID(CategoryTitleTextId, true) as Text;
            FieldInfo tabsField = typeof(ObjectPicker).GetField("mTabs", Flags);
            FieldInfo titleField = typeof(ObjectPicker).GetField("mSortText", Flags);
            WindowBase nativeTabs = tabsField != null ? tabsField.GetValue(picker) as WindowBase : null;
            Text nativeTitle = titleField != null ? titleField.GetValue(picker) as Text : null;
            if (localTitle == null || nativeTabs == null || nativeTitle == null)
            {
                return;
            }

            mCategoryTitle = localTitle;
            mOriginalNativeTitle = nativeTitle;
            mCategoriesReplaced = true;

            Button[] tabs = new Button[CategoryCount];
            bool allTabs = true;
            for (int i = 0; i < CategoryCount; i++)
            {
                tabs[i] = root.GetChildByID(TabButtonIds[i], true) as Button;
                allTabs &= tabs[i] != null;
            }
            if (allTabs)
            {
                mTabButtons = tabs;
                mUseTabs = true;
                foreach (Button tab in tabs)
                {
                    tab.Click -= OnCategoryTabClicked;
                    tab.Click += OnCategoryTabClicked;
                }
                localTitle.Visible = false;
                mCategoryPreviousButton.Visible = false;
                mCategoryNextButton.Visible = false;
            }

            UpdateCategoryVisuals();
            nativeTabs.Visible = false;
            nativeTitle.Caption = string.Empty;
            nativeTitle.Visible = false;
        }

        private void UpdateCategoryVisuals()
        {
            if (!mCategoriesReplaced)
            {
                return;
            }
            if (mUseTabs)
            {
                UpdateCategoryTabs();
            }
            if (mCategoryTitle != null)
            {
                mCategoryTitle.Caption = HideListText.TabName(mGridCategory);
                mCategoryTitle.Invalidate();
            }
            if (mCategoryPreviousButton != null)
            {
                mCategoryPreviousButton.TooltipText = HideListText.Format("PreviousCategory", "Previous category: [0]",
                    HideListText.TabName((mGridCategory + CategoryCount - 1) % CategoryCount));
            }
            if (mCategoryNextButton != null)
            {
                mCategoryNextButton.TooltipText = HideListText.Format("NextCategory", "Next category: [0]",
                    HideListText.TabName((mGridCategory + 1) % CategoryCount));
            }
            if (mOriginalNativeTitle != null)
            {
                mOriginalNativeTitle.Caption = string.Empty;
                mOriginalNativeTitle.Visible = false;
            }
        }

        // Five tabs of the same width across the panel.
        private void LayoutCategoryTabs()
        {
            if (mTabButtons == null || mGridRoot == null)
            {
                return;
            }
            float width = (mGridRoot.Area.Width - 8f - TabGap * (CategoryCount - 1)) / CategoryCount;
            for (int i = 0; i < CategoryCount; i++)
            {
                Button tab = mTabButtons[i];
                SetSize(tab, width, TabHeight);
                tab.Position = new Vector2(4f + i * (width + TabGap), TabTop);
                tab.Visible = true;
                tab.MoveToFront();
            }
            UpdateCategoryTabs();
        }

        private void UpdateCategoryTabs()
        {
            if (mTabButtons == null)
            {
                return;
            }
            for (int i = 0; i < CategoryCount; i++)
            {
                Button tab = mTabButtons[i];
                int count = BetterCASHideListData.GetPartsForTab(i).Count;
                tab.Caption = HideListText.TabName(i);
                tab.TooltipText = HideListText.TabName(i) + " : "
                    + HideListText.Count(count, "HiddenOne", "[0] hidden item", "HiddenMany", "[0] hidden items");
                tab.Selected = i == mGridCategory;
                tab.Invalidate();
            }
        }

        private void SelectCategory(int category)
        {
            if (mGridCategory != category)
            {
                mGridCategory = category;
                mGridPage = 0;
                RenderGridPage();
            }
            UpdateCategoryVisuals();
        }

        // The click handlers below run inside the game's own event dispatch: an error must
        // never leave them (RenderGridPage even throws on purpose when no tile loads, which
        // only the first build of the grid turns into EA's list). It is written to the log.
        private void OnCategoryTabClicked(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                if (args != null)
                {
                    args.Handled = true;
                }
                if (!mGridActive || mGridClosing || mTabButtons == null)
                {
                    return;
                }
                int index = Array.IndexOf(mTabButtons, sender as Button);
                if (index >= 0)
                {
                    SelectCategory(index);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.OnCategoryTabClicked", bcError);
            }
        }

        private void OnCategoryNavigationClicked(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                if (args != null)
                {
                    args.Handled = true;
                }
                if (!mGridActive || mGridClosing || !mCategoriesReplaced)
                {
                    return;
                }
                // Compared by window (==), not by C# object: the game can hand the same
                // button back as a new object.
                if (sender != null && sender == mCategoryPreviousButton)
                {
                    SelectCategory((mGridCategory + CategoryCount - 1) % CategoryCount);
                }
                else if (sender != null && sender == mCategoryNextButton)
                {
                    SelectCategory((mGridCategory + 1) % CategoryCount);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.OnCategoryNavigationClicked", bcError);
            }
        }

        // EA's own tabs (visible only when the BetterCAS ones could not load).
        private void OnNativeGridCategoryClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                if (!mGridActive || mGridClosing || mCategoryButtons == null)
                {
                    return;
                }
                int index = Array.IndexOf(mCategoryButtons, sender as Button);
                if (index < 0)
                {
                    return;
                }
                if (args != null)
                {
                    args.Handled = true;
                }
                SelectCategory(index);
                AlignVisiblePickerContent();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.OnNativeGridCategoryClick", bcError);
            }
        }

        // ================================================================ alignment

        // Centers the panel on the white frame, then its children in the panel's own
        // coordinates. Called when the grid loads and once more after EA's layout.
        private void AlignVisiblePickerContent()
        {
            Dialog modal = ModalDialogWindow;
            if (!mGridActive || mGridClosing || mGridRoot == null || mGrid == null || modal == null)
            {
                return;
            }

            float target = mWhitePanelCenter > 0f ? mWhitePanelCenter : modal.Area.Width * 0.5f;
            if (!CenterOn(mGridRoot, modal, target))
            {
                return;
            }

            if (ReferenceEquals(mGrid.Parent, mGridRoot))
            {
                mGrid.Position = new Vector2((mGridRoot.Area.Width - mGrid.Area.Width) * 0.5f, mGrid.Position.y);
            }

            if (mUseTabs)
            {
                LayoutCategoryTabs();
            }
            else if (mCategoriesReplaced && mCategoryTitle != null)
            {
                // Title centered, with the two arrows around it.
                const float arrowSize = 25f;
                float titleWidth = Math.Min(230f, mGridRoot.Area.Width - 12f);
                SetSize(mCategoryTitle, titleWidth, 23f);
                mCategoryTitle.Position = new Vector2((mGridRoot.Area.Width - titleWidth) * 0.5f, 12f);
                mCategoryTitle.Visible = true;

                float center = mGridRoot.Area.Width * 0.5f;
                PlaceArrow(mCategoryPreviousButton, arrowSize, center - 113f);
                PlaceArrow(mCategoryNextButton, arrowSize, center + 88f);
            }

            if (mCategoriesReplaced && mOriginalNativeTitle != null)
            {
                mOriginalNativeTitle.Caption = string.Empty;
                mOriginalNativeTitle.Visible = false;
            }
            mGridRoot.Invalidate();
        }

        private static void PlaceArrow(Button arrow, float size, float x)
        {
            if (arrow != null)
            {
                SetSize(arrow, size, size);
                arrow.Position = new Vector2(x, 11f);
                arrow.Visible = true;
                arrow.MoveToFront();
            }
        }

        private void QueueFinalPickerAlignment()
        {
            try
            {
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    // Does nothing if the window has closed in the meantime.
                    try
                    {
                        AlignVisiblePickerContent();
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("BetterCASHideList.QueueFinalPickerAlignment", bcError);
                    }
                }));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.QueueFinalPickerAlignment", bcError);
            }
        }

        // Moves a window horizontally so its center is on targetCenter (dialog coordinates).
        private static bool CenterOn(WindowBase window, Dialog modal, float targetCenter)
        {
            Vector2 position;
            if (window == null || modal == null || window.Area.Width <= 0f || !GetPositionInAncestor(window, modal, out position))
            {
                return false;
            }
            float delta = targetCenter - (position.x + window.Area.Width * 0.5f);
            if (Math.Abs(delta) > modal.Area.Width * 0.5f)
            {
                return false;
            }
            if (Math.Abs(delta) > 0.25f)
            {
                window.Position = new Vector2(window.Position.x + delta, window.Position.y);
                window.Invalidate();
            }
            return true;
        }

        // ================================================================ paging + selection

        private int PageCountFor(int category)
        {
            return Math.Max(1, (BetterCASHideListData.GetPartsForTab(category).Count + GridPageSize - 1) / GridPageSize);
        }

        private void OnGridWheelStep(int step)
        {
            if (!mGridActive || mGridClosing)
            {
                return;
            }
            int target = Math.Max(0, Math.Min(mGridPage + step, PageCountFor(mGridCategory) - 1));
            if (target != mGridPage)
            {
                mGridPage = target;
                RenderGridPage();
                BetterCASWheelPaging.Attach(mGrid, OnGridWheelStep);
            }
        }

        private void OnGridPageClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                if (!mGridActive || mGridClosing || sender == null)
                {
                    return;
                }
                int pages = PageCountFor(mGridCategory);
                if (sender.ID == PageFirstId)
                {
                    mGridPage = 0;
                }
                else if (sender.ID == PagePreviousId)
                {
                    mGridPage--;
                }
                else if (sender.ID == PageNextId)
                {
                    mGridPage++;
                }
                else if (sender.ID == PageLastId)
                {
                    mGridPage = pages - 1;
                }
                mGridPage = Math.Max(0, Math.Min(mGridPage, pages - 1));
                if (args != null)
                {
                    args.Handled = true;
                }
                RenderGridPage();
                BetterCASWheelPaging.Attach(mGrid, OnGridWheelStep);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.OnGridPageClick", bcError);
            }
        }

        private void OnGridHelpClicked(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                if (args != null)
                {
                    args.Handled = true;
                }
                if (mGridActive && !mGridClosing)
                {
                    BetterCASHideListWindow.ShowTutorial();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.OnGridHelpClicked", bcError);
            }
        }

        // "XML" button: asks, then saves the list of hidden items to a file.
        private void OnExportClicked(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                if (args != null)
                {
                    args.Handled = true;
                }
                if (mGridActive && !mGridClosing)
                {
                    BetterCASHideListExport.OnButton();
                    if (mExportButton != null)
                    {
                        mExportButton.Caption = BetterCASHideListExport.Caption;
                        mExportButton.Invalidate();
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.OnExportClicked", bcError);
            }
        }

        // The button has the look of "Select all": a second copy of the LAYO is loaded and
        // only that button is kept (no package change). It sits left of the "?" button.
        // Returns null, and nothing is shown, if anything is missing.
        private Button CreateExportButton(WindowBase root, Button help)
        {
            try
            {
                Window parent = root as Window;
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey("BetterCASHideListGridEA", 0U));
                WindowBase holder = layout != null ? layout.GetWindowByExportID(1) : null;
                Button export = holder != null ? holder.GetChildByID(SelectAllButtonId, true) as Button : null;
                if (parent == null || export == null)
                {
                    return null;
                }

                for (uint i = 0; i < 64; i++)
                {
                    WindowBase child = null;
                    try
                    {
                        child = holder.GetChildByIndex(i);
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("BetterCASHideList.CreateExportButton", bcError);
                    }
                    if (child == null)
                    {
                        break;
                    }
                    if (child.ID != SelectAllButtonId)
                    {
                        child.Visible = false;
                    }
                }

                const float width = 52f;
                const float height = 25f;
                SetSize(holder, width, height);
                holder.Position = new Vector2(help.Position.x - width - 4f, help.Position.y);
                SetSize(export, width, height);
                export.Position = new Vector2(0f, 0f);
                export.Caption = "XML";
                export.TooltipText = HideListText.Get("ExportTooltip", "Save the list of hidden items to an XML file");
                export.Visible = true;
                holder.Visible = true;
                parent.AddChild(holder);
                holder.MoveToFront();
                export.MoveToFront();
                return export;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.CreateExportButton", bcError);
                return null;
            }
        }

        // Select all / unselect all in the shown category.
        private void OnSelectAllClicked(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                if (args != null)
                {
                    args.Handled = true;
                }
                if (!mGridActive || mGridClosing)
                {
                    return;
                }
                List<CASPart> parts = BetterCASHideListData.GetPartsForTab(mGridCategory);
                if (parts.Count == 0)
                {
                    return;
                }
                bool allChecked = AllCheckedInCategory(parts);
                foreach (CASPart part in parts)
                {
                    if (part.Key == ResourceKey.kInvalidResourceKey)
                    {
                        continue;
                    }
                    if (allChecked)
                    {
                        mCheckedKeys.Remove(part.Key);
                    }
                    else if (!mCheckedKeys.Contains(part.Key))
                    {
                        mCheckedKeys.Add(part.Key);
                    }
                }
                Audio.StartSound("ui_tertiary_button");
                RefreshCellVisuals();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.OnSelectAllClicked", bcError);
            }
        }

        private bool AllCheckedInCategory(List<CASPart> parts)
        {
            if (parts == null || parts.Count == 0)
            {
                return false;
            }
            foreach (CASPart part in parts)
            {
                if (!mCheckedKeys.Contains(part.Key))
                {
                    return false;
                }
            }
            return true;
        }

        private void OnGridTileClicked(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                Button tile = sender as Button;
                ResourceKey key;
                if (!mGridActive || mGridClosing || tile == null || !mGridCellKeys.TryGetValue(tile, out key))
                {
                    return;
                }
                if (!mCheckedKeys.Remove(key))
                {
                    mCheckedKeys.Add(key);
                }
                if (args != null)
                {
                    args.Handled = true;
                }
                RefreshCellVisuals();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.OnGridTileClicked", bcError);
            }
        }

        private void RefreshCellVisuals()
        {
            foreach (KeyValuePair<Button, ResourceKey> binding in mGridCellKeys)
            {
                Button tile = binding.Key;
                if (tile == null)
                {
                    continue;
                }
                bool selected = mCheckedKeys.Contains(binding.Value);
                WindowBase marker;
                if (mGridCellMarks.TryGetValue(tile, out marker) && marker != null)
                {
                    marker.Visible = selected;
                    marker.Invalidate();
                }
                tile.TooltipText = selected
                    ? HideListText.Get("TileSelected", "Selected (click to unselect)")
                    : HideListText.Get("TileUnselected", "Click to select this item");
                // Tint on the selected tile (in addition to the check mark).
                try
                {
                    tile.ShadeColor = selected ? mSelectedTint : new Color(0xffffffffU);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASHideList.RefreshCellVisuals", bcError);
                }
                tile.Invalidate();
            }

            int checkedCount = mCheckedKeys.Count;
            if (mSelectionText != null)
            {
                mSelectionText.Caption = checkedCount == 0
                    ? HideListText.Get("NoneSelected", "None selected")
                    : HideListText.Count(checkedCount, "SelectedOne", "[0] selected", "SelectedMany", "[0] selected");
                mSelectionText.Invalidate();
            }
            if (mNativeOkayButton != null)
            {
                mNativeOkayButton.Enabled = checkedCount > 0;
                mNativeOkayButton.TooltipText = checkedCount == 0
                    ? HideListText.Get("SelectAtLeastOne", "Select at least one item")
                    : HideListText.Count(checkedCount, "RestoreOne", "Restore [0] item", "RestoreMany", "Restore [0] items");
            }
            if (mSelectAllButton != null)
            {
                mSelectAllButton.Caption = AllCheckedInCategory(BetterCASHideListData.GetPartsForTab(mGridCategory))
                    ? HideListText.Get("UnselectAll", "Unselect all")
                    : HideListText.Get("SelectAll", "Select all");
                mSelectAllButton.Invalidate();
            }
        }

        private void ClearGridCells()
        {
            foreach (Button tile in mGridCellKeys.Keys)
            {
                if (tile != null)
                {
                    tile.Click -= OnGridTileClicked;
                }
            }
            mGridCellKeys.Clear();
            mGridCellMarks.Clear();
            if (mGrid != null)
            {
                mGrid.ClearAllCells();
            }
            // The tile layouts are kept until the modal is destroyed.
        }

        // Large first; Medium and Small for CC with few pre-made thumbnails.
        // Both key forms (EA and older BetterCAS) are tried.
        private static bool TryAssignCASThumbnail(ImageDrawable drawable, CASPart part)
        {
            if (drawable == null || part.Key == ResourceKey.kInvalidResourceKey)
            {
                return false;
            }
            foreach (ThumbnailSize size in new ThumbnailSize[] { ThumbnailSize.Large, ThumbnailSize.Medium, ThumbnailSize.Small })
            {
                try
                {
                    drawable.Image = UIManager.GetCASThumbnailImage(new ThumbnailKey(part.Key, size, (uint)part.BodyType, (uint)part.AgeGenderSpecies));
                    if (drawable.Image != null)
                    {
                        return true;
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASHideList.TryAssignCASThumbnail", bcError);
                }
                try
                {
                    drawable.Image = UIManager.GetCASThumbnailImage(new ThumbnailKey(part.Key, -1, (uint)part.BodyType, (uint)part.AgeGenderSpecies, size));
                    if (drawable.Image != null)
                    {
                        return true;
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASHideList.TryAssignCASThumbnail", bcError);
                }
            }
            return false;
        }

        private void RenderGridPage()
        {
            if (!mGridActive || mGrid == null)
            {
                return;
            }
            List<CASPart> parts = BetterCASHideListData.GetPartsForTab(mGridCategory);
            int pages = Math.Max(1, (parts.Count + GridPageSize - 1) / GridPageSize);
            mGridPage = Math.Max(0, Math.Min(mGridPage, pages - 1));
            ClearGridCells();
            mGrid.ColumnCount = 4;
            mGrid.RowCount = 3;

            int start = mGridPage * GridPageSize;
            int end = Math.Min(start + GridPageSize, parts.Count);
            ResourceKey tileResource = ResourceKey.CreateUILayoutKey("BetterCASGridSelectableTile", 0U);
            float side = mGridCellSide;
            int loaded = 0;

            for (int index = start; index < end; index++)
            {
                CASPart part = parts[index];
                if (part.Key == ResourceKey.kInvalidResourceKey || !BetterCASHideListData.IsHidden(part.Key))
                {
                    continue;
                }
                try
                {
                    Layout tileLayout = UIManager.LoadLayout(tileResource);
                    Button tile = tileLayout != null ? tileLayout.GetWindowByExportID(1) as Button : null;
                    Window imageWindow = tile != null ? tile.GetChildByID(TileImageId, true) as Window : null;
                    WindowBase marker = tile != null ? tile.GetChildByID(TileMarkId, true) : null;
                    ImageDrawable drawable = imageWindow != null ? imageWindow.Drawable as ImageDrawable : null;
                    if (drawable == null || marker == null)
                    {
                        continue;
                    }

                    // A CC without a thumbnail stays selectable.
                    if (!TryAssignCASThumbnail(drawable, part))
                    {
                        tile.TooltipText = HideListText.Get("NoPreview", "Preview unavailable: item can still be selected");
                    }
                    imageWindow.Visible = true;
                    imageWindow.Invalidate();
                    SetSize(tile, side - 4f, side - 4f);

                    // The button is the click area: the image and the mark must not take the mouse.
                    IgnoreMouseFor(imageWindow);
                    IgnoreMouseFor(marker);
                    marker.Visible = false;
                    // Check mark at the bottom right, 2 px margin.
                    marker.Position = new Vector2(Math.Max(2f, tile.Area.Width - 26f), Math.Max(2f, tile.Area.Height - 26f));
                    marker.MoveToFront();

                    tile.Click += OnGridTileClicked;
                    mGridCellKeys[tile] = part.Key;
                    mGridCellMarks[tile] = marker;
                    mGrid.SetCellWindow((index - start) % 4, (index - start) / 4, tile, true);
                    mPageCellLayouts.Add(tileLayout);
                    loaded++;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASHideList.RenderGridPage", bcError);
                    // One item that fails must not block the gallery.
                }
            }
            if (loaded == 0 && end > start)
            {
                // No tile could load. While the grid is first built, TryAttachSelectableGrid
                // then goes back to EA's list; from a click, the handler only logs it.
                throw new InvalidOperationException("No selectable tile could be loaded.");
            }

            if (mPageText != null)
            {
                mPageText.Caption = (mGridPage + 1) + " / " + pages;
                mPageText.Invalidate();
            }
            if (mPagerButtons != null && mPagerButtons.Length == 4)
            {
                bool previous = mGridPage > 0;
                bool next = mGridPage < pages - 1;
                mPagerButtons[0].Enabled = previous;
                mPagerButtons[1].Enabled = previous;
                mPagerButtons[2].Enabled = next;
                mPagerButtons[3].Enabled = next;
                mPagerButtons[0].TooltipText = BetterCASText.FirstPage;
                mPagerButtons[1].TooltipText = BetterCASText.PreviousPage;
                mPagerButtons[2].TooltipText = BetterCASText.NextPage;
                mPagerButtons[3].TooltipText = BetterCASText.LastPage;
            }
            RefreshCellVisuals();
            mGrid.Invalidate();
        }

        // ================================================================ closing

        // EA's check button calls EndDialog(OkayID), which calls OnEnd(). EA's table
        // is hidden, so we close as Cancel and keep our own selection.
        protected override bool OnEnd(uint endID)
        {
            if (!mGridActive)
            {
                return base.OnEnd(endID);
            }
            bool accepting = endID == OkayID;
            if (accepting && mCheckedKeys.Count == 0)
            {
                return false;
            }
            mGridAccepted = accepting;
            mGridClosing = true;
            return base.OnEnd(CancelID);
        }

        private List<ObjectPicker.RowInfo> BuildPickedRowsFromGrid()
        {
            if (!mGridAccepted || mCheckedKeys.Count == 0)
            {
                return null;
            }
            List<ObjectPicker.RowInfo> result = new List<ObjectPicker.RowInfo>();
            foreach (CASPart part in BetterCASHideListData.GetPartsForTab(BetterCASHideListData.TabAll))
            {
                if (mCheckedKeys.Contains(part.Key) && BetterCASHideListData.IsHidden(part.Key))
                {
                    result.Add(new ObjectPicker.RowInfo(part, new List<ObjectPicker.ColumnInfo>()));
                }
            }
            return result.Count == 0 ? null : result;
        }

        private void CleanupGridBindings()
        {
            mGridClosing = true;
            try
            {
                if (mHelpButton != null)
                {
                    mHelpButton.Click -= OnGridHelpClicked;
                }
                if (mCategoryPreviousButton != null)
                {
                    mCategoryPreviousButton.Click -= OnCategoryNavigationClicked;
                }
                if (mCategoryNextButton != null)
                {
                    mCategoryNextButton.Click -= OnCategoryNavigationClicked;
                }
                if (mSelectAllButton != null)
                {
                    mSelectAllButton.Click -= OnSelectAllClicked;
                }
                if (mExportButton != null)
                {
                    mExportButton.Click -= OnExportClicked;
                }
                Unsubscribe(mTabButtons, OnCategoryTabClicked);
                Unsubscribe(mPagerButtons, OnGridPageClick);
                Unsubscribe(mCategoryButtons, OnNativeGridCategoryClick);
                foreach (Button tile in mGridCellKeys.Keys)
                {
                    if (tile != null)
                    {
                        tile.Click -= OnGridTileClicked;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.CleanupGridBindings", bcError);
            }

            // EA's modal still owns these windows: only drop our references.
            mGridCellKeys.Clear();
            mGridCellMarks.Clear();
            mCategoryTitle = null;
            mCategoryPreviousButton = null;
            mCategoryNextButton = null;
            mTabButtons = null;
            mSelectAllButton = null;
            mExportButton = null;
            mGridRoot = null;
            mGrid = null;
            mPageCellLayouts.Clear();
        }

        // ================================================================ helpers

        private static void Unsubscribe(Button[] buttons, UIEventHandler<UIButtonClickEventArgs> handler)
        {
            if (buttons == null)
            {
                return;
            }
            foreach (Button button in buttons)
            {
                if (button != null)
                {
                    button.Click -= handler;
                }
            }
        }

        private static void SetSize(WindowBase window, float width, float height)
        {
            Rect area = window.Area;
            area.Width = width;
            area.Height = height;
            window.Area = area;
        }

        // IgnoreMouse is not exposed by every UI.dll version: set it by reflection.
        private static bool IgnoreMouseFor(WindowBase window)
        {
            PropertyInfo property = window != null ? window.GetType().GetProperty("IgnoreMouse", Flags) : null;
            if (property == null || !property.CanWrite || property.PropertyType != typeof(bool))
            {
                return false;
            }
            try
            {
                property.SetValue(window, true, null);
                return true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideList.IgnoreMouseFor", bcError);
                return false;
            }
        }

        private static bool GetPositionInAncestor(WindowBase child, WindowBase ancestor, out Vector2 position)
        {
            float x = 0f;
            float y = 0f;
            WindowBase cursor = child;
            for (int depth = 0; cursor != null && depth < 24; depth++)
            {
                if (ReferenceEquals(cursor, ancestor))
                {
                    position = new Vector2(x, y);
                    return true;
                }
                x += cursor.Position.x;
                y += cursor.Position.y;
                cursor = cursor.Parent;
            }
            position = new Vector2(0f, 0f);
            return false;
        }
    }
}
