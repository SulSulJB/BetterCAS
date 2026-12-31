// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Xml;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Compatibility with interface themes: BetterCAS takes its look from the
     * interface the game really loaded (EA's, or a UI mod's), never from colours of its own.
     *
     * Read in UI.dll / SimIFace.dll / ScriptCore.dll of 1.67:
     *   - the settings of the layout really loaded (BetterCASLayoutData). Simulator
     *     LoadXMLString / CountResources / LoadNthXml hand the full resource key (type
     *     included) to the game's resource manager (Sims3Common.dll);
     *   - the drawing of a native icon (IconOf, HandleOf) and the theme's grid colours
     *     (GridColors).
     * New controls drawn like a native one come from BetterCASUiDelta (a fresh copy of the
     * game's layout, the theme's when a UI mod replaces it).
     *
     * Nothing here writes into the game's memory: only the public UI calls the game's own
     * code uses, and reflection on managed fields.
     */
    internal static class BetterCASStyle
    {
        // Create-a-Sim closed: what was read is read again next time (the player may have
        // changed the installed interface in between).
        internal static void Reset()
        {
            ForgetGridColors();
            BetterCASLayoutData.Forget();
            BetterCASThemeGap.Forget();
        }

        // ---- the drawing of an icon: its handle, read from the managed field the game's
        // own IconDrawable uses (DrawableBase.mDrawableHandle; the getter is internal).
        private static readonly FieldInfo DrawableHandleField =
            typeof(DrawableBase).GetField("mDrawableHandle", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        internal static IconDrawable IconOf(WindowBase window)
        {
            Button button = window as Button;
            MultiDrawable parts = button != null ? button.Drawable as MultiDrawable : null;
            return parts != null ? parts[1U] as IconDrawable : null;
        }

        // The colours the installed interface gives a list's hovered and selected cell: those
        // of the game's own catalogue grid (Hair's, 0x05DBCF21) in the CASHair layout the game
        // uses (the theme's when a UI mod replaces it), read from its text. Read once per
        // Create-a-Sim (Forget). False when the grid or its colours are not there.
        // (Before: read on the grid of a loaded copy of the layout, whose colour getter threw
        // in game - errors log of test 2e - and was tried again at every call.)
        private const uint HairGridId = 0x05DBCF21U;
        private static bool sGridTried;
        private static bool sGridRead;
        private static Color sGridHighlight;
        private static Color sGridSelected;

        internal static bool GridColors(out Color highlight, out Color selected)
        {
            if (!sGridTried)
            {
                sGridTried = true;
                try
                {
                    Dictionary<uint, BCLayoutWindow> windows = BetterCASLayoutData.Active("CASHair");
                    BCLayoutWindow grid;
                    if (windows != null && windows.TryGetValue(HairGridId, out grid)
                        && !string.IsNullOrEmpty(grid.Highlight) && !string.IsNullOrEmpty(grid.Selection))
                    {
                        sGridHighlight = new Color(BetterCASLayoutData.Number(grid.Highlight));
                        sGridSelected = new Color(BetterCASLayoutData.Number(grid.Selection));
                        sGridRead = true;
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASStyle.GridColors", bcError);
                }
            }
            highlight = sGridHighlight;
            selected = sGridSelected;
            return sGridRead && highlight.Alpha != 0;
        }

        internal static void ForgetGridColors()
        {
            sGridTried = false;
            sGridRead = false;
        }

        // A short caption of one of BetterCAS's round buttons ("1".."5", "+", "-": the
        // outfit numbers), drawn as a white picture in the button's icon instead. The code
        // cannot change a caption's colours (only the layout's, the game's blue), while an
        // icon is tinted in the button's state colours, so under a theme in the theme's
        // colours (BetterCASGameIcons), like every other icon of BetterCAS. Without the
        // picture (older package) the caption stays.
        internal static void GlyphIcon(Button button, string glyph, string caption)
        {
            if (button == null)
            {
                return;
            }
            try
            {
                IconDrawable icon = IconOf(button);
                ResourceKey key = ResourceKey.CreatePNGKey("BetterCAS_Glyph" + glyph + "_white", 0U);
                if (icon != null && World.ResourceExists(key))
                {
                    icon.Image = UIManager.LoadUIImage(key);
                    button.Caption = string.Empty;
                    button.Invalidate();
                    return;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASStyle.GlyphIcon", bcError);
            }
            button.Caption = caption;
        }

        internal static uint HandleOf(DrawableBase drawable)
        {
            object value = drawable != null && DrawableHandleField != null ? DrawableHandleField.GetValue(drawable) : null;
            return value is uint ? (uint)value : 0U;
        }

        internal static IUIManager Manager
        {
            get { return AppDomain.CurrentDomain.GetData("UIManager") as IUIManager; }
        }
    }

    // One window of a layout, as written in the layout's XML.
    internal sealed class BCLayoutWindow
    {
        public uint Id;
        public string Area;
        public uint[] StateColors;     // the first icon's 8 colours (normal, disabled, hover, pressed, then selected)
        public uint[] CaptionColors;
        public string Highlight;
        public string Selection;
        public string TextColor;
        public bool HasGlow;           // a GlowModulate effect (the halo under the mouse) and its colours
        public uint Glow1;
        public uint Glow2;
        public uint Anchor;            // SimpleLayout: 0 none, 2 hung from the bottom of its panel, 8 from the right
    }

    /*
     * The XML of a layout as the game's resource manager hands it out (see BetterCASStyle,
     * point 2). Read once per Create-a-Sim and kept as text, parsed on demand.
     */
    internal static class BetterCASLayoutData
    {
        private static readonly Dictionary<string, Dictionary<uint, BCLayoutWindow>> sActive =
            new Dictionary<string, Dictionary<uint, BCLayoutWindow>>();

        internal static void Forget()
        {
            sActive.Clear();
        }

        internal static bool IsRead(string layoutName)
        {
            return sActive.ContainsKey(layoutName);
        }

        internal static ResourceKey Key(string layoutName)
        {
            return ResourceKey.CreateUILayoutKey(layoutName, 0U);
        }

        // The windows of the layout the game resolves for this name (null: not readable).
        internal static Dictionary<uint, BCLayoutWindow> Active(string layoutName)
        {
            Dictionary<uint, BCLayoutWindow> windows;
            if (sActive.TryGetValue(layoutName, out windows))
            {
                return windows;
            }
            windows = Index(Parse(Simulator.LoadXMLString(Key(layoutName))));
            sActive[layoutName] = windows;
            return windows;
        }

        internal static XmlDocument Parse(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }
            int start = text.IndexOf('<');
            if (start < 0)
            {
                return null;
            }
            XmlDocument document = new XmlDocument();
            document.LoadXml(text.Substring(start));   // a byte-order mark comes as text before '<'
            return document;
        }

        internal static Dictionary<uint, BCLayoutWindow> Index(XmlDocument document)
        {
            if (document == null)
            {
                return null;
            }
            Dictionary<uint, BCLayoutWindow> windows = new Dictionary<uint, BCLayoutWindow>();
            foreach (XmlNode node in document.GetElementsByTagName("object"))
            {
                XmlElement element = node as XmlElement;
                if (element == null)
                {
                    continue;
                }
                BCLayoutWindow window = new BCLayoutWindow();
                foreach (XmlNode child in element.ChildNodes)
                {
                    XmlElement prop = child as XmlElement;
                    if (prop == null || prop.Name != "prop")
                    {
                        continue;
                    }
                    switch (prop.GetAttribute("name"))
                    {
                        case "ControlID": window.Id = Number(prop.GetAttribute("value")); break;
                        case "Area": window.Area = prop.GetAttribute("value"); break;
                        case "CaptionColors": window.CaptionColors = Values(prop); break;
                        case "HighlightColor": window.Highlight = prop.GetAttribute("value"); break;
                        case "SelectionColor": window.Selection = prop.GetAttribute("value"); break;
                        case "TextColor": window.TextColor = prop.GetAttribute("value"); break;
                        case "ButtonDrawable": window.StateColors = FirstStateColors(prop); break;
                        case "WinProcs": ReadGlow(prop, window); break;
                    }
                }
                if (window.Id != 0U && !windows.ContainsKey(window.Id))
                {
                    windows[window.Id] = window;
                }
            }
            return windows;
        }

        private static uint[] FirstStateColors(XmlElement drawable)
        {
            foreach (XmlNode node in drawable.GetElementsByTagName("prop"))
            {
                XmlElement prop = node as XmlElement;
                if (prop != null && prop.GetAttribute("name") == "StateColors")
                {
                    return Values(prop);
                }
            }
            return null;
        }

        // The first GlowModulate of a window's effects: its two colours. And its anchoring.
        private static void ReadGlow(XmlElement winProcs, BCLayoutWindow window)
        {
            foreach (XmlNode node in winProcs.ChildNodes)
            {
                XmlElement effect = node as XmlElement;
                string kind = effect != null && effect.Name == "object" ? effect.GetAttribute("cls") : string.Empty;
                if (kind != "SimpleLayout" && (kind != "GlowModulate" || window.HasGlow))
                {
                    continue;
                }
                foreach (XmlNode child in effect.ChildNodes)
                {
                    XmlElement prop = child as XmlElement;
                    if (prop == null || prop.Name != "prop")
                    {
                        continue;
                    }
                    string name = prop.GetAttribute("name");
                    if (name == "Color1")
                    {
                        window.Glow1 = Number(prop.GetAttribute("value"));
                    }
                    else if (name == "Color2")
                    {
                        window.Glow2 = Number(prop.GetAttribute("value"));
                    }
                    else if (name == "Anchor" && kind == "SimpleLayout")
                    {
                        window.Anchor = Number(prop.GetAttribute("value"));
                    }
                }
                window.HasGlow = window.HasGlow || kind == "GlowModulate";
            }
        }

        private static uint[] Values(XmlElement prop)
        {
            List<uint> values = new List<uint>();
            foreach (XmlNode node in prop.ChildNodes)
            {
                if (node is XmlElement && node.Name == "value")
                {
                    values.Add(Number(node.InnerText));
                }
            }
            return values.ToArray();
        }

        internal static uint Number(string text)
        {
            try
            {
                text = (text ?? string.Empty).Trim();
                if (text.StartsWith("0x") || text.StartsWith("0X"))
                {
                    return Convert.ToUInt32(text.Substring(2), 16);
                }
                return text.Length > 0 ? Convert.ToUInt32(text, CultureInfo.InvariantCulture) : 0U;
            }
            catch (Exception)
            {
                return 0U;
            }
        }

        // "l,t,r,b" of a layout, in the game's pixels (the layout's values times the UI scale).
        internal static bool AreaOf(string text, out Rect area)
        {
            area = new Rect(0f, 0f, 0f, 0f);
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            string[] parts = text.Split(',');
            if (parts.Length != 4)
            {
                return false;
            }
            float[] v = new float[4];
            for (int i = 0; i < 4; i++)
            {
                if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]))
                {
                    return false;
                }
            }
            area = BCScale.R(v[0], v[1], v[2], v[3]);
            return true;
        }
    }

    /*
     * CASPhysical, the white panel behind Hair, Eyebrows, Beard and Body hair: the first
     * screen moved from BetterCAS's copy of the layout to C# (the others: BetterCASUiDelta).
     *
     * EA's Load, same steps (UI.dll 1.67: LoadLayoutAndAddToWindow, sPhysicalLayout,
     * gSingleton), then BetterCAS's changes at once, before any other code sees the panel:
     * the panel is already attached and its Init has run (EA's Init only looks the windows
     * up by ID and wires their clicks), and nothing has measured it yet.
     *
     * BetterCAS's changes, the ones its copy of the layout made:
     *   - the panel, the "Long" and the "Short" backgrounds: 505 x 755 (EA: 409 wide);
     *   - the holder of the X (0x05DB9C00): the same distance from the right edge as in EA's;
     *   - the slicing of the "Long" picture (Slice), when it is EA's.
     * Sizes only ever grow ("at least"), so this does nothing when BetterCAS's copy of the
     * layout is still in the package (it already has these sizes), and nothing twice.
     * A window the installed layout does not have: that step is skipped and reported.
     */
    [TypePatch(typeof(CASPhysical))]
    public class CASPhysicalPatch_UiCompat
    {
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo LayoutField = typeof(CASPhysical).GetField("sPhysicalLayout", StaticFlags);
        private static readonly FieldInfo SingletonField = typeof(CASPhysical).GetField("gSingleton", StaticFlags);

        // Replaces EA CASPhysical.Load: same loading, then BetterCAS's sizes.
        private static void Load()
        {
            Layout layout = UIManager.LoadLayoutAndAddToWindow(ResourceKey.CreateUILayoutKey("CASPhysical", 0U), (UICategory)57857285);
            if (LayoutField != null)
            {
                LayoutField.SetValue(null, layout);
            }
            CASPhysical panel = layout != null ? layout.GetWindowByExportID(1) as CASPhysical : null;
            if (SingletonField != null)
            {
                SingletonField.SetValue(null, panel);
            }
            // EA's own loading is done. What follows must never stop Create-a-Sim.
            try
            {
                BetterCASPhysicalLayout.Apply(panel);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASPhysical.Load (BetterCAS sizes)", bcError);
            }
        }
    }

    internal static class BetterCASPhysicalLayout
    {
        private const string LayoutName = "CASPhysical";
        private const uint CloseButtonId = 0x05DB9C00U;
        private const uint LongPanelId = 0x05DB9D00U;
        private const uint ShortPanelId = 0x05DB9D01U;
        private const float WidthDesign = 505f;    // BetterCAS's Physical panel (EA: 409)
        private const float HeightDesign = 755f;   // (EA: 574 for the panel, 616 / 448 for the backgrounds)

        internal static void Apply(CASPhysical panel)
        {
            if (panel == null || panel.Disposed)
            {
                return;
            }
            StringBuilder report = new StringBuilder();
            if (BetterCASUiProbe.FirstTime(LayoutName))
            {
                BetterCASUiProbe.LayoutVersusLive(LayoutName, panel, report);   // P0, before anything moves
            }

            Rect before = panel.Area;
            float width = BCScale.S(WidthDesign);
            float height = BCScale.S(HeightDesign);
            Grow(panel, width, height, "panel", report);

            WindowBase close = panel.GetChildByID(CloseButtonId, true);
            WindowBase holder = close != null ? close.Parent : null;
            if (holder == null || holder == panel)
            {
                report.Append("\r\n  X holder: not found, not moved");
            }
            else
            {
                Rect area = holder.Area;
                float fromRight = before.Width - area.TopLeft.x;
                float x = panel.Area.Width - fromRight;
                if (Math.Abs(x - area.TopLeft.x) > 0.5f)
                {
                    holder.Area = new Rect(x, area.TopLeft.y, x + area.Width, area.TopLeft.y + area.Height);
                }
                report.Append("\r\n  X holder: ").Append(Describe(area)).Append(" -> ").Append(Describe(holder.Area));
            }
            WindowBase longPanel = panel.GetChildByID(LongPanelId, true);
            Grow(longPanel, width, height, "Long", report);
            Slice(longPanel as Window, report);
            Grow(panel.GetChildByID(ShortPanelId, true), width, height, "Short", report);
            BetterCASUiProbe.Line("CASPhysical sizes (UI scale " + BCScale.Factor.ToString(CultureInfo.InvariantCulture) + "):" + report);
        }

        private static void Grow(WindowBase window, float width, float height, string name, StringBuilder report)
        {
            report.Append("\r\n  ").Append(name).Append(": ");
            if (window == null)
            {
                report.Append("not found, not resized");
                return;
            }
            Rect area = window.Area;
            float w = Math.Max(area.Width, width);
            float h = Math.Max(area.Height, height);
            report.Append(Describe(area));
            if (Math.Abs(w - area.Width) > 0.5f || Math.Abs(h - area.Height) > 0.5f)
            {
                window.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.TopLeft.x + w, area.TopLeft.y + h);
                report.Append(" -> ").Append(Describe(window.Area));
            }
            else
            {
                report.Append(" (already that size)");
            }
        }

        // The "Long" background is a 9-slice picture (StdDrawable.ScaleArea: left, top, right,
        // bottom, in fractions of the picture). EA stretches it from 90 % of its height down
        // (top 0.9, bottom 0.1), for 616 pixels; BetterCAS's copy of the layout stretches it
        // between 55 % and 62 % (top 0.55, bottom 0.38), so that at 755 pixels the divider of
        // the picture stays where the catalog ends. Changed only when the slicing in use is
        // EA's: a theme that sliced its own picture its own way keeps it.
        private const float EASliceTop = 0.9f, EASliceBottom = 0.1f;
        private const float SliceTop = 0.55f, SliceBottom = 0.38f;

        private static void Slice(Window background, StringBuilder report)
        {
            report.Append("\r\n  Long slicing: ");
            StdDrawable picture = background != null ? background.Drawable as StdDrawable : null;
            if (picture == null)
            {
                report.Append("no 9-slice picture, not changed");
                return;
            }
            Rect slice = picture.ScaleArea;
            report.Append(Fractions(slice));
            if (Math.Abs(slice.TopLeft.y - EASliceTop) < 0.01f && Math.Abs(slice.BottomRight.y - EASliceBottom) < 0.01f)
            {
                picture.ScaleArea = new Rect(slice.TopLeft.x, SliceTop, slice.BottomRight.x, SliceBottom);
                report.Append(" -> ").Append(Fractions(picture.ScaleArea));
            }
            else if (Math.Abs(slice.TopLeft.y - SliceTop) < 0.01f && Math.Abs(slice.BottomRight.y - SliceBottom) < 0.01f)
            {
                report.Append(" (already BetterCAS's)");
            }
            else
            {
                report.Append(" (not EA's: the installed interface's own, kept)");
            }
        }

        private static string Fractions(Rect area)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:0.###},{1:0.###},{2:0.###},{3:0.###}",
                area.TopLeft.x, area.TopLeft.y, area.BottomRight.x, area.BottomRight.y);
        }

        internal static string Describe(Rect area)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:0.#},{1:0.#},{2:0.#},{3:0.#}",
                area.TopLeft.x, area.TopLeft.y, area.BottomRight.x, area.BottomRight.y);
        }
    }

    /*
     * Developer probes of the interface. They only READ, except P2, which works on
     * a copy never attached to the interface, and the report they write. Their file:
     * BetterCAS_UiProbe in the game's documents folder, one per game session.
     */
    internal static class BetterCASUiProbe
    {
        internal static bool Enabled;   // off in the public build; "bettercas_devlogs" turns it on (BetterCASReport)

        private const uint StateColorsProp = 0x4F3C4A2BU;    // IconDrawable/PropertyID kPropIconDrawableStateColors
        private const uint IconScaleProp = 0x4F3C4A2AU;      // IconDrawable/PropertyID kPropIconDrawableScale
        private const uint MaleButtonId = 0x05DB9703U;
        private const uint FemaleButtonId = 0x05DB9704U;
        private const uint ToddlerButtonId = 0x05DB9705U;

        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo BasicsField = typeof(CASBasics).GetField("gSingleton", StaticFlags);
        private static readonly FieldInfo HairField = typeof(CASHair).GetField("gSingleton", StaticFlags);

        private static bool sBasicsDone;
        private static bool sHairDone;
        private static int sSession;
        private static uint sFile;
        private static bool sFileFailed;
        private static string sBasicsSeen;
        private static int sBasicsSeenLines;

        // Every frame of Create-a-Sim (BetterCASFavorites' watch): two field reads until done.
        internal static void Frame()
        {
            if (!Enabled || (sBasicsDone && sHairDone))
            {
                return;
            }
            try
            {
                if (!sBasicsDone)
                {
                    CASBasics basics = BasicsField != null ? BasicsField.GetValue(null) as CASBasics : null;
                    // Test 1 never saw the Basics screen ready: what the watch sees is written
                    // each time it changes (a few lines per Create-a-Sim).
                    string seen = basics == null ? "none" : "Disposed " + basics.Disposed
                        + ", InitCalled " + basics.InitCalled + ", Visible " + basics.Visible;
                    if (seen != sBasicsSeen && sBasicsSeenLines < 8)
                    {
                        sBasicsSeen = seen;
                        sBasicsSeenLines++;
                        Line("watch: CASBasics " + seen + (BasicsField == null ? " (field gSingleton not found)" : string.Empty));
                    }
                    if (basics != null && !basics.Disposed && basics.Visible)
                    {
                        sBasicsDone = true;
                        Basics(basics);
                    }
                }
                if (!sHairDone)
                {
                    CASHair hair = HairField != null ? HairField.GetValue(null) as CASHair : null;
                    if (hair != null && !hair.Disposed && hair.Visible)
                    {
                        sHairDone = true;
                        Grids("CASHair", hair);
                    }
                }
            }
            catch (Exception bcError)
            {
                sBasicsDone = sHairDone = true;
                BetterCASLog.Error("BetterCASUiProbe.Frame", bcError);
            }
        }

        // Create-a-Sim closed: the next one is probed again.
        internal static void EndSession()
        {
            sBasicsDone = false;
            sHairDone = false;
            sProbed.Clear();
            sBasicsSeen = null;
            sBasicsSeenLines = 0;
        }

        // True the first time in this Create-a-Sim (a screen can be loaded again and again).
        private static readonly List<string> sProbed = new List<string>();

        internal static bool FirstTime(string screen)
        {
            if (!Enabled || sProbed.Contains(screen))
            {
                return false;
            }
            sProbed.Add(screen);
            return true;
        }

        // ---------------------------------------------------------------- P0: the layout really loaded

        // What the resource manager gives for this layout, compared with the windows the game
        // really made from it (before BetterCAS moves anything): if the Areas of the text
        // match the live windows, the text is the layout in use.
        internal static void LayoutVersusLive(string layoutName, WindowBase live, StringBuilder unused)
        {
            if (!Enabled)
            {
                return;
            }
            StringBuilder text = new StringBuilder("P0 " + layoutName + ":");
            try
            {
                ResourceKey key = BetterCASLayoutData.Key(layoutName);
                uint count = Simulator.CountResources(key);
                text.Append("\r\n  CountResources = ").Append(count);
                string winner = null;
                try
                {
                    winner = Simulator.LoadXMLString(key);
                }
                catch (Exception error)
                {
                    text.Append("\r\n  LoadXMLString: ").Append(error.GetType().Name).Append(' ').Append(error.Message);
                }
                text.Append("\r\n  LoadXMLString: ").Append(winner == null ? "null" : winner.Length + " characters, starts \"" + Clip(winner) + "\"");
                XmlDocument parsed = null;
                try
                {
                    parsed = BetterCASLayoutData.Parse(winner);
                }
                catch (Exception error)
                {
                    text.Append("\r\n    not readable as XML: ").Append(error.Message);
                }
                Dictionary<uint, BCLayoutWindow> active = BetterCASLayoutData.Index(parsed);
                text.Append("\r\n    ").Append(Compare(active, live));
                for (uint i = 0; i < count && i < 6U; i++)
                {
                    XmlDocument nth = null;
                    try
                    {
                        nth = Simulator.LoadNthXml(key, i);
                    }
                    catch (Exception error)
                    {
                        text.Append("\r\n  LoadNthXml(").Append(i).Append("): ").Append(error.GetType().Name).Append(' ').Append(error.Message);
                        continue;
                    }
                    Dictionary<uint, BCLayoutWindow> windows = BetterCASLayoutData.Index(nth);
                    text.Append("\r\n  LoadNthXml(").Append(i).Append("): ")
                        .Append(nth == null ? "null" : nth.OuterXml.Length + " characters"
                            + (parsed != null && nth.OuterXml == parsed.OuterXml ? ", same as LoadXMLString" : ", differs from LoadXMLString"))
                        .Append("\r\n    ").Append(Compare(windows, live));
                }
            }
            catch (Exception error)
            {
                text.Append("\r\n  stopped: ").Append(error.GetType().Name).Append(' ').Append(error.Message);
            }
            Line(text.ToString());
        }

        private static string Compare(Dictionary<uint, BCLayoutWindow> windows, WindowBase live)
        {
            if (windows == null)
            {
                return "no windows read";
            }
            int compared = 0, same = 0;
            string firstDifference = null;
            foreach (BCLayoutWindow window in windows.Values)
            {
                Rect written;
                if (!BetterCASLayoutData.AreaOf(window.Area, out written))
                {
                    continue;
                }
                WindowBase made = live != null ? live.GetChildByID(window.Id, true) : null;
                if (made == null)
                {
                    continue;
                }
                compared++;
                Rect area = made.Area;
                if (Math.Abs(area.TopLeft.x - written.TopLeft.x) < 1f && Math.Abs(area.TopLeft.y - written.TopLeft.y) < 1f
                    && Math.Abs(area.Width - written.Width) < 1f && Math.Abs(area.Height - written.Height) < 1f)
                {
                    same++;
                }
                else if (firstDifference == null)
                {
                    firstDifference = window.Id.ToString("X8") + " written " + window.Area + ", live " + BetterCASPhysicalLayout.Describe(area);
                }
            }
            return windows.Count + " windows with an ID; Areas compared with the live screen: " + same + "/" + compared + " the same"
                + (firstDifference != null ? " (first difference: " + firstDifference + ")" : string.Empty);
        }

        // ---------------------------------------------------------------- P1 on the Basics screen

        private static void Basics(CASBasics basics)
        {
            sSession++;
            Line("==== Create-a-Sim " + sSession + " of this game session");
            LayoutVersusLive("CASBasics", basics, null);
            StringBuilder text = new StringBuilder("P1, CASBasics:");
            try
            {
                Dictionary<uint, BCLayoutWindow> active = BetterCASLayoutData.Active("CASBasics");
                foreach (uint id in new uint[] { MaleButtonId, FemaleButtonId, ToddlerButtonId })
                {
                    BCLayoutWindow written = null;
                    if (active != null)
                    {
                        active.TryGetValue(id, out written);
                    }
                    text.Append("\r\n  ").Append(id.ToString("X8")).Append(" layout in use, StateColors: ")
                        .Append(written != null ? Colors(written.StateColors) : "not read");
                }
                // The other copies (EA's, a theme's...) of the same layout: their Toddler colours.
                uint count = Simulator.CountResources(BetterCASLayoutData.Key("CASBasics"));
                for (uint i = 0; i < count && i < 6U; i++)
                {
                    Dictionary<uint, BCLayoutWindow> windows = BetterCASLayoutData.Index(Simulator.LoadNthXml(BetterCASLayoutData.Key("CASBasics"), i));
                    BCLayoutWindow toddler = null;
                    if (windows != null)
                    {
                        windows.TryGetValue(ToddlerButtonId, out toddler);
                    }
                    text.Append("\r\n  copy ").Append(i).Append(", Toddler StateColors: ").Append(toddler != null ? Colors(toddler.StateColors) : "none");
                }

                // P1: one read of the icon's state colours through the game's property call.
                WindowBase native = basics.GetChildByID(ToddlerButtonId, true);
                IconDrawable icon = BetterCASStyle.IconOf(native);
                text.Append("\r\n  P1 native Toddler: ").Append(native == null ? "not found" : (icon == null ? "no icon drawing" : ReadIcon(icon)));
            }
            catch (Exception error)
            {
                text.Append("\r\n  stopped: ").Append(error.GetType().Name).Append(' ').Append(error.Message);
            }
            Line(text.ToString());
        }

        private static string ReadIcon(IconDrawable icon)
        {
            IUIManager manager = BetterCASStyle.Manager;
            uint handle = BetterCASStyle.HandleOf(icon);
            if (manager == null || handle == 0U)
            {
                return "no handle (manager " + (manager != null) + ")";
            }
            // The handle is checked first with a value both sides can read (the scale).
            float scale = icon.Scale;
            float scaleByHandle = manager.GetFloatProperty(handle, IconScaleProp);
            uint read = manager.GetUInt32Property(handle, StateColorsProp);
            return "scale " + scale.ToString(CultureInfo.InvariantCulture) + " / by handle "
                + scaleByHandle.ToString(CultureInfo.InvariantCulture) + "; GetUInt32Property(StateColors) = 0x" + read.ToString("X8");
        }

        // ---------------------------------------------------------------- P4: grid colours

        private static void Grids(string layoutName, WindowBase screen)
        {
            StringBuilder text = new StringBuilder("P4 " + layoutName + " grids (live highlight / selected, then the layout in use):");
            try
            {
                Dictionary<uint, BCLayoutWindow> active = BetterCASLayoutData.Active(layoutName);
                List<ItemGrid> grids = new List<ItemGrid>();
                FindGrids(screen, grids, 0);
                foreach (ItemGrid grid in grids)
                {
                    BCLayoutWindow written = null;
                    if (active != null)
                    {
                        active.TryGetValue(grid.ID, out written);
                    }
                    text.Append("\r\n  ").Append(grid.ID.ToString("X8"))
                        .Append(" live ").Append(grid.GridHighlightedBackgroundColor.ARGB.ToString("X8"))
                        .Append(" / ").Append(grid.GridSelectedBackgroundColor.ARGB.ToString("X8"))
                        .Append("; layout Highlight ").Append(written != null ? written.Highlight ?? "-" : "?")
                        .Append(" Selection ").Append(written != null ? written.Selection ?? "-" : "?");
                }
                if (grids.Count == 0)
                {
                    text.Append("\r\n  no grid");
                }
            }
            catch (Exception error)
            {
                text.Append("\r\n  stopped: ").Append(error.GetType().Name).Append(' ').Append(error.Message);
            }
            Line(text.ToString());
        }

        private static void FindGrids(WindowBase window, List<ItemGrid> grids, int depth)
        {
            if (window == null || depth > 30 || grids.Count > 40)
            {
                return;
            }
            ItemGrid grid = window as ItemGrid;
            if (grid != null)
            {
                grids.Add(grid);
            }
            for (uint i = 0; i < 512U; i++)
            {
                WindowBase child = window.GetChildByIndex(i);
                if (child == null)
                {
                    break;
                }
                FindGrids(child, grids, depth + 1);
            }
        }

        // ---------------------------------------------------------------- the report file

        private static string Colors(uint[] colors)
        {
            if (colors == null || colors.Length == 0)
            {
                return "none";
            }
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < colors.Length; i++)
            {
                text.Append(i == 4 ? " | " : (i > 0 ? " " : string.Empty)).Append(colors[i].ToString("X8"));
            }
            return text.ToString();
        }

        private static string Clip(string text)
        {
            string start = text.Length > 60 ? text.Substring(0, 60) : text;
            return start.Replace("\r", " ").Replace("\n", " ").Replace("\"", "'");
        }

        internal static void Line(string text)
        {
            if (!Enabled || sFileFailed)
            {
                return;
            }
            try
            {
                if (sFile == 0U)
                {
                    Simulator.CreateExportFile(ref sFile, "BetterCAS_UiProbe");
                    if (sFile == 0U)
                    {
                        sFileFailed = true;
                        return;
                    }
                    Append("BetterCAS UI probes (docs/ui_compat/phase2.md). Build: " + BetterCASReport.BuildStamp + "\r\n\r\n");
                }
                Append(text + "\r\n\r\n");
            }
            catch (Exception)
            {
                sFileFailed = true;   // the probe never stops the game
            }
        }

        private static void Append(string text)
        {
            const int chunkSize = 400;
            char[] chunk = new char[chunkSize + 1];
            int position = 0;
            while (position < text.Length)
            {
                int count = Math.Min(chunkSize, text.Length - position);
                text.CopyTo(position, chunk, 0, count);
                chunk[count] = (char)0;
                if (!Simulator.AppendToScriptErrorFile(sFile, chunk))
                {
                    sFileFailed = true;
                    return;
                }
                position += count;
            }
        }
    }
}
