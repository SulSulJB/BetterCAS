// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Face sliders: a search field (Head and ears, Eyes, Nose, Mouth, in the sliders view).
     *
     * The field sits between the picture of the face parts and the list of sliders, as
     * wide as the list. Typing two letters or more lists, in every list of the panel, the
     * sliders of the whole face whose name holds them (the game's sliders and custom ones,
     * under the names the player gave them), each followed by the part of the face it is
     * in; they work as in their own list. Only the sliders of the face panels' own lists
     * are looked at (FaceList): the game's list of sliders also holds the pets'. Accents
     * and capitals do not count ("levre" finds "Lèvre"). The "x" in the field, or leaving
     * the sliders view, gives the usual lists back.
     *
     * How it fits in:
     *   - The lists are emptied and filled again with Better CAS's own loop
     *     (BetterCASSliders.FillGrid, through BetterCASSliderTools.RebuildPanel, as for a
     *     change of order). While a search is on, the loop lists the sliders found instead
     *     of the ones of the list's part (Matches). EA's own steps make each row, so
     *     dragging, undo and presets work as usual.
     *   - The search starts a moment after the last key (WaitFrames): a list is not built
     *     again for every letter. At most MostResults sliders are listed.
     *   - BetterCASFacePanels.ApplyGeometry makes room for the field (Room) and places it
     *     (Place): the lists go down by its height and the panel grows by as much.
     *   - The field is the game's own name field (the first name field of "Name, age and
     *     gender": its picture and colours), as in the Favorites window, so an interface
     *     theme that restyles the game's field restyles it too; its texts take the theme's
     *     text colour (BetterCASThemeText, BetterCASBorrow). The typed text is white in the
     *     layout and the field is tinted, as the name fields are (BetterCASNameFields): a
     *     text field has no text colour the code can set. It comes from a small layout of
     *     its own ("BetterCASSliderSearch"): a package without it, no field.
     *   - One field for the Create-a-Sim session, in Create-a-Sim's window layer, placed
     *     over the panel on screen, as the face panels' pager row (BetterCASFacePanels.
     *     SharedStrip): the game makes the face panels again at each opening, and windows
     *     made again inside them came out now in the theme's colours, now in the game's
     *     (seen in game). Hidden when no face panel shows its sliders (HideIfIdle).
     *     The search ends with the Create-a-Sim session (Release).
     *
     * Create-a-Pet keeps EA's panels (no field). Turn it off with Enabled.
     */
    internal static class BetterCASSliderSearch
    {
        // false: no field, the lists as they are.
        public static bool Enabled = true;

        private const uint LayoutType = 0x025C95B6U;
        private const uint FrameId = 0x0BCA3B02U;    // the game's field picture
        private const uint FieldId = 0x0BCA3B01U;    // the text field (in its clip window)
        private const uint HintId = 0x0BCA3B03U;     // "Search a slider..." while empty
        private const uint ClearId = 0x0BCA3B04U;    // the "x"

        private const float RowDesign = 38f;         // the field's row: the field (35) and a gap
        private const float FieldHeightDesign = 35f;
        private const int MinLetters = 2;
        private const int MostResults = 30;
        private const int WaitFrames = 12;           // frames after the last key
        private const uint MaxLength = 30U;

        private const string HintKey = "BetterCAS/SliderSearch:Hint";
        private const string TooltipKey = "BetterCAS/SliderSearch:Tooltip";
        private const string ClearKey = "BetterCAS/SliderSearch:Clear";
        private const uint GameFieldColor = 0xff444eaaU;   // the blue of the game's name fields

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private sealed class Bar
        {
            public WindowBase Root;      // the face panel
            public WindowBase Holder;
            public WindowBase Frame;
            public TextEdit Field;
            public Text Hint;
            public Text Clear;
            public string Typed = string.Empty;
            public int Wait = -1;
        }

        private static Bar sBar;                     // the one field of this Create-a-Sim
        private static Layout sLayout;
        private static bool sNoLayout;
        private const uint CASLayer = 57857285U;     // Create-a-Sim's window layer (as SharedStrip)

        // The search the lists show: the panel and the folded words ("": the usual lists).
        private static WindowBase sQueryRoot;
        private static string sQuery = string.Empty;
        private static List<BlendUnit> sMatches;
        private static readonly Dictionary<ulong, string> sTags = new Dictionary<ulong, string>();

        // ================================================================ the lists

        // Whether this panel's lists show a search.
        internal static bool SearchingIn(CASFacialBlendPanel panel)
        {
            return Enabled && sQuery.Length > 0 && panel != null && ReferenceEquals((object)sQueryRoot, (object)panel);
        }

        // The sliders of the whole face whose shown name holds the search: those of the
        // face panels' own lists only (the game's list also holds the pets' sliders: they
        // were listed in a human Sim's panel, found in an audit).
        internal static List<BlendUnit> Matches(IEnumerable<BlendUnit> all)
        {
            if (sMatches != null)
            {
                return new List<BlendUnit>(sMatches);
            }
            List<BlendUnit> found = new List<BlendUnit>();
            Dictionary<ulong, bool> seen = new Dictionary<ulong, bool>();
            sTags.Clear();
            foreach (BlendUnit unit in all)
            {
                ulong key;
                try
                {
                    if (unit == null || !FaceList(unit.Region, unit.Category))
                    {
                        continue;
                    }
                    // The slider's name in the game's texts: the key EA's row shows (EA's
                    // GetFacialBlendData copies it from the slider), read here without
                    // making EA's data, and loading the blends, of every slider of the game.
                    key = unit.LocalizationKey;
                }
                catch (Exception)
                {
                    continue;
                }
                if (key == 0UL || seen.ContainsKey(key))
                {
                    continue;
                }
                string name = Fold(BetterCASSliderTools.ShownName(key));
                if (name.IndexOf(sQuery) < 0)
                {
                    continue;
                }
                seen[key] = true;
                found.Add(unit);
                sTags[key] = PartName(unit.Region);
                if (found.Count >= MostResults)
                {
                    break;
                }
            }
            sMatches = found;
            return new List<BlendUnit>(found);
        }

        // Whether a slider of this (region, category) has a list in one of EA's face panels:
        // each list their Init fills (CASHeadEars, CASEyes, CASNose, CASMouth, CASJaw). The
        // Misc list of a panel holds its Basic and its Global sliders.
        private static bool FaceList(FacialBlendRegions region, FacialBlendCategories category)
        {
            bool misc = category == FacialBlendCategories.Basic || category == FacialBlendCategories.Global;
            switch (region)
            {
                case FacialBlendRegions.Head:
                    return misc || category == FacialBlendCategories.Ear || category == FacialBlendCategories.Chin
                        || category == FacialBlendCategories.Cheek || category == FacialBlendCategories.Jaw;
                case FacialBlendRegions.Eyes:
                    return misc || category == FacialBlendCategories.Eyelid || category == FacialBlendCategories.Brow
                        || category == FacialBlendCategories.Eyeshape;
                case FacialBlendRegions.Nose:
                    return misc || category == FacialBlendCategories.Bridge || category == FacialBlendCategories.Tip
                        || category == FacialBlendCategories.Nostril;
                case FacialBlendRegions.Mouth:
                    return misc || category == FacialBlendCategories.Upper || category == FacialBlendCategories.Lower;
                case FacialBlendRegions.Jaw:
                    return category == FacialBlendCategories.Basic || category == FacialBlendCategories.Chin
                        || category == FacialBlendCategories.Cheek || category == FacialBlendCategories.Jaw;
                default:
                    return false;
            }
        }

        // The part of the face a slider found is in, after its name (null: not a search).
        // Only for the rows of the panel the search is in: a search left on when
        // Create-a-Sim closed gave its tags to the usual lists of the next one.
        internal static string TagFor(CASFacialBlendPanel panel, ulong key)
        {
            if (!SearchingIn(panel))
            {
                return null;
            }
            string tag;
            return sTags.TryGetValue(key, out tag) ? tag : null;
        }

        // The game's names of the face panels (the titles of Physical's buttons).
        private static string PartName(FacialBlendRegions region)
        {
            string key;
            switch (region)
            {
                case FacialBlendRegions.Nose:
                    key = "Ui/Caption/CAS/Physical:Nose";
                    break;
                case FacialBlendRegions.Mouth:
                    key = "Ui/Caption/CAS/Physical:Mouth";
                    break;
                case FacialBlendRegions.Eyes:
                    key = "Ui/Caption/CAS/Physical:Eyes";
                    break;
                default:
                    key = "Ui/Caption/CAS/Physical:HeadEars";
                    break;
            }
            try
            {
                string name = Responder.Instance.LocalizationModel.LocalizeString(key);
                return string.IsNullOrEmpty(name) || name.StartsWith("Ui/") ? string.Empty : name;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        // Small letters, no accents: "Lèvre" and "levre" are the same.
        private static string Fold(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            StringBuilder folded = new StringBuilder(text.Length);
            foreach (char c in text.ToLowerInvariant())
            {
                int at = Accented.IndexOf(c);
                folded.Append(at >= 0 ? Plain[at] : c);
            }
            return folded.ToString();
        }

        private const string Accented = "àáâãäåāăąçćčďèéêëēėęěìíîïīįłñńňòóôõöøōőŕřśšşťùúûüūůűųýÿźżž";
        private const string Plain =    "aaaaaaaaacccdeeeeeeeeiiiiiilnnnoooooooorrssstuuuuuuuuyyzzz";

        // ================================================================ the field

        // The height the field's row takes in this panel's sliders view (0: no field).
        internal static float Room(WindowBase root, bool slidersShown)
        {
            if (!Enabled || !slidersShown || root == null || BetterCASPetCatalog.IsPetSession())
            {
                return 0f;
            }
            return SharedBar() != null ? BCScale.S(RowDesign) : 0f;
        }

        // Called by BetterCASFacePanels each time it places the panel's windows: the field on
        // the row made for it (screen place and width of the list), or hidden.
        internal static void Place(WindowBase root, bool slidersShown, float left, float top, float width)
        {
            try
            {
                if (root == null || root.Disposed)
                {
                    return;
                }
                bool show = Enabled && slidersShown && width > 0f;
                Bar bar = show ? SharedBar() : Alive(sBar);
                if (bar == null)
                {
                    return;
                }
                if (!show)
                {
                    if (ReferenceEquals(bar.Root, root))
                    {
                        Hide(bar);   // this panel's sliders view is left
                    }
                    return;
                }
                if (!ReferenceEquals(bar.Root, root))
                {
                    // Another panel: its own search, from an empty field.
                    Hide(bar);
                    bar.Root = root;
                }
                if (!bar.Holder.Visible)
                {
                    Tint(bar);
                    bar.Holder.Visible = true;
                }
                bar.Holder.MoveToFront();

                // Its width: the list's, in the field's own units.
                Vector2 origin = bar.Holder.WindowToScreen(new Vector2(0f, 0f));
                Vector2 unit = bar.Holder.WindowToScreen(new Vector2(1f, 1f));
                float scale = unit.x - origin.x;
                if (scale <= 0.01f)
                {
                    scale = 1f;
                }
                float w = (float)Math.Round(width / scale);
                if (Math.Abs(bar.Holder.Area.Width - w) > 0.5f)
                {
                    Size(bar, w);
                }
                Vector2 now = bar.Holder.WindowToScreen(new Vector2(0f, 0f));
                float wantedX = (float)Math.Round(left);
                float wantedY = (float)Math.Round(top);
                if (Math.Abs(now.x - wantedX) > 0.5f || Math.Abs(now.y - wantedY) > 0.5f)
                {
                    Vector2 position = bar.Holder.Position;
                    bar.Holder.Position = new Vector2(position.x + (wantedX - now.x) / scale,
                        position.y + (wantedY - now.y) / scale);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderSearch.Place", bcError);
            }
        }

        private static void Size(Bar bar, float w)
        {
            float h = BCScale.S(FieldHeightDesign);   // as its row (Room)
            Rect holder = bar.Holder.Area;
            bar.Holder.Area = new Rect(holder.TopLeft.x, holder.TopLeft.y, holder.TopLeft.x + w, holder.TopLeft.y + h);
            if (bar.Frame != null)
            {
                bar.Frame.Area = new Rect(0f, 0f, w, h);
            }
            WindowBase clip = bar.Field != null ? bar.Field.Parent : null;
            if (clip != null && clip != bar.Frame)
            {
                Rect area = clip.Area;
                clip.Area = new Rect(area.TopLeft.x, area.TopLeft.y, w - BCScale.S(7f), area.BottomRight.y);
            }
            if (bar.Field != null)
            {
                Rect area = bar.Field.Area;
                bar.Field.Area = new Rect(area.TopLeft.x, area.TopLeft.y, w - BCScale.S(30f), area.BottomRight.y);
            }
            if (bar.Hint != null)
            {
                Rect area = bar.Hint.Area;
                bar.Hint.Area = new Rect(area.TopLeft.x, area.TopLeft.y, w - BCScale.S(28f), area.BottomRight.y);
            }
            if (bar.Clear != null)
            {
                Rect area = bar.Clear.Area;
                bar.Clear.Area = new Rect(w - BCScale.S(26f), area.TopLeft.y, w - BCScale.S(6f), area.BottomRight.y);
            }
        }

        // The typed text (white in the layout) tinted as the name fields of "Name, age and
        // gender" (BetterCASNameFields): the game's blue without an interface theme, so the
        // field looks as the game's; the theme's text colour under one (the layout's blue
        // would stay dark under a dark theme).
        private static void Tint(Bar bar)
        {
            try
            {
                Color wanted = new Color(BetterCASThemeText.Themed()
                    ? (BetterCASThemeText.Ink().ARGB | 0xff000000U) : GameFieldColor);
                if (bar.Field.ShadeColor != wanted)
                {
                    bar.Field.ShadeColor = wanted;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderSearch.Tint", bcError);
            }
        }

        private static Bar Alive(Bar bar)
        {
            return bar != null && bar.Holder != null && !bar.Holder.Disposed && bar.Field != null && !bar.Field.Disposed
                ? bar : null;
        }

        // The field of this Create-a-Sim; made the first time it has to be shown.
        private static Bar SharedBar()
        {
            Bar alive = Alive(sBar);
            if (alive != null)
            {
                return alive;
            }
            sBar = null;
            if (sNoLayout)
            {
                return null;
            }
            try
            {
                sLayout = UIManager.LoadLayoutAndAddToWindow(
                    new ResourceKey(ResourceUtils.HashString64("BetterCASSliderSearch"), LayoutType, 0U), (UICategory)CASLayer);
                WindowBase holder = sLayout != null ? sLayout.GetWindowByExportID(1) : null;
                if (holder == null)
                {
                    sNoLayout = true;
                    BetterCASLog.Note("BetterCASSliderSearch.SharedBar",
                        "The layout BetterCASSliderSearch is not in the package: no search field for the sliders.");
                    return null;
                }
                holder.Visible = false;
                BetterCASThemeText.Apply(holder);

                Bar bar = new Bar();
                bar.Holder = holder;
                bar.Frame = holder.GetChildByID(FrameId, true);
                bar.Field = holder.GetChildByID(FieldId, true) as TextEdit;
                bar.Hint = holder.GetChildByID(HintId, true) as Text;
                bar.Clear = holder.GetChildByID(ClearId, true) as Text;
                if (bar.Field == null)
                {
                    sNoLayout = true;
                    return null;
                }

                Color ink = BetterCASBorrow.TextColor();
                // A text field takes no letter until it is told how many it may hold (EA does
                // the same for its name fields).
                bar.Field.MaxTextLength = MaxLength;
                bar.Field.Caption = string.Empty;
                bar.Field.Enabled = true;
                bar.Field.TooltipText = BetterCASText.Get(TooltipKey,
                    "Part of a slider's name: the sliders of the whole face that have it. At least 2 letters.");
                bar.Field.TextChange += OnTextChange;
                bar.Field.MouseDown += OnFieldMouseDown;
                Tint(bar);
                if (bar.Hint != null)
                {
                    bar.Hint.Caption = BetterCASText.Get(HintKey, "Search a slider...");
                    bar.Hint.TextColor = new Color((ink.ARGB & 0x00FFFFFFU) | 0x99000000U);
                    IgnoreMouse(bar.Hint, true);
                }
                if (bar.Clear != null)
                {
                    bar.Clear.Caption = "x";
                    bar.Clear.TextColor = ink;
                    bar.Clear.TooltipText = BetterCASText.Get(ClearKey, "Clear the search");
                    bar.Clear.Visible = false;
                    IgnoreMouse(bar.Clear, false);
                    bar.Clear.MouseUp += OnClearMouseUp;
                }
                holder.Tick += OnTick;
                // A new field starts from no search (the one of an earlier field ends). Apart:
                // an error there must not cost the field (the catch below turns it off).
                try
                {
                    Drop();
                }
                catch (Exception bcError)
                {
                    Reset();
                    BetterCASLog.Error("BetterCASSliderSearch.SharedBar (search)", bcError);
                }
                sBar = bar;
                return bar;
            }
            catch (Exception bcError)
            {
                sNoLayout = true;
                BetterCASLog.Error("BetterCASSliderSearch.SharedBar", bcError);
                return null;
            }
        }

        // From the face panels' watch, every frame: the field goes when no face panel shows
        // its sliders (it is not a child of a panel: nothing hides it with one). shown: the
        // face panel on screen (null: none, or one being left).
        internal static void HideIfIdle(WindowBase shown)
        {
            Bar bar = Alive(sBar);
            if (bar == null || !bar.Holder.Visible)
            {
                return;
            }
            if (shown == null || !ReferenceEquals(shown, bar.Root) || bar.Root.Disposed)
            {
                Hide(bar);
            }
        }

        internal static bool Showing
        {
            get
            {
                Bar bar = Alive(sBar);
                return bar != null && bar.Holder.Visible;
            }
        }

        // The field hidden, emptied; its panel's search ends (its lists come back).
        private static void Hide(Bar bar)
        {
            if (bar.Holder.Visible)
            {
                bar.Holder.Visible = false;
            }
            if (bar.Typed.Length > 0 || (bar.Field.Caption != null && bar.Field.Caption.Length > 0))
            {
                bar.Field.Caption = string.Empty;
                bar.Typed = string.Empty;
                ShowHint(bar);
            }
            bar.Wait = -1;
            if (sQuery.Length > 0)
            {
                Drop();
            }
        }

        private static void IgnoreMouse(WindowBase window, bool ignore)
        {
            try
            {
                PropertyInfo property = window != null ? window.GetType().GetProperty("IgnoreMouse", InstanceFlags) : null;
                if ((object)property != null && property.CanWrite && property.PropertyType == typeof(bool))
                {
                    property.SetValue(window, ignore, null);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderSearch.IgnoreMouse", bcError);
            }
        }

        private static Bar BarWith(WindowBase window)
        {
            Bar bar = Alive(sBar);
            return bar != null && (bar.Field == window || bar.Clear == window || bar.Holder == window) ? bar : null;
        }

        // ================================================================ typing

        private static void OnTextChange(WindowBase sender, UITextChangeEventArgs args)
        {
            try
            {
                Bar bar = BarWith(sender);
                if (bar == null)
                {
                    return;
                }
                string typed = bar.Field.Caption;
                bar.Typed = typed != null ? typed.Trim() : string.Empty;
                bar.Wait = WaitFrames;
                ShowHint(bar);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderSearch.OnTextChange", bcError);
            }
        }

        private static void ShowHint(Bar bar)
        {
            bool empty = bar.Typed.Length == 0;
            if (bar.Hint != null && bar.Hint.Visible != empty)
            {
                bar.Hint.Visible = empty;
            }
            if (bar.Clear != null && bar.Clear.Visible == empty)
            {
                bar.Clear.Visible = !empty;
            }
        }

        // A click in the field gives it the keyboard, as EA does for its name fields.
        private static void OnFieldMouseDown(WindowBase sender, UIMouseEventArgs args)
        {
            try
            {
                UIManager.SetFocus(InputContext.kICKeyboard, sender);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderSearch.OnFieldMouseDown", bcError);
            }
        }

        private static void OnClearMouseUp(WindowBase sender, UIMouseEventArgs args)
        {
            try
            {
                Bar bar = BarWith(sender);
                if (bar == null || args == null || args.MouseKey != MouseKeys.kMouseLeft)
                {
                    return;
                }
                bar.Field.Caption = string.Empty;
                bar.Typed = string.Empty;
                bar.Wait = 1;
                ShowHint(bar);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderSearch.OnClearMouseUp", bcError);
            }
        }

        // A moment after the last key: the lists of the panel, for what is typed.
        private static void OnTick(WindowBase sender, UIEventArgs args)
        {
            Bar bar = BarWith(sender);
            if (bar == null || bar.Wait < 0)
            {
                return;
            }
            if (bar.Root == null || bar.Root.Disposed)
            {
                bar.Wait = -1;
                return;
            }
            if (bar.Wait > 0)
            {
                bar.Wait--;
                return;
            }
            bar.Wait = -1;
            try
            {
                string query = bar.Typed.Length >= MinLetters ? Fold(bar.Typed) : string.Empty;
                bool same = query == sQuery && (query.Length == 0 || ReferenceEquals(sQueryRoot, bar.Root));
                if (same)
                {
                    return;
                }
                sQuery = query;
                sQueryRoot = query.Length > 0 ? bar.Root : null;
                sMatches = null;
                sTags.Clear();
                BetterCASSliderTools.RebuildPanel(bar.Root as CASFacialBlendPanel);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderSearch.OnTick", bcError);
            }
        }

        // The search ends: its panel gets its usual lists back. Only a panel still on
        // screen: a face panel the player left is unloaded by the game and never shown
        // again (EA's SetState), and the windows of a Create-a-Sim that closed are gone
        // without being marked Disposed.
        private static void Drop()
        {
            WindowBase root = sQueryRoot;
            Reset();
            if (root != null && !root.Disposed && root.Visible)
            {
                BetterCASSliderTools.RebuildPanel(root as CASFacialBlendPanel);
            }
        }

        private static void Reset()
        {
            sQuery = string.Empty;
            sQueryRoot = null;
            sMatches = null;
            sTags.Clear();
        }

        // Create-a-Sim is closing (BetterCASSliderTools.Release): the search ends with it,
        // without filling the lists again (they go with Create-a-Sim), and the field is
        // empty in the next one.
        internal static void Release()
        {
            Reset();
            Bar bar = sBar;
            if (bar == null)
            {
                return;
            }
            bar.Typed = string.Empty;
            bar.Wait = -1;
            bar.Root = null;
            try
            {
                if (Alive(bar) != null)
                {
                    bar.Field.Caption = string.Empty;
                    ShowHint(bar);
                    if (bar.Holder.Visible)
                    {
                        bar.Holder.Visible = false;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSliderSearch.Release", bcError);
            }
        }
    }
}
