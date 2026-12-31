// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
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
     * Face sliders (Eyes, Nose, Mouth, Jaw, Head and ears).
     *
     * 1. Every slider works. EA's panel remembers a fixed number of sliders (25, all
     *    its tabs together). With custom sliders a panel can show more: the ones past
     *    that number are on screen, but EA did not remember them, so moving them does
     *    nothing. BetterCAS writes the missing ones in EA's own table (made longer when
     *    it is full). From there EA's code handles them like the others: drag, undo,
     *    presets.
     * 2. Wider range. A right-click on a face slider changes how far every face slider
     *    goes: x1 (EA), x2, x3, x4, then x1 again. A value that is already past the
     *    range (a Sim shaped with a wider range) keeps its place when the panel is
     *    built or the range changes: that slider gets the range it needs.
     *
     * EA's steps for a slider are not rewritten. Only the loop that lists a tab's
     * sliders (PopulateSliderGrid) is replaced, by the same loop: it still calls EA's
     * own, untouched methods for each slider. BetterCAS's additions run after it, and
     * an error in them never stops the panel. At x1, with 25 sliders or fewer, nothing
     * differs from EA except the tooltip.
     *
     * Create-a-Pet keeps EA's panels as they are. The eyebrow sliders are not built by
     * this loop and stay EA's.
     *
     * Kept in its own file. BetterCASSliderTools calls FillGrid again to fill the lists
     * anew (a change of order, a search) and EmptyTable / ForgetGrid when it empties
     * them; BetterCASSettings keeps Range. Turn it off with Enabled.
     */
    internal static class BetterCASSliders
    {
        // false: the face panels are built exactly as EA builds them.
        public static bool Enabled = true;

        // false: no tooltip on the sliders (the right-click still works).
        public static bool ShowTooltip = true;

        // How far the face sliders go: 1 is EA's range. A right-click on a slider changes it.
        public static int Range = 1;

        private const int WidestChoice = 4;     // right-click: x1, x2, x3, x4, x1...
        private const int WidestKept = 8;       // a value past the range keeps its place up to x8

        private const int UnitsPerAmount = 256; // EA: a slider value of 256 is a blend amount of 1.0
        private const uint RowSliderID = 4U;    // the slider in a "CASBodySlider" row
        private const uint MoreArrowID = 103729360U;

        private const string TooltipKey = "BetterCAS/Tooltip/Sliders:Range";
        private const string WiderMessageKey = "BetterCAS/Notification/Sliders:Wider";
        private const string UsualMessageKey = "BetterCAS/Notification/Sliders:Usual";

        // ---------------------------------------------------------------- EA members

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        // EA's own steps for one slider. BetterCAS does not replace them, so they can be
        // called this way (a replaced method cannot).
        private static readonly MethodInfo GetDataMethod = typeof(CASFacialBlendPanel).GetMethod("GetFacialBlendData",
            InstanceFlags, null, new Type[] { typeof(BlendUnit) }, null);
        private static readonly MethodInfo AddRowMethod = typeof(CASFacialBlendPanel).GetMethod("AddSliderGridItem",
            InstanceFlags, null, new Type[] { typeof(ItemGrid), typeof(ResourceKey), typeof(FacialBlendData) }, null);

        // EA's table of the sliders a panel remembers, and how many it holds.
        private static readonly FieldInfo TableField = typeof(CASFacialBlendPanel).GetField("mSliderData", InstanceFlags);
        private static readonly FieldInfo CountField = typeof(CASFacialBlendPanel).GetField("mNumSliders", InstanceFlags);

        // One line of that table: a slider and its data (EA's private type).
        private static Type sEntryType;
        private static FieldInfo sEntrySlider;
        private static FieldInfo sEntryData;

        // ---------------------------------------------------------------- state

        private sealed class Tracked
        {
            public Slider Control;
            public FacialBlendData Data;
            public ItemGrid Grid;      // the list the slider is in
        }

        // The face sliders on screen (for the range change).
        private static readonly List<Tracked> sTracked = new List<Tracked>();

        // ================================================================ EA replacement

        // EA CASFacialBlendPanel.PopulateSliderGrid: one row per slider of this region and
        // category, then the "more" arrow. Same steps; BetterCAS's additions come last.
        internal static bool FillGrid(CASFacialBlendPanel panel, ItemGrid grid, FacialBlendRegions region,
            FacialBlendCategories category)
        {
            int rowsBefore = grid.Count;
            int knownBefore = Enabled ? KnownCount(panel) : -1;

            // ---- EA's steps
            ResourceKey rowLayout = ResourceKey.CreateUILayoutKey("CASBodySlider", 0U);
            CASController cas = CASController.Singleton;
            List<BlendUnit> units = new List<BlendUnit>();
            bool searching = false;
            try
            {
                searching = BetterCASSliderSearch.SearchingIn(panel);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliders.FillGrid (search)", bcError);
            }
            if (searching)
            {
                // BetterCAS: a search of the sliders (BetterCASSliderSearch.cs): the sliders
                // of the whole face it finds, in every list of the panel. This method
                // replaces EA's: an error in the search gives the list its usual sliders.
                try
                {
                    units = BetterCASSliderSearch.Matches(cas.BlendUnits);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASSliders.FillGrid (search)", bcError);
                    units = new List<BlendUnit>();
                    searching = false;
                }
            }
            if (!searching)
            {
                foreach (BlendUnit unit in cas.BlendUnits)
                {
                    if (unit.Region == region && unit.Category == category)
                    {
                        units.Add(unit);
                    }
                }
            }
            // BetterCAS: the order the player chose (BetterCASSliderTools.cs). EA's order
            // when nothing was chosen, and whenever that step fails.
            try
            {
                units = BetterCASSliderTools.Ordered(units);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliders.FillGrid (order)", bcError);
            }
            if (GetDataMethod != null && AddRowMethod != null)
            {
                object[] unitArgument = new object[1];
                object[] rowArguments = new object[3];
                rowArguments[0] = grid;
                rowArguments[1] = rowLayout;
                foreach (BlendUnit unit in units)
                {
                    unitArgument[0] = unit;
                    rowArguments[2] = BetterCASCall.Invoke(GetDataMethod, panel, unitArgument);
                    if (rowArguments[2] == null)
                    {
                        break;   // EA's step refused (BetterCASCall): no row can be made
                    }
                    BetterCASCall.Invoke(AddRowMethod, panel, rowArguments);
                }
            }
            else
            {
                BetterCASLog.Error("BetterCASSliders.FillGrid", new Exception("EA's slider methods were not found."));
            }

            grid.ForceCellTooltips = CASController.Singleton.DebugTooltips;
            if ((long)grid.Count > (long)grid.VisibleRows)
            {
                Window more = grid.GetChildByID(MoreArrowID, false) as Window;
                if (more != null)
                {
                    more.Visible = true;
                }
            }
            if (grid.Count == 0)
            {
                grid.Clear();
            }

            // ---- BetterCAS's additions
            if (Enabled && knownBefore >= 0)
            {
                try
                {
                    Adopt(panel, grid, rowsBefore, knownBefore);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASSliders.Adopt", bcError);
                }
            }
            // The player's names for the sliders, and the rename click.
            try
            {
                BetterCASSliderTools.Dress(panel, grid, rowsBefore, region, category);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliders.FillGrid (names)", bcError);
            }
            return true;
        }

        // ================================================================ additions

        // The rows EA has just added to this grid: the sliders EA had no room to remember
        // are written in its table, and every slider gets the range and the right-click.
        private static void Adopt(CASFacialBlendPanel panel, ItemGrid grid, int rowsBefore, int knownBefore)
        {
            if (BetterCASPetCatalog.IsPetSession())
            {
                return;   // Create-a-Pet keeps EA's panels
            }
            List<ItemGridCellItem> rows = grid.Items;
            int added = rows.Count - rowsBefore;
            if (added <= 0)
            {
                return;
            }

            // EA remembers the rows in the order it adds them, until its table is full:
            // the ones it did not remember are the last ones.
            int knownAfter = KnownCount(panel);
            int missing = knownBefore + added - knownAfter;
            if (missing < 0)
            {
                missing = 0;
            }
            if (missing > added)
            {
                missing = added;
            }
            int firstMissing = rows.Count - missing;

            ForgetDisposed();
            for (int i = rowsBefore; i < rows.Count; i++)
            {
                ItemGridCellItem row = rows[i];
                Slider slider = row.mWin != null ? row.mWin.GetChildByID(RowSliderID, true) as Slider : null;
                FacialBlendData data = row.mTag as FacialBlendData;
                if (slider == null || data == null)
                {
                    continue;
                }
                if (i >= firstMissing)
                {
                    Remember(panel, slider, data, knownAfter);
                }
                Track(slider, data, grid);
            }
        }

        private static int KnownCount(CASFacialBlendPanel panel)
        {
            try
            {
                return CountField != null ? (int)CountField.GetValue(panel) : -1;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliders.KnownCount", bcError);
                return -1;
            }
        }

        // Writes a slider EA did not remember in EA's table, after EA's own lines. EA's
        // handlers are already on the slider: they only could not find it in the table.
        private static void Remember(CASFacialBlendPanel panel, Slider slider, FacialBlendData data, int firstSlot)
        {
            Array table = TableField != null ? TableField.GetValue(panel) as Array : null;
            if (table == null || !EntryFields(table))
            {
                return;
            }
            int slot = firstSlot < 0 ? 0 : firstSlot;
            while (slot < table.Length && sEntrySlider.GetValue(table.GetValue(slot)) != null)
            {
                slot++;
            }
            if (slot >= table.Length)
            {
                Array longer = Array.CreateInstance(sEntryType, Math.Max(table.Length * 2, slot + 16));
                Array.Copy(table, longer, table.Length);
                TableField.SetValue(panel, longer);
                table = longer;
            }
            object entry = table.GetValue(slot);
            sEntrySlider.SetValue(entry, slider);
            sEntryData.SetValue(entry, data);
            table.SetValue(entry, slot);
        }

        // After EA's ClearSliderGrid (BetterCASSliderTools.Rebuild): EA's table of sliders
        // emptied. EA's own step for it (Array.Initialize) does nothing on a table of
        // structs, so the lines of the rows just removed stayed: EA kept writing values to
        // those sliders at each undo, preset or face change (UpdateSlidersFromData goes
        // through the whole table), and Remember, which writes after the lines in use,
        // made the table longer at each change of order and each search.
        internal static void EmptyTable(CASFacialBlendPanel panel)
        {
            try
            {
                Array table = TableField != null && panel != null ? TableField.GetValue(panel) as Array : null;
                if (table != null)
                {
                    Array.Clear(table, 0, table.Length);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliders.EmptyTable", bcError);
            }
        }

        private static bool EntryFields(Array table)
        {
            if (sEntryType == null)
            {
                Type entry = table.GetType().GetElementType();
                if (entry == null)
                {
                    return false;
                }
                sEntrySlider = entry.GetField("mSlider", InstanceFlags);
                sEntryData = entry.GetField("mData", InstanceFlags);
                if (sEntrySlider == null || sEntryData == null)
                {
                    return false;
                }
                sEntryType = entry;
            }
            return true;
        }

        // ================================================================ range

        private static void Track(Slider slider, FacialBlendData data, ItemGrid grid)
        {
            for (int i = 0; i < sTracked.Count; i++)
            {
                if (ReferenceEquals(sTracked[i].Control, slider))
                {
                    return;
                }
            }
            Tracked tracked = new Tracked();
            tracked.Control = slider;
            tracked.Data = data;
            tracked.Grid = grid;
            sTracked.Add(tracked);

            slider.MouseUp += OnSliderMouseUp;
            Shape(slider, data);
        }

        private static void ForgetDisposed()
        {
            for (int i = sTracked.Count - 1; i >= 0; i--)
            {
                Slider slider = sTracked[i].Control;
                if (slider == null || slider.Disposed)
                {
                    sTracked.RemoveAt(i);
                }
            }
        }

        // The sliders of a list that was just emptied (BetterCASSliderTools.Rebuild). The
        // rows a list loses are not marked Disposed by the game: without this, each change
        // of order and each search added its rows to sTracked for good.
        internal static void ForgetGrid(ItemGrid grid)
        {
            if (grid == null)
            {
                return;
            }
            for (int i = sTracked.Count - 1; i >= 0; i--)
            {
                if (sTracked[i].Grid != null && sTracked[i].Grid == grid)
                {
                    sTracked.RemoveAt(i);
                }
            }
        }

        // Create-a-Sim is closing (BetterCASSliderTools.Release): its sliders go with it.
        internal static void Release()
        {
            sTracked.Clear();
        }

        // Gives a slider its range. Nothing is written when the range is already right,
        // which is always the case at x1 for a value inside EA's range.
        private static void Shape(Slider slider, FacialBlendData data)
        {
            float amount = data.Value;
            int most = UnitsPerAmount * ReachFor(amount);
            int least = data.mBidirectional ? -most : 0;
            if (slider.MaxValue != most || slider.MinValue != least)
            {
                slider.MaxValue = most;
                slider.MinValue = least;
                int value = (int)Math.Round((double)(amount * UnitsPerAmount));
                if (slider.Value != value)
                {
                    slider.Value = value;
                }
            }
            if (ShowTooltip)
            {
                string tooltip = BetterCASText.Format(TooltipKey,
                    "BetterCAS: right-click to make the face sliders go further (x[0] now).", Range);
                string renameHint = BetterCASSliderTools.RenameHint;
                if (!string.IsNullOrEmpty(renameHint))
                {
                    tooltip += "\n" + renameHint;
                }
                slider.TooltipText = tooltip;
            }
        }

        // How many times EA's range a slider gets: the chosen range, or more when its
        // value is already further than that.
        private static int ReachFor(float amount)
        {
            int reach = Range < 1 ? 1 : Range;
            float size = Math.Abs(amount);
            if (size > reach)
            {
                int needed = (int)Math.Ceiling((double)size - 0.01);
                if (needed > reach)
                {
                    reach = needed;
                }
            }
            return reach > WidestKept ? WidestKept : reach;
        }

        // A right-click on a face slider: the next range, for every face slider on screen.
        private static void OnSliderMouseUp(WindowBase sender, UIMouseEventArgs args)
        {
            try
            {
                if (!Enabled || args == null || args.MouseKey != MouseKeys.kMouseRight)
                {
                    return;
                }
                // Ctrl + right-click renames the slider (BetterCASSliderTools.cs).
                if ((args.Modifiers & Modifiers.kModifierMaskControl) != Modifiers.kModifierMaskNone)
                {
                    return;
                }
                Range = Range >= WidestChoice ? 1 : Range + 1;
                BetterCASSettings.Store();   // kept for the next game

                ForgetDisposed();
                for (int i = 0; i < sTracked.Count; i++)
                {
                    Shape(sTracked[i].Control, sTracked[i].Data);
                }
                BetterCASSliderTools.RefreshValues(false);   // the values in the new reach

                string message = Range <= 1
                    ? BetterCASText.Get(UsualMessageKey, "BetterCAS: the face sliders are back to their usual range.")
                    : BetterCASText.Format(WiderMessageKey, "BetterCAS: the face sliders now go [0] times as far.", Range);
                StyledNotification.Show(new StyledNotification.Format(message,
                    StyledNotification.NotificationStyle.kGameMessagePositive));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliders.OnSliderMouseUp", bcError);
            }
        }
    }

    /*
     * Only this method: any other method in this class with the name and parameters of
     * an EA CASFacialBlendPanel method would replace it too.
     */
    [TypePatch(typeof(CASFacialBlendPanel))]
    public class CASFacialBlendPanelSlidersPatch
    {
        // Replaces EA CASFacialBlendPanel.PopulateSliderGrid.
        private bool PopulateSliderGrid(ItemGrid grid, FacialBlendRegions regionFilter, FacialBlendCategories categoryFilter)
        {
            return BetterCASSliders.FillGrid((CASFacialBlendPanel)(object)this, grid, regionFilter, categoryFilter);
        }
    }
}
