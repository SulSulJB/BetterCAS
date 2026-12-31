/*
 * BetterCAS - the states (normal, under the mouse, pressed, selected, disabled) of
 * BetterCAS's own buttons in the style of their native twin.
 *
 * Why (test 2e, PrismUI): BetterCAS's own buttons (Babyborn, Pronouns, Attraction, page
 * arrows, outfit numbers...) come from frozen layouts that keep the game's vanilla style.
 * An interface theme restyles the game's buttons in its own copies of the game's layouts,
 * not ours: under a theme our buttons kept the vanilla light-blue halo under the mouse,
 * and their icons the vanilla state colours (a turquoise under the mouse). Compared on
 * the gender button, a theme changes three things only: the halo's colours (GlowModulate),
 * the icon's 8 state colours and the caption's 8 state colours; the frame pictures are
 * the same keys (a theme repaints the pictures themselves).
 *
 * What: every button of ours has a native twin, the game's button of the same type and
 * place (Babyborn: the Toddler button; Pronouns: the gender button; a page arrow: the
 * Filter button; an outfit number: the Tops button...). The arrows of Hair, of the face
 * screens and of the hide list take Clothing's Filter button too, not Hair's: a theme can
 * give the Filter button of Hair another colour than everywhere else (seen in game: white
 * on pale blue in Hair, dark grey in Clothing and Makeup), and the same arrows changed
 * colour from one screen to the next. In the game's own layouts the two are alike. The twin's
 * three style values are read from the layout the game uses for it (the theme's copy
 * when a UI mod replaces it: Simulator.LoadXMLString), never written here:
 *   - the halo: the twin's GlowModulate colours on our button's GlowModulate;
 *   - the icon: BetterCASGameIcons tints its icon copy with the twin's 8 state colours;
 *   - the caption of a text button: BetterCASOwnIcons draws it with the twin's 8 colours
 *     (an icon twin's icon colours: the text plays the icon's part, which is what the
 *     frozen layouts did with the vanilla values; a text twin's caption colours).
 * No colour, theme name or palette is written in the code. A twin that cannot be read
 * (a layout without it) leaves the button as before.
 *
 * Only under a theme (BetterCASThemeText.Themed), like the rest of the theme passes:
 * without one the frozen layouts already show the game's style.
 */
using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    internal static class BetterCASTwinStyle
    {
        private enum Role
        {
            Icon,          // the button draws an icon (or nothing): halo + icon colours
            TextFromIcon,  // a text button whose twin is an icon button: caption in the twin's icon colours
            TextFromText,  // a text button whose twin is a text button: caption in the twin's caption colours
        }

        private sealed class Twin
        {
            internal readonly uint First;
            internal readonly uint Last;
            internal readonly string Layout;
            internal readonly uint Id;
            internal readonly Role Role;

            internal Twin(uint first, uint last, string layout, uint id, Role role)
            {
                First = first;
                Last = last;
                Layout = layout;
                Id = id;
                Role = role;
            }
        }

        private const string Basics = "CASBasics";
        private const string ClothingCategory = "CASClothingCategory";
        private const string Hair = "CASHair";
        private const string Makeup = "CASMakeup";
        private const string LoadSim = "CASLoadSim";
        private const string Dialog = "TwoButtonDialog";

        private const uint Female = 0x05db9704U;       // CASBasics gender button
        private const uint Toddler = 0x05db9705U;      // CASBasics age button
        private const uint Adult = 0x05db9707U;
        private const uint OccultType = 0x0d5e1660U;   // CASBasics supernatural type button
        private const uint ClothingFilter = 0x05dbcf19U;
        private const uint Tops = 0x05dbcf11U;         // CASClothingCategory, a category radio button
        private const uint HairSave = 0x05dbcf31U;
        private const uint MakeupFilter = 0x00001006U;
        private const uint LoadSimArrow = 0x05da9806U;
        private const uint DialogOk = 0x00000002U;

        // Our button IDs (ranges, inclusive) and their native twin.
        private static readonly Twin[] Twins = new Twin[]
        {
            // Name, age and gender
            new Twin(0x0BCA5104U, 0x0BCA5104U, Basics, Toddler, Role.Icon),             // Babyborn
            new Twin(0x0BCA5101U, 0x0BCA5103U, Basics, Female, Role.TextFromIcon),      // Pronouns
            new Twin(0x0BCA5121U, 0x0BCA5123U, Basics, Adult, Role.TextFromIcon),       // Attraction
            new Twin(0x0BCA5125U, 0x0BCA5125U, Basics, Adult, Role.TextFromIcon),       // Attraction, teens
            new Twin(0x0BCA5111U, 0x0BCA5113U, Dialog, DialogOk, Role.TextFromText),    // skin filters
            new Twin(0x0BCA5153U, 0x0BCA5153U, Dialog, DialogOk, Role.TextFromText),    // Scales
            new Twin(0x0BCA5167U, 0x0BCA5167U, Dialog, DialogOk, Role.TextFromText),    // Sire
            new Twin(0x0BCA5162U, 0x0BCA5162U, Basics, OccultType, Role.Icon),          // pregnancy options (halo)
            // Page arrows, rows, columns, compact view
            new Twin(0x0BCA1001U, 0x0BCA1008U, ClothingCategory, ClothingFilter, Role.Icon),
            new Twin(0x0BCA2002U, 0x0BCA200AU, ClothingCategory, ClothingFilter, Role.Icon),            // with the hair colour button
            new Twin(0x0BCA3002U, 0x0BCA3006U, Makeup, MakeupFilter, Role.Icon),
            new Twin(0x0BCA3008U, 0x0BCA3009U, Makeup, MakeupFilter, Role.Icon),
            new Twin(0x0BCA3012U, 0x0BCA3016U, Makeup, MakeupFilter, Role.Icon),
            new Twin(0x0BCA8002U, 0x0BCA8005U, LoadSim, LoadSimArrow, Role.Icon),
            new Twin(0x0BCA3902U, 0x0BCA3909U, ClothingCategory, ClothingFilter, Role.Icon),            // face screens' pager
            new Twin(0x0BCA3A01U, 0x0BCA3A01U, ClothingCategory, ClothingFilter, Role.Icon),            // slider order
            new Twin(0x0BCA7002U, 0x0BCA7005U, ClothingCategory, ClothingFilter, Role.Icon),            // hide list pager
            new Twin(0x0BCA7019U, 0x0BCA7019U, ClothingCategory, ClothingFilter, Role.Icon),
            new Twin(0x0BCA7021U, 0x0BCA7022U, ClothingCategory, ClothingFilter, Role.Icon),
            new Twin(0x0BCA7401U, 0x0BCA7406U, Basics, Female, Role.TextFromIcon),      // hide list tabs, select all
            // Outfits: numbers, + / -, category toggles, worn items, copy, menu button
            new Twin(0x0BCA2511U, 0x0BCA2515U, ClothingCategory, Tops, Role.Icon),
            new Twin(0x0BCA2521U, 0x0BCA2522U, ClothingCategory, Tops, Role.Icon),
            new Twin(0x0BCA2611U, 0x0BCA2616U, ClothingCategory, Tops, Role.Icon),
            new Twin(0x0BCA2821U, 0x0BCA2822U, ClothingCategory, Tops, Role.Icon),
            new Twin(0x0BCA2411U, 0x0BCA2416U, ClothingCategory, Tops, Role.Icon),
            new Twin(0x0BCA2401U, 0x0BCA2401U, Hair, HairSave, Role.Icon),
            new Twin(0x0BCA2417U, 0x0BCA2418U, Hair, HairSave, Role.Icon),
            new Twin(0x0BCA2501U, 0x0BCA2501U, ClothingCategory, Tops, Role.Icon),
        };

        // The Share button of Makeup's colours and the colours' list: BetterCAS moves them, so
        // they come from a frozen copy too, but under the game's own IDs. Their twins are the
        // ones the layout in use has under the same IDs. On that screen only: other screens
        // of the game have the same numbers.
        internal const uint MakeupShareId = 0x00001004U;
        private const uint MakeupColorGridId = 0x00001002U;
        private static readonly Twin MakeupShare = new Twin(MakeupShareId, MakeupShareId, Makeup, MakeupShareId, Role.Icon);
        private static int sGridDone;    // the colours' list given its colours (its window)

        internal static bool IsFrozenCopy(uint id, string screen)
        {
            return id == MakeupShareId && screen == Makeup;
        }

        // Called for each list met by the theme's pass: the chosen and the hovered cell of
        // the makeup colours take the theme's colours (they kept the game's turquoise).
        internal static void ConsiderGrid(ItemGrid grid, string screen)
        {
            try
            {
                if (screen != Makeup || grid.ID != MakeupColorGridId || grid.GetHashCode() == sGridDone)
                {
                    return;
                }
                sGridDone = grid.GetHashCode();
                Dictionary<uint, BCLayoutWindow> windows = BetterCASLayoutData.Active(Makeup);
                BCLayoutWindow twin;
                if (windows == null || !windows.TryGetValue(MakeupColorGridId, out twin)
                    || string.IsNullOrEmpty(twin.Highlight) || string.IsNullOrEmpty(twin.Selection))
                {
                    return;
                }
                grid.GridHighlightedBackgroundColor = new Color(BetterCASLayoutData.Number(twin.Highlight));
                grid.GridSelectedBackgroundColor = new Color(BetterCASLayoutData.Number(twin.Selection));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASTwinStyle.ConsiderGrid", bcError);
            }
        }

        private static int sHalos;       // for the report: halos given their twin's colours
        private static int sMissing;     // buttons whose twin could not be read

        private static Twin Find(uint id)
        {
            if (id == MakeupShareId)
            {
                return MakeupShare;
            }
            if ((id >> 16) != 0x0BCAU)
            {
                return null;
            }
            for (int i = 0; i < Twins.Length; i++)
            {
                if (id >= Twins[i].First && id <= Twins[i].Last)
                {
                    return Twins[i];
                }
            }
            return null;
        }

        // The twin as the game's layout writes it (null: no twin, or not readable).
        private static BCLayoutWindow Read(Twin twin)
        {
            if (twin == null)
            {
                return null;
            }
            Dictionary<uint, BCLayoutWindow> windows = BetterCASLayoutData.Active(twin.Layout);
            BCLayoutWindow window;
            if (windows == null || !windows.TryGetValue(twin.Id, out window))
            {
                return null;
            }
            return window;
        }

        private static uint[] Eight(uint[] colors)
        {
            return colors != null && colors.Length >= 8 ? colors : null;
        }

        // The twin's icon colours: on a screen the theme left out, the ones the twin gets there.
        private static uint[] Icon(Twin twin, BCLayoutWindow window)
        {
            if (window == null)
            {
                return null;
            }
            BetterCASThemeGap.Fill fill = BetterCASThemeGap.Of(twin.Id, twin.Layout);
            return fill != null ? fill.Colors : Eight(window.StateColors);
        }

        // The 8 state colours of the icon of one of our buttons (null: keep the old way).
        internal static uint[] IconColors(uint id)
        {
            try
            {
                Twin twin = Find(id);
                if (twin == null || twin.Role != Role.Icon)
                {
                    return null;
                }
                return Icon(twin, Read(twin));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASTwinStyle.IconColors", bcError);
                return null;
            }
        }

        // The 8 state colours of the caption of one of our text buttons (null: none).
        internal static uint[] TextColors(uint id)
        {
            try
            {
                Twin twin = Find(id);
                if (twin == null || twin.Role == Role.Icon)
                {
                    return null;
                }
                BCLayoutWindow window = Read(twin);
                if (window == null)
                {
                    return null;
                }
                return twin.Role == Role.TextFromIcon ? Icon(twin, window) : BetterCASThemeGap.Caption(Eight(window.CaptionColors));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASTwinStyle.TextColors", bcError);
                return null;
            }
        }

        // The index of a button's state in 8 state colours (the game's order: normal,
        // disabled, under the mouse, pressed, then the same four when selected).
        internal static int StateIndex(Button button)
        {
            int index = button.Selected ? 4 : 0;
            if (!button.Enabled)
            {
                return index + 1;
            }
            if (button.Depressed)
            {
                return index + 3;
            }
            if (button.Highlighted)
            {
                return index + 2;
            }
            return index;
        }

        // Called for each button met by the theme's pass (BetterCASThemeText.Walk), every
        // half second: its halo takes its twin's colours (written only when they differ: a
        // window made again, or given its colours back, is done again), and a text button
        // gets its caption label (made once per button: BetterCASOwnIcons).
        internal static void Consider(Button button, string screen)
        {
            try
            {
                if (button == null || button.Disposed)
                {
                    return;
                }
                Twin twin = Find(button.ID);
                if (twin == null || (twin == MakeupShare && screen != Makeup))
                {
                    return;
                }
                BCLayoutWindow window = Read(twin);
                if (window == null)
                {
                    sMissing++;
                    return;
                }
                if (window.HasGlow)
                {
                    Halo(button, window);
                }
                if (twin.Role != Role.Icon)
                {
                    BetterCASOwnIcons.Caption(button);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASTwinStyle.Consider", bcError);
            }
        }

        private static void Halo(Button button, BCLayoutWindow twin)
        {
            foreach (EffectBase effect in button.EffectList)
            {
                GlowModulateEffect glow = effect as GlowModulateEffect;
                if (glow == null)
                {
                    continue;
                }
                if (glow.Color1.ARGB != twin.Glow1 || glow.Color2.ARGB != twin.Glow2)
                {
                    glow.Color1 = new Color(twin.Glow1);
                    glow.Color2 = new Color(twin.Glow2);
                    sHalos++;
                }
            }
        }

        internal static string Describe()
        {
            return "halos given their twin's colours " + sHalos + ", buttons whose twin was not found " + sMissing;
        }

        // The side sheet is gone (BetterCASThemeText.Forget): counts start again.
        internal static void Forget()
        {
            sHalos = 0;
            sMissing = 0;
            sGridDone = 0;
        }
    }
}
