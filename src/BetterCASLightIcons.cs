// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * Light content icons: fewer windows on every catalog tile of Create-a-Sim.
     *
     * The game puts one element, CustomContentIcon, on every catalog tile. It shows the
     * custom content / Store mark and the icon of the item's pack. When a tile is made,
     * that element loads a layout holding one hidden window for every mark and every pack,
     * three times (large, small and tiny icons): dozens of windows per tile, and every
     * one of them is hidden again each time the tile gets another item (EA's HideAll).
     *
     * In Create-a-Sim, BetterCAS gives the element a light layout instead: for each of the
     * three sizes, ONE window for the content mark and ONE for the pack icon, whose
     * picture is set for the item shown. 11 windows in all.
     *
     * What they look like is read from the game, not written here:
     *   - the first CustomContentIcon made in Create-a-Sim keeps the game's own layout
     *     (whatever is installed: EA's, or a mod's). It is the model: the picture and the
     *     place of each of its marks are read once (ReadModel);
     *   - every later one is light and shows those same pictures at those same places.
     *   So a tile shows what it showed before. A mark the installed layout does not have
     *   is not shown here either.
     *   - anything unexpected in the model (a mark without a picture, marks that do not
     *     share one place...) and BetterCAS gives up for the session: every element then
     *     gets the game's layout, as before. The reason is in the report (bettercas_report).
     *
     * How: EA's CustomContentIcon.PreInit is replaced (same steps, read in UI.dll of game
     * 1.67; only the name of the layout it loads can differ), and the pictures are set
     * where EA shows the pack icon (ShowEPContentWindow, replaced in BetterCASPackBadges).
     * Outside Create-a-Sim (Buy, Build, the main menu...) the element is the game's.
     *
     * "bettercas_lighticons" in the cheat console switches this off and on (for the
     * elements made afterwards), to compare.
     *
     * Kept in its own file. Layouts: BetterCASContentIcon (pack icon on the left) and
     * BetterCASContentIconRight (pack icon on the right), chosen from the model.
     */
    internal static class BetterCASLightIcons
    {
        private const string GameLayout = "CustomContentIcon";
        private const string LightLayoutLeft = "BetterCASContentIcon";
        private const string LightLayoutRight = "BetterCASContentIconRight";

        private const uint EaControlKey = 0x06749500U;   // CustomContentIcon.kControlKey
        private const uint HotspotId = 0x06749600U;
        private const uint FirstSizeId = 0x06749601U;    // large; +1 small; +2 tiny
        private const uint LocalNumber = 4U;             // kLocalUserCreated
        private const uint LocalId = EaControlKey | LocalNumber;
        private const uint FirstPackNumber = 7U;         // EA: pack windows are numbered from 7
        private const uint Ep5Number = 16U;              // the pack EA can treat as base content
        private const uint PackId = 0x0BCA2C01U;         // the pack window of the light layouts
        private const int Sizes = 3;
        private const int ModelTriesMax = 40;

        // The side, in pixels, of the marks of the light layouts (large, small, tiny).
        private static readonly float[] Side = new float[] { 24f, 18f, 9f };

        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly FieldInfo HolderField = typeof(CustomContentIcon).GetField("mHolder", AnyInstance);
        private static readonly FieldInfo HotspotField = typeof(CustomContentIcon).GetField("mHotspot", AnyInstance);
        private static readonly FieldInfo IconSizesField = typeof(CustomContentIcon).GetField("mIconSizes", AnyInstance);
        private static readonly FieldInfo LocalWindowsField = typeof(CustomContentIcon).GetField("mLocalWindows", AnyInstance);
        private static readonly FieldInfo LocalUserField = typeof(CustomContentIcon).GetField("mLocalUser", AnyInstance);
        private static readonly FieldInfo TreatEp5AsBaseField = typeof(CustomContentIcon).GetField("mTreatEP5AsBase", AnyInstance);
        private static readonly MethodInfo UpdateSizeMethod = typeof(CustomContentIcon).GetMethod("UpdateSize",
            AnyInstance, null, Type.EmptyTypes, null);

        // Where a mark sits in its size window: from the left or the right edge, and from
        // the bottom edge.
        private sealed class Spot
        {
            public bool Left;
            public float X;      // Left: from the left edge. Otherwise: from the right edge (negative).
            public float Top;    // from the bottom edge (negative)
            public float Width;
            public float Height;
        }

        // Kept on the pack window of a light size window (its Tag): the pictures the two
        // windows of that size hold now, so a picture is only set when it changes.
        private sealed class Slot
        {
            public int MarkKey;
            public int PackKey;
        }

        private static bool sOff;                 // bettercas_lighticons
        private static string sGaveUp;            // why, or null
        private static bool sAnyLight;
        private static int sLightMade;
        private static int sGameMade;
        private static bool sLogged;

        // The model, read from the game's own layout.
        private static bool sModelRead;
        private static int sModelTries;
        private static bool sPacksOnRight;
        private static Dictionary<int, UIImage> sPictures = new Dictionary<int, UIImage>();
        private static Spot[] sMarkSpots = new Spot[Sizes];
        private static Spot[] sPackSpots = new Spot[Sizes];
        private static bool[] sMoveMark = new bool[Sizes];   // not where the light layout puts it
        private static bool[] sMovePack = new bool[Sizes];

        private static UIEventHandler<UIAreaChangeEventArgs> sOnAreaChange;

        // ---- switches -----------------------------------------------------------------

        internal static bool Off
        {
            get { return sOff; }
        }

        internal static void ToggleOff()
        {
            sOff = !sOff;
        }

        // Create-a-Sim is closing: the pictures of the model are given back. The next
        // Create-a-Sim reads its model again.
        internal static void Forget()
        {
            sModelRead = false;
            sModelTries = 0;
            sPictures = new Dictionary<int, UIImage>();
        }

        // For the report file.
        internal static string Describe()
        {
            string text = sOff ? "OFF (bettercas_lighticons)" : "on";
            text += "; light elements made: " + sLightMade + "; game elements made in Create-a-Sim: " + sGameMade;
            if (sGaveUp != null)
            {
                text += "; GAVE UP: " + sGaveUp;
            }
            else if (sModelRead)
            {
                text += "; model read: " + sPictures.Count + " pictures, pack icons on the "
                    + (sPacksOnRight ? "right" : "left");
                for (int i = 0; i < Sizes; i++)
                {
                    if (sMoveMark[i] || sMovePack[i])
                    {
                        text += "; size " + i + " moved (mark " + SpotText(sMarkSpots[i]) + ", pack " + SpotText(sPackSpots[i]) + ")";
                    }
                }
            }
            else
            {
                text += "; model not read (" + sModelTries + " tries; read when Create-a-Sim makes its first tile)";
            }
            return text;
        }

        private static void GiveUp(string why)
        {
            if (sGaveUp == null)
            {
                sGaveUp = why;
                BetterCASLog.Error("BetterCASLightIcons", new Exception("Light content icons switched off for this session: " + why));
            }
        }

        // ---- EA's CustomContentIcon.PreInit ---------------------------------------------

        // The element was just made: it loads its layout and finds its windows.
        internal static void PreInit(CustomContentIcon icon)
        {
            if (icon == null)
            {
                return;
            }
            WindowBase holder = null;
            bool light = false;
            bool inCreateASim = false;
            try
            {
                inCreateASim = !sOff && sGaveUp == null && BetterCASPackBadges.InCreateASim();
                if (inCreateASim && sModelRead)
                {
                    holder = Load(icon, sPacksOnRight ? LightLayoutRight : LightLayoutLeft);
                    if (holder != null && holder.GetChildByID(FirstSizeId, false) != null)
                    {
                        light = true;
                    }
                    else
                    {
                        GiveUp("the layout " + (sPacksOnRight ? LightLayoutRight : LightLayoutLeft) + " was not found (older package?)");
                        if (holder != null)
                        {
                            icon.DestroyChild(holder);
                            holder = null;
                        }
                    }
                }
            }
            catch (Exception bcError)
            {
                GiveUp(bcError.Message);
                light = false;
                holder = null;
                try
                {
                    // Whatever the light layout left in the element goes, before EA's layout.
                    WindowBase stray = icon.GetChildByIndex(0U);
                    if (stray != null)
                    {
                        icon.DestroyChild(stray);
                    }
                }
                catch (Exception)
                {
                }
            }

            try
            {
                if (!light)
                {
                    holder = Load(icon, GameLayout);
                }
                if (light)
                {
                    sLightMade++;
                    sAnyLight = true;
                }
                Wire(icon, holder, light);
                if (!light && inCreateASim)
                {
                    sGameMade++;
                    if (!sModelRead && sGaveUp == null)
                    {
                        ReadModel(icon);
                    }
                }
            }
            catch (Exception bcError)
            {
                if (!sLogged)
                {
                    sLogged = true;
                    BetterCASLog.Error("BetterCASLightIcons.PreInit", bcError);
                }
            }
        }

        private static WindowBase Load(CustomContentIcon icon, string layout)
        {
            UIManager.LoadLayoutAndAddToWindow(ResourceKey.CreateUILayoutKey(layout, 0U), icon);
            return icon.GetChildByIndex(0U);
        }

        // EA's steps after the layout is loaded, in EA's order.
        private static void Wire(CustomContentIcon icon, WindowBase holder, bool light)
        {
            HolderField.SetValue(icon, holder);
            if (holder == null)
            {
                return;
            }
            HotspotField.SetValue(icon, holder.GetChildByID(HotspotId, false));
            WindowBase[] sizes = IconSizesField.GetValue(icon) as WindowBase[];
            WindowBase[] locals = LocalWindowsField.GetValue(icon) as WindowBase[];
            if (sizes == null || locals == null)
            {
                return;
            }
            for (int i = 0; i < Sizes && i < sizes.Length; i++)
            {
                sizes[i] = holder.GetChildByID(FirstSizeId + (uint)i, false);
            }

            object localValue = (object)LocalUserField != null ? LocalUserField.GetValue(icon) : null;
            bool localUser = localValue is bool && (bool)localValue;   // EA's mLocalUser
            uint category = (uint)icon.ContentType;
            for (int i = 0; i < Sizes && i < sizes.Length && i < locals.Length; i++)
            {
                WindowBase size = sizes[i];
                if (size == null)
                {
                    continue;
                }
                locals[i] = size.GetChildByID(LocalId, false);
                if (light)
                {
                    if (sMoveMark[i] && locals[i] != null)
                    {
                        Place(locals[i], size, sMarkSpots[i]);
                    }
                    if (sMovePack[i])
                    {
                        WindowBase pack = size.GetChildByID(PackId, false);
                        if (pack != null)
                        {
                            Place(pack, size, sPackSpots[i]);
                        }
                    }
                }
                if (localUser)
                {
                    if (locals[i] != null)
                    {
                        locals[i].Visible = true;
                    }
                    if (light)
                    {
                        BetterCASPackBadges.ShowGameBadge(icon, size);
                    }
                    else
                    {
                        WindowBase pack = size.GetChildByID(EaControlKey | PackNumber(category), false);
                        if (pack != null)
                        {
                            pack.Visible = true;
                        }
                    }
                }
                else
                {
                    WindowBase mark = size.GetChildByID(EaControlKey | (category & 7U), false);
                    if (mark != null)
                    {
                        mark.Visible = true;
                    }
                    BetterCASPackBadges.ShowGameBadge(icon, size);
                }
            }

            if (sOnAreaChange == null)
            {
                sOnAreaChange = OnIconAreaChange;
            }
            icon.AreaChange += sOnAreaChange;
            UpdateSize(icon);
        }

        // EA's OnAreaChange: the element changed size, another of the three sizes may show.
        private static void OnIconAreaChange(WindowBase sender, UIAreaChangeEventArgs eventArgs)
        {
            UpdateSize(sender as CustomContentIcon);
        }

        private static void UpdateSize(CustomContentIcon icon)
        {
            try
            {
                if (icon != null && (object)UpdateSizeMethod != null)
                {
                    BetterCASCall.Invoke(UpdateSizeMethod, icon, null);
                }
            }
            catch (Exception bcError)
            {
                if (!sLogged)
                {
                    sLogged = true;
                    BetterCASLog.Error("BetterCASLightIcons.UpdateSize", bcError);
                }
            }
        }

        // EA's UIUtils.ExtractEPContentType.
        private static uint PackNumber(uint category)
        {
            return ((category & ~7U) >> 3) + 7U;
        }

        internal static bool TreatsEp5AsBase(CustomContentIcon icon)
        {
            if ((object)TreatEp5AsBaseField == null)
            {
                return false;
            }
            object value = TreatEp5AsBaseField.GetValue(icon);
            return value is bool && (bool)value;
        }

        // ---- the marks of a light element -------------------------------------------------

        // Called where EA shows the pack icon of one size window. false: this is not a light
        // element (the caller then does what EA does). hidePack: the option "Pack icons on
        // the pictures" is off.
        // EA hid every window of the element just before (HideAll): a window only has to
        // be shown, never hidden, here.
        internal static bool ShowMarks(CustomContentIcon icon, WindowBase sizeWindow, bool hidePack)
        {
            if (!sAnyLight)
            {
                return false;
            }
            WindowBase pack = sizeWindow.GetChildByID(PackId, false);
            if (pack == null)
            {
                return false;
            }
            int size = (int)sizeWindow.ID - (int)FirstSizeId;
            if (size < 0 || size >= Sizes)
            {
                return true;
            }
            uint category = (uint)icon.ContentType;

            // The content mark. EA already showed it for custom content (number 4); the other
            // marks (Store...) have no window of their own here: same window, their picture.
            uint markNumber = icon.Localuser ? LocalNumber : (category & 7U);
            int markKey = markNumber != 0U ? Key(size, markNumber) : 0;
            if (markKey != 0 && !sPictures.ContainsKey(markKey))
            {
                markKey = 0;
            }

            int packKey = 0;
            if (!hidePack)
            {
                uint packNumber = PackNumber(category);
                if (!(packNumber == Ep5Number && TreatsEp5AsBase(icon)))
                {
                    packKey = Key(size, packNumber);
                    if (!sPictures.ContainsKey(packKey))
                    {
                        packKey = 0;   // base game, or a pack the installed layout has no icon for
                    }
                }
            }
            if (markKey == 0 && packKey == 0)
            {
                return true;
            }

            Slot slot = pack.Tag as Slot;
            if (slot == null)
            {
                slot = new Slot();
                pack.Tag = slot;
            }
            if (markKey != 0)
            {
                WindowBase mark = sizeWindow.GetChildByID(LocalId, false);
                if (mark != null)
                {
                    slot.MarkKey = SetPicture(mark, slot.MarkKey, markKey);
                }
            }
            if (packKey != 0)
            {
                slot.PackKey = SetPicture(pack, slot.PackKey, packKey);
            }
            return true;
        }

        // size 0..2, number 1..255: never 0.
        private static int Key(int size, uint number)
        {
            return size * 65536 + (int)(number & 0xFFFFU);
        }

        // Shows the window with the picture of that key. Returns the key the window holds now.
        private static int SetPicture(WindowBase window, int shownKey, int key)
        {
            if (shownKey != key)
            {
                UIImage picture;
                if (!sPictures.TryGetValue(key, out picture) || picture == null)
                {
                    return shownKey;
                }
                Window plain = window as Window;
                ImageDrawable drawable = plain != null ? plain.Drawable as ImageDrawable : null;
                if (drawable == null)
                {
                    return shownKey;
                }
                drawable.Image = picture;
                window.Invalidate();
                shownKey = key;
            }
            window.Visible = true;
            return shownKey;
        }

        // ---- the model ------------------------------------------------------------------

        // icon: an element that just loaded the game's own layout, in Create-a-Sim.
        private static void ReadModel(CustomContentIcon icon)
        {
            try
            {
                sModelTries++;
                WindowBase[] sizes = IconSizesField.GetValue(icon) as WindowBase[];
                if (sizes == null || sizes.Length < Sizes)
                {
                    GiveUp("the element has no size windows");
                    return;
                }
                Dictionary<int, UIImage> pictures = new Dictionary<int, UIImage>();
                Spot[] marks = new Spot[Sizes];
                Spot[] packs = new Spot[Sizes];
                for (int i = 0; i < Sizes; i++)
                {
                    WindowBase size = sizes[i];
                    if (size == null)
                    {
                        GiveUp("the game's layout has no size window " + i);
                        return;
                    }
                    Rect group = size.Area;
                    float width = group.Width;
                    float height = group.Height;
                    bool hasLocal = false;
                    for (uint index = 0U; index < 500U; index++)
                    {
                        WindowBase child = size.GetChildByIndex(index);
                        if (child == null)
                        {
                            break;
                        }
                        uint id = child.ID;
                        if ((id & 0xFFFFFF00U) != EaControlKey)
                        {
                            continue;   // not a mark EA's code ever shows
                        }
                        uint number = id & 0xFFU;
                        if (number == 0U)
                        {
                            continue;
                        }
                        Window plain = child as Window;
                        ImageDrawable drawable = plain != null ? plain.Drawable as ImageDrawable : null;
                        UIImage picture = drawable != null ? drawable.Image : null;
                        if (picture == null)
                        {
                            GiveUp("mark " + number + " of size " + i + " has no picture that can be read");
                            return;
                        }
                        Rect area = child.Area;
                        Spot spot = SpotOf(area, width, height);
                        if (spot == null)
                        {
                            // The side cannot be told from this element: another one will do.
                            if (sModelTries >= ModelTriesMax)
                            {
                                GiveUp("the side of mark " + number + " of size " + i + " could not be told ("
                                    + sModelTries + " elements tried; it sits at " + area.TopLeft.x + "," + area.TopLeft.y
                                    + " " + area.Width + "x" + area.Height + " in " + width + "x" + height + ")");
                            }
                            return;
                        }
                        if (spot.Top + spot.Height > 1f)
                        {
                            GiveUp("mark " + number + " of size " + i + " is not held by the bottom edge (" + SpotText(spot) + ")");
                            return;
                        }
                        bool isPack = number >= FirstPackNumber;
                        Spot known = isPack ? packs[i] : marks[i];
                        if (known == null)
                        {
                            if (isPack)
                            {
                                packs[i] = spot;
                            }
                            else
                            {
                                marks[i] = spot;
                            }
                        }
                        else if (!SameSpot(known, spot))
                        {
                            GiveUp("the " + (isPack ? "pack icons" : "content marks") + " of size " + i
                                + " do not share one place (" + SpotText(known) + " and " + SpotText(spot) + ")");
                            return;
                        }
                        pictures[Key(i, number)] = picture;
                        if (number == LocalNumber)
                        {
                            hasLocal = true;
                        }
                    }
                    if (!hasLocal || marks[i] == null)
                    {
                        GiveUp("the game's layout has no custom content mark in size " + i);
                        return;
                    }
                    if (marks[i].Left)
                    {
                        GiveUp("the content marks of size " + i + " are on the left (" + SpotText(marks[i]) + ")");
                        return;
                    }
                }

                bool anyPack = false;
                bool packsOnRight = false;
                for (int i = 0; i < Sizes; i++)
                {
                    if (packs[i] == null)
                    {
                        continue;
                    }
                    if (!anyPack)
                    {
                        anyPack = true;
                        packsOnRight = !packs[i].Left;
                    }
                    else if (packsOnRight == packs[i].Left)
                    {
                        GiveUp("the pack icons are not on the same side in the three sizes");
                        return;
                    }
                }

                for (int i = 0; i < Sizes; i++)
                {
                    sMoveMark[i] = !IsLayoutSpot(marks[i], false, Side[i]);
                    sMovePack[i] = packs[i] != null && !IsLayoutSpot(packs[i], !packsOnRight, Side[i]);
                }
                sMarkSpots = marks;
                sPackSpots = packs;
                sPacksOnRight = packsOnRight;
                sPictures = pictures;
                sModelRead = true;
            }
            catch (Exception bcError)
            {
                GiveUp("reading the game's layout failed: " + bcError.Message);
            }
        }

        // null: the window is as far from both edges, its side cannot be told.
        private static Spot SpotOf(Rect area, float groupWidth, float groupHeight)
        {
            float left = area.TopLeft.x;
            float top = area.TopLeft.y;
            float width = area.Width;
            float height = area.Height;
            float fromLeft = Math.Abs(left);
            float fromRight = Math.Abs(groupWidth - (left + width));
            if (Math.Abs(fromLeft - fromRight) < 0.5f)
            {
                return null;
            }
            Spot spot = new Spot();
            spot.Left = fromLeft < fromRight;
            spot.X = spot.Left ? left : left - groupWidth;
            spot.Top = top - groupHeight;
            spot.Width = width;
            spot.Height = height;
            return spot;
        }

        private static bool SameSpot(Spot a, Spot b)
        {
            return a.Left == b.Left && Near(a.X, b.X) && Near(a.Top, b.Top)
                && Near(a.Width, b.Width) && Near(a.Height, b.Height);
        }

        // Is it where the light layout already puts its window (a square in the corner)?
        private static bool IsLayoutSpot(Spot spot, bool left, float side)
        {
            return spot.Left == left && Near(spot.X, left ? 0f : -side) && Near(spot.Top, -side)
                && Near(spot.Width, side) && Near(spot.Height, side);
        }

        private static bool Near(float a, float b)
        {
            return Math.Abs(a - b) < 0.75f;
        }

        private static string SpotText(Spot spot)
        {
            if (spot == null)
            {
                return "none";
            }
            return (spot.Left ? "left " : "right ") + spot.X + ", bottom " + spot.Top + ", " + spot.Width + "x" + spot.Height;
        }

        // The model's place for a window of a light element (only when the light layout does
        // not already put it there).
        private static void Place(WindowBase window, WindowBase sizeWindow, Spot spot)
        {
            if (spot == null)
            {
                return;
            }
            Rect group = sizeWindow.Area;
            float x = spot.Left ? spot.X : group.Width + spot.X;
            float y = group.Height + spot.Top;
            window.Area = new Rect(x, y, x + spot.Width, y + spot.Height);
        }
    }

    // Replaces EA's CustomContentIcon.PreInit (public virtual, no parameter).
    [TypePatch(typeof(CustomContentIcon))]
    public class CustomContentIconLightLayoutPatch
    {
        public void PreInit()
        {
            BetterCASLightIcons.PreInit((CustomContentIcon)(object)this);
        }
    }
}
