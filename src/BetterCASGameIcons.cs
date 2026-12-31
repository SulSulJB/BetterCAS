/*
 * BetterCAS - the game's icons of the screens BetterCAS replaces, in the interface theme's colours.
 *
 * An icon button of the game draws a white picture tinted by a colour per state of the
 * button (normal, disabled, under the mouse, pressed, and the same when selected), written
 * in the layout. An interface theme changes these colours in its own copies of the game's
 * layouts; BetterCAS's copies of the Create-a-Sim screens (in Overrides) bring the game's
 * colours back: the category icons, page arrows and tool icons stayed dark blue under a
 * dark theme (seen in game). The code cannot change those colours, nor read them: the
 * table BetterCASIconColors (made from our layouts) gives them.
 *
 * Under a theme, each such button gets a window over it drawing the very same picture, at
 * the same scale and alignment, tinted in the state's colour: the theme's text colour
 * where the game's was blue, the game's own otherwise (white when selected, grey when
 * disabled). The button's own icon is cleared, as the game clears an icon. A picture the
 * game gives the button later is taken over the same way. The windows follow their
 * buttons every other frame (place, shown or not, state). Without a theme nothing is done.
 *
 * A copy is let go (its layout shut down) as soon as the screen it was made on is gone,
 * and every copy of a Create-a-Sim when it closes (Release): the buttons are plain
 * windows, which the game does not mark as disposed when their screen is destroyed.
 */
using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    internal static class BetterCASGameIcons
    {
        // A button anchored to an edge of its panel (SimpleLayout: its Area counts from the
        // bottom, or the right) needs a copy anchored the same way: an unanchored copy at
        // the same Area was drawn from the top (tests 78 to 80: the icons of the bottom
        // buttons of Hair and Tattoo at the top of the panel, the buttons empty). The
        // layout has one picture window per anchoring.
        private const string PictureLayout = "BetterCASIconCopy";
        private const uint PictureWindowNone = 0x0BCA2731U;
        private const uint PictureWindowBottom = 0x0BCA2732U;
        private const uint PictureWindowRight = 0x0BCA2738U;

        private sealed class Cover
        {
            internal int Key;         // the button's window (see KeyOf)
            internal Button Button;
            internal IconDrawable Own;
            internal Window Window;
            internal ImageDrawable Picture;
            internal Layout Layout;
            internal WindowBase Root;
            internal uint[] Colors;
            internal bool Twin;       // Colors are drawn as they are (the native twin's, or BetterCASThemeGap's)
            internal uint Anchor;
            internal uint Shown;      // the colour drawn now
            internal Rect Area;
            internal bool Visible;
        }

        // Per button ID: its entries (one per layout of ours that has it): layout index,
        // anchoring, then the 8 colours.
        private static Dictionary<uint, List<uint[]>> sColors;
        private static readonly Dictionary<int, Cover> sCovers = new Dictionary<int, Cover>();
        private static readonly List<Cover> sList = new List<Cover>();
        private static readonly List<WindowBase> sRoots = new List<WindowBase>();
        private static readonly List<bool> sRootShown = new List<bool>();
        private static int sFrame;
        private static int sMoved;   // copies put back over their button on screen (report)

        // A button's window, as a number. The game can hand back a NEW C# object for the same
        // window (it keeps the objects of the last 100 plain windows only): a copy was then
        // made a second time over a button that had one. WindowBase.GetHashCode is the
        // window's handle (UI.dll): the same for every object of one window. Read once, when
        // the copy is made: a disposed window's handle becomes 0.
        private static int KeyOf(WindowBase window)
        {
            return window.GetHashCode();
        }

        // The entry of a button: the one of the screen it is on when that screen is one of
        // our layouts (the same ID can have other colours on another screen), else the only
        // or first one (BetterCAS's own windows). Returns the table's own array (not to be
        // changed): layout index, anchoring, then the 8 colours. Nothing is made for a
        // button that is not in the table: the theme pass asks for every button it meets.
        private static uint[] EntryOf(uint id, string screen)
        {
            if (sColors == null)
            {
                sColors = new Dictionary<uint, List<uint[]>>();
                uint[] table = BetterCASIconColors.Table;
                for (int i = 0; i + 10 < table.Length; i += 11)
                {
                    uint[] entry = new uint[10];
                    Array.Copy(table, i + 1, entry, 0, 10);
                    List<uint[]> entries;
                    if (!sColors.TryGetValue(table[i], out entries))
                    {
                        entries = new List<uint[]>();
                        sColors[table[i]] = entries;
                    }
                    entries.Add(entry);
                }
            }
            List<uint[]> found;
            if (!sColors.TryGetValue(id, out found))
            {
                return null;
            }
            uint[] chosen = found[0];
            string[] layouts = BetterCASIconColors.Layouts;
            foreach (uint[] entry in found)
            {
                if (entry[0] < layouts.Length && layouts[(int)entry[0]] == screen)
                {
                    chosen = entry;
                    break;
                }
            }
            return chosen;
        }

        // Called for each button met by the theme's text pass (BetterCASThemeText.Walk), every
        // half second: a button that has its copy, or is not in the table, costs a lookup only.
        internal static void Consider(Button button, WindowBase root, string screen)
        {
            try
            {
                if (button == null || button.Disposed || sCovers.ContainsKey(KeyOf(button)))
                {
                    return;
                }
                BetterCASThemeGap.Fill fill = null;
                if (BetterCASUiDelta.DrawnByTheGame(button.ID, screen))
                {
                    // The game's own button, or a copy of one: the theme's colours already, but
                    // on a screen the theme left out (read when the screen shows, not before).
                    if ((button.ID >> 16) == 0x0BCAU || (!root.Visible && !BetterCASThemeGap.IsRead(screen)))
                    {
                        return;
                    }
                    fill = BetterCASThemeGap.Of(button.ID, screen);
                    if (fill == null)
                    {
                        return;
                    }
                }
                uint[] entry = EntryOf(button.ID, screen);
                if (entry == null)
                {
                    return;
                }
                // The table's anchoring is the one of BetterCAS's old copies of the screens,
                // which had taken it away from a few of the game's buttons.
                uint anchor = fill != null ? fill.Anchor : entry[1];
                uint windowId = anchor == 0U ? PictureWindowNone : anchor == 2U ? PictureWindowBottom
                    : anchor == 8U ? PictureWindowRight : 0U;
                if (windowId == 0U)
                {
                    return;   // an anchoring there is no copy for: the icon stays as it is
                }
                MultiDrawable parts = button.Drawable as MultiDrawable;
                IconDrawable own = parts != null ? parts[1U] as IconDrawable : null;
                UIImage image = own != null ? own.Image : null;
                if (image == null)
                {
                    return;   // no icon (yet): looked at again by the next pass
                }
                uint[] colors = new uint[8];
                uint[] twin = fill != null ? fill.Colors : BetterCASTwinStyle.IconColors(button.ID);
                Array.Copy(twin ?? entry, twin != null ? 0 : 2, colors, 0, 8);
                Make(button, own, image, colors, anchor, windowId, root, twin != null);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASGameIcons.Consider", bcError);
            }
        }

        private static void Make(Button button, IconDrawable own, UIImage image, uint[] colors, uint anchor, uint windowId, WindowBase root, bool twin)
        {
            WindowBase parent = button.Parent;
            if (parent == null)
            {
                return;
            }
            Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(PictureLayout, 0U));
            WindowBase pictureRoot = layout != null ? layout.GetWindowByExportID(1) : null;
            Window window = pictureRoot != null ? pictureRoot.GetChildByID(windowId, true) as Window : null;
            ImageDrawable picture = window != null ? window.Drawable as ImageDrawable : null;
            if (picture == null)
            {
                if (layout != null)
                {
                    layout.Shutdown();
                }
                return;
            }
            // Drawn as the button draws its icon: the picture's own size times the icon's
            // scale, with the icon's alignment, inside the button's area.
            picture.Image = image;
            picture.FixedWidth = true;
            picture.FixedHeight = true;
            picture.Scale = own.Scale;
            picture.HorizontalAligmnent = (ImageDrawable.HorizontalAlignments)(int)own.HorizontalAligmnent;
            picture.VerticalAligmnent = (ImageDrawable.VerticalAlignments)(int)own.VerticalAligmnent;
            WindowBase from = window.Parent;
            if (from != null)
            {
                from.RemoveChild(window);
            }
            parent.AddChild(window);
            BetterCASBorrow.IgnoreMouse(window);
            // A button flagged "topmost" in its layout (the menu's) is drawn above every
            // sibling that is not: its copy is flagged the same (seen in game: no stars).
            window.Topmost = button.Topmost;
            own.Image = null;
            button.Invalidate();

            Cover cover = new Cover();
            cover.Key = KeyOf(button);
            cover.Button = button;
            cover.Own = own;
            cover.Window = window;
            cover.Picture = picture;
            cover.Layout = layout;
            cover.Root = root;
            cover.Colors = colors;
            cover.Twin = twin;
            cover.Anchor = anchor;
            sCovers[cover.Key] = cover;
            sList.Add(cover);
            if (RootIndex(root) < 0)
            {
                sRoots.Add(root);
                sRootShown.Add(true);
            }
            Follow(cover, true);
        }

        // Compared with == (the window behind, not the C# object: see KeyOf).
        private static int RootIndex(WindowBase root)
        {
            for (int r = 0; r < sRoots.Count; r++)
            {
                if (sRoots[r] == root)
                {
                    return r;
                }
            }
            return -1;
        }

        // The colour of the button's state: its native twin's (BetterCASTwinStyle), as the
        // theme writes it; for a button without a twin, the theme's text colour where the
        // game's is blue.
        private static uint StateColor(Cover cover)
        {
            Button button = cover.Button;
            if (cover.Twin)
            {
                return cover.Colors[BetterCASTwinStyle.StateIndex(button)];
            }
            int index = button.Selected ? 4 : 0;
            if (!button.Enabled)
            {
                index += 1;
            }
            else if (button.Depressed)
            {
                index += 3;
            }
            else if (button.Highlighted)
            {
                index += 2;
            }
            uint color = cover.Colors[index];
            uint ink = BetterCASThemeText.Ink().ARGB & 0x00ffffffU;
            if (!button.Enabled)
            {
                return ink | 0x60000000U;   // disabled: the theme's colour, faded (the game's is a grey)
            }
            if (!BetterCASThemeText.IsBlue(color))
            {
                return color;
            }
            return ink | (color & 0xff000000U);
        }

        private static void Follow(Cover cover, bool front)
        {
            Button button = cover.Button;
            // A picture the game gave the button since: taken over, the button's cleared.
            UIImage given = cover.Own.Image;
            if (given != null)
            {
                cover.Picture.Image = given;
                cover.Own.Image = null;
                button.Invalidate();
            }
            Rect area = button.Area;
            if (area != cover.Area)
            {
                cover.Area = area;
                cover.Window.Area = area;
                front = true;
            }
            bool shown = button.Visible;
            if (shown != cover.Visible)
            {
                cover.Visible = shown;
                cover.Window.Visible = shown;
                front = true;
            }
            if (!shown)
            {
                return;
            }
            // An anchored copy is also put over its button ON SCREEN: the same Area did not
            // always give the same place. Seen in game: the Delete / Share / Color icons of
            // Hair drawn half the extra width left of their buttons when the catalog had 7
            // tiles per row (the color panel moved by that much; the buttons were where they
            // should be, a click in the empty place opened the colors).
            if (cover.Anchor != 0U || front)
            {
                Vector2 wanted = button.WindowToScreen(new Vector2(0f, 0f));
                Vector2 now = cover.Window.WindowToScreen(new Vector2(0f, 0f));
                if (Math.Abs(wanted.x - now.x) > 0.5f || Math.Abs(wanted.y - now.y) > 0.5f)
                {
                    Vector2 position = cover.Window.Position;
                    cover.Window.Position = new Vector2(position.x + wanted.x - now.x, position.y + wanted.y - now.y);
                    sMoved++;
                    front = true;
                }
            }
            uint color = StateColor(cover);
            if (color != cover.Shown)
            {
                cover.Shown = color;
                cover.Window.ShadeColor = new Color(color);
            }
            if (front)
            {
                cover.Window.MoveToFront();
            }
        }

        // Every frame from the catalogs' watch: every other frame, the windows of the screens
        // on view follow their buttons; every 32 frames they are also brought to the front.
        internal static void Frame()
        {
            if (sList.Count == 0 || (++sFrame & 1) != 0)
            {
                return;
            }
            bool front = (sFrame & 31) == 0;
            PruneRoots();
            for (int r = 0; r < sRoots.Count; r++)
            {
                sRootShown[r] = sRoots[r].Visible;
            }
            for (int i = sList.Count - 1; i >= 0; i--)
            {
                Cover cover = sList[i];
                try
                {
                    if (cover.Button.Disposed || cover.Window.Disposed)
                    {
                        Drop(cover, i, false);
                        continue;
                    }
                    int r = RootIndex(cover.Root);
                    if (r < 0)
                    {
                        Drop(cover, i, true);   // its screen is gone (the copy went with it)
                        continue;
                    }
                    if (!sRootShown[r])
                    {
                        continue;   // a screen not on view
                    }
                    Follow(cover, front);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASGameIcons.Frame", bcError);
                    Drop(cover, i, false);
                }
            }
        }

        // The screens that are gone. A screen of the game is marked as disposed when it is
        // unloaded (the button windows in it are not): its copies are let go by the caller.
        private static void PruneRoots()
        {
            for (int r = sRoots.Count - 1; r >= 0; r--)
            {
                if (sRoots[r] == null || sRoots[r].Disposed)
                {
                    sRoots.RemoveAt(r);
                    sRootShown.RemoveAt(r);
                }
            }
        }

        // 'screenGone': the copy was destroyed with its screen, it is not touched. Its layout
        // (the rest of BetterCASIconCopy) is shut down: nothing else would let it go.
        private static void Drop(Cover cover, int index, bool screenGone)
        {
            sList.RemoveAt(index);
            sCovers.Remove(cover.Key);
            try
            {
                if (!screenGone && !cover.Window.Disposed)
                {
                    cover.Window.Visible = false;
                }
            }
            catch (Exception)
            {
            }
            BetterCASBorrow.Drop(cover.Layout);
        }

        // For the report: where the tinted copy of a button's icon is on screen.
        internal static string DescribeCover(WindowBase button)
        {
            Cover cover;
            if (button == null || !sCovers.TryGetValue(KeyOf(button), out cover))
            {
                return "the button itself (no copy)";
            }
            try
            {
                Window window = cover.Window;
                Vector2 a = window.WindowToScreen(new Vector2(0f, 0f));
                return "(" + (int)a.x + "," + (int)a.y + ")" + (window.Visible ? string.Empty : " hidden")
                    + ", anchoring " + cover.Anchor + ", copies put back on their button so far: " + sMoved;
            }
            catch (Exception error)
            {
                return "(" + error.Message + ")";
            }
        }

        // The side sheet of Create-a-Sim is gone (at the exit, or for a part of Create-a-Sim
        // that has none: the family screen, Create-a-Style...): what is gone is let go; a
        // button that lives on keeps its window (a second one over it would never be followed).
        internal static void Forget()
        {
            PruneRoots();
            for (int i = sList.Count - 1; i >= 0; i--)
            {
                Cover cover = sList[i];
                try
                {
                    if (cover.Button.Disposed || cover.Window.Disposed)
                    {
                        Drop(cover, i, false);
                    }
                    else if (RootIndex(cover.Root) < 0)
                    {
                        Drop(cover, i, true);
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASGameIcons.Forget", bcError);
                }
            }
            sFrame = 0;
        }

        // Create-a-Sim has closed (BetterCASMemory.Release): every screen it showed is gone,
        // and every copy with them. Their layouts are shut down and nothing of them is kept;
        // the windows themselves are not touched (destroyed with their screens).
        internal static void Release()
        {
            foreach (Cover cover in sList)
            {
                BetterCASBorrow.Drop(cover.Layout);
            }
            sList.Clear();
            sCovers.Clear();
            sRoots.Clear();
            sRootShown.Clear();
            sFrame = 0;
        }
    }
}
