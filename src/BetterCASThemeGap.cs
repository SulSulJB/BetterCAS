// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Globalization;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * The game's icon buttons on a screen the interface theme left out.
     *
     * The game draws its own buttons in the colours of the layout it uses, the theme's when
     * the theme has that screen: BetterCAS leaves them alone (BetterCASUiDelta.DrawnByTheGame).
     * But one screen can come from elsewhere: a theme that does not have it, or another
     * interface mod that wins it. Seen by players:
     * under a pink theme, the age and gender icons stayed the game's blue, "Name, age and
     * gender" being the only screen another mod had won.
     *
     * A button is left out when the layout in use gives it:
     *   - one of the game's own sets of 8 state colours, blue (the table BetterCASIconColors);
     *   - or any other blue, on a screen where most buttons are blue, while the theme itself
     *     has no blue (neither its text nor its Hair icons): the screen of another mod.
     * Every other colour is the theme's choice and stays: on a complete theme nothing is done.
     *
     * Its colours: those the theme gives, on another screen, to a button that has the same
     * 8 colours in the game (age and gender: the category buttons of Clothing). Without one,
     * the friend's mapping: the theme's text colour, the colours of its catalogue cells under
     * the mouse and when pressed. No colour of a theme is written here.
     *
     * A layout is read once per Create-a-Sim, when its screen shows, and only parsed when a
     * quick look at its text finds such a blue.
     */
    internal static class BetterCASThemeGap
    {
        internal sealed class Fill
        {
            internal uint[] Colors;    // the 8 state colours to draw with
            internal uint Anchor;      // the button's anchoring in its panel (SimpleLayout)
        }

        // Where the theme's colours are looked for. Not Hair first: a theme can give Hair's
        // Filter button another colour than everywhere else (see BetterCASTwinStyle).
        private static readonly string[] References = new string[]
        {
            "CASClothingCategory", "CASHair", "CASMakeup", "CASPhysical"
        };

        private static readonly Dictionary<string, Dictionary<uint, Fill>> sScreens = new Dictionary<string, Dictionary<uint, Fill>>();
        private static List<uint[]> sGameSets;    // the game's sets of 8 colours whose normal state is blue
        private static bool sThemeRead;
        private static bool sHairThemed;          // the theme has the Hair screen
        private static bool sNoBlue;              // the theme has no blue of its own

        internal static void Forget()
        {
            sScreens.Clear();
            sThemeRead = false;
        }

        // For the report.
        internal static string Describe()
        {
            string text = string.Empty;
            foreach (KeyValuePair<string, Dictionary<uint, Fill>> screen in sScreens)
            {
                if (screen.Value.Count > 0)
                {
                    text += (text.Length > 0 ? ", " : string.Empty) + screen.Key + " " + screen.Value.Count;
                }
            }
            return text.Length > 0 ? text : "none";
        }

        internal static bool IsRead(string screen)
        {
            return sScreens.ContainsKey(screen);
        }

        // null: the button has the theme's colours (or is not an icon button of the table).
        internal static Fill Of(uint id, string screen)
        {
            Dictionary<uint, Fill> fills;
            if (!sScreens.TryGetValue(screen, out fills))
            {
                fills = new Dictionary<uint, Fill>();
                sScreens[screen] = fills;    // once, even if it fails
                try
                {
                    Read(screen, fills);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASThemeGap.Read (" + screen + ")", bcError);
                }
            }
            Fill fill;
            return fills.TryGetValue(id, out fill) ? fill : null;
        }

        // The 8 caption colours of a native text button, the same way (the theme has no
        // other place to read them from: the mapping).
        internal static uint[] Caption(uint[] colors)
        {
            ReadTheme();
            return colors != null && (BetterCASThemeText.IsGameBlue(colors[0]) || (sNoBlue && BetterCASThemeText.IsBlue(colors[0])))
                ? ByState(colors) : colors;
        }

        private static void Read(string screen, Dictionary<uint, Fill> fills)
        {
            ReadTheme();
            if (!BetterCASLayoutData.IsRead(screen) && !HasBlueIcon(Simulator.LoadXMLString(BetterCASLayoutData.Key(screen))))
            {
                return;
            }
            Dictionary<uint, BCLayoutWindow> windows = BetterCASLayoutData.Active(screen);
            if (windows == null)
            {
                return;
            }
            List<uint[]> rows = RowsOf(screen);
            int seen = 0, blue = 0;
            foreach (uint[] row in rows)
            {
                uint[] now = ColorsOf(windows, row[0]);
                if (now != null)
                {
                    seen++;
                    blue += BetterCASThemeText.IsBlue(now[0]) ? 1 : 0;
                }
            }
            bool foreign = sNoBlue && blue * 2 > seen;
            foreach (uint[] row in rows)
            {
                uint[] now = ColorsOf(windows, row[0]);
                if (now == null || fills.ContainsKey(row[0]))
                {
                    continue;
                }
                bool game = IsGameSet(now);
                if (!game && !(foreign && BetterCASThemeText.IsBlue(now[0])))
                {
                    continue;
                }
                uint[] set = game ? now : SetOf(row);
                Fill fill = new Fill();
                fill.Colors = FromTheme(set) ?? ByState(set);
                fill.Anchor = windows[row[0]].Anchor;
                fills[row[0]] = fill;
            }
        }

        // The rows of BetterCASIconColors.Table of the game's buttons of a screen, blue in
        // their normal state: ID, layout, anchoring, 8 colours.
        private static List<uint[]> RowsOf(string screen)
        {
            List<uint[]> rows = new List<uint[]>();
            int layout = Array.IndexOf(BetterCASIconColors.Layouts, screen);
            uint[] table = BetterCASIconColors.Table;
            for (int i = 0; layout >= 0 && i + 10 < table.Length; i += 11)
            {
                if (table[i + 1] == (uint)layout && (table[i] >> 16) != 0x0BCAU && BetterCASThemeText.IsBlue(table[i + 3]))
                {
                    uint[] row = new uint[11];
                    Array.Copy(table, i, row, 0, 11);
                    rows.Add(row);
                }
            }
            return rows;
        }

        private static uint[] SetOf(uint[] row)
        {
            uint[] set = new uint[8];
            Array.Copy(row, 3, set, 0, 8);
            return set;
        }

        private static uint[] ColorsOf(Dictionary<uint, BCLayoutWindow> windows, uint id)
        {
            BCLayoutWindow window;
            return windows.TryGetValue(id, out window) && window.StateColors != null && window.StateColors.Length >= 8
                ? window.StateColors : null;
        }

        private static bool Same(uint[] a, uint[] b)
        {
            for (int i = 0; i < 8; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static List<uint[]> GameSets()
        {
            if (sGameSets == null)
            {
                List<uint[]> sets = new List<uint[]>();
                foreach (string screen in BetterCASIconColors.Layouts)
                {
                    foreach (uint[] row in RowsOf(screen))
                    {
                        uint[] set = SetOf(row);
                        bool known = false;
                        foreach (uint[] other in sets)
                        {
                            known = known || Same(set, other);
                        }
                        if (!known)
                        {
                            sets.Add(set);
                        }
                    }
                }
                sGameSets = sets;
            }
            return sGameSets;
        }

        private static bool IsGameSet(uint[] colors)
        {
            foreach (uint[] set in GameSets())
            {
                if (Same(set, colors))
                {
                    return true;
                }
            }
            return false;
        }

        // The theme's Hair screen: does the theme have it, and has it any blue icon there?
        private static void ReadTheme()
        {
            if (sThemeRead)
            {
                return;
            }
            sThemeRead = true;
            sHairThemed = false;
            sNoBlue = false;
            Dictionary<uint, BCLayoutWindow> hair = BetterCASLayoutData.Active("CASHair");
            if (hair == null)
            {
                return;
            }
            bool blue = BetterCASThemeText.IsBlue(BetterCASThemeText.Ink().ARGB);
            foreach (uint[] row in RowsOf("CASHair"))
            {
                uint[] now = ColorsOf(hair, row[0]);
                if (now != null && !IsGameSet(now))
                {
                    sHairThemed = true;
                    blue = blue || BetterCASThemeText.IsBlue(now[0]);
                }
            }
            sNoBlue = sHairThemed && !blue;
        }

        // A look at a layout's text, without reading its windows: the first of the 8 state
        // colours of each icon.
        private static bool HasBlueIcon(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            int at = 0;
            while ((at = text.IndexOf("\"StateColors\"", at, StringComparison.Ordinal)) >= 0)
            {
                at = text.IndexOf("<value>", at, StringComparison.Ordinal);
                if (at < 0)
                {
                    return false;
                }
                at += 7;
                int end = text.IndexOf('<', at);
                uint color = end > at ? BetterCASLayoutData.Number(text.Substring(at, end - at)) : 0U;
                if (!BetterCASThemeText.IsBlue(color))
                {
                    continue;
                }
                if (sNoBlue)
                {
                    return true;
                }
                foreach (uint[] set in GameSets())
                {
                    if (set[0] == color)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // What the theme makes of this set of the game's colours on its other screens.
        private static uint[] FromTheme(uint[] set)
        {
            foreach (string screen in References)
            {
                Dictionary<uint, BCLayoutWindow> windows = BetterCASLayoutData.Active(screen);
                if (windows == null)
                {
                    continue;
                }
                foreach (uint[] row in RowsOf(screen))
                {
                    if (!Same(SetOf(row), set))
                    {
                        continue;
                    }
                    uint[] now = ColorsOf(windows, row[0]);
                    if (now != null && !IsGameSet(now) && !(sNoBlue && BetterCASThemeText.IsBlue(now[0])))
                    {
                        return now;
                    }
                }
            }
            return null;
        }

        // Without a model: normal and selected in the theme's text colour, faded when
        // disabled; under the mouse and pressed, the colours the theme gives a selected and a
        // hovered cell of the catalogues.
        private static uint[] ByState(uint[] set)
        {
            uint ink = BetterCASThemeText.Ink().ARGB & 0x00ffffffU;
            Color highlight, selected;
            bool cells = BetterCASStyle.GridColors(out highlight, out selected) && sHairThemed;
            uint[] colors = new uint[8];
            for (int i = 0; i < 8; i++)
            {
                uint alpha = set[i] & 0xff000000U;
                if (alpha == 0U)
                {
                    colors[i] = set[i];    // not drawn in this state
                }
                else if (i == 1 || i == 5)
                {
                    colors[i] = ink | 0x60000000U;
                }
                else if ((i == 2 || i == 3) && cells)
                {
                    colors[i] = (i == 2 ? selected : highlight).ARGB | 0xff000000U;
                }
                else
                {
                    colors[i] = ink | alpha;
                }
            }
            return colors;
        }
    }
}
