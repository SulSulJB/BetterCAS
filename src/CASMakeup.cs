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
using Sims3.SimIFace.CustomContent;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Makeup screen: pagination + "Remove all makeup".
     *
     * Normal makeup (eyeshadow, eyeliner, blush, lipstick)
     *   - 4 x 4 = 16 items per page; only the current page is created.
     *   - Opens on the page of the worn makeup.
     *   - Right-click hides an item (HideList).
     *   - The color preset grid is not paginated (5 x 2, like Hair).
     *
     * Costume makeup
     *   - All presets of all parts flow into 4 rows x 4 presets per page,
     *     with no empty cells.
     *
     * "Remove all makeup"
     *   - EA's two "delete custom preset" buttons now remove every worn
     *     eyeshadow, eyeliner, blush, lipstick and costume makeup.
     *
     * Layout: the panel uses the same footprint as the Hair screen. EA resizes
     * the rear CASFacialDetails panel after each rebuild, so the BetterCAS
     * geometry is re-applied one task later.
     *
     * Helper names must never match an EA CASMakeup method name: MonoPatcher
     * would replace EA's method with ours.
     */
    [TypePatch(typeof(CASMakeup))]
    public class CASMakeupPatch_Pagination_RemoveAll
    {
        // ---------------------------------------------------------------- sizes (scaled for interface-scaling mods)

        // Normal makeup catalog size, chosen by the player with two buttons and capped by
        // what fits on the screen (BetterCASMakeupSize.MaxColumns / MaxRows):
        //   - columns, button 0x0BCA3008 at the top right of the panel;
        //   - rows, button 0x0BCA3009 left of the pager.
        // Kept for every game (BetterCASSettings), and saved with the game. Costume makeup
        // keeps its own 4 x 4 rows.
        private const int MinSize = 4;
        private const uint ColumnsButtonControlID = 0x0BCA3008U;
        private const uint RowsButtonControlID = 0x0BCA3009U;
        [PersistableStatic]
        private static int sMakeupColumns = MinSize;
        [PersistableStatic]
        private static int sMakeupRows = MinSize;
        private static int MakeupColumns { get { return ClampSize(sMakeupColumns, BetterCASMakeupSize.MaxColumns); } }
        private static int MakeupRows
        {
            get
            {
                int max = BetterCASMakeupSize.MaxRows;
                if (max < MinSize)
                {
                    // A screen too short for 4 rows: as many as fit (see FewestRows).
                    return max;
                }
                return ClampSize(sMakeupRows, max);
            }
        }

        // The fewest rows: 4, or less on a screen too short for 4 (the panel then stays
        // above CAS's bottom bar, as in Clothing and Hair). The player's choice is kept
        // for a taller screen.
        private static int FewestRows { get { return Math.Min(MinSize, BetterCASMakeupSize.MaxRows); } }
        private static int NormalItemsPerPage { get { return MakeupColumns * MakeupRows; } }

        // The sizes the player chose, whatever the screen shows: BetterCASSettings keeps
        // them for every game.
        internal static int ChosenColumns
        {
            get { return sMakeupColumns; }
            set { sMakeupColumns = value; }
        }

        internal static int ChosenRows
        {
            get { return sMakeupRows; }
            set { sMakeupRows = value; }
        }

        private static int ClampSize(int value, int max)
        {
            if (max < MinSize)
            {
                max = MinSize;
            }
            return value < MinSize ? MinSize : (value > max ? max : value);
        }

        private const int CostumeColumns = 4;
        // Costume (face paint) tab: 4 rows (EA shows 3), or fewer on a screen too short
        // for 4 (UpdateCostumeRows). Everything under the rows (pager, "change color",
        // "copy to outfits", the panel behind, the worn makeup strip) moves up by the
        // rows left out (CostumeShiftDesign, layout pixels).
        private const int CostumeMostRows = 4;
        private const int CostumeFewestRows = 2;
        private const float CostumeRowDesign = 145f;        // one row of the Costume grid
        private const float CostumeRearDesign = 780f;       // the panel behind, at 4 rows
        private const float CostumeBottomBarDesign = 105f;  // CAS's bottom bar, as for the makeup catalog
        private static int sCostumeRows = CostumeMostRows;
        private static int CostumeRows { get { return sCostumeRows; } }
        private static int CostumeCellsPerPage { get { return CostumeColumns * sCostumeRows; } }

        internal static float CostumeShiftDesign
        {
            get { return (CostumeMostRows - sCostumeRows) * CostumeRowDesign; }
        }

        // How many Costume rows this screen has room for. The panel behind the tab starts
        // at the top of EA's Face panel and is CostumeRearDesign tall at 4 rows.
        private static void UpdateCostumeRows()
        {
            int rows = CostumeMostRows;
            try
            {
                Window main = UIManager.GetMainWindow();
                CASFacialDetails facial = FacialDetailsSingletonField != null
                    ? FacialDetailsSingletonField.GetValue(null) as CASFacialDetails : null;
                if (main != null && main.Area.Height > 0f && facial != null && !facial.Disposed)
                {
                    float top = facial.WindowToScreen(new Vector2(0f, 0f)).y;
                    // A panel not placed yet gives no usable answer: 4 rows, as before.
                    if (top >= 0f && top < main.Area.Height * 0.5f)
                    {
                        float room = main.Area.Height - BCScale.S(CostumeBottomBarDesign) - top - BCScale.S(CostumeRearDesign);
                        rows = CostumeMostRows + (int)Math.Floor(room / BCScale.S(CostumeRowDesign));
                        rows = Math.Max(CostumeFewestRows, Math.Min(CostumeMostRows, rows));
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.UpdateCostumeRows", bcError);
                rows = CostumeMostRows;
            }
            sCostumeRows = rows;
        }

        // The Costume pager's row, Makeup window pixels at 4 rows: the lowest line used on
        // the Costume tab while EA's Face panel is not placed yet.
        private const float CostumePagerBottomDesign = 707f;

        // The bottom of the white panel behind the Makeup screen, in the Makeup window's
        // own (scaled) pixels, and never under the top of CAS's bottom bar. For the worn
        // makeup strip (BetterCASMakeupWorn), which stands right of the panel, under the
        // "Outfit" chooser. Same measures as the catalog size: the white panel ends at
        // BetterCASMakeupSize.PanelBottomDesign and grows with the rear panel; on the
        // Costume tab, the panel behind starts at the top of EA's Face panel and is
        // CostumeRearDesign tall at 4 rows (UpdateCostumeRows).
        internal static float BetterWhitePanelBottom(WindowBase controller, bool costume)
        {
            float bottom = BCScale.S(costume ? CostumePagerBottomDesign - CostumeShiftDesign
                : BetterCASMakeupSize.PanelBottomDesign + BetterCASMakeupSize.RearExtraHeightDesign);
            if (controller == null)
            {
                return bottom;
            }
            try
            {
                Window main = UIManager.GetMainWindow();
                if (main == null || main.Area.Height <= 0f)
                {
                    return bottom;
                }
                if (costume)
                {
                    CASFacialDetails facial = FacialDetailsSingletonField != null
                        ? FacialDetailsSingletonField.GetValue(null) as CASFacialDetails : null;
                    float top = facial != null && !facial.Disposed ? facial.WindowToScreen(new Vector2(0f, 0f)).y : -1f;
                    // A panel not placed yet gives no usable answer (as in UpdateCostumeRows).
                    if (top >= 0f && top < main.Area.Height * 0.5f)
                    {
                        bottom = controller.ScreenToWindow(new Vector2(0f,
                            top + BCScale.S(CostumeRearDesign - CostumeShiftDesign))).y;
                    }
                }
                float bar = controller.ScreenToWindow(new Vector2(0f,
                    main.Area.Height - BCScale.S(BetterCASMakeupSize.BottomBarDesign))).y;
                return Math.Min(bottom, bar);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.BetterWhitePanelBottom", bcError);
                return bottom;
            }
        }

        // Rear CASFacialDetails "Long" panel: with this height and the LAYO ScaleArea, the
        // skin's divider lands on the bottom edge of the catalog panel, exactly like the Hair
        // screen (measured in game: 839 left it 3 px lower than in Hair).
        private static float FacialDetailsLongPanelHeight { get { return BCScale.S(834f); } }
        private static float FacialDetailsRootHeight { get { return BCScale.S(839f); } }
        private static float FacialDetailsPanelWidth { get { return BCScale.S(505f); } }

        // ---------------------------------------------------------------- control ids

        private const uint FirstPageButtonControlID = 0x0BCA3002U;
        private const uint PreviousPageButtonControlID = 0x0BCA3003U;
        private const uint NextPageButtonControlID = 0x0BCA3004U;
        private const uint LastPageButtonControlID = 0x0BCA3005U;
        private const uint PageTextControlID = 0x0BCA3006U;

        private const uint CostumeFirstPageButtonControlID = 0x0BCA3012U;
        private const uint CostumePreviousPageButtonControlID = 0x0BCA3013U;
        private const uint CostumeNextPageButtonControlID = 0x0BCA3014U;
        private const uint CostumeLastPageButtonControlID = 0x0BCA3015U;
        private const uint CostumePageTextControlID = 0x0BCA3016U;

        // EA's "Design" button of the Costume (face paint) tab: it opens Create-a-Style to
        // change the colors of the worn face paint. false: the button stays hidden.
        private static bool ShowCostumeDesignButton = true;
        // Its place (top left corner) in the Costume window's own pixels, like the pager buttons:
        // on the pager's row, just left of the "copy to outfits" button (BetterCASOutfitCopy,
        // 30 px wide, its left edge at 354 here), 6 px between them. The button is 32 x 32.
        private const float CostumeDesignButtonX = 316f;
        private const float CostumeDesignButtonY = 584f;

        private const uint NormalCatalogPanelControlID = 0x05DBCF23U;
        private const uint MakeupColorsPanelControlID = 0x0BCA3200U;
        private const uint LockButtonControlID = 0x0CD0E9E0U;

        // Old divider overlays, kept hidden (same as Hair).
        private static readonly uint[] LegacyDividerIds = new uint[] { 0x0BCA3101U, 0x0BCA3102U, 0x0BCA3103U };

        // ---------------------------------------------------------------- text

        private const string RemoveAllKey = "BetterCAS/Tooltip/Makeup:RemoveAll";
        // Same texts as the Clothing catalog.
        private const string ColumnsTooltipKey = "BetterCAS/Tooltip/Clothing:ItemsPerRow";
        private const string ColumnsMessageKey = "BetterCAS/Notification/Clothing:ItemsPerRow";
        private const string RowsTooltipKey = "BetterCAS/Tooltip/Clothing:Rows";
        private const string RowsMessageKey = "BetterCAS/Notification/Clothing:Rows";
        private static string RemoveAllTooltip { get { return BetterCASText.Get(RemoveAllKey, "Remove all makeup"); } }

        private static readonly BodyTypes[] AllMakeupTypes = new BodyTypes[]
        {
            BodyTypes.EyeShadow,
            BodyTypes.EyeLiner,
            BodyTypes.Blush,
            BodyTypes.FirstFace,
            BodyTypes.CostumeMakeup
        };

        // ---------------------------------------------------------------- EA fields

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo FacialDetailsSingletonField = typeof(CASFacialDetails).GetField("gSingleton", StaticFlags);
        private static readonly FieldInfo FacialDetailsLongPanelField = typeof(CASFacialDetails).GetField("mLongPanel", InstanceFlags);
        private static readonly FieldInfo FacialDetailsShortPanelField = typeof(CASFacialDetails).GetField("mShortPanel", InstanceFlags);

        private static readonly FieldInfo GridMakeupPartsField = typeof(CASMakeup).GetField("mGridMakeupParts", InstanceFlags);
        private static readonly FieldInfo GridMakeupPresetsField = typeof(CASMakeup).GetField("mGridMakeupPresets", InstanceFlags);
        private static readonly FieldInfo GridCostumePartsField = typeof(CASMakeup).GetField("mGridCostumeParts", InstanceFlags);
        private static readonly FieldInfo WindowMakeupField = typeof(CASMakeup).GetField("mWindowMakeup", InstanceFlags);
        private static readonly FieldInfo WindowCostumeField = typeof(CASMakeup).GetField("mWindowCostume", InstanceFlags);
        private static readonly FieldInfo ButtonColorField = typeof(CASMakeup).GetField("mButtonColor", InstanceFlags);
        private static readonly FieldInfo ButtonShareField = typeof(CASMakeup).GetField("mButtonShare", InstanceFlags);
        private static readonly FieldInfo ButtonDeleteField = typeof(CASMakeup).GetField("mButtonDelete", InstanceFlags);
        private static readonly FieldInfo ButtonFilterField = typeof(CASMakeup).GetField("mButtonFilter", InstanceFlags);
        private static readonly FieldInfo ButtonCostumeFilterField = typeof(CASMakeup).GetField("mButtonCostumeFilter", InstanceFlags);
        private static readonly FieldInfo ButtonDesignCostumeField = typeof(CASMakeup).GetField("mButtonDesignCostume", InstanceFlags);
        private static readonly FieldInfo ButtonShareCostumeField = typeof(CASMakeup).GetField("mButtonShareCostume", InstanceFlags);
        private static readonly FieldInfo ButtonDeleteCostumeField = typeof(CASMakeup).GetField("mButtonDeleteCostume", InstanceFlags);
        private static readonly FieldInfo ContentTypeFilterField = typeof(CASMakeup).GetField("mContentTypeFilter", InstanceFlags);
        private static readonly FieldInfo CurrentPresetField = typeof(CASMakeup).GetField("mCurrentPreset", InstanceFlags);
        private static readonly FieldInfo CostumeFocusedRowField = typeof(CASMakeup).GetField("mCurrentFocusedRow", InstanceFlags);
        private static readonly FieldInfo CostumeTempFocusedRowField = typeof(CASMakeup).GetField("mTempFocusedRow", InstanceFlags);

        private static readonly FieldInfo CostumeRowItemsField = typeof(CASClothingRow).GetField("mItems", InstanceFlags);
        private static readonly FieldInfo CostumeRowNumItemsField = typeof(CASClothingRow).GetField("mNumItems", InstanceFlags);
        private static readonly FieldInfo CostumeRowSelectedItemField = typeof(CASClothingRow).GetField("mSelectedItem", InstanceFlags);
        private static readonly FieldInfo CostumeRowGridPositionsField = typeof(CASClothingRow).GetField("mGridPositions", InstanceFlags);
        private static readonly FieldInfo CostumeRowWindowPaddingField = typeof(CASClothingRow).GetField("mWindowPadding", InstanceFlags);
        private static readonly MethodInfo CostumeAddPresetMethod = typeof(CASClothingRow).GetMethod("AddPresetGridItem", InstanceFlags);
        private static readonly FieldInfo CostumeVisibleWindowsField = typeof(CASClothingRow).GetField("kNumVisibleWindows", StaticFlags);
        private static readonly FieldInfo CostumeGridWindowsCountField = typeof(CASClothingRow).GetField("kNumGridWindows", StaticFlags);

        // ---------------------------------------------------------------- paging state

        private static CASMakeup sBoundController;
        private static ItemGrid sBoundGrid;

        // The catalog's grid, for the hearts of the favorites (BetterCASFavorites.cs).
        internal static ItemGrid FavoritesGrid
        {
            get { return sBoundGrid; }
        }

        private static Button sFirstPageButton;
        private static Button sPreviousPageButton;
        private static Button sNextPageButton;
        private static Button sLastPageButton;
        private static Text sPageText;
        private static Button sColumnsButton;
        private static Button sRowsButton;

        private static List<CASPart> sEntries = new List<CASPart>();
        private static BodyTypes sPagingCategory = BodyTypes.EyeShadow;
        private static int sCurrentPage;
        private static int sTotalPages;
        private static int sWornEntryIndex = -1;

        // One costume preset cell (lightweight: the window is only created for the current page).
        private sealed class CostumePresetSlot
        {
            public CASPart Part;
            public uint Ordinal;
            public bool IsDefault;

            public CostumePresetSlot(CASPart part, uint ordinal, bool isDefault)
            {
                Part = part;
                Ordinal = ordinal;
                IsDefault = isDefault;
            }
        }

        private static List<CostumePresetSlot> sCostumeSlots = new List<CostumePresetSlot>();

        // What the game says about each costume (is EA's default preset shown first, how
        // many presets). Reading it takes the game a moment per costume, and costume CC
        // can be counted in hundreds: it is read once per game session, then kept. While
        // another makeup category is open, the costumes are read a few per frame in the
        // background, so the Costume tab opens without the wait.
        private struct CostumeInfo
        {
            public bool UsesDefault;
            public uint Presets;
        }

        private static readonly Dictionary<ResourceKey, CostumeInfo> sCostumeInfo = new Dictionary<ResourceKey, CostumeInfo>();
        private const int CostumeWarmPerFrame = 3;
        private static readonly List<CASPart> sCostumeWarmList = new List<CASPart>();
        private static int sCostumeWarmIndex;
        private static WindowBase sCostumeWarmHost;
        private static string sCostumeWarmSim;   // age / gender / species the list was made for

        // ================================================================ EA replacements

        // Replaces EA CASMakeup.PopulatePartsGrid(BodyTypes).
        private void PopulatePartsGrid(BodyTypes category)
        {
            PopulateBetterPartsGrid((CASMakeup)(object)this, category);
        }

        // BetterCAS's PopulatePartsGrid. BetterCAS code calls this one directly: a call
        // through reflection may reach EA's original method instead.
        internal static void PopulateBetterPartsGrid(CASMakeup controller, BodyTypes category)
        {
            BetterCASTiming.StartIfIdle(1000);
            if (controller == null)
            {
                return;
            }
            EndPageTransition();   // a rebuilt catalog shows its pictures fully opaque
            sBoundController = controller;

            if (category == BodyTypes.CostumeMakeup)
            {
                ItemGrid costumeGrid = GetItemGrid(GridCostumePartsField, controller);
                if (costumeGrid == null)
                {
                    return;
                }
                sBoundGrid = costumeGrid;
                sPagingCategory = category;
                BindPagingControls(controller);
                BetterCASMakeupSize.SetSize(MinSize, MinSize);   // costume: EA's own footprint
                UpdateCostumeRows();   // fewer rows on a screen too short for 4
                BindSizeButtons(controller, false);

                costumeGrid.VisibleColumns = 1U;
                costumeGrid.VisibleRows = (uint)CostumeRows;
                HideNativeScrolling(costumeGrid);

                BuildCostumeSource(controller);
                RenderCostumePage(controller);
                RefreshRemoveAllButtonState(controller);
                ScheduleBetterPanelGeometry(controller, category);
                return;
            }

            ItemGrid grid = GetItemGrid(GridMakeupPartsField, controller);
            if (grid == null)
            {
                return;
            }
            sBoundGrid = grid;

            sPagingCategory = category;
            BindPagingControls(controller);

            // How many columns / rows fit on this screen: the pages depend on it.
            BetterCASMakeupSize.UpdateLimits(controller);
            BetterCASMakeupSize.SetSize(MakeupColumns, MakeupRows);
            BindSizeButtons(controller, true);

            grid.VisibleColumns = (uint)MakeupColumns;
            grid.VisibleRows = (uint)MakeupRows;
            HideNativeScrolling(grid);

            BuildPagingSource(category);
            if (BetterCASTiming.Enabled)
            {
                BetterCASTiming.Mark("list (" + sEntries.Count + ")");
            }
            RenderCurrentPage(controller);
            BetterCASTiming.Mark("page");
            BetterCASTiming.Show(sLastPageButton, "Makeup open");

            Button colorButton = GetButton(ButtonColorField, controller);
            if (colorButton != null)
            {
                colorButton.Enabled = BetterGetWornPart(category).Key != ResourceKey.kInvalidResourceKey;
            }

            RefreshRemoveAllButtonState(controller);
            ScheduleBetterPanelGeometry(controller, category);
            StartCostumeWarmup();
        }

        // Replaces EA CASMakeup.UpdatePresetState(). Share keeps EA's rule; Delete is Remove All.
        private void UpdatePresetState()
        {
            CASMakeup controller = (CASMakeup)(object)this;
            ItemGrid presets = GetItemGrid(GridMakeupPresetsField, controller);
            Button share = GetButton(ButtonShareField, controller);

            bool canShare = false;
            if (presets != null && presets.SelectedItem >= 0 && presets.Count > presets.SelectedItem)
            {
                object selectedTag = presets.SelectedTag;
                if (selectedTag is ResourceKey)
                {
                    canShare = ObjectDesigner.IsUserColorInfoPreset((ResourceKey)selectedTag);
                }
            }
            if (share != null)
            {
                share.Enabled = canShare;
            }

            RefreshRemoveAllButtonState(controller);

            // EA may shrink CASFacialDetails after a selection.
            ScheduleBetterPanelGeometry(controller, CASMakeup.sCategory);
        }

        // Replaces EA CASMakeup.UpdateCostumePresetState(). Share keeps EA's rule; Delete is Remove All.
        private void UpdateCostumePresetState()
        {
            UpdateCostumePresetStateOf((CASMakeup)(object)this);
        }

        // The same, for BetterCAS's own code. Called directly: invoking the replaced EA
        // method through reflection fails in the game ("invalid target").
        internal static void UpdateCostumePresetStateOf(CASMakeup controller)
        {
            if (controller == null)
            {
                return;
            }
            Button share = GetButton(ButtonShareCostumeField, controller);

            bool canShare = false;
            CASPartPreset currentPreset = CurrentPresetField != null
                ? CurrentPresetField.GetValue(controller) as CASPartPreset : null;
            if (currentPreset != null && currentPreset.Valid)
            {
                ObjectDesigner.SetCASPart(currentPreset.mPart.Key);
                uint designIndex = ObjectDesigner.GetDesignPresetIndexFromId(currentPreset.mPresetId);
                canShare = designIndex != uint.MaxValue && ObjectDesigner.IsUserDesignPreset(designIndex);
            }
            if (share != null)
            {
                share.Enabled = canShare;
            }

            RefreshRemoveAllButtonState(controller);
        }

        // Replaces both EA "delete preset" buttons: removes all worn makeup.
        private void OnButtonDeleteClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            CASMakeup controller = (CASMakeup)(object)this;
            List<CASPart> toRemove = GetAllWornMakeupParts();
            if (toRemove.Count <= 0)
            {
                RefreshRemoveAllButtonState(controller);
                return;
            }

            ICASModel model = Responder.Instance.CASModel;
            foreach (CASPart part in toRemove)
            {
                model.RequestRemoveCASPart(part);
            }
            Audio.StartSound("ui_tertiary_button");

            sCurrentPage = 0;
            Simulator.AddObject(new OneShotFunctionTask(new Function(FinishRemoveAllTask)));
        }

        // Keeps the buttons right when makeup is removed through EA's "None" item or Undo/Redo.
        private void OnPartRemoved(CASPart part)
        {
            CASMakeup controller = (CASMakeup)(object)this;

            if (part.BodyType == BodyTypes.CostumeMakeup)
            {
                SetEnabled(GetButton(ButtonDesignCostumeField, controller), false);
                MultiMakeupUI.RefreshCostumeRows(controller);   // the other worn costumes keep their mark
            }
            else if (part.BodyType == CASMakeup.sCategory)
            {
                // Another layer of this type may still be worn: it becomes the one being edited.
                CASPart remaining = MultiMakeupSlots.GetActivePart(part.BodyType, part.Key);
                if (remaining.Key != ResourceKey.kInvalidResourceKey)
                {
                    MultiMakeupSlots.SetActive(remaining);
                    MultiMakeupUI.ShowLayer(controller, remaining);
                }
                else
                {
                    ItemGrid presets = GetItemGrid(GridMakeupPresetsField, controller);
                    if (presets != null)
                    {
                        presets.Clear();
                    }
                    SetEnabled(GetButton(ButtonFilterField, controller), false);
                    SetEnabled(GetButton(ButtonColorField, controller), false);
                    MultiMakeupSlots.ClearActive(part.BodyType);
                    SelectActiveLayerTile();
                }
            }

            RefreshRemoveAllButtonState(controller);
            ScheduleBetterPanelGeometry(controller, CASMakeup.sCategory);
        }

        // ================================================================ normal makeup

        private static void BuildPagingSource(BodyTypes category)
        {
            sEntries = new List<CASPart>();
            sEntries.Add(default(CASPart));   // EA's "None" item

            ArrayList visible = Responder.Instance.CASModel.GetVisibleCASParts(category);
            bool onlyFavorites = BetterCASFavorites.OnlyFavoritesIn(visible);
            if (visible != null)
            {
                foreach (object item in visible)
                {
                    if (!(item is CASPart))
                    {
                        continue;
                    }
                    CASPart part = (CASPart)item;

                    // Recover saved hidden-item thumbnails, then filter hidden items
                    // before paging (EA data is never changed).
                    BetterCASHideListData.ObserveCatalogPart(part);
                    if (!BetterCASHideListData.IsHiddenInCatalog(part.Key) && !(onlyFavorites && BetterCASFavorites.FilteredOut(part.Key)))
                    {
                        sEntries.Add(part);
                    }
                }
            }

            // "Custom content first" (Hide by pack window); EA's "None" tile stays first.
            BetterCASCustomFirst.MoveCustomFirst(sEntries, 1);
            // "Favorites first" (Favorites window): the favorites lead, after "None".
            BetterCASFavorites.MoveFirst(sEntries, 1);

            sTotalPages = Math.Max(1, (sEntries.Count + NormalItemsPerPage - 1) / NormalItemsPerPage);

            sWornEntryIndex = -1;
            CASPart wornPart = BetterGetWornPart(category);
            if (wornPart.Key != ResourceKey.kInvalidResourceKey)
            {
                for (int i = 0; i < sEntries.Count; i++)
                {
                    if (sEntries[i].Key == wornPart.Key)
                    {
                        sWornEntryIndex = i;
                        break;
                    }
                }
            }

            sCurrentPage = sWornEntryIndex >= 0 ? sWornEntryIndex / NormalItemsPerPage : 0;
            ClampCurrentPage();
        }

        private static void RenderCurrentPage(CASMakeup controller)
        {
            if (controller == null || sBoundGrid == null)
            {
                return;
            }

            ItemGrid grid = sBoundGrid;
            ClampCurrentPage();

            ResourceKey layoutKey = ResourceKey.CreateUILayoutKey("GenericCasItem", 0U);
            int start = sCurrentPage * NormalItemsPerPage;
            int end = Math.Min(start + NormalItemsPerPage, sEntries.Count);

            // The tiles on screen are reused when they can be (see ReusePageTiles);
            // otherwise the grid is emptied and the page created tile by tile.
            bool created = false;
            int next = end > start ? ReusePageTiles(grid, layoutKey, start, end, out created) : -1;
            if (next < 0)
            {
                grid.Clear();
                next = start;
                created = true;
            }
            sTilesGeometry = TilesGeometryKey();
            for (int i = next; i < end; i++)
            {
                BetterAddPartsGridItem(grid, layoutKey, sEntries[i]);
            }
            if (BetterCASTiming.Enabled)
            {
                BetterCASTiming.Mark("  tiles built (" + (next - start) + " reused, " + (end - next) + " created)");
            }

            // The worn makeup lights its tile; without worn makeup, EA's "None" tile (page 1).
            int selected = sWornEntryIndex >= start && sWornEntryIndex < end ? sWornEntryIndex - start
                : (sWornEntryIndex < 0 && sCurrentPage == 0 ? 0 : -1);
            grid.SelectedItem = selected >= 0 && selected < grid.Count ? selected : -1;

            ShadeNewTilesIfFading(grid);
            HideNativeScrolling(grid);
            if (created)
            {
                AttachWheelToTiles();   // reused tiles already have it
            }
            UpdatePagingPresentation();
            SchedulePrefetch();
            OnPageBuilt();
        }

        // ================================================================ neighbor page prefetch

        // Shortly after a page is shown, the thumbnails of the next and previous
        // pages are requested, so they are already drawn when the page turns.
        private const int PrefetchDelayTicks = 3;
        // The way the player turns the pages (1 forward, -1 back): prefetch looks that way first.
        private static int sPageDirection = 1;


        private static readonly List<UIImage> sPrefetchImages = new List<UIImage>();
        private static WindowBase sPrefetchWindow;
        private static int sPrefetchTicks;
        private static int sPrefetchPage = -1;

        private static void SchedulePrefetch()
        {
            CancelPrefetch();
            if (sBoundGrid == null || sTotalPages <= 1)
            {
                return;
            }
            sPrefetchWindow = BetterCASFrame.Host(sBoundGrid);   // a window that really ticks
            sPrefetchTicks = 0;
            sPrefetchPage = sCurrentPage;
            // Keep the recent thumbnails (about 3 pages of the current size).
            int keepImages = 3 * NormalItemsPerPage;
            if (sPrefetchImages.Count > keepImages)
            {
                sPrefetchImages.RemoveRange(0, sPrefetchImages.Count - keepImages);
            }

            // The way the player is turning the pages first: the next page that way,
            // the one after, then the page back.
            int way = sPageDirection;
            sPrefetchQueue.Clear();
            sPrefetchQueue.Add(sCurrentPage + way);
            sPrefetchQueue.Add(sCurrentPage + 2 * way);
            sPrefetchQueue.Add(sCurrentPage - way);
            sPrefetchActivePage = -1;
            sPrefetchWindow.Tick += OnPrefetchTick;
        }

        private static readonly List<int> sPrefetchQueue = new List<int>();
        private static int sPrefetchActivePage = -1;
        private static int sPrefetchIndex;

        // Create-a-Sim is closing (BetterCASMemory): the pictures asked for ahead of time
        // stop being asked for. Their ticks run on a window that outlives Create-a-Sim: left
        // running, they went on drawing far pages in live mode (found in an audit).
        // The costumes read in the background stop too (same window, same reason: their
        // check for a closed Create-a-Sim never saw one, CASController.Singleton is never
        // cleared). The next Create-a-Sim reads the costumes still not read.
        internal static void BetterStopBackgroundWork()
        {
            try
            {
                CancelPrefetch();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.BetterStopBackgroundWork", bcError);
            }
            try
            {
                StopCostumeWarmup();
                sCostumeWarmSim = null;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.BetterStopBackgroundWork", bcError);
            }
            sPanelGeometryQueued = false;
            sPanelGeometryController = null;

            // The catalog of this Create-a-Sim is let go (it stayed in memory, back in the
            // world, until the next Makeup screen); the next one builds its own.
            sEntries = new List<CASPart>();
            sTotalPages = 0;
            sCurrentPage = 0;
            sWornEntryIndex = -1;
        }

        private static void CancelPrefetch()
        {
            if (sPrefetchWindow != null)
            {
                try
                {
                    sPrefetchWindow.Tick -= OnPrefetchTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASMakeup.CancelPrefetch", bcError);
                }
                sPrefetchWindow = null;
            }
            sPrefetchActivePage = -1;
        }

        private static void OnPrefetchTick(WindowBase sender, UIEventArgs args)
        {
            if (++sPrefetchTicks < PrefetchDelayTicks)
            {
                return;
            }
            if (sPrefetchPage != sCurrentPage || sPagingCategory == BodyTypes.CostumeMakeup
                || (sPrefetchQueue.Count == 0 && sPrefetchActivePage < 0))
            {
                CancelPrefetch();
                return;
            }
            try
            {
                if (sPrefetchActivePage < 0)
                {
                    sPrefetchActivePage = sPrefetchQueue[0];
                    sPrefetchQueue.RemoveAt(0);
                    sPrefetchIndex = 0;
                }
                // One row of thumbnails per frame: a whole big page at once would freeze.
                if (PrefetchChunk(sPrefetchActivePage, MakeupColumns))
                {
                    sPrefetchActivePage = -1;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.OnPrefetchTick", bcError);
                // Prefetch is a bonus: never break the CAS.
                CancelPrefetch();
            }
        }

        // Requests up to `count` thumbnails of the page; true when the page is done.
        private static bool PrefetchChunk(int page, int count)
        {
            if (page < 0 || page >= sTotalPages)
            {
                return true;
            }
            int start = page * NormalItemsPerPage;
            int end = Math.Min(start + NormalItemsPerPage, sEntries.Count);
            int stop = Math.Min(start + sPrefetchIndex + count, end);
            for (int i = start + sPrefetchIndex; i < stop; i++)
            {
                CASPart part = sEntries[i];
                if (part.Key == ResourceKey.kInvalidResourceKey)
                {
                    continue;
                }
                // Exactly the key BetterAddPartsGridItem asks for.
                UIImage image = UIManager.GetCASThumbnailImage(
                    new ThumbnailKey(part.Key, (uint)part.BodyType, (uint)part.AgeGenderSpecies, ThumbnailSize.Large));
                if (image != null)
                {
                    sPrefetchImages.Add(image);
                }
            }
            sPrefetchIndex = stop - start;
            return stop >= end;
        }

        private static void BetterAddPartsGridItem(ItemGrid catalog, ResourceKey layoutKey, CASPart part)
        {
            WindowBase itemWindow = CreatePartTile(layoutKey, part);
            if (itemWindow != null)
            {
                catalog.AddItem(new ItemGridCellItem(itemWindow, part));
            }
        }

        // A new tile; EA's "None" tile (invalid part) keeps the layout's own picture.
        private static WindowBase CreatePartTile(ResourceKey layoutKey, CASPart part)
        {
            Layout layout = UIManager.LoadLayout(layoutKey);
            WindowBase itemWindow = layout != null ? layout.GetWindowByExportID(1) : null;
            if (itemWindow != null && part.Key != ResourceKey.kInvalidResourceKey)
            {
                FillPartTile(itemWindow, part);
            }
            return itemWindow;
        }

        // Picture, content icon, name and wardrobe mark of a makeup tile.
        private static bool FillPartTile(WindowBase itemWindow, CASPart part)
        {
            Window thumbnail = itemWindow.GetChildByID(TileThumbnailID, true) as Window;
            ImageDrawable drawable = thumbnail != null ? thumbnail.Drawable as ImageDrawable : null;
            if (drawable != null)
            {
                ThumbnailKey key = new ThumbnailKey(part.Key, (uint)part.BodyType, (uint)part.AgeGenderSpecies, ThumbnailSize.Large);
                drawable.Image = UIManager.GetCASThumbnailImage(key);
                thumbnail.Invalidate();
            }

            CustomContentIcon custom = itemWindow.GetChildByID(TileContentIconID, true) as CustomContentIcon;
            if (custom != null)
            {
                custom.ContentType = UIUtils.GetCustomContentType(part.Key);
            }

            itemWindow.TooltipText = CASUtils.PartDataGetName(part.Key);

            WindowBase wardrobe = itemWindow.GetChildByID(TileWardrobeIconID, true);
            if (wardrobe != null)
            {
                wardrobe.Visible = Responder.Instance.CASModel.ActiveWardrobeContains(part);
            }
            return drawable != null;
        }

        // ---------------------------------------------------------------- tile reuse

        // Creating a tile (GenericCasItem layout) is what makes a page slow. When the page
        // on screen and the new page only hold makeup tiles of the current size, and the
        // new page has at least as many, the tiles on screen are kept: only their picture,
        // content icon, name, wardrobe mark and item change. EA's "None" tile keeps the
        // layout's own picture, so it is the one tile created again (page 1). The missing
        // tiles of a longer page are created as usual; anything else rebuilds the page.
        private const uint TileThumbnailID = 32U;
        private const uint TileContentIconID = 35U;
        private const uint TileWardrobeIconID = 41U;
        private static readonly FieldInfo NativeGridField = typeof(ItemGrid).GetField("mGrid", InstanceFlags);
        private static readonly FieldInfo GridStretchCellsField = typeof(ItemGrid).GetField("mbStretchCellWindows", InstanceFlags);
        private static readonly PropertyInfo GridColumnsProperty = typeof(ItemGrid).GetProperty("EntriesCountI", InstanceFlags);
        private static string sTilesGeometry;

        // What the tiles' places depend on: tiles laid out for another size are not reused.
        private static string TilesGeometryKey()
        {
            return MakeupColumns + ":" + MakeupRows + ":" + BCScale.S(1f);
        }

        // Returns the index of the first entry still to create (end when every tile was
        // reused), or -1 when the page must be rebuilt. created: a tile was made anyway.
        private static int ReusePageTiles(ItemGrid grid, ResourceKey layoutKey, int start, int end, out bool created)
        {
            created = false;
            try
            {
                if (grid == null || sEntries == null || NativeGridField == null || GridColumnsProperty == null
                    || grid.HasTempItem || grid.HorizontalScrolling || sTilesGeometry != TilesGeometryKey())
                {
                    return -1;
                }
                Grid nativeGrid = NativeGridField.GetValue(grid) as Grid;
                if (nativeGrid == null)
                {
                    return -1;
                }
                int columns = (int)GridColumnsProperty.GetValue(grid, null);
                List<ItemGridCellItem> tiles = grid.Items;
                int count = tiles.Count;
                if (columns <= 0 || count == 0 || count > end - start || count != grid.Count)
                {
                    return -1;
                }
                for (int k = 0; k < count; k++)
                {
                    // Makeup tiles only, each in the cell its index says.
                    if (!(tiles[k].mTag is CASPart)
                        || nativeGrid.GetCellWindow(k % columns, k / columns) != tiles[k].mWin)
                    {
                        return -1;
                    }
                }

                bool stretch = false;
                if (GridStretchCellsField != null)
                {
                    object value = GridStretchCellsField.GetValue(grid);
                    stretch = value is bool && (bool)value;
                }
                for (int k = 0; k < count; k++)
                {
                    CASPart part = sEntries[start + k];
                    int column = k % columns;
                    int row = k / columns;
                    bool wasNone = ((CASPart)tiles[k].mTag).Key == ResourceKey.kInvalidResourceKey;
                    if (part.Key == ResourceKey.kInvalidResourceKey)
                    {
                        if (!wasNone)
                        {
                            WindowBase none = CreatePartTile(layoutKey, part);
                            if (none == null || !nativeGrid.SetCellWindow(column, row, none, stretch))
                            {
                                return -1;
                            }
                            created = true;
                        }
                    }
                    else if (!FillPartTile(tiles[k].mWin, part))
                    {
                        return -1;
                    }
                    nativeGrid.CellTags[column, row] = part;
                }
                return start + count;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.ReusePageTiles", bcError);
                return -1;
            }
        }

        // ================================================================ HideList right-click

        // Right-click on a makeup tile hides it (HideList). Called by the click handler
        // of the catalog (CASMakeupMultiMakeupPatch.OnGridPartsClick); a left click never comes here.
        internal static void HideClickedMakeup(ItemGridCellClickEvent args)
        {
            if (!(args.mTag is CASPart))
            {
                return;
            }
            CASPart part = (CASPart)args.mTag;
            if (part.Key == ResourceKey.kInvalidResourceKey
                || part.BodyType == BodyTypes.CostumeMakeup
                || BetterCASHideListData.IsHidden(part.Key))
            {
                return;
            }
            BetterCASHideListData.Register(part);

            CASMakeup controller = sBoundController;
            BodyTypes category = sPagingCategory;

            // Rebuild after the click has finished, and stay on the player's page.
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                try
                {
                    if (controller == null || controller.Disposed || !ReferenceEquals(controller, sBoundController)
                        || category != sPagingCategory)
                    {
                        return;
                    }
                    int pageBeforeHide = sCurrentPage;
                    BuildPagingSource(category);
                    sCurrentPage = pageBeforeHide;
                    ClampCurrentPage();   // the last page can disappear after a hide
                    RenderCurrentPage(controller);
                }
                catch (Exception bcError)
                {
                    // OneShotFunctionTask hides the errors of its work: they are caught here.
                    BetterCASLog.Error("CASMakeup.HideClickedMakeup", bcError);
                }
            }));
        }

        // Right-click on a face paint (costume makeup) tile. These tiles are clothing rows:
        // the click is handled by CASClothingRowDenseAccessoryPatch.OnClothingSelect, which
        // hides the item and then calls this method. The face paint catalog is built again
        // (without the hidden item) after the click has finished, on the player's page.
        internal static void RefreshAfterCostumeHide(CASMakeup controller)
        {
            if (controller == null)
            {
                return;
            }
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                try
                {
                    if (!ReferenceEquals(controller, sBoundController) || sPagingCategory != BodyTypes.CostumeMakeup)
                    {
                        return;
                    }
                    int pageBeforeHide = sCurrentPage;
                    BuildCostumeSource(controller);
                    sCurrentPage = pageBeforeHide;
                    ClampCurrentPage();   // the last page can disappear after a hide
                    RenderCostumePage(controller);
                    RefreshRemoveAllButtonState(controller);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASMakeup.RefreshAfterCostumeHide", bcError);
                    // The panel may have closed in the meantime.
                }
            }));
        }

        // ================================================================ costume makeup

        private static void BuildCostumeSource(CASMakeup controller)
        {
            sCostumeSlots.Clear();

            List<object> visible = GetVisiblePartsWithInvalid(BodyTypes.CostumeMakeup);
            CatalogProductFilter filter = ContentTypeFilterField != null
                ? ContentTypeFilterField.GetValue(controller) as CatalogProductFilter : null;
            CASPart worn = BetterGetWornPart(BodyTypes.CostumeMakeup);

            bool enable = false;
            if (filter != null)
            {
                filter.FilterObjects(visible, out enable, worn);
            }

            // Keep EA's "filter available" signal on the star button.
            Button filterButton = GetButton(ButtonCostumeFilterField, controller);
            if (filterButton != null)
            {
                filterButton.Tag = enable;
                filterButton.Enabled = enable;
            }

            bool onlyFavorites = BetterCASFavorites.OnlyFavoritesIn(visible);
            foreach (object obj in visible)
            {
                if (!(obj is CASPart))
                {
                    continue;
                }
                CASPart part = (CASPart)obj;
                if (part.Key == ResourceKey.kInvalidResourceKey || BetterCASHideListData.IsHiddenInCatalog(part.Key)
                    || (onlyFavorites && BetterCASFavorites.FilteredOut(part.Key)))
                {
                    continue;
                }

                CostumeInfo info = GetCostumeInfo(part);
                if (info.UsesDefault)
                {
                    sCostumeSlots.Add(new CostumePresetSlot(part, uint.MaxValue, true));
                }
                uint count = info.Presets;
                for (uint i = 0U; i < count; ++i)
                {
                    sCostumeSlots.Add(new CostumePresetSlot(part, i, false));
                }
            }

            sTotalPages = Math.Max(1, (sCostumeSlots.Count + CostumeCellsPerPage - 1) / CostumeCellsPerPage);
            sCurrentPage = 0;
            sWornEntryIndex = -1;
            if (worn.Key != ResourceKey.kInvalidResourceKey)
            {
                for (int i = 0; i < sCostumeSlots.Count; i++)
                {
                    if (sCostumeSlots[i].Part.Key == worn.Key)
                    {
                        sCurrentPage = i / CostumeCellsPerPage;
                        break;
                    }
                }
            }
        }

        // The picture the Costume catalog shows first for a face paint: EA's default design
        // (-1) when the game shows it, else the first design of the part. For the "worn
        // makeup" strip (BetterCASMakeupWorn), which shows one picture per worn makeup.
        internal static int CostumeFirstPictureIndex(CASPart part)
        {
            CostumeInfo info = GetCostumeInfo(part);
            if (info.UsesDefault || info.Presets == 0U)
            {
                return -1;
            }
            return (int)CASUtils.PartDataGetPresetId(part.Key, 0U);
        }

        private static CostumeInfo GetCostumeInfo(CASPart part)
        {
            CostumeInfo info;
            if (sCostumeInfo.TryGetValue(part.Key, out info))
            {
                return info;
            }
            ObjectDesigner.SetCASPart(part.Key);
            info.UsesDefault = ObjectDesigner.DefaultPresetId == uint.MaxValue;
            info.Presets = CASUtils.PartDataNumPresets(part.Key);
            sCostumeInfo[part.Key] = info;
            return info;
        }

        // Starts reading the costumes not read yet (Makeup panel open on another category).
        private static void StartCostumeWarmup()
        {
            try
            {
                if (sCostumeWarmHost != null && sCostumeWarmHost.Disposed)
                {
                    StopCostumeWarmup();   // its window is gone: start again below
                    sCostumeWarmSim = null;
                }
                ICASModel model = Responder.Instance.CASModel;
                string sim = model.Age + "|" + model.Gender + "|" + model.Species;
                if (sCostumeWarmHost != null || sim == sCostumeWarmSim)
                {
                    return;   // running, or already done for this kind of Sim
                }
                sCostumeWarmSim = sim;
                sCostumeWarmList.Clear();
                sCostumeWarmIndex = 0;
                ArrayList visible = model.GetVisibleCASParts(BodyTypes.CostumeMakeup);
                if (visible != null)
                {
                    foreach (object item in visible)
                    {
                        if (item is CASPart && !sCostumeInfo.ContainsKey(((CASPart)item).Key))
                        {
                            sCostumeWarmList.Add((CASPart)item);
                        }
                    }
                }
                if (sCostumeWarmList.Count == 0)
                {
                    return;
                }
                sCostumeWarmHost = BetterCASFrame.Host(sBoundGrid);
                if (sCostumeWarmHost == null)
                {
                    return;
                }
                sCostumeWarmHost.Tick += OnCostumeWarmTick;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.StartCostumeWarmup", bcError);
                StopCostumeWarmup();
            }
        }

        private static void OnCostumeWarmTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                // Create-a-Sim closed: stop (CASLogic.Instance is gone once it closes;
                // CASController.Singleton never is). BetterStopBackgroundWork stops it too.
                if (Sims3.Gameplay.CAS.CASLogic.Instance == null)
                {
                    StopCostumeWarmup();
                    sCostumeWarmSim = null;
                    return;
                }
                // Never while Create-a-Style is open (it uses the same designer), and not on
                // the Costume tab (it reads them itself).
                CASController cas = CASController.Singleton;
                if (cas == null || cas.CurrentState.mTopState == CASTopState.Designer
                    || sPagingCategory == BodyTypes.CostumeMakeup)
                {
                    return;
                }
                for (int n = 0; n < CostumeWarmPerFrame && sCostumeWarmIndex < sCostumeWarmList.Count; n++)
                {
                    GetCostumeInfo(sCostumeWarmList[sCostumeWarmIndex++]);
                }
                if (sCostumeWarmIndex >= sCostumeWarmList.Count)
                {
                    StopCostumeWarmup();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.OnCostumeWarmTick", bcError);
                StopCostumeWarmup();
            }
        }

        private static void StopCostumeWarmup()
        {
            if (sCostumeWarmHost != null)
            {
                try
                {
                    sCostumeWarmHost.Tick -= OnCostumeWarmTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASMakeup.StopCostumeWarmup", bcError);
                }
                sCostumeWarmHost = null;
            }
            sCostumeWarmList.Clear();
            sCostumeWarmIndex = 0;
        }

        private static CASPartPreset ResolveCostumePreset(CostumePresetSlot slot)
        {
            if (slot.IsDefault)
            {
                ResourceKey key = new ResourceKey(slot.Part.Key.InstanceId, 53690476U, slot.Part.Key.GroupId);
                CASPartPreset result = new CASPartPreset(slot.Part, Simulator.LoadXMLString(key));
                return result.Valid ? result : null;
            }
            uint id = CASUtils.PartDataGetPresetId(slot.Part.Key, slot.Ordinal);
            CASPartPreset preset = new CASPartPreset(slot.Part, id, CASUtils.PartDataGetPreset(slot.Part.Key, slot.Ordinal));
            return preset.Valid ? preset : null;
        }

        // Fits EA's CASClothingRow (6 windows from the BetterCAS LAYO) to 4 presets per row.
        private static void ApplyCostumeRowGeometry(CASClothingRow row)
        {
            foreach (uint id in new uint[] { 48U, 49U, 50U, 51U })
            {
                WindowBase control = row.GetChildByID(id, true);
                if (control != null)
                {
                    control.Visible = false;
                    control.Enabled = false;
                }
            }

            WindowBase main = row.GetChildByID(256U, true);
            if (main != null)
            {
                SetRight(main, 398f);
                // The inner row background must also cover the fourth thumbnail.
                WindowBase borderMask = main.GetChildByID(0U, false);
                if (borderMask != null)
                {
                    SetRight(borderMask, 397f);
                }
            }
            WindowBase clip = row.GetChildByID(257U, true);
            if (clip != null)
            {
                SetRight(clip, 396f);
            }
            WindowBase featuredBorder = row.GetChildByID(512U, true);
            if (featuredBorder != null)
            {
                SetRight(featuredBorder, 397f);
            }

            float[] positions = CostumeRowGridPositionsField != null
                ? CostumeRowGridPositionsField.GetValue(row) as float[] : null;
            for (int i = 0; i < 6; i++)
            {
                float x = BCScale.S(-91f + 93f * i);
                WindowBase w = row.GetChildByID((uint)(80 + i), true);
                if (w != null)
                {
                    Vector2 p = w.Position;
                    p.x = x;
                    w.Position = p;
                }
                if (positions != null && i < positions.Length)
                {
                    positions[i] = x;
                }
            }
            if (CostumeRowWindowPaddingField != null)
            {
                CostumeRowWindowPaddingField.SetValue(row, BCScale.S(93f));
            }
        }

        // Puts the costume presets [first, end) in a row (new or reused). False: nothing
        // could be added.
        private static bool FillCostumeRow(CASMakeup controller, CASClothingRow row, int first, int end)
        {
            if (first >= end)
            {
                return false;
            }
            row.CASPart = sCostumeSlots[first].Part;
            row.RowController = controller;
            ArrayList items = CostumeRowItemsField.GetValue(row) as ArrayList;
            if (items == null)
            {
                return false;
            }
            items.Clear();

            ICASModel model = Responder.Instance.CASModel;
            int selected = -1;
            for (int j = first; j < end; j++)
            {
                CostumePresetSlot slot = sCostumeSlots[j];
                CASPartPreset preset = ResolveCostumePreset(slot);
                if (preset == null)
                {
                    continue;
                }

                object added = BetterCASCall.Invoke(CostumeAddPresetMethod, row, new object[]
                {
                    preset, items.Count, slot.IsDefault ? uint.MaxValue : slot.Ordinal
                });
                if (!(added is bool) || !(bool)added)
                {
                    continue;
                }

                List<CASPart> worn = model.GetWornParts(slot.Part.BodyType);
                if (worn != null && worn.Count > 0 && worn[0].Key == slot.Part.Key)
                {
                    string design = model.GetDesignPreset(worn[0]);
                    if (design != null && CASUtils.DesignPresetCompare(design, preset.mPresetString))
                    {
                        selected = items.Count - 1;
                    }
                }
            }
            if (items.Count == 0)
            {
                return false;
            }
            if (CostumeRowNumItemsField != null)
            {
                CostumeRowNumItemsField.SetValue(row, items.Count);
            }
            if (CostumeRowSelectedItemField != null)
            {
                CostumeRowSelectedItemField.SetValue(row, selected);
            }
            return true;
        }

        // A refilled row: its cells' worn / selected look, like a new row gets.
        private static void UpdateCostumeRowStates(CASClothingRow row)
        {
            try
            {
                CASClothingRowDenseAccessoryPatch.RefreshStates(row);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.UpdateCostumeRowStates", bcError);
            }
        }

        // Empties the Costume grid, and forgets its rows the way EA's PopulatePartsGrid does
        // right after its own Clear: EA's OnTick moves the focused rows every frame
        // (CASClothingRow.Update), and the rows just destroyed must not be among them.
        private static void BetterClearCostumeGrid(CASMakeup controller, ItemGrid grid)
        {
            grid.Clear();
            try
            {
                if (CostumeFocusedRowField != null)
                {
                    CostumeFocusedRowField.SetValue(controller, null);
                }
                if (CostumeTempFocusedRowField != null)
                {
                    CostumeTempFocusedRowField.SetValue(controller, null);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.BetterClearCostumeGrid", bcError);
            }
        }

        private static void SetRight(WindowBase window, float right)
        {
            Rect a = window.Area;
            window.Area = new Rect(a.TopLeft.x, a.TopLeft.y, BCScale.S(right), a.BottomRight.y);
        }

        private static void RenderCostumePage(CASMakeup controller)
        {
            // The BetterCAS row LAYO has 6 physical windows (4 visible + buffers).
            if (CostumeGridWindowsCountField != null && CostumeVisibleWindowsField != null)
            {
                try
                {
                    CostumeGridWindowsCountField.SetValue(null, 6);
                    CostumeVisibleWindowsField.SetValue(null, 4);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASMakeup.RenderCostumePage", bcError);
                }
            }

            ItemGrid grid = GetItemGrid(GridCostumePartsField, controller);
            if (grid == null)
            {
                return;
            }
            sBoundGrid = grid;
            grid.VisibleColumns = 1U;
            grid.VisibleRows = (uint)CostumeRows;
            grid.CellArea = BCScale.V(398f, 145f);
            HideNativeScrolling(grid);
            if (CostumeRowItemsField == null || CostumeAddPresetMethod == null)
            {
                BetterClearCostumeGrid(controller, grid);
                return;
            }

            int begin = sCurrentPage * CostumeCellsPerPage;
            int end = Math.Min(begin + CostumeCellsPerPage, sCostumeSlots.Count);
            int rowsNeeded = (end - begin + CostumeColumns - 1) / CostumeColumns;

            // Creating a row (CASClothingRow layout) is what makes a page slow: the rows
            // already on screen are kept and refilled; only missing rows are created.
            // A shorter page (the last one) rebuilds.
            int reused = 0;
            List<ItemGridCellItem> current = grid.Items;
            bool canReuse = current != null && current.Count > 0 && current.Count <= rowsNeeded;
            for (int k = 0; canReuse && k < current.Count; k++)
            {
                CASClothingRow existing = current[k].mWin as CASClothingRow;
                canReuse = existing != null && ReferenceEquals(existing.RowController, controller);
            }
            if (canReuse)
            {
                for (int k = 0; k < current.Count; k++)
                {
                    CASClothingRow existing = (CASClothingRow)current[k].mWin;
                    int first = begin + k * CostumeColumns;
                    if (!FillCostumeRow(controller, existing, first, Math.Min(first + CostumeColumns, end)))
                    {
                        canReuse = false;
                        break;
                    }
                    existing.PopulateGrid(true);
                    UpdateCostumeRowStates(existing);
                    reused++;
                }
            }
            if (!canReuse)
            {
                BetterClearCostumeGrid(controller, grid);
                reused = 0;
            }

            ResourceKey rowKey = ResourceKey.CreateUILayoutKey("CASClothingRow", 0U);
            for (int i = begin + reused * CostumeColumns; i < end; i += CostumeColumns)
            {
                Layout layout = UIManager.LoadLayout(rowKey);
                CASClothingRow row = layout != null ? layout.GetWindowByExportID(1) as CASClothingRow : null;
                if (row == null)
                {
                    continue;
                }
                ApplyCostumeRowGeometry(row);
                if (!FillCostumeRow(controller, row, i, Math.Min(i + CostumeColumns, end)))
                {
                    continue;
                }
                grid.AddItem(new ItemGridCellItem(row, null));
            }

            // Let EA re-evaluate the star button, then keep it clickable: EA's check
            // is row-based and can disable it even though costume CC exists.
            CatalogProductFilter costumeFilter = ContentTypeFilterField != null
                ? ContentTypeFilterField.GetValue(controller) as CatalogProductFilter : null;
            if (costumeFilter != null)
            {
                costumeFilter.UpdateFilterButtonState();
                Button costumeFilterButton = GetButton(ButtonCostumeFilterField, controller);
                if (costumeFilterButton != null && sCostumeSlots.Count > 0)
                {
                    costumeFilterButton.Tag = true;
                    costumeFilterButton.Enabled = true;
                }
            }

            AttachWheelToTiles();   // costume rows are created on every page
            UpdatePagingPresentation();
        }

        // ================================================================ panel geometry

        // EA's PopulatePresetsGrid() resizes both this panel and the rear
        // CASFacialDetails panel: wait one task so BetterCAS geometry wins.
        // One click often asks several times before the task runs (the catalog rebuilt,
        // then EA's preset and remove callbacks): one task does it once, for the last
        // controller and category asked. A task still waiting after PanelGeometryWaitMs no
        // longer holds the others back, so a task the game never ran cannot stop the panel
        // from being placed again; Create-a-Sim closing forgets it too
        // (BetterStopBackgroundWork).
        private const int PanelGeometryWaitMs = 2000;
        private static bool sPanelGeometryQueued;
        private static int sPanelGeometryQueuedTick;
        private static CASMakeup sPanelGeometryController;
        private static BodyTypes sPanelGeometryCategory;

        private static void ScheduleBetterPanelGeometry(CASMakeup controller, BodyTypes category)
        {
            if (controller == null)
            {
                return;
            }
            sPanelGeometryController = controller;
            sPanelGeometryCategory = category;
            if (sPanelGeometryQueued
                && unchecked(System.Environment.TickCount - sPanelGeometryQueuedTick) < PanelGeometryWaitMs)
            {
                return;
            }
            sPanelGeometryQueued = true;
            sPanelGeometryQueuedTick = System.Environment.TickCount;
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                sPanelGeometryQueued = false;
                CASMakeup target = sPanelGeometryController;
                sPanelGeometryController = null;
                try
                {
                    // OneShotFunctionTask hides the errors of its work: they are caught here.
                    if (target != null && !target.Disposed)
                    {
                        ApplyBetterPanelGeometry(target, sPanelGeometryCategory);
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASMakeup.ScheduleBetterPanelGeometry", bcError);
                }
            }));
        }

        private static void ApplyBetterPanelGeometry(CASMakeup controller, BodyTypes category)
        {
            ApplyBetterPanelGeometryCore(controller, category);

            // Copy-to-outfits button (every tab; on the pager's row in Costume). Last, so it
            // is drawn above the panels the geometry above just brought to the front.
            BetterCASOutfitCopy.AttachMakeup(controller, true, category == BodyTypes.CostumeMakeup);
            // "Outfit" chooser, as in the Hair screen (BetterCASMakeupOutfit.cs).
            BetterCASMakeupOutfit.Attach(controller, category == BodyTypes.CostumeMakeup);
            BetterCASThemeText.Apply(controller);   // the theme's colours before the first frame
            // "Worn makeup" strip, as the worn accessories of Clothing (BetterCASMakeupWorn.cs).
            // After the chooser: the strip stands right of it.
            BetterCASMakeupWorn.Attach(controller, category == BodyTypes.CostumeMakeup);
            BetterCASTiming.Show(sLastPageButton, "Makeup open");   // developer timing only: shows the copy button status
        }

        // One note in BetterCAS_Errors (once per session per moment): the state of EA's Design
        // button of the Costume tab. Information only, to find out why a button is not seen.
        // Developer information only: written while the timing measures are on
        // ("bettercas_timing"). In a normal game the error log holds errors and nothing else.
        private static void NoteDesignButton(string moment, Button button)
        {
            if (!BetterCASTiming.Enabled)
            {
                return;
            }
            try
            {
                string text = "Information, not an error. ";
                if (button == null)
                {
                    text += "The Design button was not found.";
                }
                else
                {
                    WindowBase parent = button.Parent;
                    text += "visible " + button.Visible + ", enabled " + button.Enabled
                        + ", position " + (int)button.Position.x + "," + (int)button.Position.y
                        + ", size " + (int)button.Area.Width + "x" + (int)button.Area.Height
                        + "; parent " + (parent == null ? "none" : "visible " + parent.Visible
                            + ", position " + (int)parent.Position.x + "," + (int)parent.Position.y
                            + ", size " + (int)parent.Area.Width + "x" + (int)parent.Area.Height);
                }
                BetterCASLog.Note("CASMakeup design button, " + moment, text);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.NoteDesignButton", bcError);
            }
        }

        private static void ApplyBetterPanelGeometryCore(CASMakeup controller, BodyTypes category)
        {
            bool costume = category == BodyTypes.CostumeMakeup;

            if (costume)
            {
                // The Design button is placed below, with the other buttons of this tab.
                SetVisible(GetButton(ButtonShareCostumeField, controller), false);
                SetVisible(GetButton(ButtonDeleteCostumeField, controller), false);
                SetVisible(GetButton(ButtonDeleteField, controller), false);
                SetVisible(GetButton(ButtonColorField, controller), false);
                SetVisible(GetButton(ButtonShareField, controller), false);

                ItemGrid costumeGrid = GetItemGrid(GridCostumePartsField, controller);
                if (costumeGrid != null)
                {
                    costumeGrid.Area = BCScale.R(13f, 0f, 411f, 650f);
                    costumeGrid.CellArea = BCScale.V(398f, 145f);
                }
                SetControlArea(controller, CostumeFirstPageButtonControlID, BCScale.R(101f, 584f, 133f, 616f));
                SetControlArea(controller, CostumePreviousPageButtonControlID, BCScale.R(136f, 584f, 168f, 616f));
                SetControlArea(controller, CostumeNextPageButtonControlID, BCScale.R(230f, 584f, 262f, 616f));
                SetControlArea(controller, CostumeLastPageButtonControlID, BCScale.R(265f, 584f, 297f, 616f));
                SetControlArea(controller, CostumePageTextControlID, BCScale.R(171f, 592f, 227f, 608f));
            }
            else
            {
                // Undo what the costume branch hid. Share stays hidden on purpose.
                SetVisible(GetButton(ButtonDeleteField, controller), true);
                SetVisible(GetButton(ButtonColorField, controller), true);
                SetVisible(GetButton(ButtonShareField, controller), false);
            }

            // Same content footprint as the Hair screen.
            FieldInfo windowField = costume ? WindowCostumeField : WindowMakeupField;
            Window window = windowField != null ? windowField.GetValue(controller) as Window : null;
            // Wider / taller normal catalog (0 for costume, see SetSize).
            float ew = BetterCASMakeupSize.ExtraDesign;
            float eh = BetterCASMakeupSize.ExtraHeightDesign;
            float hw = ew * 0.5f;
            // The rear panel grows a bit more than the catalog (see BetterCASMakeupSize):
            // the colors part below the divider gets the difference, the colors stay centered in it.
            float rearEh = BetterCASMakeupSize.RearExtraHeightDesign;
            float colorsDown = eh + (rearEh - eh) * 0.5f;
            if (window != null)
            {
                window.Area = costume ? BCScale.R(60f, 92f, 502f, 980f) : BCScale.R(60f, 92f, 502f + ew, 840f + rearEh);
            }

            // Lock button beside the star, like Hair.
            SetControlArea(controller, LockButtonControlID, BCScale.R(386f + ew, 63f, 416f + ew, 93f));
            // The rest of the header: title and category buttons stay centered, the
            // filter and EA's filter list stay on the right edge.
            SetPosition(BetterCASPanelTitle.Find(controller), 133f + hw, 36f);
            WindowBase eyeshadowButton = controller.GetChildByID(0x100U, true);
            SetPosition(eyeshadowButton != null ? eyeshadowButton.Parent : null, 153f + hw, 36f);
            WindowBase filterHolder = controller.GetChildByID(0x00002007U, true);
            SetPosition(filterHolder, 489f + ew, 18f);
            // EA's filter list follows its moved position holder.
            BetterCASClothingSize.PlaceContentFilter(filterHolder);
            SetPosition(controller.GetChildByID(0x00001006U, true), 355f + ew, -29f);
            // The two size buttons (hidden in costume, see BindSizeButtons).
            SetControlArea(controller, ColumnsButtonControlID, BCScale.R(444f + ew, 28f, 472f + ew, 56f));
            SetControlArea(controller, RowsButtonControlID, BCScale.R(6f, 396f + eh, 34f, 424f + eh));

            if (costume)
            {
                // The pager row sits under the last row shown (its layout place at 4 rows).
                float pagerY = 586f - CostumeShiftDesign;
                SetPosition(controller.GetChildByID(CostumeFirstPageButtonControlID, true), 107f, pagerY);
                SetPosition(controller.GetChildByID(CostumePreviousPageButtonControlID, true), 138f, pagerY);
                SetPosition(controller.GetChildByID(CostumeNextPageButtonControlID, true), 232f, pagerY);
                SetPosition(controller.GetChildByID(CostumeLastPageButtonControlID, true), 263f, pagerY);
                SetPosition(controller.GetChildByID(CostumePageTextControlID, true), 171f, pagerY + 6f);

                // "Change color" of the worn face paint (EA's own button and click). It is
                // on only while a face paint is worn, like EA does when one is put on or taken off.
                Button designButton = GetButton(ButtonDesignCostumeField, controller);
                if (designButton != null)
                {
                    designButton.Visible = ShowCostumeDesignButton;
                    if (ShowCostumeDesignButton)
                    {
                        // Same coordinates as the pager buttons above: the Costume window's own pixels
                        // (the button and the pager share this parent in the layout). In EA's
                        // layout this button hangs from the bottom of its window (SimpleLayout,
                        // Anchor 2), and a place given as it is put it far under the panel.
                        PlaceInParent(designButton, BCScale.S(CostumeDesignButtonX),
                            BCScale.S(CostumeDesignButtonY - CostumeShiftDesign));
                        designButton.Enabled = BetterGetWornPart(BodyTypes.CostumeMakeup).Key != ResourceKey.kInvalidResourceKey;
                        MoveToFront(designButton);
                    }
                }
                // Developer build only (timing measures on): where the button is now, and
                // a moment later. Nothing is queued in a normal game.
                if (BetterCASTiming.Enabled)
                {
                    NoteDesignButton("just placed", designButton);
                    Simulator.AddObject(new OneShotFunctionTask(delegate
                    {
                        Simulator.AddObject(new OneShotFunctionTask(delegate
                        {
                            NoteDesignButton("two ticks later", GetButton(ButtonDesignCostumeField, controller));
                        }));
                    }));
                }
            }

            if (!costume)
            {
                foreach (uint id in LegacyDividerIds)
                {
                    WindowBase divider = controller.GetChildByID(id, true);
                    if (divider != null)
                    {
                        divider.Visible = false;
                    }
                }

                // The 4 x 4 catalog stays above the rear panel skin, so the old
                // divider never shows through the fourth row.
                WindowBase catalogPanel = controller.GetChildByID(NormalCatalogPanelControlID, true);
                if (catalogPanel != null)
                {
                    catalogPanel.Area = BCScale.R(0f, -1f, 398f + ew, 434f + eh);
                    catalogPanel.MoveToFront();
                }
                ItemGrid partsGrid = GetItemGrid(GridMakeupPartsField, controller);
                if (partsGrid != null)
                {
                    partsGrid.Area = BCScale.R(3.5f, 2f, 421.5f + ew, 408f + eh);
                }

                // One-line pager "< 1 / 3 >" centered under the thumbnails.
                SetControlArea(controller, FirstPageButtonControlID, BCScale.R(101f + hw, 394f + eh, 133f + hw, 426f + eh));
                SetControlArea(controller, PreviousPageButtonControlID, BCScale.R(136f + hw, 394f + eh, 168f + hw, 426f + eh));
                SetControlArea(controller, NextPageButtonControlID, BCScale.R(230f + hw, 394f + eh, 262f + hw, 426f + eh));
                SetControlArea(controller, LastPageButtonControlID, BCScale.R(265f + hw, 394f + eh, 297f + hw, 426f + eh));
                SetControlArea(controller, PageTextControlID, BCScale.R(171f + hw, 402f + eh, 227f + hw, 418f + eh));

                // The colors panel is already at its final place in the LAYO.
                // Never set its Area here: it would break its anchored children.
                // Only its position follows the wider / taller catalog.
                WindowBase colorsPanel = controller.GetChildByID(MakeupColorsPanelControlID, true);
                if (colorsPanel != null)
                {
                    // Same place as the hair colors (measured in game).
                    SetPosition(colorsPanel, 47f + hw, 511f + colorsDown);
                    colorsPanel.MoveToFront();
                }

                // EA sometimes keeps its old column count after a rebuild.
                ItemGrid presetGrid = GetItemGrid(GridMakeupPresetsField, controller);
                if (presetGrid != null)
                {
                    presetGrid.VisibleColumns = 5U;
                    presetGrid.VisibleRows = 2U;
                    presetGrid.Area = BCScale.R(5f, 4f, 327f, 152f);
                }

                // "Remove all makeup" and "change color": under the pager, centered under
                // the catalog (their place at 4 x 4), in Makeup window pixels. In the game's
                // layout they hang from the bottom of the window: placed after its size.
                Button removeAllButton = GetButton(ButtonDeleteField, controller);
                Button colorButton = GetButton(ButtonColorField, controller);
                // Same height as the icon bar of the Hair screen (measured in game).
                PlaceInWindow(window, removeAllButton, 166f + hw, 442f + eh);
                PlaceInWindow(window, colorButton, 200f + hw, 442f + eh);
                MoveToFront(removeAllButton);
                MoveToFront(GetButton(ButtonShareField, controller));
                MoveToFront(colorButton);
            }

            // Rear panel: 505 px wide behind the 545 px makeup panel, like Hair.
            CASFacialDetails facialDetails = FacialDetailsSingletonField != null
                ? FacialDetailsSingletonField.GetValue(null) as CASFacialDetails : null;
            if (facialDetails == null)
            {
                return;
            }

            Rect facialArea = facialDetails.Area;
            facialArea.Width = FacialDetailsPanelWidth + BCScale.S(ew);
            facialArea.Height = costume ? BCScale.S(1080f) : FacialDetailsRootHeight + BCScale.S(rearEh);
            facialDetails.Area = facialArea;

            FieldInfo rearField = costume ? FacialDetailsShortPanelField : FacialDetailsLongPanelField;
            Window rearPanel = rearField != null ? rearField.GetValue(facialDetails) as Window : null;
            if (rearPanel != null)
            {
                Rect rearArea = rearPanel.Area;
                rearArea.Width = FacialDetailsPanelWidth + BCScale.S(ew);
                // Costume has no color section: the single rear panel covers the 4 rows + pager.
                rearArea.Height = costume ? BCScale.S(CostumeRearDesign - CostumeShiftDesign)
                    : FacialDetailsLongPanelHeight + BCScale.S(rearEh);
                rearPanel.Area = rearArea;
            }
            // The rear panel is shared with the other face screens: it gets its usual
            // size back once Makeup is left.
            BetterCASMakeupSize.WatchRearPanel(controller, facialDetails, rearPanel,
                FacialDetailsPanelWidth, FacialDetailsRootHeight, FacialDetailsLongPanelHeight);

            // EA's X shares the top-right notch with the columns arrow: the X follows the
            // panel's right edge, the arrow goes just left of it, above the tools row.
            BetterCASCloseButton.Place(facialDetails, FacialDetailsPanelWidth, BCScale.S(ew),
                controller.GetChildByID(ColumnsButtonControlID, true), controller.GetChildByID(LockButtonControlID, true));
        }

        // ================================================================ catalog size buttons

        private static void BindSizeButtons(CASMakeup controller, bool show)
        {
            sColumnsButton = BindSizeButton(sColumnsButton, controller.GetChildByID(ColumnsButtonControlID, true) as Button,
                OnColumnsButtonClick, show, BetterCASText.Format(ColumnsTooltipKey,
                    "Items per row: [0] (max [1] on this screen). Click for more.", MakeupColumns, BetterCASMakeupSize.MaxColumns));
            sRowsButton = BindSizeButton(sRowsButton, controller.GetChildByID(RowsButtonControlID, true) as Button,
                OnRowsButtonClick, show, BetterCASText.Format(RowsTooltipKey,
                    "Rows: [0] (max [1] on this screen). Click for more.", MakeupRows, BetterCASMakeupSize.MaxRows));
        }

        private static Button BindSizeButton(Button old, Button button, UIEventHandler<UIButtonClickEventArgs> handler,
            bool show, string tooltip)
        {
            if (old != null && !ReferenceEquals(old, button))
            {
                old.Click -= handler;
            }
            if (button == null)
            {
                return null;
            }
            button.Click -= handler;
            button.Click += handler;
            button.Selected = false;
            button.Enabled = show;
            button.Visible = show;
            button.TooltipText = tooltip;
            if (show)
            {
                button.MoveToFront();
            }
            return button;
        }

        private static void OnColumnsButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            int next = MakeupColumns + 1;
            sMakeupColumns = next > BetterCASMakeupSize.MaxColumns ? MinSize : next;
            BetterCASSettings.Store();   // kept for the next game
            if (eventArgs != null)
            {
                eventArgs.Handled = true;
            }
            ResizeMakeupCatalog(BetterCASText.Format(ColumnsMessageKey, "BetterCAS: [0] items per row.", MakeupColumns));
        }

        private static void OnRowsButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            int next = MakeupRows + 1;
            if (BetterCASMakeupSize.MaxRows < MinSize)
            {
                // A screen too short for 4 rows shows as many as fit: nothing to choose,
                // and the choice saved for a taller screen is left alone.
                if (eventArgs != null)
                {
                    eventArgs.Handled = true;
                }
                return;
            }
            sMakeupRows = next > BetterCASMakeupSize.MaxRows ? FewestRows : next;
            BetterCASSettings.Store();   // kept for the next game
            if (eventArgs != null)
            {
                eventArgs.Handled = true;
            }
            ResizeMakeupCatalog(BetterCASText.Format(RowsMessageKey, "BetterCAS: [0] rows.", MakeupRows));
        }

        // Never inside the click: the rebuild moves the clicked button itself. The
        // rebuild (BetterCAS's PopulatePartsGrid) runs on the next frame.
        private static WindowBase sResizeHost;
        private static string sResizeMessage;

        private static void ResizeMakeupCatalog(string message)
        {
            sResizeMessage = message;
            WindowBase host = sBoundController;
            if (host == null || sResizeHost != null)
            {
                return;
            }
            sResizeHost = host;
            host.Tick += OnResizeTick;
        }

        private static void OnResizeTick(WindowBase sender, UIEventArgs args)
        {
            if (sResizeHost != null)
            {
                try
                {
                    sResizeHost.Tick -= OnResizeTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASMakeup.OnResizeTick", bcError);
                }
                sResizeHost = null;
            }
            CASMakeup controller = sBoundController;
            BodyTypes category = sPagingCategory;
            if (controller != null && category != BodyTypes.CostumeMakeup)
            {
                try
                {
                    PopulateBetterPartsGrid(controller, category);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASMakeup.OnResizeTick", bcError);
                }
                // Right away as well (the rebuild also schedules it for the next task):
                // the panel, the white background and the buttons follow on this frame.
                try
                {
                    ApplyBetterPanelGeometry(controller, category);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASMakeup.OnResizeTick", bcError);
                }
            }
            if (sResizeMessage != null)
            {
                try
                {
                    if (BetterCASMessages.SizeChanges)
                    {
                        StyledNotification.Show(new StyledNotification.Format(sResizeMessage,
                            StyledNotification.NotificationStyle.kGameMessagePositive));
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASMakeup.OnResizeTick", bcError);
                }
                sResizeMessage = null;
            }
        }

        // Layout pixels (scaled for interface-scaling mods).
        // Puts a child at a place given in Makeup window layout pixels, whatever its parent.
        private static void PlaceInWindow(WindowBase window, WindowBase child, float x, float y)
        {
            if (window == null || child == null)
            {
                return;
            }
            WindowBase parent = child.Parent;
            if (parent == null)
            {
                return;
            }
            Vector2 wanted = parent.ScreenToWindow(window.WindowToScreen(BCScale.V(x, y)));
            // These buttons hang from the bottom of the window (BetterCASBorrow.PutNative).
            BetterCASBorrow.PutNative(child, wanted.x, wanted.y);
        }

        private static void SetPosition(WindowBase window, float x, float y)
        {
            if (window == null)
            {
                return;
            }
            Vector2 wanted = BCScale.V(x, y);
            Vector2 now = window.Position;
            if (Math.Abs(now.x - wanted.x) > 0.5f || Math.Abs(now.y - wanted.y) > 0.5f)
            {
                window.Position = wanted;
            }
        }

        // ================================================================ remove all

        private static void FinishRemoveAllTask()
        {
            ICASModel model = Responder.Instance.CASModel;
            while (model != null && model.IsProcessing())
            {
                Simulator.Sleep(0U);
            }

            // OneShotFunctionTask hides the errors of its work: they are caught here.
            try
            {
                CASMakeup controller = sBoundController;
                if (controller == null || controller.Disposed)
                {
                    return;
                }

                if (CASMakeup.sCategory != BodyTypes.CostumeMakeup)
                {
                    BuildPagingSource(CASMakeup.sCategory);
                    sCurrentPage = 0;
                    RenderCurrentPage(controller);

                    ItemGrid presets = GetItemGrid(GridMakeupPresetsField, controller);
                    if (presets != null)
                    {
                        presets.Clear();
                        presets.SelectedItem = -1;
                    }
                    SetEnabled(GetButton(ButtonColorField, controller), false);
                    SetEnabled(GetButton(ButtonFilterField, controller), false);
                }
                else
                {
                    PopulateBetterPartsGrid(controller, BodyTypes.CostumeMakeup);
                    SetEnabled(GetButton(ButtonDesignCostumeField, controller), false);
                }

                RefreshRemoveAllButtonState(controller);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.FinishRemoveAllTask", bcError);
            }
        }

        private static List<CASPart> GetAllWornMakeupParts()
        {
            List<CASPart> result = new List<CASPart>();
            ICASModel model = Responder.Instance.CASModel;
            foreach (BodyTypes category in AllMakeupTypes)
            {
                List<CASPart> worn = model.GetWornParts(category);
                if (worn != null)
                {
                    result.AddRange(worn);
                }
            }
            return result;
        }

        private static bool HasAnyWornMakeup()
        {
            ICASModel model = Responder.Instance.CASModel;
            foreach (BodyTypes category in AllMakeupTypes)
            {
                List<CASPart> worn = model.GetWornParts(category);
                if (worn != null && worn.Count > 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void RefreshRemoveAllButtonState(CASMakeup controller)
        {
            if (controller == null)
            {
                return;
            }
            bool enabled = HasAnyWornMakeup();
            string tooltip = RemoveAllTooltip;
            foreach (Button button in new Button[] { GetButton(ButtonDeleteField, controller), GetButton(ButtonDeleteCostumeField, controller) })
            {
                if (button != null)
                {
                    button.Enabled = enabled;
                    button.TooltipText = tooltip;
                }
            }
        }

        // ================================================================ pager

        private static void BindPagingControls(CASMakeup controller)
        {
            if (controller == null)
            {
                return;
            }

            // Mouse wheel on the catalog: previous / next page.
            BetterCASWheelPaging.Attach(controller.GetChildByID(NormalCatalogPanelControlID, true), BetterWheelPageStep);
            BetterCASWheelPaging.Attach(sBoundGrid, BetterWheelPageStep);

            bool costume = sPagingCategory == BodyTypes.CostumeMakeup;
            Button first = controller.GetChildByID(costume ? CostumeFirstPageButtonControlID : FirstPageButtonControlID, true) as Button;
            Button previous = controller.GetChildByID(costume ? CostumePreviousPageButtonControlID : PreviousPageButtonControlID, true) as Button;
            Button next = controller.GetChildByID(costume ? CostumeNextPageButtonControlID : NextPageButtonControlID, true) as Button;
            Button last = controller.GetChildByID(costume ? CostumeLastPageButtonControlID : LastPageButtonControlID, true) as Button;

            BindPageButton(ref sFirstPageButton, first, OnFirstPageClick);
            BindPageButton(ref sPreviousPageButton, previous, OnPreviousPageClick);
            BindPageButton(ref sNextPageButton, next, OnNextPageClick);
            BindPageButton(ref sLastPageButton, last, OnLastPageClick);

            sPageText = controller.GetChildByID(costume ? CostumePageTextControlID : PageTextControlID, true) as Text;
            if (sPageText != null)
            {
                sPageText.Visible = true;
                sPageText.MoveToFront();
            }

            UpdatePagingPresentation();
        }

        private static void BindPageButton(ref Button field, Button button,
            UIEventHandler<UIButtonClickEventArgs> handler)
        {
            if (field != null && !ReferenceEquals(field, button))
            {
                field.Click -= handler;
            }
            field = button;
            if (field != null)
            {
                field.Click -= handler;
                field.Click += handler;
                field.Visible = true;
                field.MoveToFront();
            }
        }

        private static void OnFirstPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            GoToPage(0);
        }

        private static void OnPreviousPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            GoToPage(sCurrentPage - 1);
        }

        private static void OnNextPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            GoToPage(sCurrentPage + 1);
        }

        private static void OnLastPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            GoToPage(sTotalPages - 1);
        }

        private static void BetterWheelPageStep(int step)
        {
            GoToPage(Math.Max(0, Math.Min(sTotalPages - 1, sCurrentPage + step)));
        }

        private static void GoToPage(int page)
        {
            if (page < 0 || page >= sTotalPages || page == sCurrentPage)
            {
                return;
            }
            sPageDirection = page > sCurrentPage ? 1 : -1;
            sCurrentPage = page;

            if (sBoundController == null || CASMakeup.sCategory != sPagingCategory)
            {
                return;
            }
            BetterCASTiming.StartIfIdle(1000);
            UpdatePagingPresentation();   // the page number follows every click at once
            RequestPageBuild();           // costume rows too: quick page changes build once
        }

        // ================================================================ page fade-in

        // The old page stays as it is until the new one replaces it (no extra wait, no
        // white phase). The new makeup pictures then appear a little transparent and fade
        // in quickly. Only the pictures fade: the tiles, their icons and the frame stay.
        // A single click builds the page on the next frame. Fast page changes (mouse
        // wheel, quick clicks) are not built one by one: while they keep coming, the old
        // page stays, and only the page the player stops on is built.
        // The fade is the opacity of each picture's ShadeColor. Costume makeup (rows)
        // keeps a direct page change.
        private const float FadeStartLevel = 0.4f;    // opacity of the new pictures when they appear
        private const int FadeInMs = 150;
        private const int MaxStepMs = 33;             // a frozen frame never skips the fade
        private const int TransitionTimeoutMs = 2000; // never leave the pictures faded
        private const int RapidRequestMs = 150;       // a request this soon after the last one (or a build) is "fast"
        private const int SettleMs = 120;             // fast page changes: build once they pause this long

        private const int TransitionIdle = 0;
        private const int TransitionPending = 1;      // build once sTransitionReadyAt is reached
        private const int TransitionBuilding = 2;
        private const int TransitionFadingIn = 3;

        private static int sTransitionState = TransitionIdle;
        private static WindowBase sTransitionHost;
        private static int sTransitionLastRequest;
        private static int sTransitionReadyAt;
        private static int sLastBuildEnd;
        private static float sShadeLevel = 1f;
        private static int sShadeLastTick;
        private static readonly List<WindowBase> sPageThumbnails = new List<WindowBase>();

        private static void RequestPageBuild()
        {
            int now = System.Environment.TickCount;
            // Measured from the end of the last build too: wheel steps that came during a
            // build's freeze all arrive right after it.
            bool rapid = unchecked(now - sTransitionLastRequest) < RapidRequestMs
                || unchecked(now - sLastBuildEnd) < RapidRequestMs;
            sTransitionLastRequest = now;
            if (sTransitionState == TransitionPending)
            {
                // Already planned: it builds the latest page, once the requests pause.
                if (rapid)
                {
                    sTransitionReadyAt = now + SettleMs;
                }
                return;
            }
            sTransitionReadyAt = rapid ? now + SettleMs : now;
            if (sTransitionState == TransitionIdle)
            {
                CancelPrefetch();
            }
            if (sTransitionHost == null)
            {
                sTransitionHost = BetterCASFrame.Host(sBoundGrid);
                if (sTransitionHost == null)
                {
                    BuildRequestedPage();   // no window to wait on: build now
                    return;
                }
                sTransitionHost.Tick += OnPageTransitionTick;
            }
            sTransitionState = TransitionPending;
        }

        private static void BuildRequestedPage()
        {
            if (sPagingCategory == BodyTypes.CostumeMakeup)
            {
                RenderCostumePage(sBoundController);
                BetterCASTiming.Mark("page");
                BetterCASTiming.Show(sLastPageButton, "Makeup page");
                return;
            }
            RenderCurrentPage(sBoundController);
        }

        private static void OnPageTransitionTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                int now = System.Environment.TickCount;
                if (sTransitionState == TransitionIdle || sBoundController == null || sBoundGrid == null
                    || CASMakeup.sCategory != sPagingCategory
                    || unchecked(now - sTransitionLastRequest) > TransitionTimeoutMs)
                {
                    EndPageTransition();
                    return;
                }

                if (sTransitionState == TransitionPending)
                {
                    if (unchecked(now - sTransitionReadyAt) < 0)
                    {
                        return;   // page changes still coming: the old page stays
                    }
                    if (sPagingCategory == BodyTypes.CostumeMakeup)
                    {
                        // Costume rows: built once the page changes pause, no fade.
                        BuildRequestedPage();
                        sLastBuildEnd = System.Environment.TickCount;
                        EndPageTransition();
                        return;
                    }
                    sTransitionState = TransitionBuilding;
                    sShadeLevel = FadeStartLevel;   // the new pictures take it as they are shown
                    RenderCurrentPage(sBoundController);   // ends with OnPageBuilt
                    sLastBuildEnd = System.Environment.TickCount;
                    BetterCASTiming.Mark("page");
                    BetterCASTiming.Show(sLastPageButton, "Makeup page");
                }
                else if (sTransitionState == TransitionFadingIn)
                {
                    AnimateShade(now);
                    if (sShadeLevel >= 1f)
                    {
                        EndPageTransition();
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.OnPageTransitionTick", bcError);
                EndPageTransition();
            }
        }

        // Called when every tile of the page on screen exists.
        private static void OnPageBuilt()
        {
            if (sTransitionState != TransitionBuilding)
            {
                return;
            }
            sTransitionState = TransitionFadingIn;
            sShadeLastTick = System.Environment.TickCount;
        }

        // Raises the pictures' opacity. Each frame counts for MaxStepMs at most: the
        // frame of a page build (the game is frozen for a moment) does not make the
        // fade jump to the end.
        private static void AnimateShade(int now)
        {
            int step = unchecked(now - sShadeLastTick);
            sShadeLastTick = now;
            if (step <= 0)
            {
                return;
            }
            if (step > MaxStepMs)
            {
                step = MaxStepMs;
            }
            float level = Math.Min(1f, sShadeLevel + (1f - FadeStartLevel) * step / FadeInMs);
            if (level != sShadeLevel)
            {
                sShadeLevel = level;
                ApplyShade();
            }
        }

        // New and refilled tiles take the current opacity in the same frame, before the
        // game draws them.
        private static void ShadeNewTilesIfFading(ItemGrid grid)
        {
            if (sTransitionState == TransitionIdle || grid == null)
            {
                return;
            }
            sPageThumbnails.Clear();
            try
            {
                foreach (ItemGridCellItem item in grid.Items)
                {
                    if (item.mWin == null)   // ItemGridCellItem is a struct
                    {
                        continue;
                    }
                    WindowBase thumbnail = item.mWin.GetChildByID(TileThumbnailID, true);
                    if (thumbnail != null)
                    {
                        sPageThumbnails.Add(thumbnail);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.ShadeNewTilesIfFading", bcError);
            }
            ApplyShade();
        }

        private static void ApplyShade()
        {
            uint alpha = (uint)(sShadeLevel * 255f + 0.5f);
            if (alpha > 255U)
            {
                alpha = 255U;
            }
            Color shade = new Color((alpha << 24) | 0x00FFFFFFU);
            for (int i = 0; i < sPageThumbnails.Count; i++)
            {
                WindowBase thumbnail = sPageThumbnails[i];
                try
                {
                    if (thumbnail != null && !thumbnail.Disposed)
                    {
                        thumbnail.ShadeColor = shade;
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASMakeup.ApplyShade", bcError);
                }
            }
        }

        // Brings the pictures to full opacity at once and stops the page change.
        private static void EndPageTransition()
        {
            sTransitionState = TransitionIdle;
            if (sTransitionHost != null)
            {
                try
                {
                    sTransitionHost.Tick -= OnPageTransitionTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASMakeup.EndPageTransition", bcError);
                }
                sTransitionHost = null;
            }
            if (sShadeLevel < 1f)
            {
                sShadeLevel = 1f;
                ApplyShade();
            }
            sPageThumbnails.Clear();
        }

        private static void ClampCurrentPage()
        {
            if (sTotalPages <= 0 || sCurrentPage < 0)
            {
                sCurrentPage = 0;
            }
            else if (sCurrentPage >= sTotalPages)
            {
                sCurrentPage = sTotalPages - 1;
            }
        }

        // New tiles need the mouse wheel too. Not done on every page change: it walks
        // every window of every tile, and reused tiles already have it.
        private static void AttachWheelToTiles()
        {
            BetterCASWheelPaging.Attach(sBoundGrid, BetterWheelPageStep);
        }

        private static void UpdatePagingPresentation()
        {
            HideNativeScrolling(sBoundGrid);

            bool hasPrevious = sCurrentPage > 0;
            bool hasNext = sCurrentPage < sTotalPages - 1;
            UpdatePageButton(sFirstPageButton, hasPrevious, BetterCASText.FirstPage);
            UpdatePageButton(sPreviousPageButton, hasPrevious, BetterCASText.PreviousPage);
            UpdatePageButton(sNextPageButton, hasNext, BetterCASText.NextPage);
            UpdatePageButton(sLastPageButton, hasNext, BetterCASText.LastPage);

            if (sPageText != null)
            {
                sPageText.Caption = (sCurrentPage + 1) + "/" + sTotalPages;
            }
        }

        private static void UpdatePageButton(Button button, bool enabled, string tooltip)
        {
            if (button != null)
            {
                button.Visible = true;
                button.Enabled = enabled;
                button.TooltipText = tooltip;
            }
        }

        // ================================================================ small helpers

        private static List<object> GetVisiblePartsWithInvalid(BodyTypes category)
        {
            List<object> result = new List<object>();
            result.Add(default(CASPart));
            ArrayList visible = Responder.Instance.CASModel.GetVisibleCASParts(category);
            if (visible != null)
            {
                foreach (object item in visible)
                {
                    if (item is CASPart)
                    {
                        BetterCASHideListData.ObserveCatalogPart((CASPart)item);
                    }
                    result.Add(item);
                }
            }
            return result;
        }

        // The makeup being edited: the active layer for makeup that can be stacked.
        private static CASPart BetterGetWornPart(BodyTypes type)
        {
            return MultiMakeupSlots.GetActivePart(type);
        }

        // Lights the catalog tile of the active layer (after a layer was added, removed or picked).
        internal static void SelectActiveLayerTile()
        {
            try
            {
                if (sBoundGrid == null || sPagingCategory == BodyTypes.CostumeMakeup)
                {
                    return;
                }
                CASPart worn = BetterGetWornPart(sPagingCategory);
                int index = -1;
                if (worn.Key != ResourceKey.kInvalidResourceKey)
                {
                    for (int i = 0; i < sEntries.Count; i++)
                    {
                        if (sEntries[i].Key == worn.Key)
                        {
                            index = i;
                            break;
                        }
                    }
                }
                sWornEntryIndex = index;
                int local = index >= 0 ? index - sCurrentPage * NormalItemsPerPage : (sCurrentPage == 0 ? 0 : -1);
                sBoundGrid.SelectedItem = local >= 0 && local < sBoundGrid.Count ? local : -1;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.SelectActiveLayerTile", bcError);
                // Cosmetic only.
            }
        }

        private static void HideNativeScrolling(ItemGrid grid)
        {
            if (grid == null)
            {
                return;
            }
            if (grid.VScrollbar != null)
            {
                grid.VScrollbar.Visible = false;
            }
            if (grid.HScrollbar != null)
            {
                grid.HScrollbar.Visible = false;
            }
        }

        // Puts a window's top-left corner at x, y of its parent (pixels already scaled),
        // whatever edge of the parent the layout ties the window to.
        private static void PlaceInParent(WindowBase window, float x, float y)
        {
            BetterCASBorrow.PutNative(window, x, y);
        }

        private static void SetControlArea(CASMakeup controller, uint controlId, Rect area)
        {
            WindowBase control = controller != null ? controller.GetChildByID(controlId, true) : null;
            if (control != null)
            {
                control.Area = area;
            }
        }

        private static void SetVisible(WindowBase window, bool visible)
        {
            if (window != null)
            {
                window.Visible = visible;
            }
        }

        private static void SetEnabled(WindowBase window, bool enabled)
        {
            if (window != null)
            {
                window.Enabled = enabled;
            }
        }

        private static void MoveToFront(WindowBase window)
        {
            if (window != null)
            {
                window.MoveToFront();
            }
        }

        private static ItemGrid GetItemGrid(FieldInfo field, CASMakeup controller)
        {
            return field != null && controller != null ? field.GetValue(controller) as ItemGrid : null;
        }

        private static Button GetButton(FieldInfo field, CASMakeup controller)
        {
            return field != null && controller != null ? field.GetValue(controller) as Button : null;
        }
    }
    /*
     * Size of the normal Makeup catalog (eyeshadow, eyeliner, blush, lipstick): columns
     * (to the right) and rows (down). Not a patch class: no MonoPatcher rules apply here.
     *
     * Each column or row beyond 4 adds 96 layout pixels. The Makeup code places every
     * window itself (ApplyBetterPanelGeometryCore) and adds ExtraDesign /
     * ExtraHeightDesign: title and category buttons and pager stay centered, the filter
     * and lock stay on the right edge, the pager and the color panel move down.
     * The rear panel (EA's CASFacialDetails, shared with the other face screens) grows
     * too, and gets its usual size back as soon as Makeup is left.
     * The limits come from the screen, like Clothing and Hair: the panel stays in the
     * left 52% of the screen, above CAS's bottom bar.
     */
    internal static class BetterCASMakeupSize
    {
        private const float PitchDesign = 96f;
        private const float PanelRightDesign = 487f;    // white panel, Makeup window pixels, at 4 columns
        internal const float PanelBottomDesign = 822f;  // white panel, Makeup window pixels, at 4 rows
        private const float RightWindowDesign = 85f;    // gap + the "copy to outfits" list on the right
        internal const float BottomBarDesign = 105f;    // top of CAS's bottom bar (outfit buttons)
        private const float LeftShareOfScreen = 0.52f;
        private const int MaxSizeEver = 8;

        // The rear panel's skin is stretched between its fixed top and bottom borders, and
        // the divider between the catalog part and the colors part is in that stretched
        // band: it only moves by about 70% of any extra height. The rear panel therefore
        // grows by ExtraHeightDesign / DividerFollowRatio, so the divider moves by the
        // whole extra height of the catalog; the colors part gets the rest.
        private const float DividerFollowRatio = 0.7f;

        internal static int MaxColumns = 4;
        internal static int MaxRows = 4;
        private const int ScreenFewestRows = 2;

        // Layout pixels added (0 at 4 x 4 and in costume makeup).
        internal static float ExtraDesign;
        internal static float ExtraHeightDesign;
        // Layout pixels added to the rear panel's height (more than ExtraHeightDesign).
        internal static float RearExtraHeightDesign;

        // Called before the pages are built.
        internal static void UpdateLimits(WindowBase controller)
        {
            try
            {
                MaxColumns = 4;
                MaxRows = 4;
                Window main = UIManager.GetMainWindow();
                if (controller == null || main == null || main.Area.Width <= 0f || main.Area.Height <= 0f)
                {
                    return;
                }
                float right = controller.WindowToScreen(new Vector2(BCScale.S(PanelRightDesign), 0f)).x;
                float bottom = controller.WindowToScreen(new Vector2(0f, BCScale.S(PanelBottomDesign))).y;
                float pitch = BCScale.S(PitchDesign);
                float rowCost = BCScale.S(PitchDesign / DividerFollowRatio);   // the rear panel grows more
                float roomRight = main.Area.Width * LeftShareOfScreen - right - BCScale.S(RightWindowDesign);
                float roomDown = main.Area.Height - BCScale.S(BottomBarDesign) - bottom;
                MaxColumns = Math.Min(MaxSizeEver, 4 + Math.Max(0, (int)Math.Floor(roomRight / pitch)));
                // Fewer than 4 rows when the screen is too short for 4 (small resolutions,
                // windowed game), never fewer than ScreenFewestRows.
                MaxRows = Math.Min(MaxSizeEver, Math.Max(ScreenFewestRows, 4 + (int)Math.Floor(roomDown / rowCost)));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.UpdateLimits", bcError);
                MaxColumns = 4;
                MaxRows = 4;
            }
        }

        internal static void SetSize(int columns, int rows)
        {
            ExtraDesign = PitchDesign * (columns - 4);
            ExtraHeightDesign = PitchDesign * (rows - 4);
            RearExtraHeightDesign = ExtraHeightDesign / DividerFollowRatio;
        }

        // ---------------------------------------------------------------- rear panel (shared)

        private static WindowBase sMakeup;
        private static WindowBase sFacial;
        private static WindowBase sRear;
        private static float sBaseWidth;
        private static float sBaseRootHeight;
        private static float sBaseRearHeight;
        private static float sSetWidth;
        private static float sSetRootHeight;
        private static float sSetRearHeight;
        private static int sWatchFrames;
        private static WindowBase sWatchHost;
        // Frames left on which the watch looks at every frame (a button of the Facial
        // details panel was just clicked: Makeup may be leaving).
        private const int FastWatchFrames = 20;
        private static int sWatchFast;
        // Makeup has been seen on screen since the panel was last sized, and when that was;
        // a button that leaves Makeup was clicked.
        private static bool sSeenShown;
        private static int sSizedTick;
        private static bool sLeaving;
        private const int AppearMs = 3000;

        // Called right after the Makeup code sized the rear panel (base sizes + extras).
        internal static void WatchRearPanel(WindowBase makeup, WindowBase facial, WindowBase rear,
            float baseWidth, float baseRootHeight, float baseRearHeight)
        {
            try
            {
                float extra = BCScale.S(ExtraDesign);
                float down = BCScale.S(RearExtraHeightDesign);
                // (Smaller counts too: fewer than 4 rows on a short screen.)
                if (facial == null || (Math.Abs(extra) < 0.5f && Math.Abs(down) < 0.5f))
                {
                    return;   // usual size: nothing to give back later
                }
                sMakeup = makeup;
                sFacial = facial;
                sRear = rear;
                sBaseWidth = baseWidth;
                sBaseRootHeight = baseRootHeight;
                sBaseRearHeight = baseRearHeight;
                sSetWidth = baseWidth + extra;
                sSetRootHeight = baseRootHeight + down;
                sSetRearHeight = baseRearHeight + down;
                sLeaving = false;
                if (makeup == null || makeup.Disposed || !makeup.Visible)
                {
                    sSeenShown = false;
                    sSizedTick = System.Environment.TickCount;
                }
                // The watch runs on a window that always ticks (the scene), not on the
                // panel: a panel of a CAS that was closed never ticks again, and the watch
                // would stay "on" for ever without doing its job.
                WindowBase host = BetterCASFrame.Host(facial);
                if (sWatchHost != null && (sWatchHost.Disposed || !(sWatchHost == host)))
                {
                    try
                    {
                        if (!sWatchHost.Disposed)
                        {
                            sWatchHost.Tick -= OnWatchTick;
                        }
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("CASMakeup.WatchRearPanel", bcError);
                    }
                    sWatchHost = null;
                }
                if (sWatchHost == null && host != null)
                {
                    sWatchHost = host;
                    sWatchFrames = 0;
                    host.Tick += OnWatchTick;
                }
                // A face screen or Tattoos pressed: the panel goes back at once.
                BetterCASTabLeave.WatchFacial(facial);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.SetSize", bcError);
            }
        }

        // A button of the Facial details panel was clicked, and EA has handled it
        // (BetterCASTabLeave). When that click left Makeup, the panel and the X go back
        // now; when Makeup is still there, the watch looks at each of the next frames
        // instead of every 15.
        internal static void TabClicked()
        {
            if (sWatchHost == null)
            {
                return;   // the panel has its usual size: nothing to give back
            }
            sWatchFast = FastWatchFrames;
            sLeaving = true;
            GiveRearBack();
        }

        // Once Makeup is gone (another face screen, another tab...), the shared panel gets
        // its usual size back, unless another screen already gave it its own size.
        private static void OnWatchTick(WindowBase sender, UIEventArgs args)
        {
            if (sWatchFast > 0)
            {
                sWatchFast--;   // a button of the panel was just clicked: every frame
            }
            else if (++sWatchFrames < 15)
            {
                return;
            }
            sWatchFrames = 0;
            GiveRearBack();
        }

        // Makeup is gone (or back at its usual size): the shared panel and the X get
        // their usual place back and the watch stops.
        private static void GiveRearBack()
        {
            try
            {
                bool shown = sMakeup != null && !sMakeup.Disposed && sMakeup.Visible;
                if (shown)
                {
                    sSeenShown = true;
                }
                if (shown && Math.Abs(ExtraDesign) + Math.Abs(ExtraHeightDesign) > 0.5f)
                {
                    return;   // still in Makeup, still at a size of its own
                }
                // Sized but not on screen yet (the game fills the catalog, then shows the
                // window): not "gone". The panel keeps its size and the watch goes on until
                // Makeup shows up, for AppearMs at most (same rule as the Hair panel).
                if (!shown && !sSeenShown && !sLeaving
                    && unchecked(System.Environment.TickCount - sSizedTick) < AppearMs)
                {
                    sWatchFast = Math.Max(sWatchFast, 2);
                    return;
                }
                // Another category was pressed: the panel fades out with Makeup, at the size
                // Makeup gave it. The watch looks again until it is gone.
                if (!shown && BetterCASTabLeave.Facial.FadingOut(sFacial))
                {
                    return;
                }
                if (!BetterCASTabLeave.Facial.Gone(sFacial))
                {
                    Restore(sFacial, sSetWidth, sSetRootHeight, sBaseWidth, sBaseRootHeight);
                    Restore(sRear, sSetWidth, sSetRearHeight, sBaseWidth, sBaseRearHeight);
                    BetterCASCloseButton.Restore(sFacial);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.OnWatchTick", bcError);
            }
            try
            {
                if (sWatchHost != null && !sWatchHost.Disposed)
                {
                    sWatchHost.Tick -= OnWatchTick;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASMakeup.OnWatchTick", bcError);
            }
            sWatchHost = null;
            sWatchFast = 0;
        }

        private static void Restore(WindowBase window, float setWidth, float setHeight, float baseWidth, float baseHeight)
        {
            if (window == null || window.Disposed)
            {
                return;
            }
            Rect area = window.Area;
            float width = Math.Abs(area.Width - setWidth) <= 0.5f ? baseWidth : area.Width;
            float height = Math.Abs(area.Height - setHeight) <= 0.5f ? baseHeight : area.Height;
            if (Math.Abs(area.Width - width) > 0.5f || Math.Abs(area.Height - height) > 0.5f)
            {
                window.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.TopLeft.x + width, area.TopLeft.y + height);
            }
        }
    }
}
