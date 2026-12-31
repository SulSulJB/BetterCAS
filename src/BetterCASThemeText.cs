/*
 * BetterCAS - the texts of the screens in the interface theme's colours.
 *
 * The texts of BetterCAS's layouts (titles, page numbers, labels) have the game's blue
 * written in them, or none (then the game's default, a blue). An interface theme does
 * not touch a colour written in a layout: under a dark theme these texts stayed dark
 * blue on black (seen in game). A text is drawn in its TextColor tinted by its
 * ShadeColor: the titles of our layouts (and of the game's) are white texts tinted
 * blue, and a theme recolours a title by its shade (seen in the themes' layouts).
 *
 * Two colours are read from dialogs the themes recolour (BetterCASBorrow): the title
 * colour (a title tinted by its shade) and the text colour (a dialog's page counter).
 * Every text of our screens gets them: a title (white tinted with the game's title
 * blue) the title colour, the other blue texts (by their colour or their shade) the
 * text colour. Without a theme both are the game's own: nothing is touched. Buttons
 * draw their own caption and cannot change colour: they keep the layout's.
 *
 * The screens made once at the entry into Create-a-Sim are done then (Apply on each
 * singleton); a panel the game makes again at each opening (face panels, Eyebrows,
 * Beard) is done where BetterCAS binds it; BetterCAS's own windows when they are made.
 * The game gives a text its colour back now and then (seen: white, then blue again):
 * every window done is done again every half second while on view, and the screens
 * of the game are looked up again every two seconds for those opened since.
 */
using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    internal static class BetterCASThemeText
    {
        // The blues of the texts of our layouts (and of the game's texts they copy).
        private static readonly uint[] OurBlues = new uint[]
        {
            0xff163996U, 0xff444eaaU, 0xff112e83U, 0xff002d74U, 0xff000591U, 0xff486cc7U,
            0xff58759eU, 0xff494044U, 0xff222b4dU, 0xff03102fU, 0xff0b246eU, 0xff0a2366U, 0xff4c69c4U
        };

        private const uint TitleShade = 0xff163996U;    // the shade of the game's titles (white text tinted)
        private const uint ScreenTitleId = 0x05dbcf01U; // the game's title text of a screen (Clothing: blue by its colour)
        private const uint OutfitsTitleId = 0x0BCA2502U;    // our panels' titles
        private const uint CategoryTitleId = 0x0BCA2602U;
        private const uint GameText = 0xff101e4cU;      // the game's own text colour of the dialog read
        private const uint GameTitle = 0xff0b246eU;     // the game's own title colour of the dialog read
        private static readonly Color White = new Color(0xffffffffU);

        private static bool sInkKnown;
        private static Color sInk;
        private static Color sTitleInk;
        private static bool sThemed;

        // The theme's text colour, found once per Create-a-Sim session (Forget at the exit).
        internal static Color Ink()
        {
            Read();
            return sInk;
        }

        // The theme's title colour.
        internal static Color TitleInk()
        {
            Read();
            return sTitleInk;
        }

        // Whether an interface theme recolours the game's dialogs. Without one the
        // colours read are the game's own: nothing is recoloured, the game looks as it does.
        internal static bool Themed()
        {
            Read();
            return sThemed;
        }

        private static void Read()
        {
            if (sInkKnown)
            {
                return;
            }
            sInk = BetterCASBorrow.TextColor();
            sTitleInk = BetterCASBorrow.TitleColor();
            // A colour that could not be read (alpha 0) is no theme: nothing is recoloured.
            sThemed = sInk.Alpha != 0 && sTitleInk.Alpha != 0 && (sInk.ARGB != GameText || sTitleInk.ARGB != GameTitle);
            sInkKnown = true;
        }

        // The side sheet of Create-a-Sim is gone (BetterCASHideListCornerButton): at the exit,
        // or for a part of Create-a-Sim that has none (the family screen, Create-a-Style...).
        internal static void Forget()
        {
            BetterCASOwnIcons.Forget();
            BetterCASGameIcons.Forget();
            BetterCASTwinStyle.Forget();
            sTracked.Clear();
            sInkKnown = false;
            sThemed = false;
            sLateTicks = 0;
            sLateDone = false;
            sPeriodic = 0;
            sRescan = 0;
        }

        // Create-a-Sim has closed (BetterCASMemory.Release, after Forget): the labels and
        // icon copies of its screens are let go for good, their layouts shut down.
        internal static void Release()
        {
            try
            {
                BetterCASOwnIcons.Release();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASThemeText.Release (labels)", bcError);
            }
            try
            {
                BetterCASGameIcons.Release();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASThemeText.Release (icons)", bcError);
            }
            sTracked.Clear();
        }

        // A screen the game loads after the menu is made would be missed by the pass at
        // the entry: a second pass runs a moment later, from the catalogs' watch tick.
        private static int sLateTicks;
        private static bool sLateDone;

        internal static void LatePass()
        {
            if (sLateDone)
            {
                return;
            }
            // The tick runs every few frames: passes a moment in, then later and later
            // (a screen the game loads late), up to about four seconds in.
            sLateTicks++;
            if (sLateTicks == 1 || sLateTicks == 2 || sLateTicks == 4 || sLateTicks == 8 || sLateTicks == 16 || sLateTicks == 32)
            {
                ApplyToScreens();
                sLateDone = sLateTicks >= 32;
            }
        }

        // A blue (the game's text and icon blues), not a blue-grey: the game's greys of a
        // disabled button or text (0x808fa9, 0x6b798f...) stay what they are.
        internal static bool IsBlue(uint argb)
        {
            uint r = (argb >> 16) & 0xffU, g = (argb >> 8) & 0xffU, b = argb & 0xffU;
            return (argb >> 24) != 0U && b > r + 48U && b > g + 20U;
        }

        // A colour that takes the theme's: one of our blues, or any blue (a text with no
        // colour of its own takes the game's default, a blue).
        private static bool Takes(Color color)
        {
            uint argb = color.ARGB;
            return IsBlue(argb) || IsGameBlue(argb);
        }

        internal static bool IsGameBlue(uint argb)
        {
            for (int i = 0; i < OurBlues.Length; i++)
            {
                if (OurBlues[i] == argb)
                {
                    return true;
                }
            }
            return false;
        }

        // The windows done, done again now and then.
        private static readonly List<WindowBase> sTracked = new List<WindowBase>();
        private static int sPeriodic;
        private static int sRescan;

        internal static void Periodic()
        {
            if (++sPeriodic < 4)   // the caller runs every few frames: about every half second
            {
                return;
            }
            sPeriodic = 0;
            if (!Themed())
            {
                return;
            }
            try
            {
                for (int i = sTracked.Count - 1; i >= 0; i--)
                {
                    WindowBase root = sTracked[i];
                    if (root == null || root.Disposed)
                    {
                        sTracked.RemoveAt(i);
                        continue;
                    }
                    if (root.Visible)
                    {
                        Apply(root);
                    }
                }
                // After the windows done: a screen found now is done once, by ApplyToScreens
                // (it was walked a second time in the same pass when this came first).
                if (++sRescan >= 4)   // about every two seconds: a screen of the game shown since
                {
                    sRescan = 0;
                    ApplyToScreens(true);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASThemeText.Periodic", bcError);
            }
        }

        // Windows are compared with ==: the game can hand back a NEW C# object for the same
        // window (it keeps the objects of the last 100 plain windows only); with the objects
        // compared, a window was tracked, and walked, twice.
        private static bool IsTracked(WindowBase root)
        {
            foreach (WindowBase tracked in sTracked)
            {
                if (tracked == root)
                {
                    return true;
                }
            }
            return false;
        }

        private static void Track(WindowBase root)
        {
            if (!IsTracked(root))
            {
                sTracked.Add(root);
            }
        }

        // Every text under 'root' (root included) that takes the theme's colours gets them.
        internal static void Apply(WindowBase root)
        {
            if (root == null)
            {
                return;
            }
            try
            {
                if (root.Disposed)
                {
                    return;
                }
                Track(root);
                if (!Themed())
                {
                    return;
                }
                Color ink = Ink();
                if (ink.Alpha == 0)
                {
                    return;
                }
                Walk(root, root.GetType().Name, root, ink, TitleInk(), 0);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASThemeText.Apply", bcError);
            }
        }

        private static void Walk(WindowBase root, string screen, WindowBase window, Color ink, Color titleInk, int depth)
        {
            Button button = window as Button;
            if (button != null)
            {
                BetterCASGameIcons.Consider(button, root, screen);   // the icons tinted blue by our layouts
                BetterCASTwinStyle.Consider(button, screen);         // our buttons: halo and caption of their native twin
                Padlock(button, screen, ink);
            }
            ItemGrid grid = window as ItemGrid;
            if (grid != null)
            {
                BetterCASTwinStyle.ConsiderGrid(grid, screen);       // the makeup colours' chosen and hovered cell
            }
            Text text = window as Text;
            if (text == null && button == null)
            {
                Picture(window, ink);
            }
            // A label laid over a button of ours has its button's state colours, given by
            // BetterCASOwnIcons: with a blue among them, this pass and that one took turns and
            // the pronouns blinked.
            if (text != null && text.ID != BetterCASOwnIcons.LabelTextId)
            {
                Color shade = text.ShadeColor;
                if (shade.ARGB == TitleShade)
                {
                    text.ShadeColor = White;      // a title: the colour seen was the shade
                    text.TextColor = titleInk;
                }
                else if (Takes(shade))
                {
                    text.ShadeColor = White;      // a sub-title tinted with another blue
                    text.TextColor = ink;
                }
                else
                {
                    // Read once (a call into the game each time): this runs for every text of
                    // every screen on view, twice a second.
                    Color color = text.TextColor;
                    if (color != titleInk && Takes(color))   // a title done before keeps its colour
                    {
                        uint id = text.ID;
                        Color wanted = id == ScreenTitleId || id == OutfitsTitleId || id == CategoryTitleId ? titleInk : ink;
                        if (color != wanted)
                        {
                            text.TextColor = wanted;
                        }
                    }
                }
            }
            if (depth > 40)
            {
                return;
            }
            for (uint i = 0; i < 512U; i++)
            {
                WindowBase child = window.GetChildByIndex(i);
                if (child == null)
                {
                    break;
                }
                Walk(root, screen, child, ink, titleInk, depth + 1);
            }
        }

        // The padlock of Hair and of Makeup ("apply to all outfits"): its pictures are drawn
        // whole, not tinted, and our copies of the two screens bring the game's back; an
        // interface theme drew them white, on its white panel they could not be seen (seen
        // in game under Cloud UI). Tinted in the theme's text colour, as the padlock of the
        // Copy-to lists.
        private const uint HairPadlockId = 0x00010005U;
        private const uint MakeupPadlockId = 0x0cd0e9e0U;

        private static void Padlock(Button button, string screen, Color ink)
        {
            uint id = button.ID;
            if (!(id == HairPadlockId && screen == "CASHair") && !(id == MakeupPadlockId && screen == "CASMakeup"))
            {
                return;
            }
            Color wanted = new Color(ink.ARGB | 0xFF000000U);
            if (button.ShadeColor != wanted)
            {
                button.ShadeColor = wanted;
            }
        }

        // A picture of our layouts tinted blue (the icons at both ends of the body sliders,
        // the Long/Short icons of Eyebrows) or a thin divider line under a section title,
        // blue too: the theme's text colour, the layout's transparency kept. A larger window
        // tinted blue (a panel) is left alone.
        private static void Picture(WindowBase window, Color ink)
        {
            uint shade = window.ShadeColor.ARGB;
            if (!IsBlue(shade))
            {
                return;
            }
            Rect area = window.Area;
            bool divider = area.Height <= 6f;
            Window plain = window as Window;
            if (!divider && !(plain != null && plain.Drawable is ImageDrawable))
            {
                return;
            }
            uint wanted = (ink.ARGB & 0x00ffffffU) | (shade & 0xff000000U);
            if (wanted != shade)
            {
                window.ShadeColor = new Color(wanted);
            }
        }

        // The screens of Create-a-Sim that BetterCAS replaces (its layouts of the same
        // name, in Overrides). The other screens come from the theme's own layouts, in the
        // theme's colours: they are left alone (an icon of the game's checkmark has the
        // same ID as a button of ours: a copy was made over it, seen in an audit).
        private static readonly string[] Screens = new string[]
        {
            "CASBasics", "CASBeard", "CASBodyHair", "CASClothing", "CASClothingCategory", "CASDresserClothing",
            "CASEyebrows", "CASEyes", "CASFacialDetails", "CASHair", "CASHeadEars", "CASLoadSim", "CASMakeup",
            "CASMouth", "CASNose", "CASPhysical", "CASTattoo"
        };

        // The gSingleton field of each screen (null: not in this game), looked up once: the
        // periodic pass reads them every two seconds.
        private static FieldInfo[] sScreenFields;

        private static FieldInfo[] ScreenFields()
        {
            if (sScreenFields == null)
            {
                Assembly ui = typeof(WindowBase).Assembly;
                FieldInfo[] fields = new FieldInfo[Screens.Length];
                for (int i = 0; i < Screens.Length; i++)
                {
                    Type type = ui.GetType("Sims3.UI.CAS." + Screens[i]);
                    fields[i] = type != null ? type.GetField("gSingleton", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public) : null;
                }
                sScreenFields = fields;
            }
            return sScreenFields;
        }

        internal static void ApplyToScreens()
        {
            ApplyToScreens(false);
        }

        // Each screen on view (or every screen made, at the entry); 'untrackedOnly': the
        // ones not done yet only (the periodic pass does the others again by itself).
        private static void ApplyToScreens(bool untrackedOnly)
        {
            try
            {
                foreach (FieldInfo field in ScreenFields())
                {
                    WindowBase root = field != null ? field.GetValue(null) as WindowBase : null;
                    if (root == null || root.Disposed || (untrackedOnly && (!root.Visible || IsTracked(root))))
                    {
                        continue;
                    }
                    Apply(root);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASThemeText.ApplyToScreens", bcError);
            }
        }
    }

    /*
     * The first and last name fields of "Name, age and gender". A text field has no
     * text colour the code can set; its layout's colour is white (BetterCAS's CASBasics)
     * and the field is tinted: the game's blue without a theme (the look is the game's),
     * the theme's text colour under a theme (seen in game: the names stayed blue).
     */
    internal static class BetterCASNameFields
    {
        private static readonly uint[] FieldIds = new uint[] { 0x05DB9701U, 0x05DB9702U };
        private const uint GameColor = 0xff444eaaU;   // the colour of the game's layout

        internal static void Color(WindowBase basics)
        {
            try
            {
                if (basics == null || basics.Disposed)
                {
                    return;
                }
                Color wanted = new Color(BetterCASThemeText.Themed()
                    ? (BetterCASThemeText.Ink().ARGB | 0xff000000U) : GameColor);
                foreach (uint id in FieldIds)
                {
                    TextEdit field = basics.GetChildByID(id, true) as TextEdit;
                    if (field != null && field.ShadeColor != wanted)
                    {
                        field.ShadeColor = wanted;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASNameFields.Color", bcError);
            }
        }
    }
}
