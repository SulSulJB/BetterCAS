// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.SimIFace.CustomContent;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Face sliders: their order and their names (Head and ears, Eyes, Nose, Mouth - the
     * sliders of custom "body" sliders are listed in these panels too).
     *
     * 1. Order. A button next to the X, in the sliders view, changes the order of every
     *    list of sliders: the game's order, A to Z, custom content first. The choice is
     *    saved with the game.
     * 2. Names. Ctrl + right-click on a slider (or a right-click on its name) asks for a
     *    new name. The name is kept for that slider, saved with the game; "-" gives the
     *    slider its own name back. Only the text on screen changes: the slider file is
     *    never touched.
     *
     * How it fits in:
     *   - BetterCASSliders.FillGrid (the loop that lists a tab's sliders) asks Ordered()
     *     for the order, then calls Dress() once EA has made the rows.
     *   - A change of order empties the lists of the panel with EA's own ClearSliderGrid
     *     (BetterCASSliders.EmptyTable then empties EA's table of sliders, which EA's step
     *     leaves full) and fills them again with the same loop, with each part EA filled
     *     them with, in EA's order (EA fills a Misc list twice: its Basic sliders, then its
     *     Global ones). Nothing of the Sim changes: EA reads each slider's value again.
     *   - BetterCASFacePanels.ApplyGeometry calls Place(): the button is shown with the
     *     sliders view and stays next to the X.
     *   - The button comes from a small layout of its own ("BetterCASSliderTools"). A
     *     package without it: no button, the sliders keep the saved order.
     *
     * A custom slider is told from the game's by the file its BlendUnit comes from
     * (UIUtils.GetCustomContentType, as for the other custom content of the CAS).
     *
     * Create-a-Pet keeps EA's panels. What is known of the panels goes when Create-a-Sim
     * closes (Release). Turn everything off with Enabled.
     */
    internal static class BetterCASSliderTools
    {
        // false: EA's order, EA's names, no button.
        public static bool Enabled = true;

        // The value of each face slider next to its name, as NRaas MasterController shows it
        // (the game's own number: -256 to 256, further when the sliders go further). A switch
        // of CAS options, on by default; it follows the player (BetterCASSettings).
        private static bool sShowValues = true;

        internal static bool ShowValues
        {
            get { return sShowValues; }
        }

        internal static void ToggleValues()
        {
            sShowValues = !sShowValues;
            RefreshValues(true);
        }

        internal const int OrderGame = 0;
        internal const int OrderAZ = 1;
        internal const int OrderCustom = 2;

        [PersistableStatic]
        private static int sOrder = OrderGame;

        // Slider (its text key in the game) -> the player's name for it.
        [PersistableStatic]
        private static Dictionary<ulong, string> sNames = new Dictionary<ulong, string>();

        private const uint LayoutType = 0x025C95B6U;
        private const uint OrderButtonId = 0x0BCA3A01U;
        private const uint DoneButtonId = 0x05DB9C00U;   // EA: the X of the Face panel
        private const uint RowLabelId = 2U;              // EA "CASBodySlider" row: the name
        private const uint RowSliderId = 4U;             // and the slider
        private const float ButtonGapDesign = 4f;

        private const string OrderTooltipKey = "BetterCAS/Tooltip/Sliders:Order";
        private const string OrderGameKey = "BetterCAS/Sliders:OrderGame";
        private const string OrderAZKey = "BetterCAS/Sliders:OrderAZ";
        private const string OrderCustomKey = "BetterCAS/Sliders:OrderCustom";
        private const string RenameTooltipKey = "BetterCAS/Tooltip/Sliders:NameHint";
        private const string HelpTooltipKey = "BetterCAS/Tooltip/Sliders:Help";
        private const string RenamePromptKey = "BetterCAS/Sliders:RenamePrompt";
        private const string OwnNameMark = "-";

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo UnitKeyField = typeof(BlendUnit).GetField("mKey", InstanceFlags);
        // EA's own reset of a list of sliders (not replaced by BetterCAS: it can be called).
        private static readonly MethodInfo ClearGridMethod = typeof(CASFacialBlendPanel).GetMethod("ClearSliderGrid",
            InstanceFlags, null, new Type[] { typeof(ItemGrid) }, null);

        // ---------------------------------------------------------------- state (not saved)

        private sealed class Entry
        {
            public BlendUnit Unit;
            public int Place;
            public string Name;
            public bool Custom;
        }

        // One part of the face EA listed in a list (a region and a category of sliders).
        private sealed class Part
        {
            public FacialBlendRegions Region;
            public FacialBlendCategories Category;
        }

        // One list of sliders of a panel, and the parts EA asked for in it, in EA's order:
        // EA's Init fills the Misc list of a panel twice (its Basic sliders, then its Global
        // ones). Keeping only the last one, the Misc list lost its Basic sliders at each
        // change of order, rename in A to Z, and start or end of a search (found in an audit).
        private sealed class Fill
        {
            public CASFacialBlendPanel Panel;
            public ItemGrid Grid;
            public readonly List<Part> Parts = new List<Part>();

            public void Add(FacialBlendRegions region, FacialBlendCategories category)
            {
                foreach (Part known in Parts)
                {
                    if (known.Region == region && known.Category == category)
                    {
                        return;   // filled again by Rebuild: already known
                    }
                }
                Part part = new Part();
                part.Region = region;
                part.Category = category;
                Parts.Add(part);
            }
        }

        // One slider on screen.
        private sealed class Row
        {
            public CASFacialBlendPanel Panel;
            public ItemGrid Grid;              // the list the row is in
            public Slider Control;
            public Text Label;
            public ulong Key;
            public int Shown = int.MinValue;   // the value written after the name (MinValue: none)
        }

        // The order button of one panel.
        private sealed class Tools
        {
            public WindowBase Root;      // the panel
            public WindowBase Holder;    // the small window of the layout
            public Button Order;
        }

        private static readonly List<Fill> sFills = new List<Fill>();
        private static readonly List<Row> sRows = new List<Row>();
        private static readonly List<Tools> sTools = new List<Tools>();
        private static bool sNoLayout;

        private static Dictionary<ulong, string> Names
        {
            get
            {
                if (sNames == null)
                {
                    sNames = new Dictionary<ulong, string>();
                }
                return sNames;
            }
        }

        private static bool Active
        {
            get { return Enabled && !BetterCASPetCatalog.IsPetSession(); }
        }

        // The hint added to the tooltip of every face slider, and shown on its name.
        // (Ctrl + right-click on the slider itself still renames, as before.)
        internal static string RenameHint
        {
            get
            {
                return Active
                    ? BetterCASText.Get(RenameTooltipKey, "Right-click the name: rename this slider.")
                    : null;
            }
        }

        // ================================================================ order

        // The sliders of one tab (already in EA's order), in the order the player chose.
        // Gives back the SAME list when EA's order is kept.
        internal static List<BlendUnit> Ordered(List<BlendUnit> units)
        {
            if (!Active || units == null || units.Count < 2)
            {
                return units;
            }
            int order = sOrder;
            if (order != OrderAZ && order != OrderCustom)
            {
                return units;
            }

            List<Entry> entries = new List<Entry>(units.Count);
            for (int i = 0; i < units.Count; i++)
            {
                Entry entry = new Entry();
                entry.Unit = units[i];
                entry.Place = i;
                if (order == OrderAZ)
                {
                    entry.Name = NameOf(units[i].LocalizationKey);
                }
                else
                {
                    entry.Custom = IsCustom(units[i]);
                }
                entries.Add(entry);
            }
            if (order == OrderAZ)
            {
                entries.Sort(CompareNames);
            }
            else
            {
                entries.Sort(CompareCustom);
            }

            List<BlendUnit> result = new List<BlendUnit>(entries.Count);
            foreach (Entry entry in entries)
            {
                result.Add(entry.Unit);
            }
            return result;
        }

        // Same name (or same group): EA's order decides, so the result never depends on
        // how the sort moves equal lines.
        private static int CompareNames(Entry a, Entry b)
        {
            int byName = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            return byName != 0 ? byName : a.Place.CompareTo(b.Place);
        }

        private static int CompareCustom(Entry a, Entry b)
        {
            if (a.Custom != b.Custom)
            {
                return a.Custom ? -1 : 1;
            }
            return a.Place.CompareTo(b.Place);
        }

        private static bool IsCustom(BlendUnit unit)
        {
            try
            {
                if (unit == null || (object)UnitKeyField == null)
                {
                    return false;
                }
                ResourceKey key = (ResourceKey)UnitKeyField.GetValue(unit);
                ResourceKeyContentCategory kind = UIUtils.GetCustomContentType(key)
                    & ResourceKeyContentCategory.kResourceKeyContentCategoryMask;
                return kind == ResourceKeyContentCategory.kUserCreated
                    || kind == ResourceKeyContentCategory.kLocalUserCreated;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderTools.IsCustom", bcError);
                return false;
            }
        }

        // ================================================================ names

        // The name shown for a slider (the slider search looks in it).
        internal static string ShownName(ulong key)
        {
            return NameOf(key);
        }

        // The name shown for a slider: the player's, else the game's.
        private static string NameOf(ulong key)
        {
            string name;
            if (Names.TryGetValue(key, out name) && !string.IsNullOrEmpty(name))
            {
                return name;
            }
            return OwnName(key);
        }

        private static string OwnName(ulong key)
        {
            try
            {
                string name = StringTable.GetLocalizedString(key);
                return name != null ? name : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        // ================================================================ rows

        // EA has just added rows to this list (the rows from rowsBefore on): they get the
        // player's names and the rename click, and the list and the part it was filled
        // with are remembered for a change of order.
        internal static void Dress(CASFacialBlendPanel panel, ItemGrid grid, int rowsBefore,
            FacialBlendRegions region, FacialBlendCategories category)
        {
            if (!Active || panel == null || grid == null)
            {
                return;
            }
            Forget();

            Fill fill = null;
            foreach (Fill known in sFills)
            {
                if (known.Grid == grid)
                {
                    fill = known;
                    break;
                }
            }
            if (fill == null)
            {
                fill = new Fill();
                sFills.Add(fill);
            }
            fill.Panel = panel;
            fill.Grid = grid;
            fill.Add(region, category);

            List<ItemGridCellItem> rows = grid.Items;
            for (int i = rowsBefore < 0 ? 0 : rowsBefore; i < rows.Count; i++)
            {
                ItemGridCellItem cell = rows[i];
                FacialBlendData data = cell.mTag as FacialBlendData;
                if (cell.mWin == null || data == null)
                {
                    continue;
                }
                Row row = new Row();
                row.Panel = panel;
                row.Grid = grid;
                row.Control = cell.mWin.GetChildByID(RowSliderId, true) as Slider;
                row.Label = cell.mWin.GetChildByID(RowLabelId, true) as Text;
                row.Key = data.mLocalizationKey;
                sRows.Add(row);

                if (row.Control != null)
                {
                    row.Control.MouseUp += OnSliderMouseUp;
                    row.Control.SliderValueChange += OnSliderValueChange;
                }
                // The player's name, its value and, for a search, its part of the face: written
                // even when the values are not shown (the part was missing then).
                ShowValue(row, true);
                if (row.Label != null)
                {
                    // EA's name text lets the mouse through (the click never reached it):
                    // it takes the mouse, so a right-click on the name asks for a new
                    // name without moving the slider.
                    TakeMouse(row.Label);
                    row.Label.MouseUp += OnLabelMouseUp;
                    string hint = RenameHint;
                    if (hint != null && string.IsNullOrEmpty(row.Label.TooltipText))
                    {
                        row.Label.TooltipText = hint;
                    }
                }
            }
        }

        // ================================================================ values

        // The name of a row, then its value when the values are shown.
        private static void ShowValue(Row row, bool force)
        {
            try
            {
                if (row.Label == null || row.Label.Disposed)
                {
                    return;
                }
                if (!sShowValues || row.Control == null || row.Control.Disposed)
                {
                    if (row.Shown != int.MinValue || force)
                    {
                        row.Shown = int.MinValue;
                        row.Label.Caption = NameOf(row.Key) + PartAfter(row);
                    }
                    return;
                }
                int value = row.Control.Value;
                if (value == row.Shown && !force)
                {
                    return;
                }
                row.Shown = value;
                row.Label.Caption = NameOf(row.Key) + " : " + value + PartAfter(row);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderTools.ShowValue", bcError);
            }
        }

        // A slider found by a search: the part of the face it is in, after its name.
        private static string PartAfter(Row row)
        {
            string part = BetterCASSliderSearch.TagFor(row.Panel, row.Key);
            return string.IsNullOrEmpty(part) ? string.Empty : " \u00B7 " + part;
        }

        private static void OnSliderValueChange(WindowBase sender, UIValueChangedEventArgs args)
        {
            if (!sShowValues || sender == null)
            {
                return;
            }
            // By window (==), not by C# object: the game can hand a window's events with
            // another C# object for the same window.
            foreach (Row row in sRows)
            {
                if (row.Control != null && (WindowBase)row.Control == sender)
                {
                    ShowValue(row, false);
                    return;
                }
            }
        }

        // The values of the rows on screen, for what moved the sliders without a value
        // change of the slider (undo, redo, a preset, the reach changed): from the face
        // panels' watch, a few times a second. Only the rows whose value changed are written.
        internal static void RefreshValues(bool force)
        {
            if (!Active)
            {
                return;
            }
            try
            {
                for (int i = sRows.Count - 1; i >= 0; i--)
                {
                    Row row = sRows[i];
                    if (row.Control != null && !row.Control.Disposed && !row.Control.Visible && !force)
                    {
                        continue;
                    }
                    ShowValue(row, force);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderTools.RefreshValues", bcError);
            }
        }

        // The rows of a list that was just emptied: the game does not mark them Disposed,
        // so without this each change of order and each search added its rows for good.
        private static void ForgetRows(ItemGrid grid)
        {
            for (int i = sRows.Count - 1; i >= 0; i--)
            {
                if (sRows[i].Grid != null && sRows[i].Grid == grid)
                {
                    sRows.RemoveAt(i);
                }
            }
        }

        // Create-a-Sim is closing (to call from BetterCASMemory.Release): its panels, lists
        // and rows go with it (the game does not mark them Disposed), and the slider search
        // ends.
        internal static void Release()
        {
            try
            {
                sRows.Clear();
                sFills.Clear();
                sTools.Clear();
                BetterCASSliders.Release();
                BetterCASSliderSearch.Release();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderTools.Release", bcError);
            }
        }

        // Rows, lists and buttons whose windows are gone.
        private static void Forget()
        {
            for (int i = sRows.Count - 1; i >= 0; i--)
            {
                Row row = sRows[i];
                if ((row.Control == null || row.Control.Disposed) && (row.Label == null || row.Label.Disposed))
                {
                    sRows.RemoveAt(i);
                }
            }
            for (int i = sFills.Count - 1; i >= 0; i--)
            {
                if (sFills[i].Grid == null || sFills[i].Grid.Disposed)
                {
                    sFills.RemoveAt(i);
                }
            }
            for (int i = sTools.Count - 1; i >= 0; i--)
            {
                if (sTools[i].Root == null || sTools[i].Root.Disposed)
                {
                    sTools.RemoveAt(i);
                }
            }
        }

        // ================================================================ rename

        // Ctrl + right-click on a slider (a plain right-click changes the range, see
        // BetterCASSliders).
        private static void OnSliderMouseUp(WindowBase sender, UIMouseEventArgs args)
        {
            try
            {
                if (!Active || args == null || args.MouseKey != MouseKeys.kMouseRight
                    || (args.Modifiers & Modifiers.kModifierMaskControl) == Modifiers.kModifierMaskNone)
                {
                    return;
                }
                AskName(sender);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderTools.OnSliderMouseUp", bcError);
            }
        }

        // The window takes the mouse (IgnoreMouse off). The property is not exposed by
        // every UI.dll version: set by reflection.
        private static void TakeMouse(WindowBase window)
        {
            try
            {
                PropertyInfo property = window != null ? window.GetType().GetProperty("IgnoreMouse", InstanceFlags) : null;
                if ((object)property != null && property.CanWrite && property.PropertyType == typeof(bool))
                {
                    property.SetValue(window, false, null);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderTools.TakeMouse", bcError);
            }
        }

        // A right-click on the name of a slider (with or without Ctrl).
        private static void OnLabelMouseUp(WindowBase sender, UIMouseEventArgs args)
        {
            try
            {
                if (!Active || args == null || args.MouseKey != MouseKeys.kMouseRight)
                {
                    return;
                }
                AskName(sender);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderTools.OnLabelMouseUp", bcError);
            }
        }

        private static void AskName(WindowBase sender)
        {
            if (sender == null)
            {
                return;
            }
            foreach (Row row in sRows)
            {
                if ((row.Control != null && (WindowBase)row.Control == sender)
                    || (row.Label != null && (WindowBase)row.Label == sender))
                {
                    ulong key = row.Key;
                    // Never inside the click: the question is a window of its own that
                    // waits for the answer (EA asks its own questions from a task too).
                    Simulator.AddObject(new OneShotFunctionTask(delegate
                    {
                        RenameTask(key);
                    }));
                    return;
                }
            }
        }

        private static void RenameTask(ulong key)
        {
            try
            {
                string own = OwnName(key);
                string current = NameOf(key);
                string prompt = BetterCASText.Format(RenamePromptKey,
                    "New name for this slider. Its own name: [0]. Type - to give it back.", own);
                string answer = StringInputDialog.Show("BetterCAS", prompt, current);
                if (answer == null)
                {
                    return;
                }
                answer = answer.Trim();
                if (answer.Length == 0 || answer == current)
                {
                    return;   // closed, or nothing changed
                }
                if (answer == OwnNameMark || answer == own)
                {
                    Names.Remove(key);
                }
                else
                {
                    Names[key] = answer;
                }

                // Every row of that slider on screen; with A to Z, its place changes too.
                CASFacialBlendPanel panel = null;
                Forget();
                foreach (Row row in sRows)
                {
                    if (row.Key == key)
                    {
                        ShowValue(row, true);   // the new name, and its value after it
                    }
                }
                if (sOrder == OrderAZ)
                {
                    foreach (Fill fill in sFills)
                    {
                        if (fill.Panel != null && !fill.Panel.Disposed && fill.Panel.Visible)
                        {
                            panel = fill.Panel;
                            break;
                        }
                    }
                    if (panel != null)
                    {
                        Rebuild(panel);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderTools.RenameTask", bcError);
            }
        }

        // ================================================================ rebuild

        // For the slider search: the lists of this panel, filled again.
        internal static void RebuildPanel(CASFacialBlendPanel panel)
        {
            if (panel != null && !((WindowBase)panel).Disposed)
            {
                Rebuild(panel);
            }
        }

        // The lists of sliders of this panel are emptied and filled again, in the order
        // chosen now.
        private static void Rebuild(CASFacialBlendPanel panel)
        {
            try
            {
                Forget();
                List<Fill> fills = new List<Fill>();
                foreach (Fill fill in sFills)
                {
                    if (fill.Panel != null && (WindowBase)fill.Panel == (WindowBase)panel)
                    {
                        fills.Add(fill);
                    }
                }
                if (fills.Count == 0 || (object)ClearGridMethod == null)
                {
                    return;
                }

                // EA's reset: empties the list it is given and sets EA's count of sliders back
                // to 0; its table of sliders is emptied after it (EA's step leaves it full).
                // Each list is emptied once.
                BetterCASCall.Invoke(ClearGridMethod, panel, new object[] { fills[0].Grid });
                BetterCASSliders.EmptyTable(panel);
                for (int i = 1; i < fills.Count; i++)
                {
                    fills[i].Grid.Clear();
                }
                foreach (Fill fill in fills)
                {
                    ForgetRows(fill.Grid);
                    BetterCASSliders.ForgetGrid(fill.Grid);
                }
                // Each part EA filled a list with, in EA's order (EA's table of sliders is
                // filled in the same order as at the panel's opening). A search lists the
                // same sliders whatever the part: each list once.
                bool searching = BetterCASSliderSearch.SearchingIn(panel);
                foreach (Fill fill in fills)
                {
                    int parts = searching && fill.Parts.Count > 1 ? 1 : fill.Parts.Count;
                    for (int p = 0; p < parts; p++)
                    {
                        BetterCASSliders.FillGrid(panel, fill.Grid, fill.Parts[p].Region, fill.Parts[p].Category);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderTools.Rebuild", bcError);
            }
        }

        // ================================================================ the order button

        // Called by BetterCASFacePanels each time it places the panel's windows.
        // root: the face panel; slidersShown: its sliders view is on screen; host: EA's Face
        // panel behind (it holds the X).
        internal static void Place(WindowBase root, bool slidersShown, WindowBase host)
        {
            try
            {
                if (root == null || root.Disposed)
                {
                    return;
                }
                Tools tools = ToolsOf(root, slidersShown && Active);
                if (tools == null || tools.Holder == null || tools.Holder.Disposed)
                {
                    return;
                }
                bool show = slidersShown && Active;
                if (tools.Holder.Visible != show)
                {
                    tools.Holder.Visible = show;
                }
                if (!show)
                {
                    return;
                }
                WindowBase done = host != null && !host.Disposed ? host.GetChildByID(DoneButtonId, true) : null;
                if (done == null || done.Disposed)
                {
                    return;
                }
                Vector2 doneCorner = done.WindowToScreen(new Vector2(0f, 0f));
                Vector2 wanted = new Vector2(
                    (float)Math.Round(doneCorner.x - tools.Holder.Area.Width - BCScale.S(ButtonGapDesign)),
                    (float)Math.Round(doneCorner.y + (done.Area.Height - tools.Holder.Area.Height) * 0.5f));
                Vector2 now = tools.Holder.WindowToScreen(new Vector2(0f, 0f));
                if (Math.Abs(now.x - wanted.x) > 0.5f || Math.Abs(now.y - wanted.y) > 0.5f)
                {
                    Vector2 position = tools.Holder.Position;
                    tools.Holder.Position = new Vector2(position.x + wanted.x - now.x, position.y + wanted.y - now.y);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderTools.Place", bcError);
            }
        }

        // The button of this panel; made the first time it has to be shown.
        private static Tools ToolsOf(WindowBase root, bool make)
        {
            foreach (Tools known in sTools)
            {
                if (known.Root == root)
                {
                    return known;
                }
            }
            if (!make || sNoLayout)
            {
                return null;
            }
            Forget();

            Layout layout = UIManager.LoadLayout(new ResourceKey(LayoutId, LayoutType, 0U));
            WindowBase holder = layout != null ? layout.GetWindowByExportID(1) : null;
            if (holder == null)
            {
                sNoLayout = true;   // an older package: no button
                BetterCASLog.Note("BetterCASSliderTools.ToolsOf",
                    "The layout BetterCASSliderTools is not in the package: no button for the order of the sliders.");
                return null;
            }
            root.AddChild(holder);
            holder.MoveToFront();

            Tools tools = new Tools();
            tools.Root = root;
            tools.Holder = holder;
            BetterCASThemeText.Apply(holder);
            tools.Order = holder.GetChildByID(OrderButtonId, true) as Button;
            if (tools.Order != null)
            {
                tools.Order.Click += OnOrderClick;
                tools.Order.TooltipText = OrderTooltip();
            }
            sTools.Add(tools);
            return tools;
        }

        // fnv64("BetterCASSliderTools"), worked out once (the game's own hash).
        private static ulong sLayoutId;
        private static ulong LayoutId
        {
            get
            {
                if (sLayoutId == 0UL)
                {
                    sLayoutId = ResourceUtils.HashString64("BetterCASSliderTools");
                }
                return sLayoutId;
            }
        }

        private static string OrderTooltip()
        {
            string name;
            if (sOrder == OrderAZ)
            {
                name = BetterCASText.Get(OrderAZKey, "A to Z");
            }
            else if (sOrder == OrderCustom)
            {
                name = BetterCASText.Get(OrderCustomKey, "custom content first");
            }
            else
            {
                name = BetterCASText.Get(OrderGameKey, "the game's order");
            }
            // The button is the one visible thing of the sliders view that is BetterCAS':
            // its tooltip also says what a right-click does on a slider and on its name.
            return BetterCASText.Format(OrderTooltipKey, "BetterCAS - Slider order: [0]. Click to change.", name)
                + "\n\n" + BetterCASText.Get(HelpTooltipKey,
                    "Right-click a slider: it goes further.\nRight-click its name: rename it.");
        }

        private static void OnOrderClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                if (args != null)
                {
                    args.Handled = true;
                }
                if (!Active)
                {
                    return;
                }
                sOrder = sOrder == OrderGame ? OrderAZ : (sOrder == OrderAZ ? OrderCustom : OrderGame);

                Forget();
                CASFacialBlendPanel panel = null;
                foreach (Tools tools in sTools)
                {
                    if (tools.Order != null && !tools.Order.Disposed)
                    {
                        tools.Order.TooltipText = OrderTooltip();
                    }
                    if (tools.Order != null && (WindowBase)tools.Order == sender)
                    {
                        panel = tools.Root as CASFacialBlendPanel;
                    }
                }
                if (panel == null)
                {
                    return;
                }
                // On the next frame, not inside the click.
                CASFacialBlendPanel target = panel;
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    if (!target.Disposed)
                    {
                        Rebuild(target);
                    }
                }));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderTools.OnOrderClick", bcError);
            }
        }
    }
}
