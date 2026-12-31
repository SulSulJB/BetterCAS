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
     * Clothing screen (tops, bottoms, outfits, shoes, accessories): pagination.
     *
     * 4 rows of 4 items per page. Two catalog modes (button in the header):
     *   - Compact : one tile per garment.
     *   - EA mode : every preset (swatch) of every garment, packed 4 per row.
     *
     * The light source list is filtered (content filter + HideList) BEFORE
     * pagination, so pages are never half empty. Only the visible rows are
     * created. In EA mode without an active filter, invisible pages only keep
     * a tiny index (no preset XML, no thumbnail).
     *
     * Speed:
     *   - The thumbnails of the next and previous pages are requested in the
     *     background shortly after a page is shown.
     *   - From the first CAS screen, a warm-up reads hairstyles and draws the
     *     first two pages of tops, bottoms, outfits and shoes, a little per frame.
     *
     * Helper names must never match an EA method with the same parameters:
     * MonoPatcher would replace EA's method with ours.
     */
    [TypePatch(typeof(CASClothingCategory))]
    public class CASClothingCategoryPatch
    {
        // Catalog size, chosen by the player with two buttons and capped by what fits on
        // the screen (BetterCASClothingSize.MaxRows / MaxItemsPerRow):
        //   - items per row (columns), button 0x0BCA1007 at the top right of the panel;
        //   - rows, button 0x0BCA1008 at the bottom left, next to the pager.
        // Both choices are kept for every game (BetterCASSettings), and saved with the game.
        private const int MinRows = 4;
        private const int MinItemsPerRow = 4;
        private const int MaxItemsPerRow = 7;   // the row LAYO carries 9 item windows (7 + 2 buffers)
        private const uint ItemsPerRowButtonControlID = 0x0BCA1007U;
        private const uint RowsButtonControlID = 0x0BCA1008U;
        [PersistableStatic]
        private static int sItemsPerRow = MinItemsPerRow;
        [PersistableStatic]
        private static int sVisualRows = MinRows;
        private static int ItemsPerRow { get { return ClampSize(sItemsPerRow, MinItemsPerRow, Math.Min(MaxItemsPerRow, BetterCASClothingSize.MaxItemsPerRow)); } }
        private static int VisualRowsPerPage { get { return ClampSize(sVisualRows, FewestRows, BetterCASClothingSize.MaxRows); } }

        // The sizes the player chose, whatever the screen shows: BetterCASSettings keeps
        // them for every game.
        internal static int ChosenColumns
        {
            get { return sItemsPerRow; }
            set { sItemsPerRow = value; }
        }

        internal static int ChosenRows
        {
            get { return sVisualRows; }
            set { sVisualRows = value; }
        }

        // The fewest rows: 4, or less on a screen too short for 4 (the catalog then stays
        // above CAS's bottom bar). The player's choice is kept for a taller screen.
        private static int FewestRows { get { return Math.Min(MinRows, BetterCASClothingSize.MaxRows); } }
        private static int DenseCellsPerPage { get { return VisualRowsPerPage * ItemsPerRow; } }

        private static int ClampSize(int value, int min, int max)
        {
            if (max < min)
            {
                max = min;
            }
            return value < min ? min : (value > max ? max : value);
        }

        // EA rows have 5 windows (3 visible + 2 buffers); BetterCAS uses ItemsPerRow + 2
        // (the row LAYO carries 9: windows 0x50 to 0x58).
        // Row width grows with ItemsPerRow at the ~93 px pitch; the 26 px are left/right
        // padding (originally 398 at 4 items = 4*93 + 26).
        private const float RowItemPitchDesign = 93f;
        private const float RowPaddingDesign = 26f;
        private static float ClothingCellWidth { get { return BCScale.S(RowItemPitchDesign * ItemsPerRow + RowPaddingDesign); } }
        private static float CompactRowPitch { get { return BCScale.S(RowItemPitchDesign); } }
        private static float CompactFirstWindowX { get { return BCScale.S(-91f); } }

        private static Button sItemsPerRowButton;
        private static Button sRowsButton;

        // ---------------------------------------------------------------- control ids

        private const uint CompactButtonControlID = 0x0BCA1001U;
        private const uint PreviousPageButtonControlID = 0x0BCA1002U;
        private const uint NextPageButtonControlID = 0x0BCA1003U;
        private const uint FirstPageButtonControlID = 0x0BCA1004U;
        private const uint LastPageButtonControlID = 0x0BCA1005U;
        private const uint PageTextControlID = 0x0BCA1006U;

        // ---------------------------------------------------------------- text

        private const string CompactOnTooltipKey = "BetterCAS/Tooltip/Clothing:CompactOn";
        private const string CompactOffTooltipKey = "BetterCAS/Tooltip/Clothing:CompactOff";
        private const string CompactOnMessageKey = "BetterCAS/Notification/Clothing:CompactOn";
        private const string CompactOffMessageKey = "BetterCAS/Notification/Clothing:CompactOff";
        private const string ItemsPerRowTooltipKey = "BetterCAS/Tooltip/Clothing:ItemsPerRow";
        private const string ItemsPerRowMessageKey = "BetterCAS/Notification/Clothing:ItemsPerRow";
        private const string RowsTooltipKey = "BetterCAS/Tooltip/Clothing:Rows";
        private const string RowsMessageKey = "BetterCAS/Notification/Clothing:Rows";

        // ---------------------------------------------------------------- state

        // true = one tile per garment; false = EA presets packed 4 per row.
        public static bool CompactCatalog = true;

        private static CASClothingCategory sBoundController;
        private static ItemGrid sBoundGrid;
        private static Button sCompactButton;

        private static Button sFirstPageButton;
        private static Button sPreviousPageButton;
        private static Button sNextPageButton;
        private static Button sLastPageButton;

        internal static Button LastPageButton
        {
            get { return sLastPageButton; }
        }
        private static Text sPageText;

        // EA's own scroll arrows: always hidden.
        private static Button sNativeVScrollUpButton;
        private static Button sNativeVScrollDownButton;
        private static Button sNativeHScrollLeftButton;
        private static Button sNativeHScrollRightButton;

        private static int sCurrentPage;
        private static int sTotalPages;

        // Rows of the whole catalog (compact mode, or EA mode with an active filter).
        private static ArrayList sPagingSource = new ArrayList();

        // EA mode without a filter: one tiny index entry per garment.
        private static bool sDenseFastMode;
        private static ArrayList sDenseFastIndex = new ArrayList();
        private static int sDenseFastVisualRows;

        private static bool sHasCategoryState;
        private static CASClothingCategory.Category sLastTypeCategory;
        private static OutfitCategories sLastStyleCategory;

        // ---------------------------------------------------------------- source entries

        // EA mode, fast index: where a garment's presets start and how many there are.
        private sealed class DensePartIndexEntry
        {
            public CASPart Part;
            public int StartCell;
            public int SlotCount;
            public bool IncludeDefault;

            public DensePartIndexEntry(CASPart part, int startCell, int slotCount, bool includeDefault)
            {
                Part = part;
                StartCell = startCell;
                SlotCount = slotCount;
                IncludeDefault = includeDefault;
            }
        }

        // EA mode, visible cell: the preset is only built when the row is shown.
        private sealed class DenseLazyPresetEntry
        {
            public CASPart Part;
            public uint PresetOrdinal;
            public bool IsDefault;

            public DenseLazyPresetEntry(CASPart part, uint presetOrdinal, bool isDefault)
            {
                Part = part;
                PresetOrdinal = presetOrdinal;
                IsDefault = isDefault;
            }
        }

        // EA mode with an active filter: exact preset (sub-presets can match on their own).
        private sealed class DensePresetEntry
        {
            public CASPartPreset Preset;
            public uint PresetIndex;

            public DensePresetEntry(CASPartPreset preset, uint presetIndex)
            {
                Preset = preset;
                PresetIndex = presetIndex;
            }
        }

        // ---------------------------------------------------------------- EA members

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo ClothingTypesGridField = typeof(CASClothingCategory).GetField("mClothingTypesGrid", InstanceFlags);
        private static readonly FieldInfo PartsListField = typeof(CASClothingCategory).GetField("mPartsList", InstanceFlags);
        private static readonly FieldInfo CurrentStyleCategoryField = typeof(CASClothingCategory).GetField("mCurrentStyleCategory", InstanceFlags);
        private static readonly FieldInfo AccessoriesSelectionField = typeof(CASClothingCategory).GetField("sAccessoriesSelection", StaticFlags);
        private static readonly FieldInfo CategoryTextField = typeof(CASClothingCategory).GetField("mCategoryText", InstanceFlags);
        private static readonly FieldInfo CurrentPresetField = typeof(CASClothingCategory).GetField("mCurrentPreset", InstanceFlags);
        private static readonly FieldInfo CurrentFocusedRowField = typeof(CASClothingCategory).GetField("mCurrentFocusedRow", InstanceFlags);
        private static readonly FieldInfo TempFocusedRowField = typeof(CASClothingCategory).GetField("mTempFocusedRow", InstanceFlags);
        private static readonly FieldInfo SelectedTypeField = typeof(CASClothingCategory).GetField("mSelectedType", InstanceFlags);
        private static readonly FieldInfo ShareButtonField = typeof(CASClothingCategory).GetField("mShareButton", InstanceFlags);
        private static readonly FieldInfo TrashButtonField = typeof(CASClothingCategory).GetField("mTrashButton", InstanceFlags);
        private static readonly FieldInfo SaveButtonField = typeof(CASClothingCategory).GetField("mSaveButton", InstanceFlags);
        private static readonly FieldInfo SortButtonField = typeof(CASClothingCategory).GetField("mSortButton", InstanceFlags);
        private static readonly FieldInfo ContentTypeFilterField = typeof(CASClothingCategory).GetField("mContentTypeFilter", InstanceFlags);
        private static readonly FieldInfo IsEp5BaseField = typeof(CASClothingCategory).GetField("mIsEp5Base", InstanceFlags);
        private static readonly FieldInfo FinishedPopulateEventField = typeof(CASClothingCategory).GetField("OnClothingGridFinishedPopulating", StaticFlags);

        private static readonly FieldInfo VScrollUpButtonField = typeof(ItemGrid).GetField("mVScrollUpButton", InstanceFlags);
        private static readonly FieldInfo VScrollDownButtonField = typeof(ItemGrid).GetField("mVScrollDownButton", InstanceFlags);
        private static readonly FieldInfo HScrollLeftButtonField = typeof(ItemGrid).GetField("mHScrollLeftButton", InstanceFlags);
        private static readonly FieldInfo HScrollRightButtonField = typeof(ItemGrid).GetField("mHScrollRightButton", InstanceFlags);

        private static readonly FieldInfo RowVisibleWindowsField = typeof(CASClothingRow).GetField("kNumVisibleWindows", StaticFlags);
        private static readonly FieldInfo RowGridWindowCountField = typeof(CASClothingRow).GetField("kNumGridWindows", StaticFlags);
        private static readonly FieldInfo RowGridWindowsField = typeof(CASClothingRow).GetField("mGridWindows", InstanceFlags);
        private static readonly FieldInfo RowGridPositionsField = typeof(CASClothingRow).GetField("mGridPositions", InstanceFlags);
        private static readonly FieldInfo RowWindowPaddingField = typeof(CASClothingRow).GetField("mWindowPadding", InstanceFlags);
        private static readonly FieldInfo RowItemsField = typeof(CASClothingRow).GetField("mItems", InstanceFlags);
        private static readonly FieldInfo RowNumItemsField = typeof(CASClothingRow).GetField("mNumItems", InstanceFlags);
        private static readonly FieldInfo RowSelectedItemField = typeof(CASClothingRow).GetField("mSelectedItem", InstanceFlags);
        private static readonly FieldInfo RowHasFilterableContentField = typeof(CASClothingRow).GetField("mHasFilterableContent", InstanceFlags);
        private static readonly MethodInfo AddPresetGridItemMethod = typeof(CASClothingRow).GetMethod("AddPresetGridItem", InstanceFlags);
        private static readonly FieldInfo RowThumbnailWindowsField = typeof(CASClothingRow).GetField("mThumbnailWindows", InstanceFlags);
        private static readonly FieldInfo RowTempWindowField = typeof(CASClothingRow).GetField("mTempWindow", InstanceFlags);
        private static readonly FieldInfo RowTempWindowValidField = typeof(CASClothingRow).GetField("mTempWindowValid", InstanceFlags);
        private static readonly FieldInfo GridPopulateCallbackField = typeof(ItemGrid).GetField("mPopulateCallback", InstanceFlags);

        // ================================================================ EA replacements

        // Replaces EA CASClothingCategory.PopulateTypesGrid(): EA calls it when the
        // category or the content filter changes. New source, back to page 1.
        private void PopulateTypesGrid()
        {
            // EA calls this from its own code (category buttons, the filter, the panel's
            // fade): an error is written down and the game carries on.
            try
            {
                PopulateTypesGridNow((CASClothingCategory)(object)this);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.PopulateTypesGrid (" + sPageStage + ")", bcError);
            }
        }

        // Another mod rebuilding the catalog itself (NRaas MasterController's filter change,
        // BetterCASMasterController): Better CAS's pages are built instead, as for the game's.
        internal static void PopulateForOtherMod(CASClothingCategory controller)
        {
            try
            {
                PopulateTypesGridNow(controller);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.PopulateForOtherMod (" + sPageStage + ")", bcError);
            }
        }

        private static void PopulateTypesGridNow(CASClothingCategory controller)
        {
            // The CAS scene may have been recreated: rebind Quick Remove.
            CASSceneQuickRemove.Attach();

            // Create-a-Pet keeps EA's own catalog (see BetterCASPetCatalog).
            if (BetterCASPetCatalog.Populate(controller))
            {
                return;
            }

            // EA often calls this twice in a row for the same category (e.g. when the
            // panel opens, then when its fade ends). The second time nothing changed:
            // keep the page already built instead of building everything again.
            string signature = SourceSignature(controller);
            int now = System.Environment.TickCount;
            if (signature != null && signature == sLastSourceSignature && unchecked(now - sLastSourceTick) < DuplicateWindowMs
                && ReferenceEquals(controller, sBoundController) && sBoundGrid != null && sBoundGrid.Count > 0)
            {
                BetterCASTiming.Note("duplicate rebuild skipped");
                return;
            }
            sLastSourceSignature = signature;
            sLastSourceTick = now;

            sCurrentPage = 0;
            RebuildPagingSourceAndPopulate(controller);
        }

        // Two calls closer than this, with the same signature, are one rebuild.
        private const int DuplicateWindowMs = 300;
        private static string sLastSourceSignature;
        private static int sLastSourceTick;

        // Everything that changes what the catalog shows.
        private static string SourceSignature(CASClothingCategory controller)
        {
            try
            {
                ArrayList parts = PartsListField != null ? PartsListField.GetValue(controller) as ArrayList : null;
                CatalogProductFilter filter = GetContentFilter(controller);
                ICASModel model = Responder.Instance.CASModel;
                object style = CurrentStyleCategoryField != null ? CurrentStyleCategoryField.GetValue(controller) : null;
                object accessory = AccessoriesSelectionField != null ? AccessoriesSelectionField.GetValue(null) : null;
                return (int)CASClothingCategory.CurrentTypeCategory + "|" + style + "|" + accessory + "|"
                    + (parts != null ? parts.Count : -1) + "|" + (filter != null && filter.Filtered) + "|" + CompactCatalog + "|"
                    + BetterCASHideListData.HiddenKeys.Count + "|" + BetterCASCustomFirst.Enabled + "|" + BetterCASAllAges.Enabled + "|" + BetterCASAllClothes.Enabled + "|" + BetterCASPregnantEdit.MaternityCatalog + "|" + BetterCASFavorites.Stamp + "|" + model.Age + "|" + model.Gender + "|" + model.Species + "|"
                    + model.OutfitCategory + "|" + model.OutfitIndex + "|" + controller.CurrentPart.Key;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.SourceSignature", bcError);
                return null;   // unknown: always rebuild
            }
        }

        // Replaces EA CASClothingCategory.PopulateGrid() (new content, undo/redo...).
        private void PopulateGrid()
        {
            try
            {
                CASSceneQuickRemove.Attach();
                if (BetterCASPetCatalog.Populate((CASClothingCategory)(object)this))
                {
                    return;
                }
                RebuildPagingSourceAndPopulate((CASClothingCategory)(object)this);
            }
            catch (Exception bcError)
            {
                // Called from EA's own code (new content, undo / redo...): written down,
                // the game carries on.
                BetterCASLog.Error("CASClothingCategoryPatch.PopulateGrid (" + sPageStage + ")", bcError);
            }
        }

        // Replaces EA CASClothingCategory.HideUnusedIcons(): which tabs show, asked each time a
        // tab is opened (BetterCASClothingTabs).
        public void HideUnusedIcons()
        {
            BetterCASClothingTabs.Refresh((CASClothingCategory)(object)this);
        }

        // Called after a right-click hide: no category change, no CAS model change.
        internal static void RefreshAfterHide(CASClothingCategory controller)
        {
            if (controller != null && !BetterCASPetCatalog.IsPetSession())
            {
                RebuildPagingSourceAndPopulate(controller);
            }
        }

        // ================================================================ source building

        private static void RebuildPagingSourceAndPopulate(CASClothingCategory controller)
        {
            BetterCASTiming.StartIfIdle(1000);
            EndPageTransition();   // a rebuilt catalog shows its pictures fully opaque
            if (controller == null || ClothingTypesGridField == null || PartsListField == null)
            {
                return;
            }
            // How many rows / items per row fit on this screen: the pages depend on it.
            BetterCASClothingSize.UpdateLimits(controller);
            ArrayList allParts = PartsListField.GetValue(controller) as ArrayList;
            if (allParts == null)
            {
                return;
            }

            bool categoryChanged = ResetPageIfCategoryChanged(controller);

            // Filter BEFORE pagination. EA filters inside each row, which is fine
            // for a scrolling list but would leave holes in pages.
            ArrayList filteredParts = BuildFilteredPartsSource(controller, allParts);
            if (BetterCASTiming.Enabled)
            {
                BetterCASTiming.Mark("filter (" + filteredParts.Count + ")");
            }

            CatalogProductFilter activeFilter = GetContentFilter(controller);
            bool exactPresetFilteringRequired = activeFilter != null && activeFilter.Filtered;

            if (CompactCatalog)
            {
                ClearDenseFastIndex();
                sPagingSource = BuildCompactRows(filteredParts);
                sTotalPages = PageCount(sPagingSource.Count);
            }
            else if (!exactPresetFilteringRequired)
            {
                // Fast path: one tiny index entry per garment.
                sPagingSource.Clear();
                BuildDenseFastIndex(filteredParts);
                sDenseFastMode = true;
                sTotalPages = PageCount(sDenseFastVisualRows);
            }
            else
            {
                // An active filter can match single presets: build them exactly.
                ClearDenseFastIndex();
                sPagingSource = BuildDensePresetRows(controller, filteredParts);
                sTotalPages = PageCount(sPagingSource.Count);
            }
            sWarmPages.Clear();   // new page set: page numbers mean other rows now
            sPrefetchRows = null;

            // Entering a category (e.g. by clicking a worn item on the Sim) opens
            // the page of the worn item. A filter change starts on page 1.
            if (categoryChanged)
            {
                JumpToPageContainingWornPart(controller);
            }

            if (sCurrentPage < 0)
            {
                sCurrentPage = 0;
            }
            if (sCurrentPage >= sTotalPages)
            {
                sCurrentPage = sTotalPages > 0 ? sTotalPages - 1 : 0;
            }

            if (BetterCASTiming.Enabled)
            {
                BetterCASTiming.Mark("pages (" + sTotalPages + ")");
            }
            PopulateCurrentPage(controller);
            BetterCASTiming.Mark("page");
            // Remove arrows follow every add / remove (clicks, Quick Remove, Undo).
            CASLogicMultiAccessoryPatch.EnsureObserved();

            // "Copy accessories to other outfits" button (Accessories only).
            BetterCASOutfitCopy.AttachAccessories(controller);
            // "Outfits" window (up to 5 outfits per category, Create-a-Sim only).
            BetterCASOutfitSlots.Attach(controller);
            BetterCASThemeText.Apply(controller);   // the theme's colours before the first frame
            BetterCASTiming.Show(sLastPageButton, "Clothing open");
        }

        private static int PageCount(int visualRows)
        {
            return (visualRows + VisualRowsPerPage - 1) / VisualRowsPerPage;
        }

        private static void ClearDenseFastIndex()
        {
            sDenseFastMode = false;
            sDenseFastIndex.Clear();
            sDenseFastVisualRows = 0;
        }

        // Light source respecting EA's content filter and the HideList.
        // No thumbnail and no row window is created here.
        private static ArrayList BuildFilteredPartsSource(CASClothingCategory controller, ArrayList allParts)
        {
            ArrayList result = new ArrayList();
            if (allParts == null)
            {
                return result;
            }

            // The work outfit, and every category with "All clothes in every category" (CAS
            // options): the clothes of the usual categories are listed too.
            allParts = BetterCASWorkClothes.Extend(controller, allParts);

            // "Clothes of all ages" (Hide by pack window): the clothes of the other ages are
            // added here, so the hide list and the content filter below apply to them too.
            // Gives back EA's own list when the option is off.
            allParts = BetterCASAllAges.Extend(controller, allParts);

            // "BetterCAS > Maternity clothes": only the clothes made for a pregnant body.
            // Gives back the same list outside that edit.
            allParts = BetterCASMaternity.Filter(allParts);

            CatalogProductFilter contentFilter = GetContentFilter(controller);
            bool filtered = contentFilter != null && contentFilter.Filtered;
            bool onlyFavorites = BetterCASFavorites.OnlyFavoritesIn(allParts);

            foreach (object current in allParts)
            {
                if (current == null)
                {
                    continue;
                }

                // Only garments make the pages. The store's rows (EA's lists of store
                // items to buy) are left out, in every game: only EA's private AddGridItem
                // can build them, and other mods replace it (Ts3Fixes swaps it in every
                // game, whatever its options), which then refuses every call.
                if (!(current is CASPart))
                {
                    continue;
                }
                CASPart part = (CASPart)current;
                // Recover saved hidden-item thumbnails, then filter hidden items.
                BetterCASHideListData.ObserveCatalogPart(part);
                if (BetterCASHideListData.IsHiddenInCatalog(part.Key) || (onlyFavorites && BetterCASFavorites.FilteredOut(part.Key)))
                {
                    continue;
                }
                if (!filtered || contentFilter.ObjectMatchesFilter(part, true))
                {
                    result.Add(part);
                }
            }

            // "Custom content first" (CAS options), then "Favorites first" (Favorites
            // window): the favorites lead, whatever they are.
            return BetterCASFavorites.MoveFirst(BetterCASCustomFirst.MoveCustomFirst(result));
        }

        // Compact: up to 4 garments per row (accessories of different types can share
        // a row: the row click patch below uses the part actually clicked).
        private static ArrayList BuildCompactRows(ArrayList parts)
        {
            ArrayList result = new ArrayList();
            ArrayList currentRow = null;

            foreach (object current in parts)
            {
                if (!(current is CASPart))
                {
                    continue;
                }
                if (currentRow == null)
                {
                    currentRow = new ArrayList();
                }
                currentRow.Add(current);
                if (currentRow.Count >= ItemsPerRow)
                {
                    result.Add(currentRow);
                    currentRow = null;
                }
            }

            if (currentRow != null && currentRow.Count > 0)
            {
                result.Add(currentRow);
            }
            return result;
        }

        // EA mode without a filter: index only (no preset string is read).
        private static void BuildDenseFastIndex(ArrayList parts)
        {
            sDenseFastIndex.Clear();
            sDenseFastVisualRows = 0;
            if (parts == null)
            {
                return;
            }

            int rowIndex = 0;
            int cellInRow = 0;

            foreach (object current in parts)
            {
                if (!(current is CASPart))
                {
                    continue;
                }
                CASPart part = (CASPart)current;
                bool includeDefault = UsesDefaultPreset(part);
                int slotCount = (int)CASUtils.PartDataNumPresets(part.Key) + (includeDefault ? 1 : 0);
                if (slotCount <= 0)
                {
                    continue;
                }

                sDenseFastIndex.Add(new DensePartIndexEntry(part, rowIndex * ItemsPerRow + cellInRow, slotCount, includeDefault));

                int occupied = cellInRow + slotCount;
                rowIndex += occupied / ItemsPerRow;
                cellInRow = occupied % ItemsPerRow;
            }

            if (cellInRow != 0)
            {
                rowIndex++;
            }
            sDenseFastVisualRows = rowIndex;
        }

        // EA mode, fast index: builds the cells of ONE page only (max 16).
        private static ArrayList BuildDenseFastPageRows(int page)
        {
            ArrayList result = new ArrayList();
            if (page < 0 || sDenseFastVisualRows <= 0)
            {
                return result;
            }

            int firstRow = page * VisualRowsPerPage;
            int lastRowExclusive = firstRow + VisualRowsPerPage;
            object[] rows = new object[VisualRowsPerPage];

            foreach (object indexEntry in sDenseFastIndex)
            {
                DensePartIndexEntry partEntry = indexEntry as DensePartIndexEntry;
                if (partEntry == null)
                {
                    continue;
                }

                int firstEntryRow = partEntry.StartCell / ItemsPerRow;
                int lastEntryRow = (partEntry.StartCell + partEntry.SlotCount - 1) / ItemsPerRow;
                if (lastEntryRow < firstRow || firstEntryRow >= lastRowExclusive)
                {
                    continue;
                }

                for (int slot = 0; slot < partEntry.SlotCount; slot++)
                {
                    int visualRow = (partEntry.StartCell + slot) / ItemsPerRow;
                    if (visualRow < firstRow || visualRow >= lastRowExclusive)
                    {
                        continue;
                    }

                    int localRow = visualRow - firstRow;
                    ArrayList row = rows[localRow] as ArrayList;
                    if (row == null)
                    {
                        row = new ArrayList();
                        rows[localRow] = row;
                    }

                    bool isDefault = partEntry.IncludeDefault && slot == 0;
                    uint presetOrdinal = isDefault ? uint.MaxValue : (uint)(slot - (partEntry.IncludeDefault ? 1 : 0));
                    row.Add(new DenseLazyPresetEntry(partEntry.Part, presetOrdinal, isDefault));
                }
            }

            foreach (object row in rows)
            {
                if (row != null)
                {
                    result.Add(row);
                }
            }
            return result;
        }

        private static CASPartPreset ResolveDenseLazyPreset(DenseLazyPresetEntry entry)
        {
            if (entry == null)
            {
                return null;
            }

            if (entry.IsDefault)
            {
                CASPartPreset defaultPreset = new CASPartPreset(entry.Part, GetDefaultPresetInfo(entry.Part).Xml);
                return defaultPreset.Valid ? defaultPreset : null;
            }

            if (entry.PresetOrdinal >= CASUtils.PartDataNumPresets(entry.Part.Key))
            {
                return null;
            }
            CASPartPreset preset = new CASPartPreset(entry.Part,
                CASUtils.PartDataGetPresetId(entry.Part.Key, entry.PresetOrdinal),
                CASUtils.PartDataGetPreset(entry.Part.Key, entry.PresetOrdinal));
            return preset.Valid ? preset : null;
        }

        // EA mode with an active filter: real presets, packed 4 per row.
        private static ArrayList BuildDensePresetRows(CASClothingCategory controller, ArrayList parts)
        {
            ArrayList result = new ArrayList();
            ArrayList currentRow = null;
            if (parts == null)
            {
                return result;
            }

            foreach (object current in parts)
            {
                if (!(current is CASPart))
                {
                    continue;
                }

                foreach (object entry in GetDensePresetEntries(controller, (CASPart)current))
                {
                    if (currentRow == null)
                    {
                        currentRow = new ArrayList();
                    }
                    currentRow.Add(entry);
                    if (currentRow.Count >= ItemsPerRow)
                    {
                        result.Add(currentRow);
                        currentRow = null;
                    }
                }
            }

            if (currentRow != null && currentRow.Count > 0)
            {
                result.Add(currentRow);
            }
            return result;
        }

        private static ArrayList GetDensePresetEntries(CASClothingCategory controller, CASPart part)
        {
            ArrayList result = new ArrayList();

            ObjectDesigner.SetCASPart(part.Key);
            string defaultPresetString = Simulator.LoadXMLString(new ResourceKey(part.Key.InstanceId, 53690476U, part.Key.GroupId));
            CASPartPreset defaultPreset = new CASPartPreset(part, defaultPresetString);
            if (defaultPreset.Valid && ObjectDesigner.DefaultPresetId == uint.MaxValue
                && DensePresetPassesFilter(controller, defaultPreset))
            {
                result.Add(new DensePresetEntry(defaultPreset, uint.MaxValue));
            }

            uint presetCount = CASUtils.PartDataNumPresets(part.Key);
            for (uint i = 0; i < presetCount; i++)
            {
                CASPartPreset preset = new CASPartPreset(part,
                    CASUtils.PartDataGetPresetId(part.Key, i), CASUtils.PartDataGetPreset(part.Key, i));
                if (preset.Valid && DensePresetPassesFilter(controller, preset))
                {
                    result.Add(new DensePresetEntry(preset, i));
                }
            }
            return result;
        }

        private static bool DensePresetPassesFilter(CASClothingCategory controller, CASPartPreset preset)
        {
            if (preset == null)
            {
                return false;
            }
            CatalogProductFilter contentFilter = GetContentFilter(controller);
            return contentFilter == null || !contentFilter.Filtered || contentFilter.ObjectMatchesFilter(preset, true);
        }

        // ================================================================ page rendering

        private static void PopulateCurrentPage(CASClothingCategory controller)
        {
            if (controller == null || ClothingTypesGridField == null)
            {
                return;
            }
            ItemGrid grid = ClothingTypesGridField.GetValue(controller) as ItemGrid;
            if (grid == null)
            {
                return;
            }

            sBoundController = controller;
            sPageStage = "buttons";
            BindGridPresentation(grid);
            EnsureCompactButton(controller);
            EnsureItemsPerRowButton(controller);
            EnsureRowsButton(controller);
            EnsurePageButtons(controller);
            ApplyPanelWidth(controller);

            // The rows on screen may be reused (ReusePageRows): the grid is only emptied
            // when the page is rebuilt.
            ApplyRowVisibleWindowMode();
            if (Math.Abs(grid.CellArea.x - ClothingCellWidth) >= 0.01f)
            {
                grid.CellArea = new Vector2(ClothingCellWidth, grid.CellArea.y);
            }

            // A Sim with a work outfit: that outfit can be changed (BetterCASCareerOutfit.cs).
            BetterCASCareerOutfit.KeepInStep();

            // EA: the Career outfit is not editable outside uniform editing.
            Text categoryText = CategoryTextField != null ? CategoryTextField.GetValue(controller) as Text : null;
            string careerCaption = Responder.Instance.LocalizationModel.LocalizeString("Ui/Caption/CAS/Clothing:" + CASClothingState.Career);
            if (categoryText != null && categoryText.Caption.Equals(careerCaption)
                && Responder.Instance.CASModel.OutfitIndex == 0)
            {
                InvokeFinishedPopulateEvent();
                if (!CASController.Singleton.AccessCareer && !Responder.Instance.CASModel.IsEditingUniform)
                {
                    grid.Clear(false);
                    return;
                }
            }

            if (CurrentPresetField != null)
            {
                CurrentPresetField.SetValue(controller, null);
            }
            if (CurrentFocusedRowField != null)
            {
                CurrentFocusedRowField.SetValue(controller, null);
            }
            if (TempFocusedRowField != null)
            {
                TempFocusedRowField.SetValue(controller, null);
            }
            if (SelectedTypeField != null)
            {
                SelectedTypeField.SetValue(controller, CASClothingRow.SelectedTypes.None);
            }

            DisableButton(ShareButtonField, controller);
            DisableButton(TrashButtonField, controller);
            DisableButton(SaveButtonField, controller);
            DisableButton(SortButtonField, controller);

            // Never let UpdateFilterButtonState() reset an ACTIVE filter just
            // because the current page has no filterable row.
            Button sortButton = SortButtonField != null ? SortButtonField.GetValue(controller) as Button : null;
            CatalogProductFilter contentFilter = GetContentFilter(controller);
            if (sortButton != null)
            {
                sortButton.Tag = contentFilter != null && contentFilter.Filtered;
            }

            if (sTotalPages == 0)
            {
                grid.Clear(false);
                sCurrentPage = 0;
                UpdatePageText();
                ApplyPagingPresentation();
                if (contentFilter != null)
                {
                    contentFilter.UpdateFilterButtonState();
                }
                InvokeFinishedPopulateEvent();
                return;
            }

            UpdatePageText();
            ApplyPagingPresentation();

            ArrayList pageRows = GetPageRows(sCurrentPage);

            // The rows on screen are refilled when they can be; otherwise the page is rebuilt.
            sPageStage = "rows reused";
            int reused = ReusePageRows(controller, grid, pageRows);
            if (reused < 0)
            {
                grid.Clear(false);
                sRowsGeometry = RowGeometryKey();
                reused = 0;
            }
            ShadePageIfFading(grid);
            if (BetterCASTiming.Enabled)
            {
                BetterCASTiming.Mark("  rows reused (" + reused + ")");
            }

            // Both modes use light rows of up to 4 cells.
            // EA creates 3 rows at once, then the rest on the next frame: one ~280 ms freeze.
            // One row per frame (~90 ms each) keeps the game moving while the page fills.
            // A "warm" page (thumbnails prefetched or just shown) is cheap: all its rows at
            // once, so nothing pops in one row after the other. A cold page fills row by row.
            sPageStage = reused < pageRows.Count ? "rows made" : "end of populate";
            if (reused < pageRows.Count)
            {
                ArrayList newRows = reused > 0 ? pageRows.GetRange(reused, pageRows.Count - reused) : pageRows;
                int stride = sWarmPages.Contains(sCurrentPage) ? Math.Max(RowsPerFrame, newRows.Count) : RowsPerFrame;
                grid.BeginPopulating(new ItemGridPopulateCallback(AddGridItemProxy), newRows, stride,
                    ResourceKey.CreateUILayoutKey("CASClothingRow", 0U), controller);
                if (BetterCASTiming.Enabled)
                {
                    BetterCASTiming.Mark("  rows requested (" + newRows.Count + (stride > RowsPerFrame ? ", whole page" : ", row by row") + ")");
                }
            }
            else
            {
                // Every row was reused: no populate runs, so run its last step here. EA's
                // AddGridItem(null) ends a populate: filter button, selection buttons...
                AddGridItemProxy(grid, null, ResourceKey.CreateUILayoutKey("CASClothingRow", 0U), controller);
            }

            sPageStage = "after the rows";
            ApplyPagingPresentation();

            // Real clothing browsing has started: the neighbor-page prefetch takes
            // over for clothing thumbnails. But Hair is a separate tab the player
            // may still open next, so its own warm-up (hairstyles, then hair
            // colors) is left running in the background until it finishes.
            StopClothingWarmupPhase();
            SchedulePrefetch();
        }

        // Rows of one page (same logic for display and prefetch).
        // Every row is an ArrayList of garments (a BetterCAS row).
        private static ArrayList GetPageRows(int page)
        {
            if (page < 0 || page >= sTotalPages)
            {
                return new ArrayList();
            }
            if (!CompactCatalog && sDenseFastMode)
            {
                return BuildDenseFastPageRows(page);
            }

            ArrayList pageRows = new ArrayList();
            int end = Math.Min(page * VisualRowsPerPage + VisualRowsPerPage, sPagingSource.Count);
            for (int i = page * VisualRowsPerPage; i < end; i++)
            {
                pageRows.Add(sPagingSource[i]);
            }
            return pageRows;
        }

        // EA's grid calls this for each row of a populate (ItemGrid.BeginPopulating, then
        // its tick), with no protection of its own: an error is written down and the row
        // is left out, the populate goes on.
        private static bool AddGridItemProxy(ItemGrid grid, object current, ResourceKey layoutKey, object context)
        {
            try
            {
                return AddGridItemNow(grid, current, layoutKey, context);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.AddGridItemProxy (" + sPageStage + ")", bcError);
                return false;
            }
        }

        private static bool AddGridItemNow(ItemGrid grid, object current, ResourceKey layoutKey, object context)
        {
            CASClothingCategory controller = context as CASClothingCategory;
            if (controller == null)
            {
                return false;
            }

            ArrayList customRow = current as ArrayList;
            if (customRow != null)
            {
                int began = System.Environment.TickCount;
                bool added = CompactCatalog
                    ? AddCompactRow(controller, grid, customRow, layoutKey)
                    : AddDensePresetRow(controller, grid, customRow, layoutKey);
                if (BetterCASTiming.Enabled)
                {
                    BetterCASTiming.Work("row built " + unchecked(System.Environment.TickCount - began) + " ms");
                }
                return added;
            }

            // The end of a populate (EA's grid ends each one with a null item): EA's own
            // last steps, done here in every game. EA's private AddGridItem is never called:
            // other mods replace it (Ts3Fixes swaps it in every game, whatever its options),
            // and reflection then refuses every call ("Unable to invoke an invalid target",
            // once per row, frame after frame). The store's rows, the only other thing it
            // builds, are not in Better CAS's pages (BuildFilteredPartsSource).
            if (current == null)
            {
                // Filter button, the Share / Delete / Save buttons for the selection, then
                // EA's "finished" event.
                try
                {
                    CatalogProductFilter contentFilter = GetContentFilter(controller);
                    if (contentFilter != null)
                    {
                        contentFilter.UpdateFilterButtonState();
                    }
                    if (UpdateButtonsMethod != null && SelectedTypeField != null)
                    {
                        BetterCASCall.Invoke(UpdateButtonsMethod, controller, new object[] { SelectedTypeField.GetValue(controller) });
                    }
                    InvokeFinishedPopulateEvent();
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASClothingCategoryPatch.AddGridItemProxy (end of populate)", bcError);
                }
            }
            return false;
        }

        private static readonly MethodInfo UpdateButtonsMethod = typeof(CASClothingCategory).GetMethod("UpdateButtons",
            InstanceFlags, null, new Type[] { typeof(CASClothingRow.SelectedTypes) }, null);

        // The catalog's grid, for the hearts of the favorites (BetterCASFavorites.cs).
        internal static ItemGrid FavoritesGrid
        {
            get { return sBoundGrid; }
        }

        // Which step of a page build is running: written with an error of the page
        // change, so a bug report says where it stopped.
        private static string sPageStage = "idle";

        // Creates an empty EA row ready for our cells, or null.
        private static CASClothingRow CreateEmptyRow(CASClothingCategory controller, ResourceKey layoutKey, CASPart anchorPart, out ArrayList rowItems)
        {
            rowItems = null;
            Layout layout = UIManager.LoadLayout(layoutKey);
            CASClothingRow row = layout != null ? layout.GetWindowByExportID(1) as CASClothingRow : null;
            if (row == null)
            {
                return null;
            }

            // No per-row horizontal scrolling: the pager owns navigation.
            ApplyCompactRowGeometry(row);
            return PrepareRow(controller, row, anchorPart, out rowItems) ? row : null;
        }

        // Empties a row (new or reused) for the cells of another garment group.
        private static bool PrepareRow(CASClothingCategory controller, CASClothingRow row, CASPart anchorPart, out ArrayList rowItems)
        {
            rowItems = null;
            row.CASPart = anchorPart;
            row.RowController = controller;

            if (IsEp5BaseField != null)
            {
                object value = IsEp5BaseField.GetValue(controller);
                if (value is bool)
                {
                    row.UseEp5AsBaseContent = (bool)value;
                }
            }

            rowItems = RowItemsField.GetValue(row) as ArrayList;
            if (rowItems == null)
            {
                return false;
            }
            rowItems.Clear();
            if (RowSelectedItemField != null)
            {
                RowSelectedItemField.SetValue(row, -1);
            }
            if (RowHasFilterableContentField != null)
            {
                RowHasFilterableContentField.SetValue(row, false);
            }
            // EA's "worn item not in this row" cell belongs to the old content.
            if (RowTempWindowField != null)
            {
                RowTempWindowField.SetValue(row, null);
            }
            if (RowTempWindowValidField != null)
            {
                RowTempWindowValidField.SetValue(row, false);
            }
            return true;
        }

        // Adds a filled row to the grid and keeps EA's filter-button signal.
        private static bool FinishRow(CASClothingCategory controller, ItemGrid grid, CASClothingRow row, int count)
        {
            if (count == 0)
            {
                return false;
            }
            if (RowNumItemsField != null)
            {
                RowNumItemsField.SetValue(row, count);
            }
            NoteFilterableContent(controller, row);

            grid.AddItem(new ItemGridCellItem(row, null));
            ShadeNewRowIfFading(row);

            // BetterCAS builds rows itself, so EA never refreshes their cells here:
            // show the selection and the remove arrows of every worn accessory now.
            try
            {
                CASClothingRowDenseAccessoryPatch.RefreshStates(row);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.FinishRow", bcError);
            }
            return true;
        }

        // EA's filter-button signal: does any row of the page hold filterable content?
        private static void NoteFilterableContent(CASClothingCategory controller, CASClothingRow row)
        {
            Button sortButton = SortButtonField != null ? SortButtonField.GetValue(controller) as Button : null;
            if (sortButton != null)
            {
                bool oldValue = sortButton.Tag is bool && (bool)sortButton.Tag;
                sortButton.Tag = oldValue || row.HasFilterableContent;
            }
        }

        private static bool AddDensePresetRow(CASClothingCategory controller, ItemGrid grid, ArrayList entries, ResourceKey layoutKey)
        {
            if (entries == null || entries.Count == 0 || RowItemsField == null || AddPresetGridItemMethod == null)
            {
                return false;
            }
            CASPart anchorPart;
            if (!GetDenseAnchor(entries, out anchorPart))
            {
                return false;
            }

            ArrayList rowItems;
            CASClothingRow row = CreateEmptyRow(controller, layoutKey, anchorPart, out rowItems);
            if (row == null)
            {
                return false;
            }
            FillDenseRow(row, rowItems, entries);
            return FinishRow(controller, grid, row, rowItems.Count);
        }

        // The garment that represents a dense row (its first cell).
        private static bool GetDenseAnchor(ArrayList entries, out CASPart anchorPart)
        {
            anchorPart = new CASPart();
            DensePresetEntry firstEntry = entries[0] as DensePresetEntry;
            DenseLazyPresetEntry firstLazyEntry = entries[0] as DenseLazyPresetEntry;
            if (firstEntry != null && firstEntry.Preset != null)
            {
                anchorPart = firstEntry.Preset.mPart;
                return true;
            }
            if (firstLazyEntry != null)
            {
                anchorPart = firstLazyEntry.Part;
                return true;
            }
            return false;
        }

        // Dense row: the presets of the entries, and the worn one selected.
        private static void FillDenseRow(CASClothingRow row, ArrayList rowItems, ArrayList entries)
        {
            ICASModel model = Responder.Instance.CASModel;
            int selectedIndex = -1;

            for (int i = 0; i < entries.Count && i < ItemsPerRow; i++)
            {
                DensePresetEntry entry = entries[i] as DensePresetEntry;
                DenseLazyPresetEntry lazyEntry = entries[i] as DenseLazyPresetEntry;

                CASPartPreset preset = null;
                uint presetIndex = uint.MaxValue;
                if (entry != null && entry.Preset != null)
                {
                    preset = entry.Preset;
                    presetIndex = entry.PresetIndex;
                }
                else if (lazyEntry != null)
                {
                    // Only visible cells become real presets.
                    preset = ResolveDenseLazyPreset(lazyEntry);
                    presetIndex = lazyEntry.IsDefault ? uint.MaxValue : lazyEntry.PresetOrdinal;
                }
                if (preset == null)
                {
                    continue;
                }

                object added = BetterCASCall.Invoke(AddPresetGridItemMethod, row, new object[] { preset, rowItems.Count, presetIndex });
                if (!(added is bool) || !(bool)added)
                {
                    continue;
                }

                // Any worn layer counts (multiple accessories), not only the first.
                List<CASPart> wornParts = model.GetWornParts(preset.mPart.BodyType);
                if (selectedIndex < 0 && wornParts != null)
                {
                    foreach (CASPart worn in wornParts)
                    {
                        if (worn.Key != preset.mPart.Key)
                        {
                            continue;
                        }
                        string designPreset = model.GetDesignPreset(worn);
                        if (designPreset != null && CASUtils.DesignPresetCompare(designPreset, preset.mPresetString))
                        {
                            selectedIndex = rowItems.Count - 1;
                            break;
                        }
                    }
                }
            }

            if (rowItems.Count > 0 && RowSelectedItemField != null)
            {
                RowSelectedItemField.SetValue(row, selectedIndex);
            }
        }

        private static bool AddCompactRow(CASClothingCategory controller, ItemGrid grid, ArrayList parts, ResourceKey layoutKey)
        {
            if (parts == null || parts.Count == 0 || RowItemsField == null || AddPresetGridItemMethod == null)
            {
                return false;
            }

            ArrayList rowItems;
            CASClothingRow row = CreateEmptyRow(controller, layoutKey, (CASPart)parts[0], out rowItems);
            if (row == null)
            {
                return false;
            }
            FillCompactRow(row, rowItems, parts);
            return FinishRow(controller, grid, row, rowItems.Count);
        }

        // Compact row: one tile per garment.
        private static void FillCompactRow(CASClothingRow row, ArrayList rowItems, ArrayList parts)
        {
            for (int i = 0; i < parts.Count && i < ItemsPerRow; i++)
            {
                AddRepresentativePreset(row, rowItems, (CASPart)parts[i]);
            }
        }

        // ---------------------------------------------------------------- row reuse

        // Creating a row (CASClothingRow layout, with all its cells) is what makes a page
        // slow. When the rows on screen are BetterCAS rows of the current size, they are
        // kept and refilled with the garments of the new page, the way EA refreshes a row
        // itself (new items, then PopulateGrid). The missing rows of a longer page are
        // created as usual. Anything else (a shorter page) rebuilds the page.
        private static string sRowsGeometry;

        // What a row's layout depends on: rows built for another size are not reused.
        private static string RowGeometryKey()
        {
            return ItemsPerRow + ":" + ClothingCellWidth;
        }

        // Returns how many rows of the page were reused (the first ones), or -1 when the
        // page must be rebuilt.
        private static int ReusePageRows(CASClothingCategory controller, ItemGrid grid, ArrayList pageRows)
        {
            try
            {
                if (controller == null || grid == null || pageRows == null || RowItemsField == null
                    || AddPresetGridItemMethod == null || sRowsGeometry != RowGeometryKey())
                {
                    return -1;
                }
                // A page still being built row by row: stop it first.
                grid.AbortPopulating();
                List<ItemGridCellItem> items = grid.Items;
                int count = items.Count;
                if (count == 0 || count > pageRows.Count)
                {
                    return -1;
                }
                for (int k = 0; k < count; k++)
                {
                    // A BetterCAS row: EA keeps its CASPart in ObjectOfInterest.
                    CASClothingRow row = items[k].mWin as CASClothingRow;
                    if (row == null || !(row.ObjectOfInterest == null || row.ObjectOfInterest is CASPart)
                        || !ReferenceEquals(row.RowController, controller) || !(pageRows[k] is ArrayList))
                    {
                        return -1;
                    }
                }
                int began = System.Environment.TickCount;
                sRefillPrepareMs = 0;
                sRefillFillMs = 0;
                sRefillRedrawMs = 0;
                sRefillStatesMs = 0;
                for (int k = 0; k < count; k++)
                {
                    if (!RefillRow(controller, (CASClothingRow)items[k].mWin, (ArrayList)pageRows[k]))
                    {
                        return -1;
                    }
                }
                if (BetterCASTiming.Enabled)
                {
                    BetterCASTiming.Work("rows refilled (" + count + ") " + unchecked(System.Environment.TickCount - began)
                        + " ms [empty " + sRefillPrepareMs + ", items " + sRefillFillMs
                        + ", redraw " + sRefillRedrawMs + ", states " + sRefillStatesMs + "]");
                }
                return count;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.ReusePageRows", bcError);
                return -1;
            }
        }

        // Developer timing: where the time of a refill goes (the game's clock counts by
        // steps of about 15 ms: only the totals over a page mean something).
        private static int sRefillPrepareMs;
        private static int sRefillFillMs;
        private static int sRefillRedrawMs;
        private static int sRefillStatesMs;

        // Puts another group of garments in an existing row.
        private static bool RefillRow(CASClothingCategory controller, CASClothingRow row, ArrayList data)
        {
            if (data == null || data.Count == 0)
            {
                return false;
            }
            CASPart anchorPart;
            if (CompactCatalog)
            {
                if (!(data[0] is CASPart))
                {
                    return false;
                }
                anchorPart = (CASPart)data[0];
            }
            else if (!GetDenseAnchor(data, out anchorPart))
            {
                return false;
            }

            ArrayList rowItems;
            int t0 = System.Environment.TickCount;
            if (!PrepareRow(controller, row, anchorPart, out rowItems))
            {
                return false;
            }
            int t1 = System.Environment.TickCount;
            if (CompactCatalog)
            {
                FillCompactRow(row, rowItems, data);
            }
            else
            {
                FillDenseRow(row, rowItems, data);
            }
            int t2 = System.Environment.TickCount;
            sRefillPrepareMs += unchecked(t1 - t0);
            sRefillFillMs += unchecked(t2 - t1);
            int count = rowItems.Count;
            if (count == 0)
            {
                return false;   // an empty row would stay on the page: rebuild instead
            }
            if (RowNumItemsField != null)
            {
                RowNumItemsField.SetValue(row, count);
            }
            NoteFilterableContent(controller, row);

            // What EA does after new items: redraw the cells (Init does the same).
            int t3 = System.Environment.TickCount;
            row.PopulateGrid(true);
            int t4 = System.Environment.TickCount;
            try
            {
                CASClothingRowDenseAccessoryPatch.RefreshStates(row);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.RefillRow", bcError);
            }
            sRefillRedrawMs += unchecked(t4 - t3);
            sRefillStatesMs += unchecked(System.Environment.TickCount - t4);
            return true;
        }

        // Compact tile: the default preset if EA uses it, otherwise the first valid preset.
        private static bool AddRepresentativePreset(CASClothingRow row, ArrayList items, CASPart part)
        {
            DefaultPresetInfo defaultInfo = GetDefaultPresetInfo(part);
            CASPartPreset defaultPreset = new CASPartPreset(part, defaultInfo.Xml);
            if (defaultPreset.Valid && defaultInfo.UseDefault && AddPresetToRow(row, items, defaultPreset, uint.MaxValue))
            {
                return true;
            }

            uint presetCount = CASUtils.PartDataNumPresets(part.Key);
            for (uint i = 0; i < presetCount; i++)
            {
                CASPartPreset nativePreset = new CASPartPreset(part,
                    CASUtils.PartDataGetPresetId(part.Key, i), CASUtils.PartDataGetPreset(part.Key, i));
                if (nativePreset.Valid && AddPresetToRow(row, items, nativePreset, i))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool AddPresetToRow(CASClothingRow row, ArrayList items, CASPartPreset preset, uint presetIndex)
        {
            object result = BetterCASCall.Invoke(AddPresetGridItemMethod, row, new object[] { preset, items.Count, presetIndex });
            return result is bool && (bool)result;
        }

        // EA: 3 visible + 2 buffer windows; BetterCAS: ItemsPerRow + 2 (the row LAYO adds
        // windows 0x55 to 0x58; 0x56 to 0x58 start hidden for the other catalogs).
        private static void ApplyRowVisibleWindowMode()
        {
            if (RowVisibleWindowsField == null || RowGridWindowCountField == null)
            {
                return;
            }
            try
            {
                RowGridWindowCountField.SetValue(null, ItemsPerRow + 2);
                RowVisibleWindowsField.SetValue(null, ItemsPerRow);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.ApplyRowVisibleWindowMode", bcError);
            }
        }

        // Hides EA's row arrows and uses their space for the fourth item.
        private static void ApplyCompactRowGeometry(CASClothingRow row)
        {
            if (row == null)
            {
                return;
            }

            foreach (uint id in new uint[] { 48U, 49U, 50U, 51U })
            {
                WindowBase control = row.GetChildByID(id, true);
                if (control != null)
                {
                    control.Visible = false;
                    control.Enabled = false;
                }
            }

            Rect rowArea = row.Area;
            row.Area = new Rect(rowArea.TopLeft.x, rowArea.TopLeft.y, rowArea.TopLeft.x + ClothingCellWidth, rowArea.BottomRight.y);

            // These widths grow with ItemsPerRow (design units: 93 per item + 26 padding).
            float cellWidthDesign = RowItemPitchDesign * ItemsPerRow + RowPaddingDesign;

            WindowBase mainWindow = row.GetChildByID(256U, true);
            if (mainWindow != null)
            {
                SetRight(mainWindow, cellWidthDesign);
                // The inner row background must also cover the last item.
                WindowBase borderMask = mainWindow.GetChildByID(0U, false);
                if (borderMask != null)
                {
                    SetRight(borderMask, cellWidthDesign - 1f);
                }
            }
            WindowBase clipWindow = row.GetChildByID(257U, true);
            if (clipWindow != null)
            {
                SetRight(clipWindow, cellWidthDesign - 2f);
            }
            WindowBase featuredBorder = row.GetChildByID(512U, true);
            if (featuredBorder != null)
            {
                SetRight(featuredBorder, cellWidthDesign - 1f);
            }

            float[] positions = RowGridPositionsField != null ? RowGridPositionsField.GetValue(row) as float[] : null;
            WindowBase[] nativeWindows = RowGridWindowsField != null ? RowGridWindowsField.GetValue(row) as WindowBase[] : null;

            int windowCount = ItemsPerRow + 2;
            for (int i = 0; i < MaxItemsPerRow + 2; i++)
            {
                float x = CompactFirstWindowX + CompactRowPitch * i;
                WindowBase window = row.GetChildByID((uint)(80 + i), true);
                if (window != null)
                {
                    Vector2 position = window.Position;
                    position.x = x;
                    window.Position = position;
                    // Windows past the count are not used by EA this time: keep them hidden.
                    // The extra LAYO windows 0x56 to 0x58 start hidden: show them when used.
                    if (i >= windowCount)
                    {
                        window.Visible = false;
                    }
                    else if (i >= 6)
                    {
                        window.Visible = true;
                    }
                }
                if (i >= windowCount)
                {
                    continue;
                }
                if (positions != null && i < positions.Length)
                {
                    positions[i] = x;
                }
                if (nativeWindows != null && i < nativeWindows.Length && window != null)
                {
                    nativeWindows[i] = window;
                }
            }

            if (RowWindowPaddingField != null)
            {
                RowWindowPaddingField.SetValue(row, CompactRowPitch);
            }
        }

        private static void SetRight(WindowBase window, float right)
        {
            Rect a = window.Area;
            window.Area = new Rect(a.TopLeft.x, a.TopLeft.y, BCScale.S(right), a.BottomRight.y);
        }

        // ================================================================ opening page

        private static bool ResetPageIfCategoryChanged(CASClothingCategory controller)
        {
            CASClothingCategory.Category currentType = CASClothingCategory.CurrentTypeCategory;
            OutfitCategories currentStyle = default(OutfitCategories);
            if (CurrentStyleCategoryField != null)
            {
                object value = CurrentStyleCategoryField.GetValue(controller);
                if (value is OutfitCategories)
                {
                    currentStyle = (OutfitCategories)value;
                }
            }

            bool changed = !sHasCategoryState || currentType != sLastTypeCategory || currentStyle != sLastStyleCategory;
            if (changed)
            {
                sCurrentPage = 0;
                sLastTypeCategory = currentType;
                sLastStyleCategory = currentStyle;
                sHasCategoryState = true;
            }
            return changed;
        }

        private static void JumpToPageContainingWornPart(CASClothingCategory controller)
        {
            if (controller == null)
            {
                return;
            }

            CASPart wornPart = default(CASPart);
            bool hasWornPart = false;

            if (CASClothingCategory.CurrentTypeCategory == CASClothingCategory.Category.Accessories && AccessoriesSelectionField != null)
            {
                object value = AccessoriesSelectionField.GetValue(null);
                if (value is int)
                {
                    List<CASPart> wornAccessories = Responder.Instance.CASModel.GetWornParts((BodyTypes)(int)value);
                    if (wornAccessories != null && wornAccessories.Count > 0)
                    {
                        wornPart = wornAccessories[0];
                        hasWornPart = true;
                    }
                }
            }
            else
            {
                wornPart = controller.CurrentPart;
                hasWornPart = wornPart.Key != ResourceKey.kInvalidResourceKey;
            }

            if (!hasWornPart)
            {
                return;
            }

            if (!CompactCatalog && sDenseFastMode)
            {
                foreach (object indexEntry in sDenseFastIndex)
                {
                    DensePartIndexEntry fastEntry = indexEntry as DensePartIndexEntry;
                    if (fastEntry != null && fastEntry.Part.Key == wornPart.Key)
                    {
                        sCurrentPage = fastEntry.StartCell / ItemsPerRow / VisualRowsPerPage;
                        return;
                    }
                }
                return;
            }

            if (sPagingSource == null)
            {
                return;
            }
            for (int i = 0; i < sPagingSource.Count; i++)
            {
                if (PagingEntryContainsPart(sPagingSource[i], wornPart.Key))
                {
                    sCurrentPage = i / VisualRowsPerPage;
                    return;
                }
            }
        }

        private static bool PagingEntryContainsPart(object entry, ResourceKey key)
        {
            if (entry is CASPart)
            {
                return ((CASPart)entry).Key == key;
            }
            ArrayList row = entry as ArrayList;
            if (row == null)
            {
                return false;
            }
            foreach (object cell in row)
            {
                if (cell is CASPart && ((CASPart)cell).Key == key)
                {
                    return true;
                }
                DensePresetEntry denseEntry = cell as DensePresetEntry;
                if (denseEntry != null && denseEntry.Preset != null && denseEntry.Preset.mPart.Key == key)
                {
                    return true;
                }
            }
            return false;
        }

        // ================================================================ speed: prefetch + default preset cache

        /*
         * What makes a page slow is the game drawing each thumbnail, and EA only
         * asks for it when its row is created. Shortly after a page is shown we
         * request the thumbnails of the next and previous pages, so they are
         * already drawn when the player turns the page.
         */
        private const int PrefetchDelayTicks = 6;   // after the last rows of the page are built
        private const int PrefetchKeepPages = 3;    // thumbnails kept around the current page
        private const int RowsPerFrame = 1;

        // Pages whose thumbnails are ready (small list: Contains is fine).
        private static readonly List<int> sWarmPages = new List<int>();

        private static void MarkWarm(int page)
        {
            if (!sWarmPages.Contains(page))
            {
                sWarmPages.Add(page);
            }
        }
        private const int MaxDefaultPresetCache = 1000;   // texts of several thousand characters
        private const int MaxUsesDefaultCache = 8000;     // yes or no: small

        private static readonly List<UIImage> sPrefetchImages = new List<UIImage>();
        private static WindowBase sPrefetchWindow;
        private static int sPrefetchTicks;
        private static int sPrefetchPage = -1;

        private sealed class DefaultPresetInfo
        {
            public string Xml;
            public bool UseDefault;
        }

        private static readonly Dictionary<ResourceKey, DefaultPresetInfo> sDefaultPresetCache = new Dictionary<ResourceKey, DefaultPresetInfo>();

        // Does EA show the garment's default preset? Read once per garment
        // (ObjectDesigner.SetCASPart is the slow part of building the EA-mode index).
        private static readonly Dictionary<ResourceKey, bool> sUsesDefaultCache = new Dictionary<ResourceKey, bool>();

        private static bool UsesDefaultPreset(CASPart part)
        {
            bool usesDefault;
            if (!sUsesDefaultCache.TryGetValue(part.Key, out usesDefault))
            {
                ObjectDesigner.SetCASPart(part.Key);
                usesDefault = ObjectDesigner.DefaultPresetId == uint.MaxValue;
                if (sUsesDefaultCache.Count >= MaxUsesDefaultCache)
                {
                    sUsesDefaultCache.Clear();
                }
                sUsesDefaultCache[part.Key] = usesDefault;
            }
            return usesDefault;
        }

        // A garment's default preset XML, read from the game only once.
        private static DefaultPresetInfo GetDefaultPresetInfo(CASPart part)
        {
            DefaultPresetInfo info;
            if (sDefaultPresetCache.TryGetValue(part.Key, out info))
            {
                return info;
            }

            ObjectDesigner.SetCASPart(part.Key);
            info = new DefaultPresetInfo();
            info.Xml = Simulator.LoadXMLString(new ResourceKey(part.Key.InstanceId, 53690476U, part.Key.GroupId));
            info.UseDefault = ObjectDesigner.DefaultPresetId == uint.MaxValue;
            sUsesDefaultCache[part.Key] = info.UseDefault;

            if (sDefaultPresetCache.Count >= MaxDefaultPresetCache)
            {
                sDefaultPresetCache.Clear();
            }
            sDefaultPresetCache[part.Key] = info;
            return info;
        }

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
            sPrefetchSawPage = false;
            // Keep the recent thumbnails (about 3 pages of the current size): turning
            // back stays cheap.
            int keepImages = PrefetchKeepPages * DenseCellsPerPage;
            if (sPrefetchImages.Count > keepImages)
            {
                sPrefetchImages.RemoveRange(0, sPrefetchImages.Count - keepImages);
            }
            for (int i = sWarmPages.Count - 1; i >= 0; i--)
            {
                if (Math.Abs(sWarmPages[i] - sCurrentPage) > PrefetchKeepPages - 1)
                {
                    sWarmPages.RemoveAt(i);
                }
            }
            MarkWarm(sCurrentPage);    // its rows hold their thumbnails

            // The way the player is turning the pages first: the next page that way,
            // the one after, then the page back. These pages keep their pictures loaded.
            // Never the whole catalog: for each picture the game loads the garment itself
            // (meshes, textures) and its design text, in the 4 GB it has. Up to 300 pages
            // were drawn ahead while the mouse rested, and with a lot of custom content
            // the game ran out of memory (a player's crash file, 2026-12-28: 88 MB left).
            int way = sPageDirection;
            sPrefetchQueue.Clear();
            sPrefetchQueue.Add(sCurrentPage + way);
            sPrefetchQueue.Add(sCurrentPage + 2 * way);
            sPrefetchQueue.Add(sCurrentPage - way);
            sPrefetchNearLeft = sPrefetchQueue.Count;
            sPrefetchActivePage = -1;
            sPrefetchWindow.Tick += OnPrefetchTick;
        }

        private static readonly List<int> sPrefetchQueue = new List<int>();
        private const int PrefetchRestMs = 250;        // the mouse rests this long before a picture is drawn ahead
        private const int PrefetchTickBudgetMs = 12;   // one frame's worth of prefetch work, at the most
        private const int PrefetchMovingGapMs = 400;   // mouse moving: one picture of a near page this often
        private static int sPrefetchLastDraw;

        private static int sPrefetchNearLeft;      // queued pages still to take that keep their pictures
        private static bool sPrefetchActiveKeep;   // the page being prefetched keeps its pictures
        private static bool sPrefetchSawPage;      // the pictures of the page on screen are followed

        // Create-a-Sim is closing (BetterCASMemory): the pictures asked for ahead of time
        // stop being asked for. Their ticks run on a window that outlives Create-a-Sim: left
        // running, they went on drawing far pages in live mode (found in an audit).
        internal static void BetterStopBackgroundWork()
        {
            try
            {
                CancelPrefetch();
                sPrefetchQueue.Clear();
                StopWarmup();
                BetterCASThumbQueue.Clear();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.BetterStopBackgroundWork", bcError);
            }
            BetterForgetSession();
        }

        // The rest of the closing Create-a-Sim is let go too (found in an audit: it stayed in
        // memory in the world, and some of it was read again by the next Create-a-Sim):
        //   - the catalog's windows and its lists of garments and presets;
        //   - the last category opened: the next Create-a-Sim opens its first category on
        //     the page of the garment worn, even when it is the same category as last time;
        //   - the default presets read from the game (up to 4000 texts), read again when
        //     needed;
        //   - the accessories clicked (AccessoryArrowRefresh), the CAS objects followed by
        //     the multiple accessories and by the Outfits window.
        private static void BetterForgetSession()
        {
            sLastSourceSignature = null;
            sHasCategoryState = false;
            sPagingSource.Clear();
            ClearDenseFastIndex();
            sTotalPages = 0;
            sCurrentPage = 0;
            sDefaultPresetCache.Clear();
            // A size change still waiting for its frame: its window is gone and will not
            // tick again, and while it is set no other size change can start.
            WindowBase resizeHost = sResizeHost;
            sResizeHost = null;
            sResizeMessage = null;
            try
            {
                if (resizeHost != null)
                {
                    resizeHost.Tick -= OnResizeTick;
                }
                UnbindGridPresentation();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.BetterForgetSession", bcError);
            }
            sBoundGrid = null;
            sBoundController = null;
            sCompactButton = null;
            sItemsPerRowButton = null;
            sRowsButton = null;
            sPageText = null;
            AccessoryArrowRefresh.Forget();
            CASLogicMultiAccessoryPatch.BetterForgetSession();
            BetterCASOutfitSlots.ForgetSession();
        }

        // EA's own catalog of the moment (null once its panel is unloaded).
        private static readonly FieldInfo CategorySingletonField = typeof(CASClothingCategory).GetField("gSingleton", StaticFlags);

        // The catalog bound here is no longer on screen. Leaving Clothing (Hair, another
        // tab, or Create-a-Sim itself), EA's Unload sets its singleton to null and destroys
        // the panel; the grid kept here is not marked Disposed then (a window destroyed
        // with its panel keeps its handle in C#), so the prefetch, which ticks on the scene
        // window, went on preparing Clothing pages behind the Hair screen (found in an audit).
        private static bool BetterCatalogGone()
        {
            if (sBoundGrid == null || sBoundController == null)
            {
                return true;
            }
            if (CategorySingletonField == null)
            {
                return false;   // another game version: as before
            }
            CASClothingCategory current = CategorySingletonField.GetValue(null) as CASClothingCategory;
            // == compares the windows themselves (the game can hand the same window over
            // as another C# object).
            return current == null || current != sBoundController;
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
                    BetterCASLog.Error("CASClothingCategoryPatch.CancelPrefetch", bcError);
                }
                sPrefetchWindow = null;
            }
            sPrefetchActivePage = -1;
            sPrefetchRows = null;
        }

        // The rows of the page being prefetched, made once for that page: PrefetchChunk runs
        // on every frame, and in EA mode GetPageRows goes through the index of the whole
        // catalog each time. Forgotten with the prefetch and whenever the pages are rebuilt.
        private static ArrayList sPrefetchRows;
        private static int sPrefetchRowsPage = -1;

        private static void OnPrefetchTick(WindowBase sender, UIEventArgs args)
        {
            // Followed on every frame, so "resting" is known when it is asked below.
            bool mouseStill = BetterCASIdle.MouseStill(PrefetchRestMs);

            // Let the current page finish building first.
            sPrefetchTicks++;
            if (sPrefetchTicks < PrefetchDelayTicks)
            {
                return;
            }

            // The player already turned the page: the new page schedules its own. The
            // Clothing panel was closed (another tab): nothing more to prepare.
            if (sPrefetchPage != sCurrentPage || BetterCatalogGone())
            {
                CancelPrefetch();
                return;
            }
            try
            {
                if (BetterCASThumbQueue.On)
                {
                    if (!sPrefetchSawPage)
                    {
                        // The page on screen first: until its own pictures are drawn,
                        // nothing else is asked for.
                        sPrefetchSawPage = true;
                        WatchPage(sCurrentPage);
                        return;
                    }
                    BetterCASThumbQueue.Update();
                    if (BetterCASThumbQueue.WatchedWaiting > 0)
                    {
                        return;   // the page on screen is not complete: it comes first
                    }
                    if (BetterCASThumbQueue.Waiting >= PrefetchWindowSize)
                    {
                        return;   // the game is still drawing: ask for more later
                    }
                }

                if (sPrefetchActivePage < 0)
                {
                    if (sPrefetchQueue.Count == 0)
                    {
                        // Done. Keep ticking while pictures are still being drawn, so
                        // the ones to keep are kept.
                        if (BetterCASThumbQueue.Waiting == 0 || !BetterCASThumbQueue.On)
                        {
                            CancelPrefetch();
                        }
                        return;
                    }
                    // A few thumbnails per frame: one whole page in one frame froze the
                    // game for about a quarter of a second.
                    sPrefetchActivePage = sPrefetchQueue[0];
                    sPrefetchQueue.RemoveAt(0);
                    sPrefetchSlot = 0;
                    sPrefetchActiveKeep = sPrefetchNearLeft > 0;
                    sPrefetchNearLeft--;
                }
                if (PrefetchChunk(sPrefetchActivePage, sPrefetchActiveKeep, mouseStill))
                {
                    sPrefetchActivePage = -1;
                }

            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.OnPrefetchTick", bcError);
                // Prefetch is a bonus: never break the CAS.
                sPrefetchActivePage = -1;
                CancelPrefetch();
            }
        }

        // Thumbnails requested per frame: 2 at 4 x 4, more for bigger pages (up to one
        // row, 4 at most), so the next page is ready about as soon as at 4 x 4.
        private static int PrefetchThumbsPerTick
        {
            get { return Math.Max(2, Math.Min(Math.Min(4, ItemsPerRow), DenseCellsPerPage / 8)); }
        }

        // Pictures asked for and not drawn yet, at most: enough to keep the game drawing,
        // few enough that the page the player turns to never waits behind a long queue.
        private static int PrefetchWindowSize
        {
            get { return Math.Max(8, 2 * ItemsPerRow); }
        }

        // Pictures of a far page already drawn are only checked: a few more per frame.
        private const int PrefetchChecksPerTick = 16;

        // The way the player turns the pages (1 forward, -1 back): prefetch looks that way first.
        private static int sPageDirection = 1;

        private static int sPrefetchActivePage = -1;
        private static int sPrefetchSlot;   // thumbnails of the active page already handled

        // Requests up to PrefetchThumbsPerTick thumbnails of the page; true when the page
        // is done. keep: the pictures stay loaded (near pages).
        //
        // Measured in game: a picture the game has never drawn is drawn at the request
        // itself, about a tenth of a second each with custom content; several in one
        // frame froze the game for a quarter of a second, again and again. So:
        //   - such a picture is asked for one per frame while the mouse rests;
        //   - while the mouse moves, only the near pages go on, one picture every
        //     PrefetchMovingGapMs: the next pages still get ready, without a stutter;
        //   - a far page (not kept) is only looked at while the mouse rests;
        //   - a frame never spends more than PrefetchTickBudgetMs here.
        private static bool PrefetchChunk(int page, bool keep, bool mouseStill)
        {
            if (!keep && !mouseStill)
            {
                return false;   // far pages wait for the mouse to rest
            }
            int slot = 0;
            int requested = 0;
            int checks = 0;
            int began = System.Environment.TickCount;
            if (sPrefetchRows == null || sPrefetchRowsPage != page)
            {
                sPrefetchRows = GetPageRows(page);
                sPrefetchRowsPage = page;
            }
            foreach (object rowObject in sPrefetchRows)
            {
                ArrayList row = rowObject as ArrayList;
                if (row == null)
                {
                    continue;   // not a row of garments
                }
                for (int i = 0; i < row.Count && i < ItemsPerRow; i++)
                {
                    if (slot++ < sPrefetchSlot)
                    {
                        continue;
                    }
                    CASPartPreset preset = EntryPreset(row[i]);
                    if (preset == null)
                    {
                        sPrefetchSlot = slot;
                        continue;
                    }
                    ThumbnailKey key = PresetThumbKey(preset);
                    bool toDraw = BetterCASThumbQueue.On && !BetterCASThumbQueue.IsDrawn(key);
                    if (toDraw && !mouseStill
                        && (!keep || unchecked(System.Environment.TickCount - sPrefetchLastDraw) < PrefetchMovingGapMs))
                    {
                        return false;   // this same picture again, a little later
                    }
                    sPrefetchSlot = slot;
                    if (BetterCASThumbQueue.Request(key, keep ? sPrefetchImages : null))
                    {
                        if (toDraw)
                        {
                            sPrefetchLastDraw = System.Environment.TickCount;
                            if (BetterCASTiming.Enabled)
                            {
                                BetterCASTiming.Work("picture drawn ahead " + unchecked(System.Environment.TickCount - began) + " ms");
                            }
                            return false;   // one drawing per frame
                        }
                        if (++requested >= PrefetchThumbsPerTick
                            || (BetterCASThumbQueue.On && BetterCASThumbQueue.Waiting >= PrefetchWindowSize)
                            || unchecked(System.Environment.TickCount - began) >= PrefetchTickBudgetMs)
                        {
                            return false;   // the rest on a next frame
                        }
                    }
                    else if (++checks >= PrefetchChecksPerTick
                        || unchecked(System.Environment.TickCount - began) >= PrefetchTickBudgetMs)
                    {
                        return false;
                    }
                }
            }
            MarkWarm(page);
            return true;
        }

        // The picture shown for a catalog entry (a garment, or one of its presets).
        private static CASPartPreset EntryPreset(object entry)
        {
            if (entry is CASPart)
            {
                return GetRepresentativePreset((CASPart)entry);
            }
            if (entry is DensePresetEntry)
            {
                return ((DensePresetEntry)entry).Preset;
            }
            if (entry is DenseLazyPresetEntry)
            {
                return ResolveDenseLazyPreset((DenseLazyPresetEntry)entry);
            }
            return null;
        }

        // The pictures of a page (BetterCAS rows only).
        private static void CollectPageKeys(int page, List<ThumbnailKey> keys)
        {
            keys.Clear();
            foreach (object rowObject in GetPageRows(page))
            {
                ArrayList row = rowObject as ArrayList;
                if (row == null)
                {
                    continue;
                }
                for (int i = 0; i < row.Count && i < ItemsPerRow; i++)
                {
                    CASPartPreset preset = EntryPreset(row[i]);
                    if (preset != null)
                    {
                        keys.Add(PresetThumbKey(preset));
                    }
                }
            }
        }

        private static readonly List<ThumbnailKey> sPageKeys = new List<ThumbnailKey>();

        // The page on screen asked for its own pictures: follow those not drawn yet.
        private static void WatchPage(int page)
        {
            BetterCASThumbQueue.ForgetWatched();
            CollectPageKeys(page, sPageKeys);
            foreach (ThumbnailKey key in sPageKeys)
            {
                BetterCASThumbQueue.Watch(key);
            }
            sPageKeys.Clear();
        }

        // Exactly the key CASClothingRow.AddPresetGridItem asks for.
        private static ThumbnailKey PresetThumbKey(CASPartPreset preset)
        {
            return new ThumbnailKey(preset.mPart.Key,
                preset.mPresetId == uint.MaxValue ? -1 : (int)preset.mPresetId,
                (uint)preset.mPart.BodyType, (uint)preset.mPart.AgeGenderSpecies, (ThumbnailSize)2);
        }

        private static UIImage RequestThumbnail(CASPartPreset preset)
        {
            if (preset == null)
            {
                return null;
            }
            return UIManager.GetCASThumbnailImage(PresetThumbKey(preset));
        }

        // Same choice as AddRepresentativePreset, without touching any row.
        private static CASPartPreset GetRepresentativePreset(CASPart part)
        {
            DefaultPresetInfo info = GetDefaultPresetInfo(part);
            if (info.UseDefault)
            {
                CASPartPreset defaultPreset = new CASPartPreset(part, info.Xml);
                if (defaultPreset.Valid)
                {
                    return defaultPreset;
                }
            }

            uint presetCount = CASUtils.PartDataNumPresets(part.Key);
            for (uint i = 0; i < presetCount; i++)
            {
                CASPartPreset nativePreset = new CASPartPreset(part,
                    CASUtils.PartDataGetPresetId(part.Key, i), CASUtils.PartDataGetPreset(part.Key, i));
                if (nativePreset.Valid)
                {
                    return nativePreset;
                }
            }
            return null;
        }

        // ================================================================ speed: warm-up from the first CAS screen

        /*
         * While the player is still on the first CAS screen (name, age...), we
         * quietly read the hairstyles and hats (with their variants) and draw the
         * first Hair and Hats pages (Hair is the next tab), then draw the first pages of tops, bottoms, outfits
         * and shoes for the current Sim (how many: WarmupHairPages / WarmupClothingPages).
         * A little per frame, so the game never freezes. Started again only if
         * age, gender, species or outfit category change.
         */
        // How much is drawn ahead of time, in pages of the size the player chose (rows x
        // items per row, saved with the game): 1 page per clothing type, 2 pages of
        // hairstyles and 1 of hats (4, 6 and 6 before 2.2.1: up to 1,500 pictures, too much
        // memory with a lot of custom content). The CAS loading screen waits for it (see
        // BetterCASLoadScreenWarmup.cs); what is not done then goes on in the background.
        private const int WarmupClothingPages = 1;
        private const int WarmupHairPages = 2;
        private const int WarmupHatPages = 1;
        private static int WarmupPartsPerBodyType { get { return WarmupClothingPages * WarmupPageSize; } }
        private static int WarmupHairThumbnails { get { return WarmupHairPages * CASHairPatch_Pagination.WarmupPageSize; } }
        private static int WarmupHatThumbnails { get { return WarmupHatPages * CASHairPatch_Pagination.WarmupPageSize; } }

        // The page size the player chose. The screen limits are only known once the
        // catalog has opened, so the saved choice is used as it is (at most 7 x 8).
        private static int WarmupPageSize
        {
            get { return ClampSize(sVisualRows, MinRows, 8) * ClampSize(sItemsPerRow, MinItemsPerRow, MaxItemsPerRow); }
        }
        private const int WarmupPartsPerTick = 2;
        private const int HairReadsPerTick = 3;
        private const int HairSkipsPerTick = 60;

        private static readonly BodyTypes[] WarmupBodyTypes = new BodyTypes[]
        {
            BodyTypes.UpperBody,
            BodyTypes.LowerBody,
            BodyTypes.FullBody,
            BodyTypes.Shoes
        };

        private static readonly List<UIImage> sWarmupImages = new List<UIImage>();
        private static readonly List<CASPart> sWarmupQueue = new List<CASPart>();
        private static WindowBase sWarmupWindow;
        private static int sWarmupBodyIndex;
        private static int sWarmupQueueIndex;
        private static string sWarmupSignature;

        private static int sHairThumbsRequested;
        private static int sHatThumbsRequested;
        private static bool sHairWarmDone;
        private static bool sHairColorsWarmDone;

        // Developer timing: was Hair prepared in the background before it opened?
        internal static string HairWarmupState
        {
            get
            {
                return sHairWarmDone ? (sHairColorsWarmDone ? "done" : "styles done, colors not yet") : "not done";
            }
        }
        // True once the whole background warm-up (hair, hats, hair colors, then the
        // first clothing pages) has finished by itself. Used by the CAS loading
        // screen patch to know when everything is ready.
        internal static bool AllWarmupDone
        {
            get { return sHairWarmDone && sHairColorsWarmDone && sWarmupWindow == null; }
        }
        private const int HairColorReadsPerTick = 4;
        private static ArrayList sHairWarmParts;
        private static int sHairWarmIndex;

        // Called by the first CAS panel (CASBasics). Cheap when nothing changed.
        public static void WarmupClothing(WindowBase host)
        {
            // The pictures kept here and around the pages are given back when Create-a-Sim
            // closes (BetterCASMemory.cs).
            BetterCASMemory.Watch();
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                if (host == null || model == null)
                {
                    return;
                }

                string signature = model.Age + "|" + model.Gender + "|" + model.Species + "|" + model.OutfitCategory;
                if (signature == sWarmupSignature)
                {
                    return;   // already warmed (or warming) for this Sim
                }

                StopWarmup();
                sWarmupImages.Clear();
                sWarmupSignature = signature;
                sWarmupBodyIndex = 0;
                sHairWarmDone = false;
                sHairColorsWarmDone = false;
                sHairWarmParts = null;
                sHairThumbsRequested = 0;
                sHatThumbsRequested = 0;
                sWarmupQueue.Clear();
                sWarmupQueueIndex = 0;

                sClothingPhaseStopped = false;
                sWarmupWindow = BetterCASFrame.Host(host);   // a window that really ticks
                sWarmupWindow.Tick += OnWarmupTick;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.WarmupClothing", bcError);
                StopWarmup();
            }
        }

        // The CAS loading screen calls this on each of its own ticks, so the
        // warm-up keeps moving even if no other window ticks during loading.
        internal static void WarmupPump()
        {
            if (sWarmupWindow != null)
            {
                OnWarmupTick(sWarmupWindow, null);
            }
        }

        private static void StopWarmup()
        {
            if (sWarmupWindow != null)
            {
                try
                {
                    sWarmupWindow.Tick -= OnWarmupTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASClothingCategoryPatch.StopWarmup", bcError);
                }
                sWarmupWindow = null;
            }
        }

        // The player opened a real clothing category (Tops, Bottoms...): the
        // neighbor-page prefetch now covers clothing thumbnails, so phase 2
        // (reading other body types ahead of time) is no longer useful. Hair
        // (phase 1 / 1b) is a different tab and keeps warming in the background
        // until it is done, since the player may still open it next.
        private static bool sClothingPhaseStopped;

        private static void StopClothingWarmupPhase()
        {
            sClothingPhaseStopped = true;
            if (sHairWarmDone && sHairColorsWarmDone)
            {
                StopWarmup();
            }
        }

        // The Clothing page on screen is still being made, or still waits for pictures:
        // the Hair warm-up, which goes on behind it, asks nothing of the game meanwhile
        // (its pictures went into the same queue, ahead of the page the player looks at).
        // Never longer than WarmupYieldMaxMs in a row: the warm-up always ends.
        private const int WarmupYieldMaxMs = 30000;
        private static int sWarmupYieldSince;
        private static bool sWarmupYielding;

        private static bool WarmupYieldsToPage()
        {
            bool busy = sClothingPhaseStopped && !BetterCatalogGone()
                && ((sPrefetchWindow != null && !sPrefetchSawPage && BetterCASThumbQueue.On)
                    || BetterCASThumbQueue.WatchedWaiting > 0);
            if (!busy)
            {
                sWarmupYielding = false;
                return false;
            }
            int now = System.Environment.TickCount;
            if (!sWarmupYielding)
            {
                sWarmupYielding = true;
                sWarmupYieldSince = now;
            }
            return unchecked(now - sWarmupYieldSince) < WarmupYieldMaxMs;
        }

        private static void OnWarmupTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                if (WarmupYieldsToPage())
                {
                    return;
                }
                if (BetterCASTiming.Enabled)
                {
                    BetterCASTiming.Work("warm-up");
                }
                // 1) Hairstyles first (read once and kept by CASHair.cs).
                if (!sHairWarmDone)
                {
                    WarmupHairStep();
                    if (sHairWarmDone && sHairColorsWarmDone && sClothingPhaseStopped)
                    {
                        StopWarmup();
                    }
                    return;
                }

                // 1b) Then the hair color presets (the color strip under Hair).
                if (!sHairColorsWarmDone)
                {
                    sHairColorsWarmDone = CASHairPatch_Pagination.WarmupHairColorsStep(HairColorReadsPerTick);
                    if (sHairColorsWarmDone && sClothingPhaseStopped)
                    {
                        StopWarmup();
                    }
                    return;
                }

                // Clothing phase 2 was stopped (real browsing started) and hair
                // is now fully warm too: nothing left to do in the background.
                if (sClothingPhaseStopped)
                {
                    StopWarmup();
                    return;
                }

                // 2) Clothing: load the next body type's list (one per frame).
                if (sWarmupQueueIndex >= sWarmupQueue.Count)
                {
                    if (sWarmupBodyIndex >= WarmupBodyTypes.Length)
                    {
                        StopWarmup();
                        return;
                    }
                    LoadWarmupQueue(WarmupBodyTypes[sWarmupBodyIndex]);
                    sWarmupBodyIndex++;
                    return;
                }

                for (int n = 0; n < WarmupPartsPerTick && sWarmupQueueIndex < sWarmupQueue.Count; n++)
                {
                    CASPart part = sWarmupQueue[sWarmupQueueIndex];
                    sWarmupQueueIndex++;
                    UIImage image = RequestThumbnail(GetRepresentativePreset(part));
                    if (image != null)
                    {
                        sWarmupImages.Add(image);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.OnWarmupTick", bcError);
                // Warm-up is a bonus: never break the CAS.
                StopWarmup();
            }
        }

        private static void WarmupHairStep()
        {
            if (sHairWarmParts == null)
            {
                ICASModel model = Responder.Instance.CASModel;
                sHairWarmParts = BetterCASCustomFirst.MoveCustomFirst(BetterCASMasterController.WithHair(
                    model.GetVisibleCASParts(BodyTypes.Hair, (uint)model.OutfitCategory), (uint)model.OutfitCategory));
                sHairWarmIndex = 0;
                if (sHairWarmParts == null)
                {
                    sHairWarmDone = true;
                }
                return;
            }

            int reads = 0;
            int steps = 0;
            while (sHairWarmIndex < sHairWarmParts.Count && reads < HairReadsPerTick && steps < HairSkipsPerTick)
            {
                object item = sHairWarmParts[sHairWarmIndex];
                sHairWarmIndex++;
                steps++;
                if (!(item is CASPart))
                {
                    continue;
                }
                CASPart part = (CASPart)item;
                if (BetterCASHideListData.IsHiddenInCatalog(part.Key))
                {
                    continue;
                }
                if (CASHair.PartIsHat(part))
                {
                    // Hats and all their variants: the slowest list to build.
                    if (CASHairPatch_Pagination.WarmupHatPart(part))
                    {
                        reads += 2;
                    }
                    // The first Hats page also gets its thumbnails drawn.
                    if (sHatThumbsRequested < WarmupHatThumbnails)
                    {
                        UIImage hatImage = CASHairPatch_Pagination.WarmupHatThumbnail(part);
                        if (hatImage != null)
                        {
                            sWarmupImages.Add(hatImage);
                        }
                        sHatThumbsRequested++;
                        reads++;
                    }
                    continue;
                }
                if (CASHairPatch_Pagination.WarmupHairPart(part))
                {
                    reads++;
                }
                // The first Hair pages also get their thumbnails drawn now:
                // drawing them is most of the wait when Hair opens.
                if (sHairThumbsRequested < WarmupHairThumbnails)
                {
                    UIImage image = CASHairPatch_Pagination.WarmupHairThumbnail(part);
                    if (image != null)
                    {
                        sWarmupImages.Add(image);
                    }
                    sHairThumbsRequested++;
                    reads++;
                }
            }

            if (sHairWarmIndex >= sHairWarmParts.Count)
            {
                sHairWarmDone = true;
                sHairWarmParts = null;
            }
        }

        // Same garments, same order as the catalog's first pages (hidden ones skipped).
        private static void LoadWarmupQueue(BodyTypes bodyType)
        {
            sWarmupQueue.Clear();
            sWarmupQueueIndex = 0;

            ICASModel model = Responder.Instance.CASModel;
            ArrayList parts = BetterCASCustomFirst.MoveCustomFirst(model.GetVisibleCASParts(bodyType, (uint)model.OutfitCategory));
            if (parts == null)
            {
                return;
            }
            for (int i = 0; i < parts.Count && sWarmupQueue.Count < WarmupPartsPerBodyType; i++)
            {
                if (parts[i] is CASPart && !BetterCASHideListData.IsHiddenInCatalog(((CASPart)parts[i]).Key))
                {
                    sWarmupQueue.Add((CASPart)parts[i]);
                }
            }
        }

        // ================================================================ grid + pager

        private static void BindGridPresentation(ItemGrid grid)
        {
            if (grid == null)
            {
                return;
            }

            if (!ReferenceEquals(sBoundGrid, grid))
            {
                UnbindGridPresentation();

                sBoundGrid = grid;
                sBoundGrid.ItemRowsChanged += OnGridRowsChanged;
                sBoundGrid.VisibleSizeChanged += OnGridRowsChanged;

                // Mouse wheel: previous / next page, like the pager buttons.
                BetterCASWheelPaging.Attach(grid.Parent, BetterWheelPageStep);
                BetterCASWheelPaging.Attach(grid, BetterWheelPageStep);

                sNativeVScrollUpButton = GetGridButton(VScrollUpButtonField, grid);
                sNativeVScrollDownButton = GetGridButton(VScrollDownButtonField, grid);
                sNativeHScrollLeftButton = GetGridButton(HScrollLeftButtonField, grid);
                sNativeHScrollRightButton = GetGridButton(HScrollRightButtonField, grid);
            }

            grid.VisibleRows = (uint)VisualRowsPerPage;
            ApplyPagingPresentation();
        }

        private static void UnbindGridPresentation()
        {
            EndPageTransition();
            CancelPrefetch();
            sPrefetchImages.Clear();
            sWarmPages.Clear();
            BetterCASThumbQueue.Clear();

            if (sBoundGrid != null)
            {
                sBoundGrid.ItemRowsChanged -= OnGridRowsChanged;
                sBoundGrid.VisibleSizeChanged -= OnGridRowsChanged;
            }
            if (sFirstPageButton != null)
            {
                sFirstPageButton.Click -= OnFirstPageClick;
            }
            if (sPreviousPageButton != null)
            {
                sPreviousPageButton.Click -= OnPreviousPageClick;
            }
            if (sNextPageButton != null)
            {
                sNextPageButton.Click -= OnNextPageClick;
            }
            if (sLastPageButton != null)
            {
                sLastPageButton.Click -= OnLastPageClick;
            }

            sBoundGrid = null;
            sFirstPageButton = null;
            sPreviousPageButton = null;
            sNextPageButton = null;
            sLastPageButton = null;
            sNativeVScrollUpButton = null;
            sNativeVScrollDownButton = null;
            sNativeHScrollLeftButton = null;
            sNativeHScrollRightButton = null;
        }

        private static void OnGridRowsChanged()
        {
            ApplyPagingPresentation();
            // Each new row has its own small grid that keeps the wheel for itself:
            // attach the wheel down to those windows too.
            BetterCASWheelPaging.Attach(sBoundGrid, BetterWheelPageStep);
        }

        // BetterCAS uses its own LAYO pager; EA's scrollbars and arrows stay hidden.
        private static void ApplyPagingPresentation()
        {
            if (sBoundGrid == null)
            {
                return;
            }
            if (sBoundGrid.VScrollbar != null)
            {
                sBoundGrid.VScrollbar.Visible = false;
            }
            if (sBoundGrid.HScrollbar != null)
            {
                sBoundGrid.HScrollbar.Visible = false;
            }
            SetVisible(sNativeVScrollUpButton, false);
            SetVisible(sNativeVScrollDownButton, false);
            SetVisible(sNativeHScrollLeftButton, false);
            SetVisible(sNativeHScrollRightButton, false);

            bool canGoBack = sCurrentPage > 0;
            bool canGoForward = sCurrentPage < sTotalPages - 1;
            UpdatePageButton(sFirstPageButton, canGoBack, BetterCASText.FirstPage);
            UpdatePageButton(sPreviousPageButton, canGoBack, BetterCASText.PreviousPage);
            UpdatePageButton(sNextPageButton, canGoForward, BetterCASText.NextPage);
            UpdatePageButton(sLastPageButton, canGoForward, BetterCASText.LastPage);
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

        private static void UpdatePageText()
        {
            if (sPageText != null)
            {
                sPageText.Caption = sTotalPages <= 0 ? "0/0" : (sCurrentPage + 1) + "/" + sTotalPages;
            }
        }

        private static void EnsurePageButtons(CASClothingCategory controller)
        {
            sPageText = controller.GetChildByID(PageTextControlID, true) as Text;
            if (sPageText != null)
            {
                sPageText.Visible = true;   // the layout starts it hidden (Create-a-Pet never shows it)
            }
            BindPageButton(ref sFirstPageButton, controller.GetChildByID(FirstPageButtonControlID, true) as Button, OnFirstPageClick);
            BindPageButton(ref sPreviousPageButton, controller.GetChildByID(PreviousPageButtonControlID, true) as Button, OnPreviousPageClick);
            BindPageButton(ref sNextPageButton, controller.GetChildByID(NextPageButtonControlID, true) as Button, OnNextPageClick);
            BindPageButton(ref sLastPageButton, controller.GetChildByID(LastPageButtonControlID, true) as Button, OnLastPageClick);
            ApplyPagingPresentation();
        }

        private static void BindPageButton(ref Button field, Button button, UIEventHandler<UIButtonClickEventArgs> handler)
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

        // The compact / EA mode button (a momentary button: never Selected).
        private static void EnsureCompactButton(CASClothingCategory controller)
        {
            Button button = controller.GetChildByID(CompactButtonControlID, true) as Button;
            if (sCompactButton != null && !ReferenceEquals(sCompactButton, button))
            {
                sCompactButton.Click -= OnCompactButtonClick;
            }
            sCompactButton = button;
            if (sCompactButton == null)
            {
                return;
            }

            sCompactButton.Click -= OnCompactButtonClick;
            sCompactButton.Click += OnCompactButtonClick;
            sCompactButton.Selected = false;
            sCompactButton.Enabled = true;
            sCompactButton.Visible = true;
            sCompactButton.TooltipText = CompactCatalog
                ? BetterCASText.Get(CompactOnTooltipKey, "Compact mode on (one tile per garment)")
                : BetterCASText.Get(CompactOffTooltipKey, "EA mode on (all colors and swatches)");
            sCompactButton.MoveToFront();
        }

        private static void OnCompactButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            try
            {
                CompactCatalog = !CompactCatalog;
                sCurrentPage = 0;

                // The two modes use different source shapes: rebuild before drawing.
                if (sBoundController != null)
                {
                    RebuildPagingSourceAndPopulate(sBoundController);
                }

                StyledNotification.Show(new StyledNotification.Format(
                    CompactCatalog
                        ? BetterCASText.Get(CompactOnMessageKey, "BetterCAS: compact catalog on")
                        : BetterCASText.Get(CompactOffMessageKey, "BetterCAS: EA swatches on"),
                    StyledNotification.NotificationStyle.kGameMessagePositive));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.OnCompactButtonClick (" + sPageStage + ")", bcError);
            }
        }

        // The "items per row" button: 4, 5... up to what fits on the screen (7 at most:
        // the row LAYO carries 9 item windows, 7 + 2 buffers), then back to 4.
        private static void EnsureItemsPerRowButton(CASClothingCategory controller)
        {
            Button button = controller.GetChildByID(ItemsPerRowButtonControlID, true) as Button;
            if (sItemsPerRowButton != null && !ReferenceEquals(sItemsPerRowButton, button))
            {
                sItemsPerRowButton.Click -= OnItemsPerRowButtonClick;
            }
            sItemsPerRowButton = button;
            if (sItemsPerRowButton == null)
            {
                return;
            }

            sItemsPerRowButton.Click -= OnItemsPerRowButtonClick;
            sItemsPerRowButton.Click += OnItemsPerRowButtonClick;
            sItemsPerRowButton.Selected = false;
            sItemsPerRowButton.Enabled = true;
            sItemsPerRowButton.Visible = true;
            sItemsPerRowButton.TooltipText = BetterCASText.Format(ItemsPerRowTooltipKey,
                "Items per row: [0] (max [1] on this screen). Click for more.", ItemsPerRow,
                Math.Min(MaxItemsPerRow, BetterCASClothingSize.MaxItemsPerRow));
            sItemsPerRowButton.MoveToFront();
        }

        private static void OnItemsPerRowButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            int next = ItemsPerRow + 1;
            if (next > Math.Min(MaxItemsPerRow, BetterCASClothingSize.MaxItemsPerRow))
            {
                next = MinItemsPerRow;
            }
            sItemsPerRow = next;
            BetterCASSettings.Store();   // kept for the next game
            if (eventArgs != null)
            {
                eventArgs.Handled = true;
            }
            ResizeCatalog(BetterCASText.Format(ItemsPerRowMessageKey, "BetterCAS: [0] items per row.", ItemsPerRow));
        }

        // The "rows" button: 4, 5... up to what fits under the panel, then back to 4.
        private static void EnsureRowsButton(CASClothingCategory controller)
        {
            Button button = controller.GetChildByID(RowsButtonControlID, true) as Button;
            if (sRowsButton != null && !ReferenceEquals(sRowsButton, button))
            {
                sRowsButton.Click -= OnRowsButtonClick;
            }
            sRowsButton = button;
            if (sRowsButton == null)
            {
                return;
            }
            sRowsButton.Click -= OnRowsButtonClick;
            sRowsButton.Click += OnRowsButtonClick;
            sRowsButton.Selected = false;
            sRowsButton.Enabled = true;
            sRowsButton.Visible = true;
            sRowsButton.TooltipText = BetterCASText.Format(RowsTooltipKey,
                "Rows: [0] (max [1] on this screen). Click for more.", VisualRowsPerPage, BetterCASClothingSize.MaxRows);
            sRowsButton.MoveToFront();
        }

        private static void OnRowsButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            if (BetterCASClothingSize.MaxRows < MinRows)
            {
                // A screen too short for the usual rows shows as many as fit: nothing to
                // choose, and the choice saved for a taller screen is left alone (as Hair
                // and Makeup do).
                if (eventArgs != null)
                {
                    eventArgs.Handled = true;
                }
                return;
            }
            int next = VisualRowsPerPage + 1;
            if (next > BetterCASClothingSize.MaxRows)
            {
                next = FewestRows;
            }
            sVisualRows = next;
            BetterCASSettings.Store();   // kept for the next game
            if (eventArgs != null)
            {
                eventArgs.Handled = true;
            }
            ResizeCatalog(BetterCASText.Format(RowsMessageKey, "BetterCAS: [0] rows.", VisualRowsPerPage));
        }

        // Same garments, new page shape: back to the first page and rebuild.
        // Never inside the click: the rebuild moves the clicked button itself (it follows
        // the panel edge), and EA then kept the mouse on it (no zoom on the Sim, no clicks
        // elsewhere until another category). The rebuild runs on the next frame instead.
        private static WindowBase sResizeHost;
        private static string sResizeMessage;

        private static void ResizeCatalog(string message)
        {
            sResizeMessage = message;
            WindowBase host = sBoundController;
            if (host == null || sResizeHost != null)
            {
                return;   // no catalog, or already waiting for the next frame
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
                    BetterCASLog.Error("CASClothingCategoryPatch.OnResizeTick", bcError);
                }
                sResizeHost = null;
            }
            try
            {
                sCurrentPage = 0;
                if (sBoundController != null)
                {
                    RebuildPagingSourceAndPopulate(sBoundController);
                }
                if (sResizeMessage != null)
                {
                    if (BetterCASMessages.SizeChanges)
                    {
                        Notify(sResizeMessage);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.OnResizeTick (" + sPageStage + ")", bcError);
            }
            sResizeMessage = null;
        }

        private static void Notify(string text)
        {
            try
            {
                StyledNotification.Show(new StyledNotification.Format(text,
                    StyledNotification.NotificationStyle.kGameMessagePositive));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.Notify", bcError);
            }
        }

        // Grows the white panel to the right (items per row) and down (rows) and keeps
        // the title, the tabs and the buttons in place (BetterCASClothingSize, end of file).
        private static void ApplyPanelWidth(CASClothingCategory controller)
        {
            BetterCASClothingSize.Apply(controller, sBoundGrid, ItemsPerRow, VisualRowsPerPage);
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

        // Only the visible rows are replaced. Never call EA's SetTypeCategory
        // here: it reloads mPartsList and can reset the content filter.
        private static void GoToPage(int page)
        {
            if (page < 0 || page >= sTotalPages || page == sCurrentPage || sBoundController == null)
            {
                return;
            }
            BetterCASTiming.StartIfIdle(1000);
            sPageDirection = page > sCurrentPage ? 1 : -1;
            sCurrentPage = page;
            UpdatePageText();             // the page number follows every click at once
            ApplyPagingPresentation();
            RequestPageBuild();
        }

        // ================================================================ page fade-in

        // The old page stays as it is until the new one replaces it (no extra wait, no
        // white phase). The new pictures then appear a little transparent and fade in
        // quickly. Only the pictures fade: the rows, their icons and the frame stay.
        // A single click builds the page on the next frame. Fast page changes (mouse
        // wheel, quick clicks) are not built one by one: while they keep coming, the old
        // page stays, and only the page the player stops on is built.
        // The fade is the opacity of each picture's ShadeColor.
        private const float FadeStartLevel = 0.4f;    // opacity of the new pictures when they appear
        private const int FadeInMs = 150;
        private const int MaxStepMs = 33;             // a frozen frame never skips the fade
        private const int TransitionTimeoutMs = 3000; // never leave the pictures faded
        private const int RapidRequestMs = 150;       // a request this soon after the last one (or a build) is "fast"
        private const int SettleMs = 120;             // fast page changes: build once they pause this long

        private const int TransitionIdle = 0;
        private const int TransitionPending = 1;      // build once sTransitionReadyAt is reached
        private const int TransitionBuilding = 2;     // rows still being created, a row per frame
        private const int TransitionFadingIn = 3;

        private static int sTransitionState = TransitionIdle;
        private static WindowBase sTransitionHost;
        private static int sTransitionLastRequest;
        private static int sTransitionReadyAt;
        private static int sLastBuildEnd;
        private static int sTransitionBuildPage = -1;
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
            // A page still being built is no longer wanted.
            if (sBoundGrid != null)
            {
                sBoundGrid.AbortPopulating();
            }
            if (sTransitionState == TransitionIdle)
            {
                CancelPrefetch();
            }
            if (sTransitionHost == null)
            {
                sTransitionHost = BetterCASFrame.Host(sBoundGrid);
                if (sTransitionHost == null)
                {
                    PopulateCurrentPage(sBoundController);   // no window to wait on: build now
                    return;
                }
                sTransitionHost.Tick += OnPageTransitionTick;
            }
            sTransitionState = TransitionPending;
        }

        private static void OnPageTransitionTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                int now = System.Environment.TickCount;
                if (sTransitionState == TransitionIdle || BetterCatalogGone()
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
                    if (HoldForPictures(now))
                    {
                        return;   // the new page's last pictures are being drawn: the old page stays
                    }
                    sHoldPage = -1;
                    sTransitionState = TransitionBuilding;
                    sTransitionBuildPage = sCurrentPage;
                    sShadeLevel = FadeStartLevel;   // the new pictures take it as they are shown
                    // The time since the last step is the player's own pause between two
                    // pages: kept apart, so the steps below only count the page's work.
                    BetterCASTiming.Mark("waited before the page");
                    PopulateCurrentPage(sBoundController);
                    sLastBuildEnd = System.Environment.TickCount;
                    BetterCASTiming.Mark("page");
                    BetterCASTiming.Show(sLastPageButton, "Clothing page");
                    if (!IsGridPopulating())
                    {
                        OnPageBuilt();   // every row at once (reused, or a warm page)
                    }
                }
                else if (sTransitionState == TransitionBuilding)
                {
                    if (!IsGridPopulating())
                    {
                        OnPageBuilt();   // the last row of a cold page is in
                    }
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
                BetterCASLog.Error("CASClothingCategoryPatch.OnPageTransitionTick (" + sPageStage + ")", bcError);
                EndPageTransition();
            }
        }

        private static bool IsGridPopulating()
        {
            try
            {
                return GridPopulateCallbackField != null && sBoundGrid != null
                    && GridPopulateCallbackField.GetValue(sBoundGrid) != null;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.IsGridPopulating", bcError);
                return false;
            }
        }

        // Called when every row of the page on screen exists.
        private static void OnPageBuilt()
        {
            if (sTransitionState != TransitionBuilding)
            {
                return;
            }
            if (sTransitionBuildPage != sCurrentPage)
            {
                sTransitionState = TransitionPending;   // another page was asked for meanwhile
                sTransitionReadyAt = System.Environment.TickCount;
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
                ApplyShade(0);
            }
        }

        // The rows on screen (reused ones included) take the current opacity before the
        // game draws them.
        private static void ShadePageIfFading(ItemGrid grid)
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
                    AddRowThumbnails(item.mWin as CASClothingRow);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.ShadePageIfFading", bcError);
            }
            ApplyShade(0);
        }

        // A row created during a page change: it takes the current opacity in the same
        // frame, before the game draws it.
        private static void ShadeNewRowIfFading(CASClothingRow row)
        {
            if (sTransitionState == TransitionIdle || row == null)
            {
                return;
            }
            int first = sPageThumbnails.Count;
            AddRowThumbnails(row);
            ApplyShade(first);
        }

        private static void AddRowThumbnails(CASClothingRow row)
        {
            if (row == null || RowThumbnailWindowsField == null)
            {
                return;
            }
            try
            {
                Window[] thumbnails = RowThumbnailWindowsField.GetValue(row) as Window[];
                if (thumbnails == null)
                {
                    return;
                }
                foreach (Window thumbnail in thumbnails)
                {
                    if (thumbnail != null)
                    {
                        sPageThumbnails.Add(thumbnail);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.AddRowThumbnails", bcError);
            }
        }

        private static void ApplyShade(int first)
        {
            uint alpha = (uint)(sShadeLevel * 255f + 0.5f);
            if (alpha > 255U)
            {
                alpha = 255U;
            }
            Color shade = new Color((alpha << 24) | 0x00FFFFFFU);
            for (int i = first; i < sPageThumbnails.Count; i++)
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
                    BetterCASLog.Error("CASClothingCategoryPatch.ApplyShade", bcError);
                }
            }
        }

        // A page whose pictures are nearly all drawn (one row missing at most) waits a
        // short moment for the last ones, the old page staying on screen: it then
        // appears whole instead of filling in. A page far from ready is shown at once.
        private const int HoldMaxMs = 300;
        private static int sHoldPage = -1;
        private static int sHoldStart;
        private static readonly List<ThumbnailKey> sHoldKeys = new List<ThumbnailKey>();

        private static bool HoldForPictures(int now)
        {
            if (!BetterCASThumbQueue.Proven)
            {
                return false;
            }
            if (sHoldPage != sCurrentPage)
            {
                CollectPageKeys(sCurrentPage, sHoldKeys);
                int missing = BetterCASThumbQueue.CountNotDrawn(sHoldKeys, ItemsPerRow + 1);
                if (missing == 0 || missing > ItemsPerRow)
                {
                    return false;
                }
                // The missing ones are asked for now (and stay loaded: the page needs them).
                foreach (ThumbnailKey key in sHoldKeys)
                {
                    if (!BetterCASThumbQueue.IsDrawn(key))
                    {
                        BetterCASThumbQueue.Request(key, sPrefetchImages);
                    }
                }
                sHoldPage = sCurrentPage;
                sHoldStart = now;
                return true;
            }
            return unchecked(now - sHoldStart) < HoldMaxMs
                && BetterCASThumbQueue.CountNotDrawn(sHoldKeys, 1) > 0;
        }

        // Brings the pictures to full opacity at once and stops the page change.
        private static void EndPageTransition()
        {
            sTransitionState = TransitionIdle;
            sTransitionBuildPage = -1;
            sHoldPage = -1;
            if (sTransitionHost != null)
            {
                try
                {
                    sTransitionHost.Tick -= OnPageTransitionTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASClothingCategoryPatch.EndPageTransition", bcError);
                }
                sTransitionHost = null;
            }
            if (sShadeLevel < 1f)
            {
                sShadeLevel = 1f;
                ApplyShade(0);
            }
            sPageThumbnails.Clear();
        }

        // ================================================================ small helpers

        private static CatalogProductFilter GetContentFilter(CASClothingCategory controller)
        {
            return ContentTypeFilterField != null && controller != null
                ? ContentTypeFilterField.GetValue(controller) as CatalogProductFilter : null;
        }

        private static Button GetGridButton(FieldInfo field, ItemGrid grid)
        {
            return field != null ? field.GetValue(grid) as Button : null;
        }

        private static void SetVisible(WindowBase window, bool visible)
        {
            if (window != null)
            {
                window.Visible = visible;
            }
        }

        private static void DisableButton(FieldInfo field, CASClothingCategory controller)
        {
            Button button = field != null ? field.GetValue(controller) as Button : null;
            if (button != null)
            {
                button.Enabled = false;
            }
        }

        private static void InvokeFinishedPopulateEvent()
        {
            if (FinishedPopulateEventField == null)
            {
                return;
            }
            CASClothingCategory.ClothingGridFinishedPopulateDelegate callback =
                FinishedPopulateEventField.GetValue(null) as CASClothingCategory.ClothingGridFinishedPopulateDelegate;
            if (callback != null)
            {
                callback();
            }
        }
    }

    /*
     * Clothing row click fix.
     *
     * BetterCAS rows can mix several accessory types (and several garments).
     * EA uses row.CASPart; we use the part actually clicked for selection,
     * removal and OnRowInItemSelected(). Right-click hides the item (HideList).
     */
    [TypePatch(typeof(CASClothingRow))]
    public class CASClothingRowDenseAccessoryPatch
    {
        private const BindingFlags ThumbFieldFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        // Replaces EA CASClothingRow.OnClothingSelect. A click of the player: an error is
        // written down, the click then does nothing.
        private void OnClothingSelect(WindowBase sender, UIMouseEventArgs args)
        {
            try
            {
                SelectClickedCell((CASClothingRow)(object)this, sender, args);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingRow.OnClothingSelect", bcError);
            }
        }

        private static void SelectClickedCell(CASClothingRow row, WindowBase sender, UIMouseEventArgs args)
        {
            if (sender == null || sender.Tag == null || row.RowController == null)
            {
                return;
            }

            object thumbnail = sender.Tag;
            object data = GetThumbnailField(thumbnail, "mData");
            object indexValue = GetThumbnailField(thumbnail, "mIndex");
            object stateValue = GetThumbnailField(thumbnail, "mState");

            int clickedIndex = indexValue is int ? (int)indexValue : -1;
            uint state = stateValue != null ? Convert.ToUInt32(stateValue) : 0U;

            CASPartPreset preset = data as CASPartPreset;
            CASPart clickedPart;
            if (data is CASPart)
            {
                clickedPart = (CASPart)data;
            }
            else if (preset != null)
            {
                clickedPart = preset.mPart;
            }
            else
            {
                if (IsFeaturedStoreLike(data))
                {
                    return;
                }
                // EA's "none" cell: remove this row's type.
                CASPart fallback = row.CASPart;
                if (fallback.Key.InstanceId != 0)
                {
                    row.RowController.RemoveItem(fallback.BodyType);
                    row.SelectedItem = -1;
                    row.RowController.OnRowInItemSelected(row, fallback.BodyType);
                }
                return;
            }

            BodyTypes clickedBodyType = clickedPart.BodyType;

            // Right-click hides this item only; EA's select / remove is not called.
            if (args != null && args.MouseKey == MouseKeys.kMouseRight)
            {
                if (clickedPart.Key != ResourceKey.kInvalidResourceKey
                    && !BetterCASHideListData.IsHidden(clickedPart.Key))
                {
                    BetterCASHideListData.Register(clickedPart);
                    CASMakeup makeupController = row.RowController as CASMakeup;
                    if (makeupController != null)
                    {
                        // Face paint (costume makeup) rows are clothing rows too: the Makeup
                        // catalog is the one to build again, not the Clothing one.
                        CASMakeupPatch_Pagination_RemoveAll.RefreshAfterCostumeHide(makeupController);
                    }
                    else
                    {
                        CASClothingCategoryPatch.RefreshAfterHide(row.RowController as CASClothingCategory);
                    }
                }
                return;
            }

            bool accessory = row.RowController.IsAccessoryType(clickedBodyType);
            bool active = (state & 2U) != 0U;   // CASClothingRow.WindowState.Active
            if (accessory)
            {
                // The cell can be lit or not lit by mistake (the game applies a part
                // a few frames late): what the Sim really wears decides add / remove.
                ICASModel clickModel = Responder.Instance != null ? Responder.Instance.CASModel : null;
                if (clickModel != null)
                {
                    active = AccessoryArrowRefresh.ShownWorn(clickModel, clickModel.GetWornParts(clickedBodyType),
                        clickedPart, preset, row.SelectedItem == clickedIndex);
                }
            }

            if (accessory && active)
            {
                // Asked to put on a moment ago and not applied by the game yet?
                bool queuedAdd = AccessoryArrowRefresh.HasPendingAdd(clickedPart.Key);

                // The check mark goes right away (the game removes it a bit later).
                AccessoryArrowRefresh.MarkPending(clickedPart, preset, false);

                // Tell the multi-accessory RemoveItem which layer was clicked.
                CASClothingCategoryMultiAccessoryPatch.ClickedTarget = clickedPart;
                CASClothingCategoryMultiAccessoryPatch.ClickedTargetQueued = queuedAdd;
                CASClothingCategoryMultiAccessoryPatch.ClickedTargetValid = true;
                try
                {
                    row.RowController.RemoveItem(clickedBodyType);
                }
                finally
                {
                    CASClothingCategoryMultiAccessoryPatch.ClickedTargetValid = false;
                    CASClothingCategoryMultiAccessoryPatch.ClickedTargetQueued = false;
                }
                row.SelectedItem = -1;
            }
            else
            {
                CASPart wornSame = default(CASPart);
                bool recolor = accessory && preset != null && !string.IsNullOrEmpty(preset.mPresetString)
                    && CASClothingCategoryMultiAccessoryPatch.TryGetWornSamePart(clickedPart, out wornSame);
                if (accessory && !recolor && !CASClothingCategoryMultiAccessoryPatch.CanPutOn(clickedPart))
                {
                    // Too many accessories, or too many still being put on: the game is
                    // not built for more (the Sim is rebuilt for each one). The player is
                    // told why (the error sound alone looked like the + no longer working).
                    Audio.StartSound("ui_error");
                    BetterCASLimitNote.Refused(CASClothingCategoryMultiAccessoryPatch.LastRefusal);
                    AccessoryArrowRefresh.RefreshNow();
                    return;
                }
                if (accessory)
                {
                    // The check mark comes right away (the game adds it a bit later).
                    AccessoryArrowRefresh.MarkPending(clickedPart, preset, true);
                    // Create-a-Style opens this accessory (put on or recolored last).
                    CASClothingCategoryMultiAccessoryPatch.RememberChosenAccessory(clickedPart);
                }
                if (recolor)
                {
                    // Another color of an accessory already worn: recolor THAT accessory.
                    // EA's select only recolors the first accessory worn of a type; any
                    // other one is put on a second time (a duplicate), its colors going
                    // to the first one.
                    Responder.Instance.CASModel.RequestCommitPresetToPart(wornSame, preset.mPresetString);
                    Audio.StartSound("ui_tertiary_button");
                    if (row.RowController is CASMakeup)
                    {
                        // A face paint's cells sit side by side, one per design: another
                        // design of one worn changes its design (the game cannot wear the
                        // same face paint twice). Said, or it looks like no layer was added.
                        BetterCASLimitNote.SameFacePaint();
                    }
                }
                else
                {
                    // "Clothes of all ages": a part of another age is given to the game with
                    // the Sim's age added. Any other part goes through untouched.
                    CASPart toApply = BetterCASAllAges.ForSim(clickedPart);
                    bool otherAge = toApply.AgeGenderSpecies != clickedPart.AgeGenderSpecies;
                    row.RowController.SelectItem(toApply, preset);
                    if (otherAge)
                    {
                        BetterCASAllAges.NoteResultSoon(clickedPart);
                    }
                }
                row.SelectedItem = clickedPart.Key.InstanceId != 0 ? clickedIndex : -1;
            }

            row.RowController.OnRowInItemSelected(row, clickedBodyType);

            // Show the expected result at once, then follow what the game really
            // does (it adds / removes the part a few frames later).
            if (accessory)
            {
                AccessoryArrowRefresh.Watch(clickedPart, preset);
                AccessoryArrowRefresh.RefreshNow();
                AccessoryArrowRefresh.Request("click");
            }
        }

        private static readonly FieldInfo GridWindowsField = typeof(CASClothingRow).GetField("mGridWindows", ThumbFieldFlags);
        private static readonly FieldInfo EffectPlayingField = typeof(CASClothingRow).GetField("mEffectPlaying", ThumbFieldFlags);
        private static readonly FieldInfo HighlightImageField = typeof(CASClothingRow).GetField("kHighlightImage", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        private static bool sTriggerEffectNoted;

        /*
         * Replaces EA CASClothingRow.TriggerEffect: the same, with a null check on the
         * cell. When the mouse enters a row, the game runs this for every cell of the
         * row it was on before (CurrentFocusedRow), up to kNumGridWindows: a cell that
         * row does not have (null in mGridWindows) threw a NullReferenceException at
         * each hover (seen in a player's error trap log, 84 times in a session). Such a
         * cell has nothing to light or unlight: it is skipped. The first time, a note
         * says which cell, to find why the row lacks it.
         */
        private void TriggerEffect(int index, bool leaving, bool force)
        {
            try
            {
                CASClothingRow row = (CASClothingRow)(object)this;
                WindowBase[] windows = GridWindowsField != null ? GridWindowsField.GetValue(row) as WindowBase[] : null;
                bool[] playing = EffectPlayingField != null ? EffectPlayingField.GetValue(row) as bool[] : null;
                Window win = windows != null && index >= 0 && index < windows.Length ? windows[index] as Window : null;
                if (win == null || win.Disposed)
                {
                    if (!sTriggerEffectNoted)
                    {
                        sTriggerEffectNoted = true;
                        BetterCASLog.Note("CASClothingRow.TriggerEffect", "No cell " + index + " in a row of "
                            + (windows != null ? windows.Length.ToString() : "no") + " cells: nothing to light.");
                    }
                    return;
                }
                if (!force && playing != null && index < playing.Length && playing[index] == !leaving)
                {
                    return;   // already as wanted
                }
                foreach (EffectBase effect in win.EffectList)
                {
                    effect.TriggerEffect(leaving);
                }
                if (playing != null && index < playing.Length)
                {
                    playing[index] = !leaving;
                }
                StdDrawable drawable = win.Drawable as StdDrawable;
                object thumb = win.Tag;
                FieldInfo stateField = thumb != null ? ThumbField(thumb.GetType(), "mState") : null;
                uint state = stateField != null ? Convert.ToUInt32(stateField.GetValue(thumb)) : 0U;
                bool active = stateField != null && (state & 2U) != 0U;
                string activeImage = ActiveImageField != null ? ActiveImageField.GetValue(null) as string : null;
                string normalImage = NormalImageField != null ? NormalImageField.GetValue(null) as string : null;
                string highlightImage = HighlightImageField != null ? HighlightImageField.GetValue(null) as string : null;
                string name = leaving ? (active ? activeImage : normalImage) : highlightImage;
                if (drawable != null && name != null)
                {
                    drawable[DrawableBase.ControlStates.kNormal] = CellImage(name);
                }
                if (!leaving)
                {
                    win.MoveToFront();
                }
                if (stateField != null)
                {
                    uint newState = leaving ? (state & ~1U) : (state | 1U);
                    stateField.SetValue(thumb, Enum.ToObject(stateField.FieldType, newState));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingRow.TriggerEffect", bcError);
            }
        }
        private static readonly FieldInfo SelectedItemField = typeof(CASClothingRow).GetField("mSelectedItem", ThumbFieldFlags);
        private static readonly FieldInfo ActiveImageField = typeof(CASClothingRow).GetField("kActiveImage", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo NormalImageField = typeof(CASClothingRow).GetField("kNormalImage", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        private const uint RemoveArrowId = 39U;

        /*
         * Replaces EA CASClothingRow.UpdateSelectedStates.
         * EA marks only ONE cell per row as active (with a remove arrow), and
         * only the first worn part of a slot. With multiple accessories, every
         * accessory the Sim wears gets a colored cell, like clothing, so the
         * player sees what is worn and can click any of them to take it off.
         * Clothing (non-accessory) cells behave exactly like EA.
         */
        private void UpdateSelectedStates()
        {
            try
            {
                RefreshCellStates((CASClothingRow)(object)this);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.UpdateSelectedStates", bcError);
                // Never break the catalog: the cells simply keep their last look.
            }
        }

        // The same refresh, for BetterCAS's own code. Called directly: invoking the
        // patched EA method through reflection fails in the game ("invalid target").
        internal static void RefreshStates(CASClothingRow row)
        {
            if (row == null)
            {
                return;
            }
            try
            {
                RefreshCellStates(row);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingRow.RefreshStates", bcError);
            }
        }

        private static void RefreshCellStates(CASClothingRow row)
        {
            WindowBase[] windows = GridWindowsField != null ? GridWindowsField.GetValue(row) as WindowBase[] : null;
            if (windows == null)
            {
                return;
            }

            object selectedValue = SelectedItemField != null ? SelectedItemField.GetValue(row) : null;
            int selectedItem = selectedValue is int ? (int)selectedValue : -1;
            string activeImage = ActiveImageField != null ? ActiveImageField.GetValue(null) as string : null;
            string normalImage = NormalImageField != null ? NormalImageField.GetValue(null) as string : null;
            ICASRowController controller = row.RowController;
            CASPart rowPart = row.CASPart;

            ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
            BodyTypes wornType = (BodyTypes)0;
            List<CASPart> worn = null;
            Vector2 cursor = UIManager.GetCursorPosition();

            for (int i = 0; i < windows.Length; i++)
            {
                Window win = windows[i] as Window;
                if (win == null || win.Tag == null)
                {
                    continue;
                }
                object thumb = win.Tag;
                FieldInfo stateField = ThumbField(thumb.GetType(), "mState");
                object indexValue = GetThumbnailField(thumb, "mIndex");
                if (stateField == null || !(indexValue is int))
                {
                    continue;
                }
                uint state = Convert.ToUInt32(stateField.GetValue(thumb));

                // The part shown in this cell (dense rows mix several parts).
                object data = GetThumbnailField(thumb, "mData");
                CASPartPreset preset = data as CASPartPreset;
                CASPart cellPart = preset != null ? preset.mPart : (data is CASPart ? (CASPart)data : rowPart);
                bool accessory = controller != null && cellPart.Key.InstanceId != 0 && controller.IsAccessoryType(cellPart.BodyType);

                bool active = (int)indexValue == selectedItem;
                if (accessory && model != null)
                {
                    // Accessories: the lit cell follows what the Sim really wears
                    // (and a click just made shows its result before the game applies it).
                    if (worn == null || wornType != cellPart.BodyType)
                    {
                        wornType = cellPart.BodyType;
                        worn = model.GetWornParts(wornType);
                    }
                    active = AccessoryArrowRefresh.ShownWorn(model, worn, cellPart, preset, active);
                }

                // The cell under the mouse shows EA's hover image (state bit 1). When its
                // lit / not lit state just changed (a click on it), show the new state
                // right away instead of leaving the hover image, which looks lit.
                bool wasActive = (state & 2U) != 0U;
                bool hovered = (state & 1U) != 0U;
                if (hovered)
                {
                    // The game can miss the moment the mouse leaves a cell, which leaves
                    // its hover look (white frame) on. Trust the real cursor position.
                    Vector2 local = win.ScreenToWindow(cursor);
                    Rect area = win.Area;
                    bool cursorOver = local.x >= 0f && local.y >= 0f && local.x <= area.Width && local.y <= area.Height;
                    if (cursorOver)
                    {
                        AccessoryArrowRefresh.HoverSeen = true;
                    }
                    else
                    {
                        state &= ~1U;
                        hovered = false;
                        wasActive = !active;   // redraw the cell for sure
                    }
                }
                bool changed = wasActive != active;
                string image = null;
                if (active)
                {
                    state |= 2U;
                    if (!hovered || changed)
                    {
                        image = activeImage;
                    }
                }
                else
                {
                    state &= ~2U;
                    if (state == 0U || changed)
                    {
                        image = normalImage;
                    }
                }
                stateField.SetValue(thumb, Enum.ToObject(stateField.FieldType, (int)state));

                // Accessories are shown like clothing: a worn item's cell is
                // colored; no remove arrow. Clicking a colored cell removes it.
                // (Looked up for accessory cells only: this runs for every cell of every
                // row, ten times a second while a change is followed.)
                if (accessory)
                {
                    WindowBase arrow = win.GetChildByID(RemoveArrowId, true);
                    if (arrow != null)
                    {
                        arrow.Visible = false;
                    }
                }

                StdDrawable drawable = win.Drawable as StdDrawable;
                if (image != null && drawable != null)
                {
                    drawable[DrawableBase.ControlStates.kNormal] = CellImage(image);
                    win.Invalidate();
                }
            }
        }

        // The two cell backgrounds (lit / not lit), loaded once and kept until
        // Create-a-Sim closes (BetterCASMemory). This refresh runs for every cell of every
        // row, twice at each page: it used to look the picture up in the game's files each
        // time (LoadUIImage), about 50 times a page, which the tiles of Hair never do.
        // The suspected reason a page of Clothing took 0.2 to 0.4 s; to be measured.
        private static readonly Dictionary<string, UIImage> sCellImages = new Dictionary<string, UIImage>();

        private static UIImage CellImage(string name)
        {
            UIImage image;
            if (!sCellImages.TryGetValue(name, out image) || image == null)
            {
                image = UIManager.LoadUIImage(ResourceKey.CreatePNGKey(name, 0U));
                sCellImages[name] = image;
            }
            return image;
        }

        private static object GetThumbnailField(object thumbnail, string fieldName)
        {
            if (thumbnail == null)
            {
                return null;
            }
            FieldInfo field = ThumbField(thumbnail.GetType(), fieldName);
            return field != null ? field.GetValue(thumbnail) : null;
        }

        // The fields of EA's cell data, looked up once (not for every cell of every row).
        private static Type sThumbType;
        private static FieldInfo sThumbData;
        private static FieldInfo sThumbIndex;
        private static FieldInfo sThumbState;

        private static FieldInfo ThumbField(Type type, string fieldName)
        {
            if (!ReferenceEquals(type, sThumbType))
            {
                sThumbType = type;
                sThumbData = type.GetField("mData", ThumbFieldFlags);
                sThumbIndex = type.GetField("mIndex", ThumbFieldFlags);
                sThumbState = type.GetField("mState", ThumbFieldFlags);
            }
            switch (fieldName)
            {
                case "mData": return sThumbData;
                case "mIndex": return sThumbIndex;
                case "mState": return sThumbState;
            }
            return type.GetField(fieldName, ThumbFieldFlags);
        }

        private static bool IsFeaturedStoreLike(object data)
        {
            if (data == null)
            {
                return false;
            }
            foreach (Type type in data.GetType().GetInterfaces())
            {
                if (type.Name == "IFeaturedStoreItem")
                {
                    return true;
                }
            }
            return false;
        }
    }

    /*
     * Remove arrows of the accessories: the game applies an add / remove (and
     * its colors) up to a few seconds after the click, and Quick Remove or Undo
     * do not click a row, so the visible rows are refreshed for a short while.
     */
    internal static class AccessoryArrowRefresh
    {
        // After a request, the rows are refreshed about every 100 ms for three
        // seconds: the game can take that long to apply a part and its colors.
        // (A simulator task, like EA's own CAS code: window ticks do not run here.)
        private const int RefreshEveryMs = 100;
        private const int RefreshForMs = 3000;

        private static readonly FieldInfo SingletonField = typeof(CASClothingCategory).GetField("gSingleton",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        // Set while a cell is under the mouse: the refresh keeps going (a little
        // longer) so a hover look that stays on after the mouse left is cleaned.
        internal static bool HoverSeen;
        private const int HoverFollowMs = 10000;
        private const int PendingFollowMs = 12000;

        private static bool sRunning;
        private static int sRequestTick;
        private static int sLastRefreshTick;

        // ---------------------------------------------------------------- developer timing build only
        // What the arrows see for the last clicked accessory, written in the
        // tooltip of the "last page" button (») when BetterCASTiming is on.
        private static CASPart sWatchedPart;
        private static CASPartPreset sWatchedPreset;
        private static readonly Dictionary<string, int> sRequestCounts = new Dictionary<string, int>();
        private static int sRefreshRuns;

        public static void Watch(CASPart part, CASPartPreset preset)
        {
            sWatchedPart = part;
            sWatchedPreset = preset;
            sRequestCounts.Clear();
            sRefreshRuns = 0;
        }

        private static void Report()
        {
            if (!BetterCASTiming.Enabled)
            {
                return;
            }
            try
            {
                string requests = string.Empty;
                foreach (KeyValuePair<string, int> pair in sRequestCounts)
                {
                    requests += pair.Key + " x" + pair.Value + " ";
                }
                ICASModel model = Responder.Instance.CASModel;
                List<CASPart> worn = model.GetWornParts(sWatchedPart.BodyType);
                bool isWorn = false;
                string sameDesign = "-";
                if (worn != null)
                {
                    foreach (CASPart part in worn)
                    {
                        if (part.Key == sWatchedPart.Key)
                        {
                            isWorn = true;
                            string design = model.GetDesignPreset(part);
                            sameDesign = (sWatchedPreset != null && design != null
                                && CASUtils.DesignPresetCompare(design, sWatchedPreset.mPresetString)) ? "yes" : "no";
                        }
                    }
                }
                BetterCASTiming.SetLine("arrows", requests + "| refreshes " + sRefreshRuns
                    + " | worn " + (isWorn ? "yes" : "no") + " | same colors " + sameDesign
                    + " | " + (worn != null ? worn.Count : 0) + " worn in slot");
                BetterCASTiming.Show(CASClothingCategoryPatch.LastPageButton, "Accessories");
            }
            catch (Exception e)
            {
                BetterCASTiming.SetLine("arrows", "report error " + e.GetType().Name);
            }
        }

        // ---------------------------------------------------------------- instant feedback
        // A clicked accessory shows (or loses) its mark immediately; the mark then
        // follows the game again once it agrees, or after a few seconds.
        private const int PendingMs = 4000;

        private sealed class Pending
        {
            public ResourceKey Key;
            public BodyTypes BodyType;
            public string Preset;
            public bool Add;
            public int Tick;
        }

        private static readonly List<Pending> sPending = new List<Pending>();

        // The accessories the player put on by clicking a cell. The colors the game
        // reports for a worn part can differ a little from the cell's preset, and the
        // cell would then lose its light; a claim keeps it lit while the part is worn.
        private sealed class Claim
        {
            public ResourceKey Key;
            public string Preset;
            public BodyTypes Slot;
            public int Tick;
            // Set while the Sim does not wear the part: the claim is dropped only after the
            // part has been gone for a while, not after one look in the middle of a change.
            public bool Missing;
            public int MissingTick;
        }

        private static readonly List<Claim> sClaims = new List<Claim>();

        // The Sim and the outfit the claims were made on. The outfit buttons, the dresser's
        // wardrobe or another Sim of the household put other accessories on screen, or the
        // same ones in other colors: a claim from before then lit the cell of colors not
        // worn, and a click on that cell took the accessory off (found in an audit).
        private static object sClaimSim;
        private static OutfitCategories sClaimCategory = OutfitCategories.None;
        private static int sClaimIndex = -1;

        // Drops the claims made on another Sim or outfit than the one on screen.
        private static void ForgetClaimsOfOtherOutfit(ICASModel model)
        {
            if (sClaims.Count == 0 || model == null)
            {
                return;
            }
            if (ReferenceEquals(model.CurrentSimDescription, sClaimSim)
                && model.OutfitCategory == sClaimCategory && model.OutfitIndex == sClaimIndex)
            {
                return;
            }
            sClaims.Clear();
        }

        // The parts whose cells this class follows: the ones the Clothing catalog shows as
        // accessories (EA's CASClothingCategory.IsAccessoryType: every accessory, and the
        // collar of a pet), and the layered slots of BetterCAS.
        internal static bool Follows(BodyTypes type)
        {
            return MultiAccessorySlots.IsLayered(type) || type == BodyTypes.PetCollar;
        }

        // The game put a preset on a part (CASLogic.OnPresetAppliedToPart, followed by
        // BetterCASMultiAccessory): Undo, Redo, Create-a-Style or another click gave the
        // accessory other colors than the ones its claim was made for. The claim goes: it
        // would keep lit a cell whose colors are no longer worn. The colors of the click
        // itself are the claim's own and keep it.
        internal static void PresetApplied(CASPart part, string preset)
        {
            if (sClaims.Count == 0 || preset == null)
            {
                return;
            }
            sClaims.RemoveAll(delegate (Claim c)
            {
                return c.Key == part.Key && c.Preset != null && !CASUtils.DesignPresetCompare(c.Preset, preset);
            });
        }

        // Create-a-Sim is closing (CASClothingCategoryPatch.BetterStopBackgroundWork): the
        // clicks of this Create-a-Sim mean nothing for the next one.
        internal static void Forget()
        {
            sClaims.Clear();
            sPending.Clear();
            sClaimSim = null;
            sClaimCategory = OutfitCategories.None;
            sClaimIndex = -1;
            sWatchedPart = default(CASPart);
            sWatchedPreset = null;
            HoverSeen = false;
        }

        private static void ClearMissing(ResourceKey key)
        {
            foreach (Claim claim in sClaims)
            {
                if (claim.Key == key)
                {
                    claim.Missing = false;
                }
            }
        }

        private static void AddClaim(CASPart part, CASPartPreset preset)
        {
            ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
            ForgetClaimsOfOtherOutfit(model);
            sClaimSim = model != null ? model.CurrentSimDescription : null;
            sClaimCategory = model != null ? model.OutfitCategory : OutfitCategories.None;
            sClaimIndex = model != null ? model.OutfitIndex : -1;
            sClaims.RemoveAll(delegate (Claim c) { return c.Key == part.Key; });
            if (!MultiAccessorySlots.IsLayered(part.BodyType))
            {
                sClaims.RemoveAll(delegate (Claim c) { return c.Slot == part.BodyType; });
            }
            Claim claim = new Claim();
            claim.Key = part.Key;
            claim.Preset = preset != null ? preset.mPresetString : null;
            claim.Slot = part.BodyType;
            claim.Tick = System.Environment.TickCount;
            sClaims.Add(claim);
        }

        private static bool HasClaim(ResourceKey key, CASPartPreset preset)
        {
            foreach (Claim claim in sClaims)
            {
                if (claim.Key != key)
                {
                    continue;
                }
                if (preset == null || claim.Preset == null || preset.mPresetString == null)
                {
                    return preset == null || claim.Preset == null;
                }
                if (CASUtils.DesignPresetCompare(claim.Preset, preset.mPresetString))
                {
                    return true;
                }
            }
            return false;
        }

        // Does the Sim wear what this cell shows?
        private static bool IsCellWorn(ICASModel model, List<CASPart> worn, CASPart cellPart, CASPartPreset preset)
        {
            ForgetClaimsOfOtherOutfit(model);
            bool keyWorn = false;
            if (worn != null)
            {
                for (int i = 0; i < worn.Count; i++)
                {
                    if (worn[i].Key != cellPart.Key)
                    {
                        continue;
                    }
                    if (!keyWorn)
                    {
                        ClearMissing(cellPart.Key);
                    }
                    keyWorn = true;
                    if (preset == null || preset.mPresetString == null)
                    {
                        return true;
                    }
                    string design = model.GetDesignPreset(worn[i]);
                    if (design != null && CASUtils.DesignPresetCompare(design, preset.mPresetString))
                    {
                        return true;
                    }
                }
            }
            if (!keyWorn)
            {
                // Not worn (anymore): forget its claims, but only once it has been gone for a while
                // (the game can take a part off and put it back in one change).
                int now = System.Environment.TickCount;
                foreach (Claim claim in sClaims)
                {
                    if (claim.Key == cellPart.Key && !claim.Missing)
                    {
                        claim.Missing = true;
                        claim.MissingTick = now;
                    }
                }
                sClaims.RemoveAll(delegate (Claim c)
                {
                    return c.Key == cellPart.Key && c.Missing && unchecked(now - c.MissingTick) > PendingMs;
                });
                return false;
            }
            return HasClaim(cellPart.Key, preset);
        }

        // What the cell shows: worn (lit) or not. "selected" is the row's selected cell.
        internal static bool ShownWorn(ICASModel model, List<CASPart> worn, CASPart cellPart, CASPartPreset preset, bool selected)
        {
            bool wornNow = IsCellWorn(model, worn, cellPart, preset)
                || (selected && MultiAccessorySlots.Contains(worn, cellPart));
            if (preset == null)
            {
                return wornNow;
            }
            int pending = PendingState(preset, wornNow, MultiAccessorySlots.Contains(worn, cellPart));
            return pending > 0 || (pending == 0 && wornNow);
        }

        public static void MarkPending(CASPart part, CASPartPreset preset, bool add)
        {
            if (add)
            {
                AddClaim(part, preset);
            }
            else
            {
                sClaims.RemoveAll(delegate (Claim c) { return c.Key == part.Key; });
            }
            sPending.RemoveAll(delegate (Pending p) { return p.Key == part.Key; });
            Pending item = new Pending();
            item.Key = part.Key;
            item.BodyType = part.BodyType;
            item.Preset = preset != null ? preset.mPresetString : null;
            item.Add = add;
            item.Tick = System.Environment.TickCount;
            sPending.Add(item);

            // One-slot accessories: the one already worn in that slot goes away.
            if (add && !MultiAccessorySlots.IsLayered(part.BodyType))
            {
                List<CASPart> worn = Responder.Instance.CASModel.GetWornParts(part.BodyType);
                if (worn != null)
                {
                    foreach (CASPart old in worn)
                    {
                        if (old.Key != part.Key)
                        {
                            Pending gone = new Pending();
                            gone.Key = old.Key;
                            gone.BodyType = old.BodyType;
                            gone.Preset = null;
                            gone.Add = false;
                            gone.Tick = item.Tick;
                            sPending.Add(gone);
                        }
                    }
                }
            }
        }

        // Was this accessory just put on by a click, with the game not having applied it yet?
        public static bool HasPendingAdd(ResourceKey key)
        {
            int now = System.Environment.TickCount;
            foreach (Pending p in sPending)
            {
                if (p.Add && p.Key == key && unchecked(now - p.Tick) <= PendingMs)
                {
                    return true;
                }
            }
            return false;
        }

        // Accessories put on by a click that the game has not applied yet.
        public static int UnappliedAddCount(ICASModel model)
        {
            int now = System.Environment.TickCount;
            int count = 0;
            foreach (Pending p in sPending)
            {
                if (p.Add && unchecked(now - p.Tick) <= PendingMs
                    && !MultiAccessorySlots.Contains(model.GetWornParts(p.BodyType), PartWithKey(p.Key)))
                {
                    count++;
                }
            }
            return count;
        }

        private static CASPart PartWithKey(ResourceKey key)
        {
            CASPart part = default(CASPart);
            part.Key = key;
            return part;
        }

        // Drops the expired pending marks (the refresh chain waits for them).
        private static void PrunePending()
        {
            int now = System.Environment.TickCount;
            sPending.RemoveAll(delegate (Pending p) { return unchecked(now - p.Tick) > PendingMs; });
        }

        // 1: show as worn, -1: show as not worn, 0: follow the game.
        public static int PendingState(CASPartPreset cell, bool wornNow, bool keyWorn)
        {
            if (sPending.Count == 0 || cell == null)
            {
                return 0;
            }
            int now = System.Environment.TickCount;
            for (int i = sPending.Count - 1; i >= 0; i--)
            {
                Pending p = sPending[i];
                if (unchecked(now - p.Tick) > PendingMs)
                {
                    sPending.RemoveAt(i);
                    continue;
                }
                if (p.Key != cell.mPart.Key)
                {
                    continue;
                }
                if (p.Add)
                {
                    // Only the clicked color variant, not every variant of the item.
                    if (p.Preset != null && cell.mPresetString != null
                        && !CASUtils.DesignPresetCompare(p.Preset, cell.mPresetString))
                    {
                        continue;
                    }
                    if (wornNow)
                    {
                        sPending.RemoveAt(i);   // the game agrees now
                        return 0;
                    }
                    return 1;
                }
                // A removal is over only when the item is gone altogether (not just this
                // color variant), so one cell cannot end it for the cells of the same item.
                if (!keyWorn)
                {
                    sPending.RemoveAt(i);
                    return 0;
                }
                return -1;
            }
            return 0;
        }

        public static void RefreshNow()
        {
            try
            {
                RefreshRows();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.RefreshNow", bcError);
            }
        }

        public static void Request(string source)
        {
            if (BetterCASTiming.Enabled)
            {
                int count;
                sRequestCounts.TryGetValue(source, out count);
                sRequestCounts[source] = count + 1;
                Report();
            }
            Request();
        }

        public static void Request()
        {
            sRequestTick = System.Environment.TickCount;
            sLastRefreshTick = sRequestTick - RefreshEveryMs;   // first refresh right away
            if (sRunning)
            {
                return;   // the running chain simply goes on longer
            }
            sRunning = true;
            Schedule();
        }

        private static void Schedule()
        {
            try
            {
                Simulator.AddObject(new OneShotFunctionTask(new Function(Step)));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.Schedule", bcError);
                sRunning = false;
            }
        }

        private static void Step()
        {
            try
            {
                int now = System.Environment.TickCount;
                if (unchecked(now - sLastRefreshTick) >= RefreshEveryMs)
                {
                    sLastRefreshTick = now;
                    RefreshRows();
                }
                int sinceRequest = unchecked(now - sRequestTick);
                // Keep going while a click's expected result is still waiting for the game,
                // so the cells never stay in a state the game did not confirm.
                bool waiting = sPending.Count > 0 && sinceRequest < PendingFollowMs;
                if (sinceRequest >= RefreshForMs && !waiting && !(HoverSeen && sinceRequest < HoverFollowMs))
                {
                    sRunning = false;
                    return;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.Step", bcError);
                sRunning = false;
                return;
            }
            Schedule();
        }

        private static void RefreshRows()
        {
            CASClothingCategory category = SingletonField != null ? SingletonField.GetValue(null) as CASClothingCategory : null;
            if (category == null || category.Disposed
                || category.ContainerGrid == null || category.ContainerGrid.Items == null)
            {
                return;
            }
            HoverSeen = false;
            PrunePending();
            foreach (ItemGridCellItem cell in category.ContainerGrid.Items)
            {
                CASClothingRow row = cell.mWin as CASClothingRow;
                if (row != null)
                {
                    CASClothingRowDenseAccessoryPatch.RefreshStates(row);
                }
            }
            sRefreshRuns++;
            Report();
        }
    }

    /*
     * Size of the Clothing panel: items per row (to the right) and rows (down).
     * Not a patch class: no MonoPatcher rules apply here.
     *
     * Each item beyond 4 adds 93 layout pixels to the right, each row beyond 4 adds 135
     * pixels down:
     *   - the white panel (an ancestor of the catalog), the grid and its container grow;
     *   - the title, the category tabs and the pager move by half the extra width (they
     *     stay centered);
     *   - the Compact / filter icons, the items-per-row button, the Design button and
     *     EA's filter list holder move by the whole extra width (they stay on the right
     *     edge, so the filter list opens right beside its button);
     *   - everything under the grid (pager, Design, save / share icons, rows button)
     *     moves down by the extra height.
     * Original positions and sizes are kept per catalog window, so going back to 4
     * restores them.
     *
     * The limits come from the screen: the panel and the Outfits window stay in the
     * left 52% of the screen (the Sim stands on the right, even zoomed in), and the
     * panel stays above CAS's bottom bar.
     */
    internal static class BetterCASClothingSize
    {
        private const float ItemPitchDesign = 93f;
        private const float RowPitchDesign = 135f;
        private const float PanelRightDesign = 441f;    // white panel, catalog pixels, at 4 items
        private const float PanelBottomDesign = 709f;   // white panel, catalog pixels, at 4 rows
        private const float OutfitsWindowDesign = 84f;  // gap + "Outfits" window, right of the panel
        private const float BottomBarDesign = 120f;     // CAS bottom bar + margin
        private const float LeftShareOfScreen = 0.52f;

        // Limits for this screen (4 = no room).
        internal static int MaxItemsPerRow = 4;
        internal static int MaxRows = 4;
        private const int ScreenFewestRows = 2;

        // Layout pixels added (0 at 4 x 4). Read by the Outfits window and the accessory
        // copy button.
        internal static float ExtraDesign;
        internal static float ExtraHeightDesign;

        private const int MoveNone = 0;
        private const int MoveHalf = 1;
        private const int MoveFull = 2;

        // id, horizontal move, moves down with the rows
        private static readonly uint[] Ids = new uint[]
        {
            0x05DBCF01U,   // title
            0x05DBCF10U,   // category tabs
            0x0BCA1001U,   // compact
            0x05DBCF19U,   // filter
            0x0BCA1007U,   // items per row
            0x05DBCF20U,   // EA's content filter list position holder
            0x0BCA1002U, 0x0BCA1003U, 0x0BCA1004U, 0x0BCA1005U, 0x0BCA1006U,   // pager
            0x05DBCF1AU,   // Design
            0x05DBB904U, 0x05DBB905U, 0x05DBCF17U,   // save / delete / share
            0x0BCA1008U    // rows
        };
        // The compact and filter buttons stay on the right edge, beside EA's filter
        // list (its connector line points at the filter button), like Hair and Makeup.
        private static readonly int[] MoveX = new int[]
        {
            MoveHalf, MoveHalf, MoveFull, MoveFull, MoveFull, MoveFull,
            MoveHalf, MoveHalf, MoveHalf, MoveHalf, MoveHalf,
            MoveFull,
            MoveNone, MoveNone, MoveNone,
            MoveNone
        };
        private static readonly bool[] MoveDown = new bool[]
        {
            false, false, false, false, false, false,
            true, true, true, true, true,
            true,
            true, true, true,
            true
        };

        // Windows are compared with ==: for a plain window the game returns a NEW C# object
        // each time it is asked for (grid.Parent...), == compares the real window behind.
        private static WindowBase sController;
        private static WindowBase sBackground;
        private static bool sBackgroundSearched;
        private static readonly Dictionary<uint, Vector2> sOriginalPositions = new Dictionary<uint, Vector2>();
        private static readonly List<WindowBase> sResized = new List<WindowBase>();
        private static readonly List<Vector2> sResizedOriginal = new List<Vector2>();

        // Called before the pages are built.
        internal static void UpdateLimits(WindowBase controller)
        {
            try
            {
                Bind(controller);
                MaxItemsPerRow = 4;
                MaxRows = 4;
                Window main = UIManager.GetMainWindow();
                if (controller == null || main == null || main.Area.Width <= 0f || main.Area.Height <= 0f)
                {
                    return;
                }
                float right = controller.WindowToScreen(new Vector2(BCScale.S(PanelRightDesign), 0f)).x;
                float bottom = controller.WindowToScreen(new Vector2(0f, BCScale.S(PanelBottomDesign))).y;

                float roomRight = main.Area.Width * LeftShareOfScreen - right - BCScale.S(OutfitsWindowDesign);
                float roomDown = main.Area.Height - BCScale.S(BottomBarDesign) - bottom;
                MaxItemsPerRow = 4 + Math.Max(0, (int)Math.Floor(roomRight / BCScale.S(ItemPitchDesign)));
                // Fewer than 4 rows when the screen is too short for 4 (small resolutions,
                // windowed game), never fewer than ScreenFewestRows.
                MaxRows = 4 + (int)Math.Floor(roomDown / BCScale.S(RowPitchDesign));
                if (MaxRows > 8)
                {
                    MaxRows = 8;
                }
                if (MaxRows < ScreenFewestRows)
                {
                    MaxRows = ScreenFewestRows;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.UpdateLimits", bcError);
                MaxItemsPerRow = 4;
                MaxRows = 4;
            }
        }

        internal static void Apply(WindowBase controller, ItemGrid grid, int itemsPerRow, int rows)
        {
            try
            {
                if (controller == null)
                {
                    return;
                }
                Bind(controller);

                ExtraDesign = ItemPitchDesign * (itemsPerRow - 4);
                ExtraHeightDesign = RowPitchDesign * (rows - 4);
                float extra = BCScale.S(ExtraDesign);
                float half = (float)Math.Floor(extra / 2f);
                float down = BCScale.S(ExtraHeightDesign);

                for (int i = 0; i < Ids.Length; i++)
                {
                    float dx = MoveX[i] == MoveFull ? extra : (MoveX[i] == MoveHalf ? half : 0f);
                    float dy = MoveDown[i] ? down : 0f;
                    if (Ids[i] == RowsButtonId)
                    {
                        dx += BCScale.S(RowsButtonNudgeDesign);
                        dy -= BCScale.S(RowsButtonLiftDesign);
                    }
                    Shift(controller, Ids[i], dx, dy);
                }
                PlaceContentFilter(controller.GetChildByID(ContentFilterHolderId, true));
                if (grid != null)
                {
                    Resize(grid, extra, down);
                    Resize(grid.Parent, extra, down);
                }
                if (!sBackgroundSearched)
                {
                    sBackground = FindBackground(controller);
                    sBackgroundSearched = true;
                }
                Resize(sBackground, extra, down);

                // EA's X shares the top-right notch with the items-per-row arrow: the X
                // follows the panel's right edge, the arrow goes just left of it, above
                // the tools row (compact view, filter).
                if (sBackground != null)
                {
                    WindowBase toolsRow = controller.GetChildByID(FilterButtonId, true);
                    if (toolsRow == null)
                    {
                        toolsRow = controller.GetChildByID(CompactButtonId, true);
                    }
                    BetterCASCloseButton.Place(sBackground, BaseWidth(sBackground), extra,
                        controller.GetChildByID(ItemsPerRowButtonId, true), toolsRow,
                        controller.GetChildByID(FilterButtonId, true));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.Apply", bcError);
            }
        }

        private const uint CompactButtonId = 0x0BCA1001U;
        private const uint FilterButtonId = 0x05DBCF19U;
        private const uint ItemsPerRowButtonId = 0x0BCA1007U;

        // The rows button sits on the pager row (centers 18 layout pixels higher than in
        // the LAYO), clear of EA's Delete button below it, like in Hair and Makeup. It is
        // also moved 10 layout pixels right so it is centered above the Delete button.
        private const uint RowsButtonId = 0x0BCA1008U;
        private const float RowsButtonLiftDesign = 18f;
        private const float RowsButtonNudgeDesign = 10f;

        // Width of a window before BetterCAS resized it.
        private static float BaseWidth(WindowBase window)
        {
            for (int i = 0; i < sResized.Count; i++)
            {
                if (sResized[i] == window)
                {
                    return sResizedOriginal[i].x;
                }
            }
            return window.Area.Width;
        }

        private const uint ContentFilterHolderId = 0x05DBCF20U;

        // EA's "filter content" list is one window shared by the CAS screens (Clothing,
        // Hair, Makeup...). Each screen places it once, when it loads, at its position
        // holder. The holder moves with a wider catalog, so the list is placed again
        // with EA's own method (Tattoos does the same on each filter click).
        private static readonly MethodInfo SetContentFilterPositionMethod = typeof(CASPuck).GetMethod(
            "SetContentFilterPosition", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        internal static void PlaceContentFilter(WindowBase holder)
        {
            try
            {
                if (holder != null && SetContentFilterPositionMethod != null)
                {
                    BetterCASCall.Invoke(SetContentFilterPositionMethod, null, new object[] { holder });
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.PlaceContentFilter", bcError);
            }
        }

        // New catalog window (new CAS session): forget the old positions. Sizes are kept
        // for the windows still alive (EA's white panel can outlive the catalog window:
        // its original size must not be taken from our enlarged one).
        private static void Bind(WindowBase controller)
        {
            if (controller == sController)
            {
                return;
            }
            sController = controller;
            sOriginalPositions.Clear();
            for (int i = sResized.Count - 1; i >= 0; i--)
            {
                bool gone = true;
                try
                {
                    gone = sResized[i] == null || sResized[i].Disposed;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASClothingCategoryPatch.Bind", bcError);
                }
                if (gone)
                {
                    sResized.RemoveAt(i);
                    sResizedOriginal.RemoveAt(i);
                }
            }
            sBackground = null;
            sBackgroundSearched = false;
        }

        private static void Shift(WindowBase root, uint id, float dx, float dy)
        {
            try
            {
                WindowBase window = root.GetChildByID(id, true);
                if (window == null)
                {
                    return;
                }
                Vector2 position = window.Position;
                Vector2 original;
                if (!sOriginalPositions.TryGetValue(id, out original))
                {
                    original = position;
                    sOriginalPositions[id] = original;
                }
                Vector2 wanted = new Vector2(original.x + dx, original.y + dy);
                if (Math.Abs(position.x - wanted.x) > 0.5f || Math.Abs(position.y - wanted.y) > 0.5f)
                {
                    window.Position = wanted;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.Shift", bcError);
            }
        }

        private static void Resize(WindowBase window, float extraWidth, float extraHeight)
        {
            try
            {
                if (window == null)
                {
                    return;
                }
                int index = -1;
                for (int i = 0; i < sResized.Count; i++)
                {
                    if (sResized[i] == window)
                    {
                        index = i;
                        break;
                    }
                }
                Rect area = window.Area;
                Vector2 original;
                if (index < 0)
                {
                    original = new Vector2(area.Width, area.Height);
                    sResized.Add(window);
                    sResizedOriginal.Add(original);
                }
                else
                {
                    original = sResizedOriginal[index];
                }
                float width = original.x + extraWidth;
                float height = original.y + extraHeight;
                if (Math.Abs(area.Width - width) > 0.5f || Math.Abs(area.Height - height) > 0.5f)
                {
                    window.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.TopLeft.x + width, area.TopLeft.y + height);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.Resize", bcError);
            }
        }

        // The window that draws the white panel: EA's Clothing panel of the CAS mode on
        // screen (see BetterCASMakeover.cs); if it cannot be read, the closest ancestor
        // of the catalog whose right edge is the panel's right edge (441 catalog pixels
        // from its left).
        private static WindowBase FindBackground(WindowBase controller)
        {
            try
            {
                WindowBase panel = BetterCASMakeover.ClothingPanel();
                if (panel != null)
                {
                    return panel;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.FindBackground", bcError);
            }
            try
            {
                float target = controller.WindowToScreen(new Vector2(BCScale.S(PanelRightDesign), 0f)).x;
                WindowBase best = null;
                float bestGap = BCScale.S(40f);
                WindowBase ancestor = controller.Parent;
                for (int depth = 0; ancestor != null && depth < 4; depth++)
                {
                    float width = ancestor.Area.Width;
                    if (width > BCScale.S(300f) && width < BCScale.S(800f))
                    {
                        float right = ancestor.WindowToScreen(new Vector2(width, 0f)).x;
                        float gap = Math.Abs(right - target);
                        if (gap < bestGap)
                        {
                            best = ancestor;
                            bestGap = gap;
                        }
                    }
                    ancestor = ancestor.Parent;
                }
                return best;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASClothingCategoryPatch.FindBackground", bcError);
                return null;
            }
        }
    }
}
