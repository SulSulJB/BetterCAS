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
     * Freckles, moles and weathering (EA's CASMoles, a tab of the Face panel).
     *
     * EA shows ONE row of each. The others can only be reached with the mouse wheel, and
     * nothing says that they are there: the lists' own scroll bars fall outside of them,
     * cut off. With custom content most of the pictures are never seen.
     *
     * Here each list gets the rows it needs. The panel grows down to make room for them, as
     * far as the screen allows. What still does not fit keeps the game's own scroll bar,
     * with one picture less per row so that the bar is inside the list.
     *
     * With one row of each or less (the game without custom content), nothing changes.
     */
    internal static class BetterCASMoles
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly MethodInfo AddGridItemMethod = typeof(CASMoles).GetMethod("AddGridItem", InstanceFlags);
        private static readonly FieldInfo CheckBoxesField = typeof(CASMoles).GetField("mCheckBoxes", InstanceFlags);
        private static readonly FieldInfo DetailsField = typeof(CASFacialDetails).GetField("gSingleton",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo ShortPanelField = typeof(CASFacialDetails).GetField("mShortPanel", InstanceFlags);

        // The three lists, in EA's order on screen: grid, its title (the grid is a child of it),
        // the kind of part.
        private static readonly uint[] GridIds = new uint[] { 0x100U, 0x101U, 0x102U };
        private static readonly uint[] TitleIds = new uint[] { 0x105U, 0x106U, 0x107U };
        private static readonly BodyTypes[] Kinds = new BodyTypes[] { (BodyTypes)28, (BodyTypes)27, (BodyTypes)29 };
        // EA fills them in this order (moles, freckles, weathering).
        private static readonly int[] FillOrder = new int[] { 1, 0, 2 };

        internal const int ColumnsAlone = 7;      // EA's freckles: the width of the list
        internal const int ColumnsWithBar = 6;    // room for the bar (24 px)

        private const float TitleTop = 11f;       // EA: the first title
        private const float GridTop = 12f;        // EA: from a title to its pictures
        private const float SectionGap = 8f;      // from the pictures to the next title
        private const float BarOver = 4f;         // the bar goes that far under the pictures
        private const float BottomGap = 6f;       // kept under the last list, more than SectionGap
        private const float BottomBar = 120f;     // Create-a-Sim's own bar at the bottom of the screen

        private static WindowBase sWhitePanel;    // EA's white panel behind, made taller
        private static float sWhiteHeight;        // the height EA gave it
        private static float sExtra;
        private static int sTicks;

        // EA's PopulateGrid, with the lists sized for what goes in them.
        internal static void Populate(CASMoles self)
        {
            ICASModel model = Responder.Instance.CASModel;
            ItemGrid[] grids = new ItemGrid[GridIds.Length];
            WindowBase[] titles = new WindowBase[GridIds.Length];
            ArrayList[] parts = new ArrayList[GridIds.Length];
            int[] counts = new int[GridIds.Length];
            for (int i = 0; i < GridIds.Length; i++)
            {
                grids[i] = self.GetChildByID(GridIds[i], true) as ItemGrid;
                titles[i] = self.GetChildByID(TitleIds[i], true);
                if (grids[i] != null)
                {
                    grids[i].Clear();
                }
                parts[i] = model.GetVisibleCASParts(Kinds[i]);
                counts[i] = parts[i] != null ? parts[i].Count : 0;
            }
            IList checkBoxes = CheckBoxesField != null ? CheckBoxesField.GetValue(self) as IList : null;
            if (checkBoxes != null)
            {
                checkBoxes.Clear();
            }

            sExtra = 0f;
            try
            {
                sExtra = Arrange(self, grids, titles, counts, RoomBelow());
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMoles.Arrange", bcError);   // EA's one row of each
            }

            ResourceKey entry = ResourceKey.CreateUILayoutKey("MolesFrecklesEntry", 0U);
            foreach (int i in FillOrder)
            {
                if (grids[i] == null || parts[i] == null)
                {
                    continue;
                }
                object worn = model.GetWornParts(Kinds[i]);
                foreach (CASPart part in parts[i])
                {
                    BetterCASCall.Invoke(AddGridItemMethod, self, new object[] { grids[i], entry, part, worn });
                }
            }
            if (counts[2] <= 0 && titles[2] != null)
            {
                titles[2].Visible = false;   // EA
            }

            if (sExtra > 0f)
            {
                // EA gives the white panel its usual height just after this (CASMoles.Init).
                sWhitePanel = null;
                sTicks = 0;
                self.Tick -= OnTick;
                self.Tick += OnTick;
                self.UINodeShutdown -= OnShutdown;
                self.UINodeShutdown += OnShutdown;
            }
        }

        // ================================================================ sizes

        // Rows shown for each list: what it needs, or its share when all do not fit. The rows
        // are given one at a time to the list that hides the most pictures. columns: 7, or 6
        // for a list that keeps a scroll bar.
        internal static void ShareRows(int[] counts, int rowsThatFit, int[] rows, int[] columns)
        {
            int left = rowsThatFit;
            for (int i = 0; i < counts.Length; i++)
            {
                columns[i] = ColumnsAlone;
                rows[i] = counts[i] > 0 ? 1 : 0;
                left -= rows[i];
            }
            while (left > 0)
            {
                int most = -1;
                int mostHidden = 0;
                for (int i = 0; i < counts.Length; i++)
                {
                    int hidden = counts[i] - rows[i] * ColumnsAlone;
                    if (hidden > mostHidden)
                    {
                        mostHidden = hidden;
                        most = i;
                    }
                }
                if (most < 0)
                {
                    break;   // every picture is in view
                }
                rows[most]++;
                left--;
            }
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] > rows[i] * ColumnsAlone)
                {
                    columns[i] = ColumnsWithBar;
                }
            }
        }

        // Places the titles and sizes the lists. Returns how much taller the panel must be
        // (0: EA's height, or nothing to change). room: free height under EA's white panel.
        internal static float Arrange(WindowBase root, ItemGrid[] grids, WindowBase[] titles, int[] counts, float room)
        {
            int full = 0;
            int shown = 0;
            for (int i = 0; i < grids.Length; i++)
            {
                if (grids[i] == null || titles[i] == null)
                {
                    return 0f;   // another layout than EA's
                }
                counts[i] = i < 2 ? Math.Max(1, counts[i]) : counts[i];   // EA shows the first two even when empty
                if (counts[i] > 0)
                {
                    shown++;
                }
                if (counts[i] > (int)grids[i].VisibleColumns)
                {
                    full++;
                }
            }
            WindowBase scroll = titles[0].Parent;
            WindowBase frame = scroll != null ? scroll.Parent : null;
            WindowBase holder = frame != null ? frame.Parent : null;
            if (full == 0 || holder == null)
            {
                return 0f;
            }

            Rect padding = grids[0].GridPadding;
            float rowHeight = grids[0].CellArea.y;
            float around = padding.TopLeft.y + padding.BottomRight.y;
            float has = scroll.Area.Height;
            float section = BCScale.S(GridTop + SectionGap + BarOver) + around;
            float fixedHeight = BCScale.S(TitleTop + BottomGap) + shown * section;
            int[] rows = new int[grids.Length];
            int[] columns = new int[grids.Length];
            int fit = Math.Max(shown, (int)Math.Floor((has + Math.Max(0f, room) - fixedHeight) / rowHeight));
            ShareRows(counts, fit, rows, columns);

            float y = BCScale.S(TitleTop);
            for (int i = 0; i < grids.Length; i++)
            {
                if (rows[i] == 0)
                {
                    continue;
                }
                Vector2 place = titles[i].Position;
                titles[i].Position = new Vector2(place.x, y);
                float height = rows[i] * rowHeight + around + (columns[i] == ColumnsWithBar ? BCScale.S(BarOver) : 0f);
                Rect area = grids[i].Area;
                float top = area.TopLeft.y;
                grids[i].Area = new Rect(area.TopLeft.x, top, area.BottomRight.x, top + height);
                grids[i].VisibleColumns = (uint)columns[i];
                grids[i].VisibleRows = (uint)rows[i];
                y += top + height + BCScale.S(SectionGap);
            }
            float extra = Math.Max(0f, y + BCScale.S(BottomGap) - has);
            if (extra > 0f)
            {
                Grow(scroll, extra);
                Grow(frame, extra);
                Contain(holder, frame);
                Contain(root, holder);
            }
            return extra;
        }

        // A window made taller only when what is inside goes past its bottom.
        private static void Contain(WindowBase window, WindowBase inside)
        {
            float over = inside.Area.BottomRight.y - window.Area.Height;
            if (over > 0f)
            {
                Grow(window, over);
            }
        }

        private static void Grow(WindowBase window, float extra)
        {
            Rect area = window.Area;
            window.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.BottomRight.x, area.BottomRight.y + extra);
        }

        // ================================================================ the white panel behind

        private static CASFacialDetails Details()
        {
            return DetailsField != null ? DetailsField.GetValue(null) as CASFacialDetails : null;
        }

        private static WindowBase WhitePanel()
        {
            CASFacialDetails details = Details();
            return details != null && ShortPanelField != null ? ShortPanelField.GetValue(details) as WindowBase : null;
        }

        private static float RoomBelow()
        {
            WindowBase white = WhitePanel();
            Window main = UIManager.GetMainWindow();
            if (white == null || main == null)
            {
                return 0f;
            }
            // EA's height for this tab (448), and not the one of the tab before.
            float bottom = white.WindowToScreen(new Vector2(0f, 0f)).y + BCScale.S(448f);
            return main.Area.Height - BCScale.S(BottomBar) - bottom;
        }

        // The first moments of the tab: EA, then the tab before that is closing, can still give
        // the white panel its usual height.
        private static void OnTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                if (++sTicks > 30 || sExtra <= 0f)
                {
                    sender.Tick -= OnTick;
                    return;
                }
                WindowBase white = WhitePanel();
                if (white == null)
                {
                    return;
                }
                float height = white.Area.Height;
                if (sWhitePanel == null || Math.Abs(height - (sWhiteHeight + sExtra)) > 0.5f)
                {
                    sWhitePanel = white;
                    sWhiteHeight = height;
                    Grow(white, sExtra);
                }
            }
            catch (Exception bcError)
            {
                sTicks = 1000;
                BetterCASLog.Error("BetterCASMoles.OnTick", bcError);
            }
        }

        // Another tab of the Face panel: EA's height again, before that tab opens. When the
        // whole Face panel closes it fades out at the size it has.
        private static void OnShutdown(CASState state)
        {
            sExtra = 0f;
            try
            {
                CASFacialDetails details = Details();
                bool closing = (int)state.mPhysicalState == 0 || details == null || !details.Visible;
                if (!closing && sWhitePanel != null && !sWhitePanel.Disposed)
                {
                    Rect area = sWhitePanel.Area;
                    sWhitePanel.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.BottomRight.x, area.TopLeft.y + sWhiteHeight);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMoles.OnShutdown", bcError);
            }
            sWhitePanel = null;
        }
    }

    [TypePatch(typeof(CASMoles))]
    public class BetterCASMolesPatch
    {
        private void PopulateGrid()
        {
            BetterCASMoles.Populate((CASMoles)(object)this);
        }
    }
}
