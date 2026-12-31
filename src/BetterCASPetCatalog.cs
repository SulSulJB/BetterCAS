// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Create-a-Pet keeps EA's own accessory catalog.
     *
     * The pet accessories (collar, bridle, saddle...) use the same panel as the
     * clothing of Sims (CASClothingCategory). BetterCAS' paged catalog is made for
     * Sims, so for a pet this class does what EA's own PopulateGrid() does, and the
     * BetterCAS pager, compact button and copy button are hidden.
     *
     * This is a separate class on purpose: the Sims catalog (CASClothingCategoryPatch)
     * only asks "Populate(controller)" first and carries on if the answer is false.
     */
    public static class BetterCASPetCatalog
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        // BetterCAS controls of the CASClothingCategory LAYO (pager, page text, compact).
        private static readonly uint[] BetterCASControlIds = new uint[]
        {
            0x0BCA1001U, 0x0BCA1002U, 0x0BCA1003U, 0x0BCA1004U, 0x0BCA1005U, 0x0BCA1006U
        };

        private static readonly FieldInfo ClothingTypesGridField = typeof(CASClothingCategory).GetField("mClothingTypesGrid", InstanceFlags);
        private static readonly FieldInfo PartsListField = typeof(CASClothingCategory).GetField("mPartsList", InstanceFlags);
        private static readonly FieldInfo CategoryTextField = typeof(CASClothingCategory).GetField("mCategoryText", InstanceFlags);
        private static readonly FieldInfo CurrentPresetField = typeof(CASClothingCategory).GetField("mCurrentPreset", InstanceFlags);
        private static readonly FieldInfo CurrentFocusedRowField = typeof(CASClothingCategory).GetField("mCurrentFocusedRow", InstanceFlags);
        private static readonly FieldInfo TempFocusedRowField = typeof(CASClothingCategory).GetField("mTempFocusedRow", InstanceFlags);
        private static readonly FieldInfo SelectedTypeField = typeof(CASClothingCategory).GetField("mSelectedType", InstanceFlags);
        private static readonly FieldInfo ShareButtonField = typeof(CASClothingCategory).GetField("mShareButton", InstanceFlags);
        private static readonly FieldInfo TrashButtonField = typeof(CASClothingCategory).GetField("mTrashButton", InstanceFlags);
        private static readonly FieldInfo SaveButtonField = typeof(CASClothingCategory).GetField("mSaveButton", InstanceFlags);
        private static readonly FieldInfo SortButtonField = typeof(CASClothingCategory).GetField("mSortButton", InstanceFlags);
        private static readonly FieldInfo CurrentStyleCategoryField = typeof(CASClothingCategory).GetField("mCurrentStyleCategory", InstanceFlags);
        private static readonly FieldInfo FinishedPopulateEventField = typeof(CASClothingCategory).GetField("OnClothingGridFinishedPopulating", StaticFlags);
        private static readonly FieldInfo VScrollUpButtonField = typeof(ItemGrid).GetField("mVScrollUpButton", InstanceFlags);
        private static readonly FieldInfo VScrollDownButtonField = typeof(ItemGrid).GetField("mVScrollDownButton", InstanceFlags);
        private static readonly FieldInfo RowVisibleWindowsField = typeof(CASClothingRow).GetField("kNumVisibleWindows", StaticFlags);
        private static readonly FieldInfo RowGridWindowCountField = typeof(CASClothingRow).GetField("kNumGridWindows", StaticFlags);
        private static readonly FieldInfo IsEp5BaseField = typeof(CASClothingCategory).GetField("mIsEp5Base", InstanceFlags);
        private static readonly FieldInfo ContentTypeFilterField = typeof(CASClothingCategory).GetField("mContentTypeFilter", InstanceFlags);
        private static readonly FieldInfo AccessoriesSelectionField = typeof(CASClothingCategory).GetField("sAccessoriesSelection", StaticFlags);

        private static readonly FieldInfo BuilderField = typeof(Sims3.Gameplay.CAS.CASLogic).GetField("mBuilder", InstanceFlags);

        // The game reads the species from Create-a-Sim's Sim builder without checking that
        // there is one: outside Create-a-Sim (the options read when the game starts, a panel's
        // last watch) there is none, and no pet either.
        public static bool IsPetSession()
        {
            try
            {
                Sims3.Gameplay.CAS.CASLogic logic = Sims3.Gameplay.CAS.CASLogic.Instance;
                if (logic == null || (BuilderField != null && BuilderField.GetValue(logic) == null))
                {
                    return false;
                }
                ICASModel model = Responder.Instance.CASModel;
                return model != null
                    && model.Species != CASAgeGenderFlags.Human
                    && model.Species != CASAgeGenderFlags.None;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPetCatalog.IsPetSession", bcError);
                return false;
            }
        }

        // Returns true when this was a pet (the catalog is built here), false for a Sim.
        public static bool Populate(CASClothingCategory controller)
        {
            if (controller == null || !IsPetSession())
            {
                return false;
            }
            try
            {
                BuildEaCatalog(controller);
            }
            catch (Exception e)
            {
                BetterCASTiming.Note("pet catalog error: " + e.GetType().Name + " " + e.Message);
                BetterCASLog.Error("BetterCASPetCatalog.Populate", e);
            }
            return true;
        }

        // The steps of EA's CASClothingCategory.PopulateGrid().
        private static void BuildEaCatalog(CASClothingCategory controller)
        {
            ItemGrid grid = ClothingTypesGridField != null ? ClothingTypesGridField.GetValue(controller) as ItemGrid : null;
            if (grid == null)
            {
                return;
            }

            // The look of the panel: never in the way of the catalog itself.
            try
            {
                HideBetterCASControls(controller);
                MoveToolbarUp(controller);
                FitGridToFrame(grid);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPetCatalog.BuildEaCatalog#layout", bcError);
            }
            grid.Clear();

            // EA: the Career outfit is not editable outside uniform editing.
            Text categoryText = CategoryTextField != null ? CategoryTextField.GetValue(controller) as Text : null;
            string careerCaption = Responder.Instance.LocalizationModel.LocalizeString("Ui/Caption/CAS/Clothing:" + CASClothingState.Career);
            if (categoryText != null && categoryText.Caption.Equals(careerCaption)
                && Responder.Instance.CASModel.OutfitIndex == 0)
            {
                RaiseFinishedPopulating();
                if (!CASController.Singleton.AccessCareer && !Responder.Instance.CASModel.IsEditingUniform)
                {
                    return;
                }
            }

            SetField(CurrentPresetField, controller, null);
            SetField(CurrentFocusedRowField, controller, null);
            SetField(TempFocusedRowField, controller, null);
            SetField(SelectedTypeField, controller, CASClothingRow.SelectedTypes.None);
            DisableButton(ShareButtonField, controller);
            DisableButton(TrashButtonField, controller);
            DisableButton(SaveButtonField, controller);
            Button sortButton = DisableButton(SortButtonField, controller);
            if (sortButton != null)
            {
                sortButton.Tag = false;
            }

            ArrayList parts = PartsListField != null ? PartsListField.GetValue(controller) as ArrayList : null;

            // Rows of 6 windows, 4 visible: the counts of BetterCAS's first row layout, which the
            // pet catalog was made with (EA's own class starts with 3 visible out of 5). The
            // package's row layout now has 9 windows and the Sims' catalog changes these counts:
            // they are set back here, whatever was opened before.
            try
            {
                if (RowGridWindowCountField != null && RowVisibleWindowsField != null)
                {
                    RowGridWindowCountField.SetValue(null, 6);
                    RowVisibleWindowsField.SetValue(null, 4);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPetCatalog.BuildEaCatalog", bcError);
            }

            // EA's scrollbar and arrows, not the BetterCAS pager.
            if (grid.VScrollbar != null)
            {
                grid.VScrollbar.Visible = true;
            }
            ShowGridButton(VScrollUpButtonField, grid);
            ShowGridButton(VScrollDownButtonField, grid);

            ShowDeveloperInfo(controller, parts, sortButton);

            grid.BeginPopulating(new ItemGridPopulateCallback(AddEaGridItem), parts, 3,
                ResourceKey.CreateUILayoutKey("CASClothingRow", 0U), controller);
        }

        // EA's CASClothingCategory.AddGridItem, done here step by step (the controller travels
        // as the context). It was called by reflection; in some games that call is refused
        // ("Unable to invoke an invalid target", seen with the Sims' catalog), and every row was
        // then left out: the pet catalog came out empty (seen in game). Public members, and the
        // private fields read once.
        private static bool AddEaGridItem(ItemGrid grid, object current, ResourceKey layoutKey, object context)
        {
            CASClothingCategory controller = context as CASClothingCategory;
            if (controller == null)
            {
                return false;
            }
            try
            {
                return AddRow(controller, grid, current, layoutKey);
            }
            catch (Exception bcError)
            {
                // Written down once; the row is left out instead of breaking the grid's populate.
                Exception inner = bcError.InnerException != null ? bcError.InnerException : bcError;
                BetterCASLog.Error("BetterCASPetCatalog.AddEaGridItem", inner);
                return false;
            }
        }

        private static bool AddRow(CASClothingCategory controller, ItemGrid grid, object current, ResourceKey layoutKey)
        {
            if (current == null)
            {
                // EA: the end of the populate.
                CatalogProductFilter filter = ContentTypeFilterField != null
                    ? ContentTypeFilterField.GetValue(controller) as CatalogProductFilter : null;
                if (filter != null)
                {
                    filter.UpdateFilterButtonState();
                }
                object selectedType = SelectedTypeField != null ? SelectedTypeField.GetValue(controller) : null;
                controller.UpdateButtons(selectedType is CASClothingRow.SelectedTypes
                    ? (CASClothingRow.SelectedTypes)selectedType : CASClothingRow.SelectedTypes.None);
                RaiseFinishedPopulating();
                return false;
            }

            List<object> storeItems = current as List<object>;
            if (!(current is CASPart) && storeItems == null)
            {
                return false;
            }
            Layout layout = UIManager.LoadLayout(layoutKey);
            CASClothingRow row = layout != null ? layout.GetWindowByExportID(1) as CASClothingRow : null;
            if (row == null)
            {
                return false;
            }
            if (current is CASPart)
            {
                object ep5 = IsEp5BaseField != null ? IsEp5BaseField.GetValue(controller) : null;
                row.UseEp5AsBaseContent = ep5 is bool && (bool)ep5;
                row.CASPart = (CASPart)current;
            }
            else
            {
                row.ObjectOfInterest = storeItems;
            }
            row.RowController = controller;
            ArrayList items = row.CreateGridItems(true);

            Button sortButton = SortButtonField != null ? SortButtonField.GetValue(controller) as Button : null;
            if (sortButton != null)
            {
                bool filterable = sortButton.Tag is bool && (bool)sortButton.Tag;
                sortButton.Tag = filterable || row.HasFilterableContent;
            }

            if (storeItems != null)
            {
                if (items != null && items.Count > 0)
                {
                    grid.AddItem(new ItemGridCellItem(row, null));
                }
                return true;   // EA counts the store row as added
            }
            if (items == null || items.Count <= 0)
            {
                return false;
            }
            grid.AddItem(new ItemGridCellItem(row, null));
            if (row.SelectedItem == -1)
            {
                return true;
            }

            // The row of what the pet wears becomes the selected one (EA: one accessory type
            // at a time, the one chosen last if it is still worn).
            CASPart part = (CASPart)current;
            if (controller.IsAccessoryType(part.BodyType) && AccessoriesSelectionField != null)
            {
                object chosen = AccessoriesSelectionField.GetValue(null);
                int selection = chosen is int ? (int)chosen : 0;
                if (controller.GetWornPart((BodyTypes)selection).Key != ResourceKey.kInvalidResourceKey
                    && (int)part.BodyType != selection)
                {
                    return true;
                }
                AccessoriesSelectionField.SetValue(null, (int)part.BodyType);
            }
            grid.SelectedItem = grid.Count - 1;
            SetField(SelectedTypeField, controller, row.SelectedType);
            SetField(CurrentPresetField, controller, row.Selection as CASPartPreset);
            return true;
        }

        // The icon bar at the bottom of the panel (trash, filter, share, Design button)
        // sits where the bottom of the Sims panel is. The pet panel is shorter: move the
        // whole bar up, once per panel.
        // Measured on screenshots (1080p): the bar sits at y = 710 untouched and the pet
        // frame ends at 548, so the bar goes up by 185 to end inside the frame.
        private const float ToolbarShiftUp = 185f;
        // The Design button sits at the right end of the Sims-size bar, outside the narrower
        // pet frame: bring it back inside.
        private const float DesignButtonShiftLeft = 92f;
        private const uint DesignButtonControlID = 0x05DBCF1AU;
        // The scroll bar of the grid sits at the right edge of the Sims-size grid (outside the
        // pet frame) and the grid shows 4 rows where the frame holds 3.
        private const float GridShrinkRight = 91f;
        private const float GridShrinkBottom = 135f;
        private const uint ToolbarAnchorControlID = 0x05DBB904U;   // a button of that bar
        // The title and the row of type icons are centered on the Sims-size panel: bring them
        // to the middle of the narrower pet frame.
        private const float HeaderShiftLeft = 40f;
        private const uint TitleControlID = 0x05DBCF01U;
        private const uint TypeIconsHolderControlID = 0x05DBCF10U;
        private static CASClothingCategory sShiftedController;

        private static void MoveToolbarUp(CASClothingCategory controller)
        {
            if (ReferenceEquals(sShiftedController, controller))
            {
                return;
            }
            WindowBase anchor = controller.GetChildByID(ToolbarAnchorControlID, true);
            WindowBase bar = anchor != null ? anchor.Parent : null;
            if (bar == null)
            {
                return;
            }
            Vector2 position = bar.Position;
            bar.Position = new Vector2(position.x, position.y - BCScale.S(ToolbarShiftUp));
            WindowBase design = controller.GetChildByID(DesignButtonControlID, true);
            if (design != null)
            {
                Vector2 designPosition = design.Position;
                design.Position = new Vector2(designPosition.x - BCScale.S(DesignButtonShiftLeft), designPosition.y);
            }
            WindowBase title = controller.GetChildByID(TitleControlID, true);
            WindowBase icons = controller.GetChildByID(TypeIconsHolderControlID, true);
            sShiftedWindows.Clear();
            ShiftLeftOnce(title, HeaderShiftLeft);
            ShiftLeftOnce(icons, HeaderShiftLeft);
            sShiftedController = controller;
        }

        // Once per grid: scroll bar inside the frame, 3 rows like the frame holds.
        private static ItemGrid sFittedGrid;

        private static void FitGridToFrame(ItemGrid grid)
        {
            if (grid == null || ReferenceEquals(sFittedGrid, grid))
            {
                return;
            }
            Rect area = grid.Area;
            grid.Area = new Rect(area.TopLeft.x, area.TopLeft.y,
                area.BottomRight.x - BCScale.S(GridShrinkRight), area.BottomRight.y - BCScale.S(GridShrinkBottom));
            grid.VisibleRows = 3U;
            sFittedGrid = grid;

            // The scroll bar and its arrows are siblings of the grid, not part of it:
            // bring them in with the grid's new right edge.
            ShiftLeftOnce(grid.VScrollbar, GridShrinkRight);
            ShiftLeftOnce(GridButton(VScrollUpButtonField, grid), GridShrinkRight);
            ShiftLeftOnce(GridButton(VScrollDownButtonField, grid), GridShrinkRight);
        }

        private static Button GridButton(FieldInfo field, ItemGrid grid)
        {
            return field != null ? field.GetValue(grid) as Button : null;
        }

        // Moves a window left, unless it already moved with a parent that was moved.
        private static readonly List<WindowBase> sShiftedWindows = new List<WindowBase>();

        private static void ShiftLeftOnce(WindowBase window, float amount)
        {
            if (window == null || window.Disposed)
            {
                return;
            }
            for (WindowBase walk = window; walk != null; walk = walk.Parent)
            {
                if (sShiftedWindows.Contains(walk))
                {
                    return;
                }
            }
            Vector2 position = window.Position;
            window.Position = new Vector2(position.x - BCScale.S(amount), position.y);
            sShiftedWindows.Add(window);
        }

        private static void ShowGridButton(FieldInfo field, ItemGrid grid)
        {
            Button button = field != null ? field.GetValue(grid) as Button : null;
            if (button != null)
            {
                button.Visible = true;
            }
        }

        private static void HideBetterCASControls(CASClothingCategory controller)
        {
            foreach (uint id in BetterCASControlIds)
            {
                WindowBase control = controller.GetChildByID(id, true);
                if (control != null)
                {
                    control.Visible = false;
                }
            }
            BetterCASOutfitCopy.AttachAccessories(null);   // hides the copy button
            BetterCASOutfitSlots.Attach(null);             // hides the outfits window
        }

        private static void RaiseFinishedPopulating()
        {
            CASClothingCategory.ClothingGridFinishedPopulateDelegate callback = FinishedPopulateEventField != null
                ? FinishedPopulateEventField.GetValue(null) as CASClothingCategory.ClothingGridFinishedPopulateDelegate : null;
            if (callback != null)
            {
                callback();
            }
        }

        private static void SetField(FieldInfo field, object target, object value)
        {
            if (field != null)
            {
                field.SetValue(target, value);
            }
        }

        private static Button DisableButton(FieldInfo field, object controller)
        {
            Button button = field != null ? field.GetValue(controller) as Button : null;
            if (button != null)
            {
                button.Enabled = false;
            }
            return button;
        }

        // Developer timing build only: what the pet catalog was given, in the tooltip
        // of the filter button.
        private static void ShowDeveloperInfo(CASClothingCategory controller, ArrayList parts, Button target)
        {
            if (!BetterCASTiming.Enabled)
            {
                return;
            }
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                object style = CurrentStyleCategoryField != null ? CurrentStyleCategoryField.GetValue(controller) : null;
                BetterCASTiming.Start();
                BetterCASTiming.Note("pet catalog (EA): species " + model.Species + ", type "
                    + CASClothingCategory.CurrentTypeCategory + ", style " + style + ", parts "
                    + (parts != null ? parts.Count.ToString() : "null")
                    + ", panel " + controller.Area.Width + "x" + controller.Area.Height);
                ItemGrid grid = ClothingTypesGridField != null ? ClothingTypesGridField.GetValue(controller) as ItemGrid : null;
                WindowBase anchor = controller.GetChildByID(ToolbarAnchorControlID, true);
                WindowBase bar = anchor != null ? anchor.Parent : null;
                BetterCASTiming.Note("pet layout: grid " + (grid != null
                        ? grid.Area.TopLeft.x + "," + grid.Area.TopLeft.y + " " + grid.Area.Width + "x" + grid.Area.Height
                            + " rows " + grid.VisibleRows + " cols " + grid.VisibleColumns
                        : "null")
                    + ", bar " + (bar != null ? bar.Position.x + "," + bar.Position.y : "null")
                    + ", controller at " + controller.Position.x + "," + controller.Position.y);
                BetterCASTiming.Show(target, "Create-a-Pet accessories");
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPetCatalog.ShowDeveloperInfo", bcError);
            }
        }
    }
}
