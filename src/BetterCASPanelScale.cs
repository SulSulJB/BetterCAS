// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * Makes a whole panel smaller by one factor, so it fits on a small screen and keeps
     * its look: every window inside it, every picture and every grid is resized by the
     * same factor. The way Better Build reduces its Create-a-Style panel (same author),
     * brought here for the panels of Create-a-Sim that cannot simply show less.
     *
     * How a panel uses it (see BetterCASBasics.BCApplySliderHeight):
     *   1. Restore(panel)  - before its own layout code runs: every window gets back
     *                        the area it had, so that code works in full-size pixels;
     *   2. the panel's usual layout code;
     *   3. Fit(panel, factor) - reads the areas as they are now (full size) and applies
     *                        the factor. A factor of 1 does nothing at all.
     * The panel keeps its top-left corner. Text keeps its size: a factor is meant for the
     * last few percent a panel is too tall, not for halving it (SmallestFactor).
     *
     * One panel at a time. The grids of the panel (popups with tiles) lay their cells out
     * themselves: their cell size is scaled, and the inside of each cell follows when the
     * grid gets new rows.
     */
    internal static class BetterCASPanelScale
    {
        internal const float SmallestFactor = 0.6f;

        // Buttons drawn with a stretched centre (rounded corners of a fixed size) keep
        // that way of drawing, and their corners shrink with the panel. Smaller than
        // this, the whole picture is stretched like everything else.
        private const float CenterStretchMinSize = 16f;

        private static WindowBase sPanel;
        private static Node sRoot;
        private static float sFactor = 1f;
        private static bool sApplying;
        private static readonly List<GridState> sGrids = new List<GridState>();

        // Gives every window of the panel its full-size area back. Does nothing for a
        // panel that is not reduced.
        internal static void Restore(WindowBase panel)
        {
            try
            {
                if (sPanel != null && (sPanel.Disposed || panel == null || !(sPanel == panel)))
                {
                    if (sPanel.Disposed)
                    {
                        Forget();   // the panel of a Create-a-Sim that was closed
                    }
                    return;
                }
                if (sRoot == null || sApplying)
                {
                    return;
                }
                sApplying = true;
                try
                {
                    // The size it had, at the place it is now: the game may have moved
                    // the panel while it was reduced (slide-in, another screen).
                    Rect full = sRoot.Area;
                    Vector2 corner = sPanel.Area.TopLeft;
                    sPanel.Area = new Rect(corner.x, corner.y, corner.x + full.Width, corner.y + full.Height);
                    sRoot.ApplyInner(1f);
                    // By place: a cell that holds a grid adds it to the list on the way.
                    for (int g = 0; g < sGrids.Count; g++)
                    {
                        sGrids[g].ApplyItems(1f);
                    }
                }
                finally
                {
                    sApplying = false;
                }
                Forget();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPanelScale.Restore", bcError);
                Forget();
            }
        }

        // Reduces the panel, which must be at full size (Restore first). The factor is
        // kept between SmallestFactor and 1.
        internal static void Fit(WindowBase panel, float factor)
        {
            try
            {
                if (panel == null || panel.Disposed || sApplying)
                {
                    return;
                }
                if (factor < SmallestFactor)
                {
                    factor = SmallestFactor;
                }
                if (factor > 0.995f)
                {
                    return;   // fits as it is: nothing is read, nothing is written
                }
                if (sRoot != null)
                {
                    Restore(sPanel);   // another panel was reduced (or this one twice)
                }
                Forget();   // also what an earlier, failed Fit may have left

                sPanel = panel;
                sRoot = Capture(panel);
                sFactor = factor;
                sApplying = true;
                try
                {
                    Rect full = sRoot.Area;
                    panel.Area = new Rect(full.TopLeft.x, full.TopLeft.y,
                        full.TopLeft.x + full.Width * factor, full.TopLeft.y + full.Height * factor);
                    sRoot.ApplyInner(factor);
                    // By place: a cell that holds a grid adds it to the list on the way.
                    for (int g = 0; g < sGrids.Count; g++)
                    {
                        sGrids[g].ApplyItems(factor);
                    }
                }
                finally
                {
                    sApplying = false;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPanelScale.Fit", bcError);
                Forget();
            }
        }

        private static void Forget()
        {
            foreach (GridState grid in sGrids)
            {
                try
                {
                    if (!grid.Grid.Disposed)
                    {
                        grid.Grid.ItemRowsChanged -= OnGridRowsChanged;
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASPanelScale.Forget", bcError);
                }
            }
            sGrids.Clear();
            sPanel = null;
            sRoot = null;
            sFactor = 1f;
        }

        // A grid of the reduced panel got new rows: the inside of its cells follows.
        private static void OnGridRowsChanged()
        {
            if (sApplying || sRoot == null || sFactor == 1f)
            {
                return;
            }
            sApplying = true;
            try
            {
                // By place: a cell that holds a grid adds it to the list on the way.
                for (int g = 0; g < sGrids.Count; g++)
                {
                    sGrids[g].ApplyItems(sFactor);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPanelScale.OnGridRowsChanged", bcError);
            }
            finally
            {
                sApplying = false;
            }
        }

        private static Node Capture(WindowBase window)
        {
            Node node = new Node(window);
            ItemGrid itemGrid = window as ItemGrid;
            if (itemGrid != null)
            {
                node.Grid = new GridState(itemGrid);
                sGrids.Add(node.Grid);
                itemGrid.ItemRowsChanged += OnGridRowsChanged;
                // The grid lays out its own cells and scrollbars.
                return node;
            }
            for (uint i = 0; ; i++)
            {
                WindowBase child = window.GetChildByIndex(i);
                if (child == null)
                {
                    break;
                }
                node.Children.Add(Capture(child));
            }
            return node;
        }

        private static Rect Scale(Rect r, float factor)
        {
            return new Rect(r.TopLeft.x * factor, r.TopLeft.y * factor,
                r.BottomRight.x * factor, r.BottomRight.y * factor);
        }

        // ================================================================ pictures of a window

        // One picture of a window, with what it held before any scale.
        private sealed class DrawState
        {
            internal DrawableBase Base;
            internal StdDrawable Std;
            internal ImageDrawable Image;
            internal IconDrawable Icon;
            internal StdDrawable.ScalingType StdType;
            internal UIHitMask StdMask;
            internal bool OnButton;
            internal Vector2 StdAmount;
            internal float OriginalScale;
            internal bool FixedSize;

            internal void Apply(float factor, float width, float height)
            {
                if (Std != null)
                {
                    bool keeps = factor == 1f || (OnButton && StdType == StdDrawable.ScalingType.StretchCenter
                        && Math.Min(width, height) >= CenterStretchMinSize);
                    Std.ScaleType = keeps ? StdType : StdDrawable.ScalingType.StretchImage;
                    if (OnButton && StdType == StdDrawable.ScalingType.StretchCenter)
                    {
                        Std.ScaleAmount = keeps && factor != 1f
                            ? new Vector2(StdAmount.x * factor, StdAmount.y * factor)
                            : StdAmount;
                    }
                    // A bitmap hit mask does not follow a resized picture: use the rectangle.
                    Std.HitMask = factor == 1f ? StdMask : null;
                }
                else if (Image != null)
                {
                    // Without a fixed size the picture already follows the window.
                    if (FixedSize)
                    {
                        Image.Scale = OriginalScale * factor;
                    }
                }
                else if (Icon != null)
                {
                    if (FixedSize)
                    {
                        Icon.Scale = OriginalScale * factor;
                    }
                }
            }
        }

        private static readonly Dictionary<Type, PropertyInfo> sDrawableProperties = new Dictionary<Type, PropertyInfo>();

        private static DrawableBase ReadDrawable(WindowBase window)
        {
            try
            {
                // One reflection lookup per window type instead of one per window.
                Type type = window.GetType();
                PropertyInfo prop;
                if (!sDrawableProperties.TryGetValue(type, out prop))
                {
                    prop = type.GetProperty("Drawable", BindingFlags.Public | BindingFlags.Instance);
                    sDrawableProperties[type] = prop;
                }
                return prop == null ? null : prop.GetValue(window, null) as DrawableBase;
            }
            catch (Exception)
            {
                return null;   // a window without a picture
            }
        }

        // Every picture found behind a drawable (an icon button holds several).
        private static void CollectDrawables(DrawableBase drawable, List<DrawState> list, int depth)
        {
            if (drawable == null || depth > 3)
            {
                return;
            }
            try
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Base != null && list[i].Base.Equals(drawable))
                    {
                        return;
                    }
                }

                StdDrawable std = drawable as StdDrawable;
                if (std != null)
                {
                    DrawState state = new DrawState();
                    state.Base = drawable;
                    state.Std = std;
                    state.StdType = std.ScaleType;
                    state.StdMask = std.HitMask;
                    state.StdAmount = std.ScaleAmount;
                    list.Add(state);
                    return;
                }

                ImageDrawable image = drawable as ImageDrawable;
                if (image != null)
                {
                    DrawState state = new DrawState();
                    state.Base = drawable;
                    state.Image = image;
                    state.OriginalScale = image.Scale;
                    state.FixedSize = image.FixedWidth || image.FixedHeight;
                    list.Add(state);
                    return;
                }

                IconDrawable icon = drawable as IconDrawable;
                if (icon != null)
                {
                    DrawState state = new DrawState();
                    state.Base = drawable;
                    state.Icon = icon;
                    state.OriginalScale = icon.Scale;
                    state.FixedSize = icon.FixedWidth || icon.FixedHeight;
                    list.Add(state);
                    return;
                }

                MultiDrawable multi = drawable as MultiDrawable;
                if (multi != null)
                {
                    for (uint i = 0; i < 8; i++)
                    {
                        DrawableBase inner = null;
                        try
                        {
                            inner = multi[i];
                        }
                        catch (Exception)
                        {
                            break;   // no more pictures in it
                        }
                        if (inner == null)
                        {
                            break;
                        }
                        CollectDrawables(inner, list, depth + 1);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPanelScale.CollectDrawables", bcError);
            }
        }

        // ================================================================ window tree

        private sealed class Node
        {
            internal readonly WindowBase Window;
            internal readonly Rect Area;
            internal readonly List<Node> Children = new List<Node>();
            internal GridState Grid;
            private readonly List<DrawState> Drawables = new List<DrawState>();
            private readonly Rect TextBorder;

            internal Node(WindowBase window)
            {
                Window = window;
                Area = window.Area;
                CollectDrawables(ReadDrawable(window), Drawables, 0);
                bool isButton = window is Button;
                if (!isButton)
                {
                    string typeName = window.GetType().Name;
                    isButton = typeName != null && typeName.IndexOf("Button") >= 0;
                }
                foreach (DrawState drawable in Drawables)
                {
                    drawable.OnButton = isButton;
                }
                Text text = window as Text;
                if (text != null)
                {
                    TextBorder = text.TextBorder;
                }
            }

            internal void Apply(float factor)
            {
                if (Window.Disposed)
                {
                    return;
                }
                Window.Area = Scale(Area, factor);
                ApplyInner(factor);
            }

            // Everything except the window's own area.
            internal void ApplyInner(float factor)
            {
                if (Window.Disposed)
                {
                    return;
                }
                Rect now = Window.Area;
                foreach (DrawState drawable in Drawables)
                {
                    drawable.Apply(factor, now.Width, now.Height);
                }
                Text text = Window as Text;
                if (text != null)
                {
                    text.TextBorder = Scale(TextBorder, factor);
                }
                if (Grid != null)
                {
                    Grid.Apply(factor);
                }
                foreach (Node child in Children)
                {
                    child.Apply(factor);
                }
            }
        }

        private sealed class GridState
        {
            internal readonly ItemGrid Grid;
            private readonly Vector2 CellArea;
            private readonly Rect CellPadding;
            private readonly Rect Padding;
            private readonly Rect ClipGutter;
            private readonly bool Stretch;
            private Dictionary<WindowBase, Node> Items = new Dictionary<WindowBase, Node>();

            internal GridState(ItemGrid grid)
            {
                Grid = grid;
                CellArea = grid.CellArea;
                CellPadding = grid.CellPadding;
                Padding = grid.GridPadding;
                ClipGutter = grid.GridClipGutter;
                Stretch = grid.StretchCellWindows;
            }

            internal void Apply(float factor)
            {
                if (Grid.Disposed)
                {
                    return;
                }
                Grid.CellPadding = Scale(CellPadding, factor);
                Grid.GridPadding = Scale(Padding, factor);
                Grid.GridClipGutter = Scale(ClipGutter, factor);
                // Whole-pixel cells, so no column or row is lost.
                Grid.CellArea = factor == 1f ? CellArea :
                    new Vector2(Math.Max(1f, (float)Math.Floor(CellArea.x * factor)),
                        Math.Max(1f, (float)Math.Floor(CellArea.y * factor)));
                Grid.StretchCellWindows = factor == 1f ? Stretch : true;
            }

            internal void ApplyItems(float factor)
            {
                if (Grid.Disposed)
                {
                    return;
                }
                // A window is found in a table by its handle, which is 0 once it is disposed:
                // Remove could not find a disposed cell any more and it stayed for good. The
                // cells still alive are copied to a new table instead.
                bool dead = false;
                foreach (WindowBase item in Items.Keys)
                {
                    if (item.Disposed)
                    {
                        dead = true;
                        break;
                    }
                }
                if (dead)
                {
                    Dictionary<WindowBase, Node> alive = new Dictionary<WindowBase, Node>();
                    foreach (KeyValuePair<WindowBase, Node> item in Items)
                    {
                        if (!item.Key.Disposed)
                        {
                            alive[item.Key] = item.Value;
                        }
                    }
                    Items = alive;
                }
                foreach (ItemGridCellItem cell in Grid.Items)
                {
                    if (cell.mWin == null || cell.mWin.Disposed)
                    {
                        continue;
                    }
                    Node node;
                    if (!Items.TryGetValue(cell.mWin, out node))
                    {
                        node = Capture(cell.mWin);
                        Items.Add(cell.mWin, node);
                    }
                    // The grid places each cell: scale only what is inside.
                    foreach (Node child in node.Children)
                    {
                        child.Apply(factor);
                    }
                }
            }
        }
    }
}
