// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * BetterCAS badge on the catalog tiles of BetterCAS's own items (the Babyborn
     * wardrobe and diaper bodies).
     *
     * The game marks every item that is not its own with its round custom content badge
     * (bottom right of the tile). For BetterCAS's own items a small "BetterCAS" button
     * covers it, so the player sees which clothes come from BetterCAS.
     *
     * The badge is the game's own button, borrowed from the game's OK / Cancel dialog
     * (BetterCASBorrow.Button, as the Apply button of the outfit copy): its frame, its
     * caption colours and its font are those of the interface installed (the theme's when
     * a UI mod restyles the dialog). Nothing of its look is drawn or written here. It lets
     * the mouse through to the tile.
     *
     * How: the catalogs already visit every tile on screen for the favourite hearts
     * (BetterCASFavorites.Mark). For a tile showing one of our items, the badge is put in
     * the size window of the tile's content element (large or small; the tiny one keeps
     * the game's mark) that shows the game's custom content mark, its right end on the
     * mark. Hidden while the game's mark is hidden and when the tile gets another item.
     * Nothing of the game's mark is changed.
     *
     * Only display: nothing is written to the Sim, the outfit or the save.
     */
    internal static class BetterCASOwnBadge
    {
        private const uint FirstSizeId = 0x06749601U;   // CustomContentIcon: large; +1 small; +2 tiny
        private const uint MarkId = 0x06749504U;        // its custom content mark
        private const uint CasPartType = 0x034AEECBU;
        private const int BadgedSizes = 2;              // large and small
        private const float WidthPerHeight = 3.4f;      // room for "BetterCAS"
        private const float MinHeight = 22f;            // the caption's height, at least

        // The CAS parts of BetterCAS.
        private static readonly Dictionary<ulong, bool> OurParts = new Dictionary<ulong, bool>
        {
            { 0x4585122306FC3709UL, true },   // baby top, nude
            { 0x6ECA452B4B1BF6A3UL, true },   // baby top, T-shirt
            { 0xB3FD49E6BFDD6094UL, true },   // baby bottom, diaper
            { 0x1FBDFB482DED538BUL, true },   // baby bottom, pants
            { 0xBBF01B611DDFB443UL, true },   // baby body, onesie
            { 0xE4B03E94DFC9B1ADUL, true },   // baby shoes, socks
            { 0x2C579B59677B6CC7UL, true },   // baby shoes, booties
            { 0x7975DF5B32EDB1FDUL, true },   // baby boy diaper body
            { 0x0BF9C6A278843CAAUL, true },   // baby girl diaper body
        };

        // Tiles that showed one of our items at least once (few: 9 items). One badge per
        // tile, moved to the size window on view.
        private sealed class Entry
        {
            public WindowBase[] Sizes = new WindowBase[BadgedSizes];
            public Button Badge;
            public WindowBase Holder;   // the size window the badge is in now
            public Rect Area;           // the area given last
        }

        private static readonly Dictionary<WindowBase, Entry> sTiles = new Dictionary<WindowBase, Entry>();
        private static bool sFailed;
        private static string sCaption;

        // Test 2f showed no badge: what the badge meets is written to the Babyborn log, each
        // distinct line once (at most 60 a session).
        private static readonly Dictionary<string, bool> sSaid = new Dictionary<string, bool>();

        private static void Say(string text)
        {
            if (sSaid.Count < 60 && !sSaid.ContainsKey(text))
            {
                sSaid[text] = true;
                BetterCASBabyLog.Step("BADGE", text);
            }
        }

        internal static bool IsOurs(ResourceKey key)
        {
            return key.TypeId == CasPartType && OurParts.ContainsKey(key.InstanceId);
        }

        // Called for every tile on screen, with the key of the item it shows (or invalid).
        internal static void Mark(WindowBase tile, ResourceKey key)
        {
            if (sFailed || tile == null)
            {
                return;
            }
            try
            {
                bool ours = IsOurs(key);
                if (ours)
                {
                    Say("our item " + key.InstanceId.ToString("X16") + " on a tile " + tile.GetType().Name + " 0x" + tile.ID.ToString("X"));
                }
                Entry entry;
                if (!sTiles.TryGetValue(tile, out entry))
                {
                    if (!ours)
                    {
                        return;
                    }
                    entry = new Entry();
                    sTiles[tile] = entry;
                }
                Update(tile, entry, ours);
            }
            catch (Exception bcError)
            {
                sFailed = true;   // display only: off for the rest of this Create-a-Sim
                Say("error: " + bcError.GetType().Name + ": " + bcError.Message);
                BetterCASLog.Error("BetterCASOwnBadge.Mark", bcError);
            }
        }

        private static void Update(WindowBase tile, Entry entry, bool ours)
        {
            Button badge = entry.Badge;
            if (badge != null && badge.Disposed)
            {
                badge = null;
                entry.Badge = null;
                entry.Holder = null;
            }

            // The size window whose game's mark is on view.
            WindowBase holder = null;
            WindowBase mark = null;
            if (ours)
            {
                for (int i = 0; i < BadgedSizes && holder == null; i++)
                {
                    WindowBase size = entry.Sizes[i];
                    if (size == null || size.Disposed)
                    {
                        size = tile.GetChildByID(FirstSizeId + (uint)i, true);
                        entry.Sizes[i] = size;
                    }
                    WindowBase sizeMark = size != null ? size.GetChildByID(MarkId, false) : null;
                    Say("size " + i + ": " + (size == null ? "not found" : (size.Visible ? "shown" : "hidden")
                        + ", mark " + (sizeMark == null ? "not found" : (sizeMark.Visible ? "shown" : "hidden") + " " + sizeMark.Area)));
                    if (size == null || !size.Visible)
                    {
                        continue;
                    }
                    if (sizeMark != null && sizeMark.Visible)
                    {
                        holder = size;
                        mark = sizeMark;
                    }
                }
            }
            if (holder == null)
            {
                if (badge != null && badge.Visible)
                {
                    badge.Visible = false;
                }
                return;
            }

            if (badge == null)
            {
                badge = BetterCASBorrow.Button(holder, new Rect(0f, 0f, 1f, 1f));
                if (badge == null)
                {
                    sFailed = true;   // the game's dialog could not be borrowed: no badge
                    BetterCASLog.Note("BetterCASOwnBadge.Update", "The game's dialog button could not be borrowed: no BetterCAS badge on the tiles.");
                    return;
                }
                Say("badge borrowed into size window 0x" + holder.ID.ToString("X") + " " + holder.Area);
                badge.Caption = Caption();
                badge.TooltipText = string.Empty;
                BetterCASBorrow.IgnoreMouse(badge);   // clicks and the mouse go to the tile
                entry.Badge = badge;
                entry.Holder = holder;
                entry.Area = new Rect(0f, 0f, 0f, 0f);
            }
            else if (entry.Holder != holder)
            {
                WindowBase from = badge.Parent;
                if (from != null)
                {
                    from.RemoveChild(badge);
                }
                holder.AddChild(badge);
                entry.Holder = holder;
                entry.Area = new Rect(0f, 0f, 0f, 0f);
            }

            // The mark's place from the top left of its size window (its layout counts it
            // from the bottom right: negative values), then the badge's, right end on it.
            Rect room = holder.Area;
            Rect m = mark.Area;
            float dx = m.TopLeft.x < 0f || m.BottomRight.x <= 0f ? room.Width : 0f;
            float dy = m.TopLeft.y < 0f || m.BottomRight.y <= 0f ? room.Height : 0f;
            float right = m.BottomRight.x + dx;
            float bottom = m.BottomRight.y + dy;
            float height = Math.Max(m.Height, MinHeight);
            Rect wanted = new Rect(right - height * WidthPerHeight, bottom - height, right, bottom);
            if (!(wanted.TopLeft.x == entry.Area.TopLeft.x && wanted.TopLeft.y == entry.Area.TopLeft.y
                && wanted.BottomRight.x == entry.Area.BottomRight.x && wanted.BottomRight.y == entry.Area.BottomRight.y))
            {
                entry.Area = wanted;
                BetterCASBorrow.Put(badge, wanted);
                badge.MoveToFront();   // above the game's mark
                Say("badge placed " + wanted + ", area now " + badge.Area + ", visible " + badge.Visible);
            }
            if (!badge.Visible)
            {
                badge.Visible = true;
            }
        }

        private static string Caption()
        {
            if (sCaption == null)
            {
                sCaption = "BetterCAS";   // the mod's name: the same in every language
            }
            return sCaption;
        }

        // Leaving Create-a-Sim: the tiles go with it (the borrowed buttons' dialogs are
        // shut down by BetterCASBorrow.Release).
        internal static void Forget()
        {
            sTiles.Clear();
            sFailed = false;
            sSaid.Clear();
        }
    }
}
