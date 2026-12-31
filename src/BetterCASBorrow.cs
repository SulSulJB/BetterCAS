/*
 * BetterCAS - pieces borrowed from the game's own dialogs.
 *
 * An interface mod restyles the game's windows in one of two ways: it replaces the
 * game's pictures, or it replaces whole layouts with its own pictures in them (then
 * the game's pictures stay as they are). A window of BetterCAS drawn with the game's
 * pictures follows the first kind only (seen in game: our menu and buttons stayed the
 * game's blue under a theme of the second kind). What follows every theme is a window
 * the game shows itself, from its own layouts: every theme restyles the dialogs.
 *
 * So the panels and buttons of BetterCAS are taken from copies of the game's dialogs:
 * a copy of the dialog is loaded (never shown), the piece is moved out of it into our
 * window, at the place of our own piece, which is hidden. Each helper returns null when
 * the game's dialog is not as expected: the caller then keeps its own piece.
 *
 * The copies of the dialogs stay loaded while their pieces are in use, and are shut down
 * when Create-a-Sim closes (Release, from BetterCASMemory): the windows that hold their
 * pieces belong to that Create-a-Sim and are gone by then. A piece put in a window that
 * lives on (the swatches box) is borrowed with 'keep': its dialog is never shut down.
 */
using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    internal static class BetterCASBorrow
    {
        // The game's "OK / Cancel" dialog: its OK button (TwoButtonDialog.ControlID.kOKButtonID).
        private const string ButtonDialog = "TwoButtonDialog";
        private const int ButtonDialogExport = 0x00010000;
        private const uint OkButtonId = 2U;

        // The game's tutorial dialog: the frame around its text (the window with no
        // name whose area holds the text), and the text itself for the theme's text colour.
        private const string FrameDialog = "TutorialetteDialog";
        private const int FrameDialogExport = 2;
        private const uint BodyTextId = 9U;        // the body text: the frame is the window around it
        private const uint CounterTextId = 4U;     // the page counter: a text every theme gives a colour of its own
        private const string TitleDialog = "MultiLineStringInputDialog";   // a title the themes recolour (by its shade)
        private const int TitleDialogExport = 0x1000;
        private const uint TitleTextId = 5U;

        // The dialogs stay loaded: the pieces taken out of them belong to them (held here: a
        // Layout object nobody holds frees its layout when it is collected). Those of this
        // Create-a-Sim are shut down when it closes (Release); the kept ones never.
        private static readonly List<Layout> sLayouts = new List<Layout>();
        private static readonly List<Layout> sKeptLayouts = new List<Layout>();

        // A button of the game's dialog, put in 'into' at 'area'. Null if not available.
        internal static Button Button(WindowBase into, Rect area)
        {
            try
            {
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(ButtonDialog, 0U));
                WindowBase dialog = layout != null ? layout.GetWindowByExportID(ButtonDialogExport) : null;
                Button button = dialog != null ? dialog.GetChildByID(OkButtonId, true) as Button : null;
                if (button == null)
                {
                    Drop(layout);
                    return null;
                }
                RememberAnchors(button, false);
                Move(button, into);
                Put(button, area);
                button.Caption = string.Empty;
                button.Visible = true;
                button.Enabled = true;
                sLayouts.Add(layout);
                return button;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBorrow.Button", bcError);
                return null;
            }
        }

        // Same button, for a window that is not part of Create-a-Sim (the Sim's identity
        // panel, in Live mode): the copy of the dialog goes in 'holder', and the caller drops
        // it (Drop) once its window is gone. 'size' is the button's own size in the game's
        // dialog; the caller places the button with Put.
        internal static Button Button(WindowBase into, List<Layout> holder, out Vector2 size)
        {
            size = new Vector2(0f, 0f);
            try
            {
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(ButtonDialog, 0U));
                WindowBase dialog = layout != null ? layout.GetWindowByExportID(ButtonDialogExport) : null;
                Button button = dialog != null ? dialog.GetChildByID(OkButtonId, true) as Button : null;
                if (button == null)
                {
                    Drop(layout);
                    return null;
                }
                Rect own = button.Area;
                size = new Vector2(own.Width, own.Height);
                // Live mode has no Create-a-Sim exit (Release) to clear the list: the buttons
                // of the windows already closed are forgotten here.
                ForgetDisposed();
                RememberAnchors(button, false);
                Move(button, into);
                button.Caption = string.Empty;
                button.Visible = true;
                button.Enabled = true;
                holder.Add(layout);
                return button;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBorrow.Button", bcError);
                return null;
            }
        }

        // The frame of the game's dialog, put in 'into' at 'area'. Null if not available.
        internal static WindowBase Frame(WindowBase into, Rect area)
        {
            return Frame(into, area, false);
        }

        // 'keep': 'into' outlives Create-a-Sim, the dialog of the frame is never shut down.
        private static WindowBase Frame(WindowBase into, Rect area, bool keep)
        {
            try
            {
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(FrameDialog, 0U));
                WindowBase dialog = layout != null ? layout.GetWindowByExportID(FrameDialogExport) : null;
                WindowBase frame = dialog != null ? FindFrame(dialog) : null;
                if (frame == null)
                {
                    Drop(layout);
                    return null;
                }
                // The frame keeps nothing of the dialog's own (it has no children in the
                // game's layout; a theme's version could).
                foreach (WindowBase child in Children(frame))
                {
                    child.Visible = false;
                }
                RememberAnchors(frame, keep);
                Move(frame, into);
                Put(frame, area);
                frame.Visible = true;
                (keep ? sKeptLayouts : sLayouts).Add(layout);
                return frame;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBorrow.Frame", bcError);
                return null;
            }
        }

        // The colour of the dialog's text under the theme in use (white if unknown).
        internal static Color TextColor()
        {
            try
            {
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(FrameDialog, 0U));
                WindowBase dialog = layout != null ? layout.GetWindowByExportID(FrameDialogExport) : null;
                Text text = dialog != null ? dialog.GetChildByID(CounterTextId, true) as Text : null;
                Color color = text != null ? text.TextColor : new Color(0U);   // not read: no colour
                Drop(layout);
                return color;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBorrow.TextColor", bcError);
                return new Color(0U);
            }
        }

        // The colour a theme gives a title: the title of a small input dialog, white tinted
        // by its shade (what the game and the themes do with titles). The colour seen is
        // the text colour times the shade.
        internal static Color TitleColor()
        {
            try
            {
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(TitleDialog, 0U));
                WindowBase dialog = layout != null ? layout.GetWindowByExportID(TitleDialogExport) : null;
                Text text = dialog != null ? dialog.GetChildByID(TitleTextId, true) as Text : null;
                Color color = text != null ? Times(text.TextColor, text.ShadeColor) : new Color(0U);   // not read: no colour
                Drop(layout);
                return color;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBorrow.TitleColor", bcError);
                return new Color(0U);
            }
        }

        internal static Color Times(Color a, Color b)
        {
            uint x = a.ARGB, y = b.ARGB, argb = 0U;
            for (int shift = 0; shift < 32; shift += 8)
            {
                uint c = (((x >> shift) & 0xffU) * ((y >> shift) & 0xffU) + 127U) / 255U;
                argb |= c << shift;
            }
            return new Color(argb);
        }

        // Replaces a panel of ours (a window drawn with a picture of the game) by the
        // dialog's frame: same parent, same place, same ID, and the panel's children
        // moved into the frame, so that everything found by ID keeps working. The panel
        // itself is hidden. Returns the frame, or null when the panel is kept.
        internal static WindowBase ReplacePanel(WindowBase panel)
        {
            return ReplacePanel(panel, false);
        }

        // 'keep': the panel is in a window that outlives Create-a-Sim (the swatches box,
        // made once for the whole game): its frame is not let go when Create-a-Sim closes.
        internal static WindowBase ReplacePanel(WindowBase panel, bool keep)
        {
            if (panel == null)
            {
                return null;
            }
            try
            {
                WindowBase parent = panel.Parent;
                if (parent == null)
                {
                    return null;
                }
                WindowBase frame = Frame(parent, panel.Area, keep);
                if (frame == null)
                {
                    return null;
                }
                foreach (WindowBase child in Children(panel))
                {
                    Move(child, frame);
                }
                uint id = panel.ID;
                bool shown = panel.Visible;
                panel.ID = 0U;
                panel.Visible = false;
                frame.ID = id;
                frame.Visible = shown;
                return frame;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBorrow.ReplacePanel", bcError);
                return null;
            }
        }

        // A borrowed piece keeps the anchors of its dialog. For a piece anchored to the
        // bottom edge (a dialog's button), the game takes the y values of its Area as
        // counted from the bottom of its window: an area given with ordinary values is
        // drawn lower by the window's whole height, while it reads back as given (seen in
        // game, whatever was tried around it). In the game's layouts such a piece has
        // negative y values; the same goes for x and the right edge. So the anchors of a
        // piece are told from the signs of its area as it comes out of the dialog, and
        // Put gives an area in the convention the piece expects.
        private sealed class Anchors
        {
            internal WindowBase Window;
            internal bool Bottom;
            internal bool Right;
            internal bool Kept;      // a piece of a window that outlives Create-a-Sim
        }

        private static readonly List<Anchors> sAnchors = new List<Anchors>();

        private static void RememberAnchors(WindowBase window, bool kept)
        {
            Rect area = window.Area;
            Anchors anchors = new Anchors();
            anchors.Window = window;
            anchors.Bottom = area.TopLeft.y < 0f || area.BottomRight.y <= 0f;
            anchors.Right = area.TopLeft.x < 0f || area.BottomRight.x <= 0f;
            anchors.Kept = kept;
            sAnchors.Add(anchors);
        }

        private static void ForgetDisposed()
        {
            for (int i = sAnchors.Count - 1; i >= 0; i--)
            {
                if (sAnchors[i].Window == null || sAnchors[i].Window.Disposed)
                {
                    sAnchors.RemoveAt(i);
                }
            }
        }

        // Compared with ==: the game can hand back a NEW C# object for the same window (it
        // keeps the objects of the last 100 plain windows only); == compares the window behind.
        private static Anchors AnchorsOf(WindowBase window)
        {
            for (int i = sAnchors.Count - 1; i >= 0; i--)
            {
                if (sAnchors[i].Window == window)
                {
                    return sAnchors[i];
                }
                if (sAnchors[i].Window.Disposed)
                {
                    sAnchors.RemoveAt(i);
                }
            }
            return null;
        }

        // Gives a borrowed piece the area 'wanted' (ordinary values, from the top left of
        // its window), in the convention its anchors expect. Works for any window: one
        // that is not borrowed is given the area as it is.
        internal static void Put(WindowBase window, Rect wanted)
        {
            if (window == null)
            {
                return;
            }
            try
            {
                if (window.Disposed)
                {
                    return;
                }
                Anchors anchors = AnchorsOf(window);
                WindowBase parent = window.Parent;
                float dx = 0f;
                float dy = 0f;
                if (anchors != null && parent != null && !parent.Disposed)
                {
                    Rect room = parent.Area;
                    dx = anchors.Right ? -room.Width : 0f;
                    dy = anchors.Bottom ? -room.Height : 0f;
                }
                window.Area = new Rect(wanted.TopLeft.x + dx, wanted.TopLeft.y + dy,
                    wanted.BottomRight.x + dx, wanted.BottomRight.y + dy);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBorrow.Put", bcError);
            }
        }

        // The same for a window of the game's own screens that BetterCAS moves: one hung from
        // the bottom of its panel (negative y in the game's layout: the Colour and Delete
        // buttons of Makeup, the Colour button of the face paints and of Eyes) keeps that
        // convention wherever it goes. Given an ordinary place as it is, it was drawn under
        // the panel, out of sight, while its place read back as the one given.
        // Hung from the bottom only, it is not tied to the left of its panel either: the game
        // counts its x from where the panel's own x is counted (the window around the panel).
        // Seen in game: the two buttons of Makeup 60 px left of their place, its panel
        // being at x = 60; EA's own layouts give such buttons that way too.
        internal static void PutNative(WindowBase window, Rect wanted)
        {
            if (window == null || window.Disposed)
            {
                return;
            }
            WindowBase parent = window.Parent;
            float up = 0f;
            float across = 0f;
            if (parent != null && wanted.TopLeft.y >= 0f && window.Area.TopLeft.y < 0f)
            {
                Rect room = parent.Area;
                up = room.Height;
                across = room.TopLeft.x;
            }
            window.Area = new Rect(wanted.TopLeft.x + across, wanted.TopLeft.y - up,
                wanted.BottomRight.x + across, wanted.BottomRight.y - up);
        }

        // Its top left corner at 'x', 'y' (ordinary values, from the top left of its panel);
        // its size stays.
        internal static void PutNative(WindowBase window, float x, float y)
        {
            if (window == null || window.Disposed)
            {
                return;
            }
            Rect area = window.Area;
            PutNative(window, new Rect(x, y, x + area.Width, y + area.Height));
        }

        // IgnoreMouse is not exposed by every UI.dll version: set by reflection (a label
        // over a button must let the mouse through to it).
        internal static void IgnoreMouse(WindowBase window)
        {
            try
            {
                System.Reflection.PropertyInfo property = window.GetType().GetProperty("IgnoreMouse",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (property != null && property.CanWrite && property.PropertyType == typeof(bool))
                {
                    property.SetValue(window, true, null);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBorrow.IgnoreMouse", bcError);
            }
        }

        // Create-a-Sim is closing (BetterCASMemory.Release): the copies of the dialogs whose
        // pieces were in its windows are shut down, and their anchors forgotten. Those windows
        // are destroyed with their screens, but the game does not mark them as disposed:
        // nothing else would ever let these copies go. The kept ones (swatches box) stay.
        internal static void Release()
        {
            foreach (Layout layout in sLayouts)
            {
                Drop(layout);
            }
            sLayouts.Clear();
            for (int i = sAnchors.Count - 1; i >= 0; i--)
            {
                if (!sAnchors[i].Kept)
                {
                    sAnchors.RemoveAt(i);
                }
            }
        }

        // ---------------------------------------------------------------- helpers

        private static void Move(WindowBase window, WindowBase into)
        {
            WindowBase from = window.Parent;
            if (from != null)
            {
                from.RemoveChild(window);
            }
            into.AddChild(window);
        }

        private static List<WindowBase> Children(WindowBase window)
        {
            List<WindowBase> children = new List<WindowBase>();
            for (uint i = 0; i < 256U; i++)
            {
                WindowBase child = window.GetChildByIndex(i);
                if (child == null)
                {
                    break;
                }
                children.Add(child);
            }
            return children;
        }

        // The dialog's frame: the smallest window with no name whose area holds the
        // middle of the dialog's text.
        private static WindowBase FindFrame(WindowBase dialog)
        {
            Text text = dialog.GetChildByID(BodyTextId, true) as Text;
            if (text == null)
            {
                return null;
            }
            Vector2 middle = text.Area.Center();
            WindowBase best = null;
            float bestSize = float.MaxValue;
            foreach (WindowBase child in Children(dialog))
            {
                if (child.ID != 0U || child is Text)
                {
                    continue;
                }
                Rect area = child.Area;
                if (middle.x < area.TopLeft.x || middle.x > area.BottomRight.x
                    || middle.y < area.TopLeft.y || middle.y > area.BottomRight.y)
                {
                    continue;
                }
                float size = area.Width * area.Height;
                if (size < bestSize)
                {
                    best = child;
                    bestSize = size;
                }
            }
            return best;
        }

        // Shuts a layout down and frees it, as EA does when a screen closes (CASHair.Unload:
        // Shutdown, then Dispose). Also used by BetterCASGameIcons and BetterCASOwnIcons.
        internal static void Drop(Layout layout)
        {
            try
            {
                if (layout != null)
                {
                    layout.Shutdown();
                    layout.Dispose();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBorrow.Drop", bcError);
            }
        }
    }
}
