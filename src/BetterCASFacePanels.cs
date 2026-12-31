// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;
using static Sims3.SimIFace.CAS.FacialBlend;   // PresetFacialRegions is declared inside FacialBlend

namespace BetterCAS
{
    /*
     * Face panels: Head and ears, Eyes, Nose, Mouth - and Eyebrows and Beard.
     *
     * 1. Presets in pages. EA lists every face preset in one scrolling grid. Here the grid
     *    shows one page, with a pager under it (first, previous, "2/5", next, last) and the
     *    mouse wheel, like Hair. Only the presets of the page are built.
     * 2. Bigger panel. Two buttons in the pager row add items per row and rows (click for
     *    more, back to EA's 4 x 3 after the most this screen has room for), like Hair.
     * 3. Taller sliders. In the Advanced view (sliders), the list shows up to 3 more sliders
     *    when the screen has room, so less scrolling.
     *
     * How it is done:
     *   - EA's CASFacialBlendPanel.PopulatePresetsGrid (the loop that fills the presets
     *     grid, shared by the four panels) is replaced by the same loop, for one page.
     *   - The pager row is in the panel layouts (window 0x0BCA3900). A layout without it
     *     gets it from a small layout of its own ("BetterCASFacePager"). The row sits
     *     inside EA's frame, under the grid, with the "rows" button on its left; the
     *     "items per row" arrow (0x0BCA3908, a child of the panel) sits next to the X.
     *     Like Hair, Clothing and Makeup.
     *   - Sizes: every window that is resized or moved keeps the size / place EA gave it,
     *     and gets it back at 4 x 3, in the other view, and when the panel is left.
     *   - The white panel behind is EA's Face panel (CASFacialDetails), shared with
     *     Makeup and Tattoos: it gets its size back when no face panel is shown.
     *
     * Eyebrows (EA's CASEyebrows, a panel of its own in Physical) gets the same pages,
     * pager and size buttons:
     *   - EA's CASEyebrows.PopulateEyebrowGrid is replaced by the same loop, for one page.
     *     Each tile is still made by EA's own AddPresetGridItem. The page of the eyebrows
     *     the Sim wears is the one shown first.
     *   - The white panel behind is EA's Physical panel (CASPhysical), shared with Hair.
     *     It gets its size back when Eyebrows is left: at once when Hair, Beard or Body
     *     hair is pressed, so the next screen always finds EA's size.
     *
     * Beard (EA's CASBeard, another panel of Physical) works like Eyebrows. Its own code
     * is in BetterCASBeardPages.cs (the other part of this class).
     *
     * At 4 x 3 nothing is resized: only the pager is added and the scrollbar hidden.
     * Create-a-Pet keeps EA's panels. An error in here never stops the panel: EA's full
     * list is shown instead.
     *
     * Kept in its own files (this one and BetterCASBeardPages.cs). Another file calls it
     * only for the Beard (CASBeardBodyHairCustomFilterBridge: BeardStarClicked). It drives
     * the sliders' order button and search field (BetterCASSliderTools.cs,
     * BetterCASSliderSearch.cs): it places them with the sliders view, and its watch hides
     * the field and refreshes the sliders' values. Turn it off with Enabled.
     */
    internal static partial class BetterCASFacePanels
    {
        // false: the face presets are listed exactly as EA lists them.
        public static bool Enabled = true;

        // false: the sliders list of the Advanced view keeps EA's height.
        public static bool TallSliders = true;

        private const int MinColumns = 4;        // EA's grid: 4 x 3
        private const int MinRows = 3;
        private const int MaxSizeEver = 8;
        private const int SliderRowsMore = 3;    // sliders added to the 3 EA shows

        [PersistableStatic]
        private static int sColumns = MinColumns;
        [PersistableStatic]
        private static int sRows = MinRows;

        private static int sMaxColumns = MinColumns;
        private static int sMaxRows = MinRows;

        private static int Columns { get { return Clamp(sColumns, MinColumns, sMaxColumns); } }
        private static int Rows { get { return Clamp(sRows, MinRows, sMaxRows); } }

        // The sizes the player chose, whatever the screen shows: BetterCASSettings keeps
        // them for every game (the same for all
        // these panels).
        internal static int ChosenColumns
        {
            get { return sColumns; }
            set { sColumns = value; }
        }

        internal static int ChosenRows
        {
            get { return sRows; }
            set { sRows = value; }
        }

        // Layout pixels (scaled with BCScale).
        private const float PitchDesign = 96f;            // one preset tile
        private const float SliderPitchDesign = 60f;      // one slider row
        private const float FrameWidthDesign = 398f;      // EA's frame around the presets grid
        private const float FacialWidthDesign = 505f;     // EA's Face panel
        private const float SlidersPanelHeightDesign = 545f;
        private const float RightWindowDesign = 85f;
        private const float BottomBarDesign = 120f;
        private const float LeftShareOfScreen = 0.52f;
        // The pager row in the frame: EA's frame already leaves about 9 px under the last
        // row of tiles, so the row starts 2 px inside that band and keeps 10 px under it
        // (the frame's own border takes 3): about 7 px above and 7 px below the buttons.
        private const float StripGapDesign = -2f;         // from EA's frame bottom to the pager row
        private const float StripBottomGapDesign = 10f;   // under the pager row, inside the frame
        private const float ArrowGapDesign = 4f;          // between the "items per row" arrow and the X

        // Eyes: EA shows its two-part "long" Face panel behind the presets and the eye
        // colors. The line between its two parts is in the stretched band of its skin: it
        // only moves by about 70% of any extra height, so a taller grid needs a much taller
        // panel and the colors part grows for nothing. BetterCAS shows EA's one-part "short"
        // panel there instead, at the long panel's height plus what the grid needs (like the
        // Eyebrows panel: grid above, colors under, one panel).
        private const uint DoneButtonId = 0x05DB9C00U;    // EA: the X of the Face and Physical panels

        private const ulong PagerLayoutInstance = 0xD57DB349F4942DF2UL;   // fnv64("BetterCASFacePager")
        private const uint LayoutType = 0x025C95B6U;
        private const uint StripId = 0x0BCA3900U;
        private const uint FirstPageId = 0x0BCA3902U;
        private const uint PreviousPageId = 0x0BCA3903U;
        private const uint NextPageId = 0x0BCA3904U;
        private const uint LastPageId = 0x0BCA3905U;
        private const uint PageTextId = 0x0BCA3906U;
        private const uint ColumnsButtonId = 0x0BCA3908U;
        private const uint RowsButtonId = 0x0BCA3909U;

        private const uint TilePictureId = 32U;           // EA: the picture in a preset tile

        // Same texts as Hair and Clothing (already in the package, every language).
        private const string ColumnsTooltipKey = "BetterCAS/Tooltip/Clothing:ItemsPerRow";
        private const string ColumnsMessageKey = "BetterCAS/Notification/Clothing:ItemsPerRow";
        private const string RowsTooltipKey = "BetterCAS/Tooltip/Clothing:Rows";
        private const string RowsMessageKey = "BetterCAS/Notification/Clothing:Rows";

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo FacialSingletonField = typeof(CASFacialDetails).GetField("gSingleton", StaticFlags);
        private static readonly FieldInfo FacialShortPanelField = typeof(CASFacialDetails).GetField("mShortPanel", InstanceFlags);
        private static readonly FieldInfo FacialLongPanelField = typeof(CASFacialDetails).GetField("mLongPanel", InstanceFlags);
        private static readonly FieldInfo MakeupSingletonField = typeof(CASMakeup).GetField("gSingleton", StaticFlags);

        // Eyebrows: EA's CASEyebrows panel, over EA's CASPhysical panel (shared with Hair).
        private static readonly FieldInfo PhysicalSingletonField = typeof(CASPhysical).GetField("gSingleton", StaticFlags);
        private static readonly FieldInfo PhysicalShortPanelField = typeof(CASPhysical).GetField("mShortPanel", InstanceFlags);
        private static readonly FieldInfo HairSingletonField = typeof(CASHair).GetField("gSingleton", StaticFlags);
        private static readonly FieldInfo BrowGridField = typeof(CASEyebrows).GetField("mEyebrowPresetsGrid", InstanceFlags);
        private static readonly FieldInfo BrowCurrentField = typeof(CASEyebrows).GetField("mCurrentEyebrowPreset", InstanceFlags);
        private static readonly MethodInfo BrowAddItemMethod = typeof(CASEyebrows).GetMethod("AddPresetGridItem", InstanceFlags);

        private const BodyTypes BrowType = (BodyTypes)22;    // EA: eyebrows
        private const int BrowPageKey = -1;                  // its page in sPages (face regions are 0 and up)
        private const uint PhysicalHairTabId = 0x05DB9C03U;
        private const uint PhysicalBeardTabId = 0x05DB9C0AU;
        private const uint PhysicalBodyHairTabId = 0x05DB9C0CU;

        // ================================================================ small trackers

        // A window whose size BetterCAS changes. It remembers the size it had before (its
        // "base"). When someone else (EA) gives the window another size, that size becomes
        // the new base: BetterCAS's extra is then added to it.
        private sealed class Sized
        {
            public WindowBase Window;
            public float BaseWidth;
            public float BaseHeight;
            private float mSetWidth = -1f;
            private float mSetHeight = -1f;

            public Sized(WindowBase window)
            {
                Window = window;
            }

            public bool Alive
            {
                get { return Window != null && !Window.Disposed; }
            }

            // Reads the base size, changes nothing.
            public void Refresh()
            {
                if (!Alive)
                {
                    return;
                }
                Rect area = Window.Area;
                if (mSetWidth < 0f || Math.Abs(area.Width - mSetWidth) > 0.5f)
                {
                    BaseWidth = area.Width;
                    mSetWidth = area.Width;
                }
                if (mSetHeight < 0f || Math.Abs(area.Height - mSetHeight) > 0.5f)
                {
                    BaseHeight = area.Height;
                    mSetHeight = area.Height;
                }
            }

            public void Apply(float extraWidth, float extraHeight)
            {
                if (!Alive)
                {
                    return;
                }
                Refresh();
                Rect area = Window.Area;
                float width = BaseWidth + extraWidth;
                float height = BaseHeight + extraHeight;
                if (Math.Abs(area.Width - width) > 0.5f || Math.Abs(area.Height - height) > 0.5f)
                {
                    Window.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.TopLeft.x + width, area.TopLeft.y + height);
                }
                mSetWidth = width;
                mSetHeight = height;
            }
        }

        // A window BetterCAS moves. Its place is kept as a distance, on screen, from the
        // top-left corner of a window that does not move (its anchor): the same code then
        // works for a window placed from the left / top and for one placed from the
        // bottom of its parent.
        private sealed class Moved
        {
            public WindowBase Window;
            public WindowBase Anchor;
            public Vector2 Base;      // screen distance from the anchor, before BetterCAS

            public Moved(WindowBase window, WindowBase anchor)
            {
                Window = window;
                Anchor = anchor;
                Base = Distance();
            }

            public bool Alive
            {
                get { return Window != null && !Window.Disposed && Anchor != null && !Anchor.Disposed; }
            }

            private Vector2 Distance()
            {
                Vector2 window = Window.WindowToScreen(new Vector2(0f, 0f));
                Vector2 anchor = Anchor.WindowToScreen(new Vector2(0f, 0f));
                return new Vector2(window.x - anchor.x, window.y - anchor.y);
            }

            public void Apply(float dx, float dy)
            {
                if (!Alive)
                {
                    return;
                }
                Vector2 now = Distance();
                float moveX = Base.x + dx - now.x;
                float moveY = Base.y + dy - now.y;
                if (Math.Abs(moveX) > 0.5f || Math.Abs(moveY) > 0.5f)
                {
                    Vector2 position = Window.Position;
                    Window.Position = new Vector2(position.x + moveX, position.y + moveY);
                }
            }
        }

        // Like Moved, for the Eyebrows panel. There EA itself moves things after the list
        // is built (its panel gets taller when there are many saved colors): a move that
        // BetterCAS did not make becomes the window's new usual place. Check() runs before
        // BetterCAS resizes anything in the round.
        private sealed class Follower
        {
            public WindowBase Window;
            public WindowBase Anchor;
            public Vector2 Base;      // screen distance from the anchor, before BetterCAS
            private float mAppliedX;
            private float mAppliedY;
            private bool mApplied;

            public Follower(WindowBase window, WindowBase anchor)
            {
                Window = window;
                Anchor = anchor;
                Base = Distance();
            }

            public bool Alive
            {
                get { return Window != null && !Window.Disposed && Anchor != null && !Anchor.Disposed; }
            }

            private Vector2 Distance()
            {
                Vector2 window = Window.WindowToScreen(new Vector2(0f, 0f));
                Vector2 anchor = Anchor.WindowToScreen(new Vector2(0f, 0f));
                return new Vector2(window.x - anchor.x, window.y - anchor.y);
            }

            public void Check()
            {
                if (!Alive || !mApplied)
                {
                    return;
                }
                Vector2 now = Distance();
                float driftX = now.x - (Base.x + mAppliedX);
                float driftY = now.y - (Base.y + mAppliedY);
                if (Math.Abs(driftX) > 1.5f || Math.Abs(driftY) > 1.5f)
                {
                    Base = new Vector2(Base.x + driftX, Base.y + driftY);
                }
            }

            public void Apply(float dx, float dy)
            {
                if (!Alive)
                {
                    return;
                }
                Vector2 now = Distance();
                float moveX = Base.x + dx - now.x;
                float moveY = Base.y + dy - now.y;
                if (Math.Abs(moveX) > 0.5f || Math.Abs(moveY) > 0.5f)
                {
                    Vector2 position = Window.Position;
                    Window.Position = new Vector2(position.x + moveX, position.y + moveY);
                }
                mAppliedX = dx;
                mAppliedY = dy;
                mApplied = true;
            }
        }

        // One eyebrow of the list (EA: one tile).
        private sealed class BrowEntry
        {
            public CASPartPreset Preset;
            public CASPart Part;
            public uint Number;       // EA's last argument of AddPresetGridItem
        }

        // ================================================================ one face panel

        private sealed partial class Context
        {
            public WindowBase Root;          // the EA panel (CASHeadEars, CASEyes...)
            public ItemGrid Grid;            // its presets grid
            public PresetFacialRegions Region;
            public WindowBase Frame;         // EA's frame around the grid
            public WindowBase Basics;        // the "presets" view
            public WindowBase Strip;         // BetterCAS pager row

            public Button First;
            public Button Previous;
            public Button Next;
            public Button Last;
            public Button ColumnsButton;
            public Button RowsButton;
            public Text PageText;

            public ArrayList Blends;

            public bool Brows;               // a panel of Physical: Eyebrows, or Beard (then Beard is set too)
            public CASEyebrows BrowPanel;
            public List<BrowEntry> BrowList;
            public int JumpTo = -1;          // place in the list whose page is shown next
            public readonly List<Follower> Followers = new List<Follower>();   // Eyebrows: under the grid

            public int ShownColumns = MinColumns;
            public int ShownRows = MinRows;

            public Sized GridSize;
            public Sized FrameSize;
            public Sized BasicsSize;
            public readonly List<Moved> Below = new List<Moved>();      // under the grid (eye colors...)
            public readonly List<Moved> Centered = new List<Moved>();   // title, the two view buttons

            public Sized Advanced;           // the "sliders" view
            public readonly List<Sized> SliderGrids = new List<Sized>();
            public readonly List<uint> SliderRows = new List<uint>();   // EA's visible rows
            public readonly List<Sized> SliderHolders = new List<Sized>();
            // The lists (their frames, or the lists themselves), moved down by the row of
            // the sliders search (BetterCASSliderSearch.cs).
            public readonly List<Moved> SliderMoves = new List<Moved>();
        }

        private static readonly List<Context> sContexts = new List<Context>();
        private static readonly Dictionary<int, int> sPages = new Dictionary<int, int>();   // region -> page

        // ================================================================ entry (EA's loop)

        // Replaces EA's CASFacialBlendPanel.PopulatePresetsGrid.
        internal static void Fill(CASFacialBlendPanel panel, ItemGrid grid, PresetFacialRegions region)
        {
            ICASModel model = Responder.Instance.CASModel;
            if (model == null || grid == null)
            {
                return;
            }
            ArrayList blends = model.GetPresetBlendsForRegion(region, model.Species);

            bool paged = false;
            try
            {
                paged = Enabled && panel != null && IsHumanRegion(region) && !BetterCASPetCatalog.IsPetSession();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.Fill", bcError);
            }
            if (paged)
            {
                try
                {
                    Context context = Bind((WindowBase)(object)panel, grid, panel, null, false);
                    if (context != null)
                    {
                        context.Region = region;
                        context.Blends = blends != null ? blends : new ArrayList();
                        ShowPage(context);
                        return;
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASFacePanels.Fill", bcError);
                }
            }

            // EA's full list.
            grid.Clear();
            if (blends != null)
            {
                AddItems(grid, model, region, blends, 0, blends.Count);
            }
        }

        private static bool IsHumanRegion(PresetFacialRegions region)
        {
            return region == PresetFacialRegions.Head || region == PresetFacialRegions.Eyes
                || region == PresetFacialRegions.Nose || region == PresetFacialRegions.Mouth;
        }

        // EA's own steps for each preset (CASFacialBlendPanel.PopulatePresetsGrid), for the
        // presets from..to of the list.
        private static void AddItems(ItemGrid grid, ICASModel model, PresetFacialRegions region, ArrayList blends, int from, int to)
        {
            ResourceKey layoutKey = ResourceKey.CreateUILayoutKey("GenericCasItemGrow_115x115", 0U);
            if (!string.IsNullOrEmpty(grid.DefaultLayout))
            {
                layoutKey = ResourceKey.CreateUILayoutKey(grid.DefaultLayout, 0U);
            }
            CASAgeGenderFlags species = model.Species;
            CASAgeGenderFlags age = model.Age;
            CASAgeGenderFlags gender = model.Gender;
            uint who = (uint)species | (uint)age | (uint)gender;

            for (int i = from; i < to; i++)
            {
                CompoundBlend blend = blends[i] as CompoundBlend;
                if (blend == null)
                {
                    continue;
                }
                Layout layout = UIManager.LoadLayout(layoutKey);
                Window window = layout != null ? layout.GetWindowByExportID(1) as Window : null;
                if (window == null)
                {
                    continue;
                }
                Window picture = window.GetChildByID(TilePictureId, true) as Window;
                ImageDrawable drawable = picture != null ? picture.Drawable as ImageDrawable : null;
                if (drawable != null)
                {
                    ResourceKey blendKey = blend.GetKey();
                    uint version = (uint)ResourceUtils.GroupIdToProductVersion(blendKey.GroupId);
                    int index;
                    if ((uint)species == 256U && version < 128U)
                    {
                        index = (int)(65536U | (uint)age | (uint)gender);
                    }
                    else
                    {
                        index = (int)who;
                    }
                    ThumbnailKey thumbnail = new ThumbnailKey(blendKey, index, (uint)region, who, (ThumbnailSize)1);
                    drawable.Image = UIManager.GetCASThumbnailImage(thumbnail);
                    window.Invalidate();
                }
                window.TooltipText = blend.Name;
                grid.AddItem(new ItemGridCellItem(window, blend));
            }
        }

        // ================================================================ eyebrows (EA's loop)

        // Replaces EA's CASEyebrows.PopulateEyebrowGrid.
        internal static void FillEyebrows(CASEyebrows panel)
        {
            ICASModel model = Responder.Instance.CASModel;
            ItemGrid grid = BrowGridField != null ? BrowGridField.GetValue(panel) as ItemGrid : null;
            if (model == null || grid == null)
            {
                return;
            }
            grid.Clear();

            // The whole list (no pictures yet), as EA goes through it.
            CASPartPreset worn = null;
            int wornIndex = -1;
            List<BrowEntry> list;
            try
            {
                list = BrowEntries(model, out worn, out wornIndex);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.FillEyebrows (list)", bcError);
                return;
            }
            if (worn != null && BrowCurrentField != null)
            {
                BrowCurrentField.SetValue(panel, worn);
            }

            bool paged = false;
            try
            {
                paged = Enabled && BrowAddItemMethod != null && !BetterCASPetCatalog.IsPetSession();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.FillEyebrows", bcError);
            }
            if (paged)
            {
                try
                {
                    Context context = Bind(panel, grid, null, panel, true);
                    if (context != null)
                    {
                        context.BrowPanel = panel;
                        context.BrowList = list;
                        context.JumpTo = wornIndex;   // open on the page of the eyebrows in use
                        ShowPage(context);
                        return;
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASFacePanels.FillEyebrows", bcError);
                }
            }

            // EA's full list.
            try
            {
                grid.Clear();
                AddBrows(panel, grid, list, 0, list.Count);
                if (wornIndex >= 0)
                {
                    grid.SelectedItem = wornIndex;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.FillEyebrows (full list)", bcError);
            }
        }

        // EA's own walk through the eyebrows (CASEyebrows.PopulateEyebrowGrid), without the
        // tiles. worn: the preset the Sim wears (null: none); wornIndex: its place in the
        // list (-1: not listed).
        private static List<BrowEntry> BrowEntries(ICASModel model, out CASPartPreset worn, out int wornIndex)
        {
            worn = null;
            wornIndex = -1;
            List<BrowEntry> list = new List<BrowEntry>();

            List<CASPart> wornParts = model.GetWornParts(BrowType);
            CASPart wornPart = wornParts != null && wornParts.Count > 0 ? wornParts[0] : default(CASPart);
            string wornDesign = null;
            try
            {
                wornDesign = model.GetDesignPreset(wornPart);   // can fail for a Sim without eyebrows
            }
            catch (Exception)
            {
            }

            ArrayList parts = model.GetVisibleCASParts(BrowType);
            if (parts == null)
            {
                return list;
            }
            foreach (object boxed in parts)
            {
                CASPart part = (CASPart)boxed;
                ObjectDesigner.SetCASPart(part.Key);
                uint presets = CASUtils.PartDataNumPresets(part.Key);
                for (uint i = 0U; i < presets; i++)
                {
                    CASPartPreset preset = new CASPartPreset(part, CASUtils.PartDataGetPresetId(part.Key, i),
                        CASUtils.PartDataGetPreset(part.Key, i));
                    bool listed = AddBrowEntry(list, preset, part, i + 1U);
                    if (wornPart.Key == part.Key && wornDesign == preset.mPresetString)
                    {
                        worn = preset;
                        wornIndex = listed ? list.Count - 1 : -1;
                    }
                }
                if (presets == 0U)
                {
                    CASPartPreset single = new CASPartPreset(part, model.GetDesignPreset(part));
                    if (single.Valid)
                    {
                        bool listed = AddBrowEntry(list, single, part, 0U);
                        if (wornPart.Key == part.Key)
                        {
                            worn = single;
                            wornIndex = listed ? list.Count - 1 : -1;
                        }
                    }
                }
            }
            return list;
        }

        // EA's AddPresetGridItem makes no tile for content the player switched off: such an
        // eyebrow is left out of the list, so every page is full.
        private static bool AddBrowEntry(List<BrowEntry> list, CASPartPreset preset, CASPart part, uint number)
        {
            if (UIUtils.IsContentTypeDisabled(UIUtils.GetCustomContentType(part.Key, preset.mPresetId)))
            {
                return false;
            }
            BrowEntry entry = new BrowEntry();
            entry.Preset = preset;
            entry.Part = part;
            entry.Number = number;
            list.Add(entry);
            return true;
        }

        // The tiles from..to of the list, each made by EA's own CASEyebrows.AddPresetGridItem.
        private static void AddBrows(CASEyebrows panel, ItemGrid grid, List<BrowEntry> list, int from, int to)
        {
            if (BrowAddItemMethod == null || list == null)
            {
                return;
            }
            ResourceKey layoutKey = ResourceKey.CreateUILayoutKey("GenericCasItem", 0U);
            for (int i = from; i < to; i++)
            {
                BrowEntry entry = list[i];
                BetterCASCall.Invoke(BrowAddItemMethod, panel, new object[] { grid, layoutKey, entry.Preset, entry.Part, entry.Number });
            }
        }

        // The eyebrows in use (EA keeps them in mCurrentEyebrowPreset): highlighted when
        // they are on the page shown.
        private static void SelectCurrentBrow(Context context)
        {
            object current = BrowCurrentField != null ? BrowCurrentField.GetValue(context.BrowPanel) : null;
            int found = -1;
            if (current != null)
            {
                int index = 0;
                foreach (ItemGridCellItem item in context.Grid.Items)
                {
                    if (object.ReferenceEquals(item.mTag, current))
                    {
                        found = index;
                        break;
                    }
                    index++;
                }
            }
            context.Grid.SelectedItem = found;
        }

        // Place in the list of the eyebrows in use (-1: not in the list).
        private static int CurrentBrowIndex(Context context)
        {
            object current = BrowCurrentField != null ? BrowCurrentField.GetValue(context.BrowPanel) : null;
            if (current == null || context.BrowList == null)
            {
                return -1;
            }
            for (int i = 0; i < context.BrowList.Count; i++)
            {
                if (object.ReferenceEquals(context.BrowList[i].Preset, current))
                {
                    return i;
                }
            }
            return -1;
        }

        // ================================================================ binding

        private static Context Find(ItemGrid grid)
        {
            for (int i = sContexts.Count - 1; i >= 0; i--)
            {
                Context context = sContexts[i];
                if (context.Grid == null || context.Grid.Disposed || context.Root == null || context.Root.Disposed)
                {
                    sContexts.RemoveAt(i);
                    continue;
                }
                if (context.Grid == grid)
                {
                    return context;
                }
            }
            return null;
        }

        // facePanel: one of the four face panels; browPanel: the Eyebrows panel (one of the
        // two is null, both for Beard). physical: a panel of Physical (Eyebrows, Beard).
        private static Context Bind(WindowBase root, ItemGrid grid, CASFacialBlendPanel facePanel, CASEyebrows browPanel,
            bool physical)
        {
            Context context = Find(grid);
            if (context != null)
            {
                return context;
            }

            bool brows = physical;
            WindowBase frame = grid.Parent;
            WindowBase basics = frame != null ? frame.Parent : null;
            if (frame == null || basics == null)
            {
                BetterCASLog.Note("BetterCASFacePanels.Bind", "The presets grid has no frame / view window around it.");
                return null;
            }

            // The pager row is in the panel's own layout (BetterCAS's CASHeadEars, CASEyes,
            // CASNose, CASMouth, CASEyebrows), like the pagers of Hair and Clothing. A layout without it
            // (another skin's version of these panels) gets it from the small layout
            // "BetterCASFacePager", added to the panel.
            // The pager row of the panel's layout is not used: these panels are made again
            // by the game at each opening, and a row made again came out now in the
            // colours of the interface theme, now in the game's (seen in game, two
            // players), unlike the rows of Hair, Clothing and Makeup, made once. So one
            // row serves every face panel: made once for the Create-a-Sim session, in its
            // window layer (like the Hair panel), placed over the panel on screen
            // (PlaceStrip works in screen coordinates), hidden when none is. The panel's
            // own row, when its layout has one, is hidden.
            WindowBase own = root.GetChildByID(StripId, true);
            if (own != null)
            {
                own.Visible = false;
            }
            WindowBase strip = SharedStrip();
            // The row needs adding to the panel only when it is a new copy of the pager
            // layout: the shared row lives elsewhere, the panel's own one is in it already.
            bool stripInPanel = strip != null;
            if (strip == null && own != null)
            {
                strip = own;   // the shared row could not be made: the panel's own one, as before
                own.Visible = true;
                stripInPanel = true;
            }
            if (strip == null)
            {
                Layout layout = UIManager.LoadLayout(new ResourceKey(PagerLayoutInstance, LayoutType, 0U));
                strip = layout != null ? layout.GetWindowByExportID(1) : null;
                stripInPanel = false;
            }
            if (strip == null)
            {
                BetterCASLog.Note("BetterCASFacePanels.Bind",
                    "No pager row: it is neither in the panel's layout nor in the package (BetterCASFacePager). The presets keep EA's list.");
                return null;
            }

            context = new Context();
            context.Root = root;
            context.Grid = grid;
            context.Brows = brows;
            context.BrowPanel = browPanel;
            context.Frame = frame;
            context.Basics = basics;
            context.GridSize = new Sized(grid);
            context.FrameSize = new Sized(frame);
            context.BasicsSize = new Sized(basics);
            context.GridSize.Refresh();
            context.FrameSize.Refresh();
            context.BasicsSize.Refresh();

            // What sits under the grid (the eye colors, their buttons) follows the grid down.
            // Read before the pager is added: the pager is not one of them.
            try
            {
                float frameBottom = frame.WindowToScreen(new Vector2(0f, 0f)).y + frame.Area.Height;
                for (uint i = 0U; i < 64U; i++)
                {
                    WindowBase child = basics.GetChildByIndex(i);
                    if (child == null)
                    {
                        break;
                    }
                    if (child == frame)
                    {
                        continue;
                    }
                    if (child.WindowToScreen(new Vector2(0f, 0f)).y >= frameBottom - 1f)
                    {
                        if (brows)
                        {
                            context.Followers.Add(new Follower(child, basics));
                        }
                        else
                        {
                            context.Below.Add(new Moved(child, basics));
                        }
                    }
                }

                // Eyebrows: the eyelash slider is a child of the panel itself, under the view.
                for (uint i = 0U; brows && i < 64U; i++)
                {
                    WindowBase child = root.GetChildByIndex(i);
                    if (child == null)
                    {
                        break;
                    }
                    if (child == basics || child.ID == StripId)
                    {
                        continue;
                    }
                    if (child.WindowToScreen(new Vector2(0f, 0f)).y >= frameBottom - 1f)
                    {
                        context.Followers.Add(new Follower(child, root));
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.Bind (below)", bcError);
            }

            // The title and the two view buttons stay centered over a wider grid.
            try
            {
                Text title = BetterCASPanelTitle.Find(root);
                if (title != null)
                {
                    context.Centered.Add(new Moved(title, root));
                }
                uint baseId = basics.ID & 0xFFFFFF00U;
                for (uint i = 1U; !brows && i <= 2U; i++)
                {
                    WindowBase viewButton = root.GetChildByID(baseId | i, true);
                    if (viewButton != null)
                    {
                        context.Centered.Add(new Moved(viewButton, root));
                        Button asButton = viewButton as Button;
                        if (asButton != null)
                        {
                            asButton.Click -= OnViewButtonClick;
                            asButton.Click += OnViewButtonClick;
                        }
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.Bind (centered)", bcError);
            }

            if (facePanel != null)
            {
                BindSliders(context, facePanel);
            }
            if (brows)
            {
                HookPhysicalTabs();
            }

            // Child of the panel itself, last: drawn over everything, so no other window of
            // the panel can take its clicks.
            if (!stripInPanel)
            {
                root.AddChild(strip);
            }
            strip.MoveToFront();
            context.Strip = strip;
            context.First = BindButton(strip, FirstPageId, OnFirstPageClick);
            context.Previous = BindButton(strip, PreviousPageId, OnPreviousPageClick);
            context.Next = BindButton(strip, NextPageId, OnNextPageClick);
            context.Last = BindButton(strip, LastPageId, OnLastPageClick);
            // The "items per row" arrow: next to the X (see PlaceColumnsButton). In the panel's
            // layout it is a child of the panel, which takes in the clicks at that place; the
            // shared row's one would be moved out of its row there and get no click (a window
            // gets no click outside its parent: found in an audit). The panel's own is used,
            // its colour under a theme comes from BetterCASGameIcons; the row's is hidden.
            Button ownColumns = root.GetChildByID(ColumnsButtonId, true) as Button;
            Button sharedColumns = ReferenceEquals(strip, sSharedStrip) ? strip.GetChildByID(ColumnsButtonId, true) as Button : null;
            if (ownColumns != null && !ReferenceEquals(ownColumns, sharedColumns))
            {
                if (sharedColumns != null)
                {
                    sharedColumns.Visible = false;
                }
                context.ColumnsButton = BindButton(root, ColumnsButtonId, OnColumnsButtonClick);
            }
            else
            {
                context.ColumnsButton = BindButton(strip, ColumnsButtonId, OnColumnsButtonClick);   // an older layout: the row's
            }
            context.RowsButton = BindButton(strip, RowsButtonId, OnRowsButtonClick);
            context.PageText = strip.GetChildByID(PageTextId, true) as Text;

            sContexts.Add(context);
            BetterCASThemeText.Apply(root);    // a panel made again at each opening
            BetterCASThemeText.Apply(strip);
            EnsureWatch(root);
            return context;
        }

        // The pager row shared by the face panels (see Bind). Made once per Create-a-Sim
        // session, in the Create-a-Sim window layer; the game drops it with that layer.
        private static Layout sSharedLayout;
        private static WindowBase sSharedStrip;

        private static WindowBase SharedStrip()
        {
            try
            {
                if (sSharedStrip != null && !sSharedStrip.Disposed)
                {
                    sSharedStrip.MoveToFront();
                    return sSharedStrip;
                }
                sSharedLayout = UIManager.LoadLayoutAndAddToWindow(new ResourceKey(PagerLayoutInstance, LayoutType, 0U), (UICategory)57857285);
                sSharedStrip = sSharedLayout != null ? sSharedLayout.GetWindowByExportID(1) : null;
                if (sSharedStrip != null)
                {
                    sSharedStrip.Visible = false;
                    sSharedStrip.MoveToFront();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.SharedStrip", bcError);
                sSharedStrip = null;
            }
            return sSharedStrip;
        }

        // The sliders search field (BetterCASSliderSearch.cs) likewise: hidden as soon as
        // no face panel shows its sliders.
        private static void HideSliderSearchIfIdle()
        {
            try
            {
                if (!BetterCASSliderSearch.Showing)
                {
                    return;
                }
                // The panel on screen in its sliders view (Active() only knows the presets
                // view: with it, the field was hidden at every frame and shown again by the
                // next placing, seen in game as a flicker).
                WindowBase shown = null;
                for (int i = sContexts.Count - 1; i >= 0; i--)
                {
                    Context context = sContexts[i];
                    if (!context.Brows && Shown(context.Root) && context.Advanced != null
                        && Shown(context.Advanced.Window) && !Shown(context.Basics))
                    {
                        shown = context.Root;
                        break;
                    }
                }
                BetterCASSliderSearch.HideIfIdle(shown);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.HideSliderSearchIfIdle", bcError);
            }
        }

        // The shared row is hidden as soon as no face panel is on screen in its presets
        // view (it is not a child of a panel: nothing hides it with one).
        private static void HideSharedStripIfIdle()
        {
            // From the watch tick, every frame: an error here must not stop the tick.
            try
            {
                if (sSharedStrip == null || sSharedStrip.Disposed || !sSharedStrip.Visible)
                {
                    return;
                }
                Context active = Active();
                if (active == null || Leaving(active))
                {
                    sSharedStrip.Visible = false;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.HideSharedStripIfIdle", bcError);
            }
        }

        private static Button BindButton(WindowBase strip, uint id, UIEventHandler<UIButtonClickEventArgs> handler)
        {
            Button button = strip.GetChildByID(id, true) as Button;
            if (button != null)
            {
                button.Click -= handler;
                button.Click += handler;
                button.Visible = true;
            }
            return button;
        }

        // The sliders of the Advanced view: every ItemGrid field of the EA panel, except
        // the presets and the eye colors.
        private static void BindSliders(Context context, CASFacialBlendPanel panel)
        {
            try
            {
                Type type = panel.GetType();
                FieldInfo advancedField = type.GetField("mAdvancedPanel", InstanceFlags);
                WindowBase advanced = advancedField != null ? advancedField.GetValue(panel) as WindowBase : null;
                if (advanced == null)
                {
                    return;
                }
                context.Advanced = new Sized(advanced);
                context.Advanced.Refresh();
                foreach (FieldInfo field in type.GetFields(InstanceFlags))
                {
                    if (field.FieldType != typeof(ItemGrid) || field.Name == "mPresetsGrid" || field.Name == "mColorPresetsGrid")
                    {
                        continue;
                    }
                    ItemGrid sliders = field.GetValue(panel) as ItemGrid;
                    if (sliders == null || sliders == context.Grid)
                    {
                        continue;
                    }
                    Sized sized = new Sized(sliders);
                    sized.Refresh();
                    context.SliderGrids.Add(sized);
                    context.SliderRows.Add(sliders.VisibleRows);

                    WindowBase holder = sliders.Parent;
                    if (holder == null || holder == advanced)
                    {
                        context.SliderMoves.Add(new Moved(sliders, advanced));
                        continue;
                    }
                    bool known = false;
                    foreach (Sized other in context.SliderHolders)
                    {
                        if (other.Window == holder)
                        {
                            known = true;
                            break;
                        }
                    }
                    if (!known)
                    {
                        Sized holderSize = new Sized(holder);
                        holderSize.Refresh();
                        context.SliderHolders.Add(holderSize);
                        context.SliderMoves.Add(new Moved(holder, advanced));
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.BindSliders", bcError);
            }
        }

        // ================================================================ one page

        private static int PageKey(Context context)
        {
            if (context.Beard)
            {
                return BeardPageKey;
            }
            return context.Brows ? BrowPageKey : (int)context.Region;
        }

        private static int PageOf(Context context)
        {
            int page;
            return sPages.TryGetValue(PageKey(context), out page) ? page : 0;
        }

        private static int Count(Context context)
        {
            if (context.Beard)
            {
                return context.BeardList != null ? context.BeardList.Count : 0;
            }
            if (context.Brows)
            {
                return context.BrowList != null ? context.BrowList.Count : 0;
            }
            return context.Blends != null ? context.Blends.Count : 0;
        }

        private static void ShowPage(Context context)
        {
            ICASModel model = Responder.Instance.CASModel;
            ItemGrid grid = context.Grid;
            if (model == null || grid == null || grid.Disposed)
            {
                return;
            }
            UpdateLimits(context);
            int columns = Columns;
            int rows = Rows;
            context.ShownColumns = columns;
            context.ShownRows = rows;

            int count = Count(context);
            int perPage = columns * rows;
            int pages = Math.Max(1, (count + perPage - 1) / perPage);
            int page = PageOf(context);
            if (context.JumpTo >= 0)
            {
                page = context.JumpTo / perPage;
                context.JumpTo = -1;
            }
            page = Clamp(page, 0, pages - 1);
            sPages[PageKey(context)] = page;

            ApplyGeometry(context);   // the grid gets its size before its tiles

            int from = page * perPage;
            int to = Math.Min(count, (page + 1) * perPage);
            // Eyebrows, Beard: the tiles on screen are kept when the page has the same
            // size, only what they show changes (BetterCASTileReuse.cs). -1: rebuilt.
            int next = count > 0 ? ReusePageTiles(context, columns, rows, from, to) : -1;
            if (next < 0)
            {
                grid.Clear();
                grid.VisibleColumns = (uint)columns;
                grid.VisibleRows = (uint)rows;
                next = from;
            }
            context.TileColumns = columns;
            context.TileRows = rows;
            if (count > 0 && context.Beard)
            {
                AddBeards(context.BeardPanel, grid, context.BeardList, next, to);
                SelectCurrentBeard(context);
            }
            else if (count > 0 && context.Brows)
            {
                AddBrows(context.BrowPanel, grid, context.BrowList, next, to);
                SelectCurrentBrow(context);
            }
            else if (count > 0)
            {
                AddItems(grid, model, context.Region, context.Blends, next, to);
            }
            HideNativeScrolling(grid);

            UpdatePager(context, page, pages);
            BetterCASWheelPaging.Attach(context.Frame, WheelStep);   // the new tiles listen too
        }

        private static void HideNativeScrolling(ItemGrid grid)
        {
            if (grid.VScrollbar != null)
            {
                grid.VScrollbar.Visible = false;
            }
            if (grid.HScrollbar != null)
            {
                grid.HScrollbar.Visible = false;
            }
        }

        private static void UpdatePager(Context context, int page, int pages)
        {
            bool hasPrevious = page > 0;
            bool hasNext = page < pages - 1;
            UpdatePageButton(context.First, hasPrevious, BetterCASText.FirstPage);
            UpdatePageButton(context.Previous, hasPrevious, BetterCASText.PreviousPage);
            UpdatePageButton(context.Next, hasNext, BetterCASText.NextPage);
            UpdatePageButton(context.Last, hasNext, BetterCASText.LastPage);
            if (context.PageText != null)
            {
                context.PageText.Caption = (page + 1) + "/" + pages;
                context.PageText.Visible = true;
            }
            UpdatePageButton(context.ColumnsButton, true, BetterCASText.Format(ColumnsTooltipKey,
                "Items per row: [0] (max [1] on this screen). Click for more.", context.ShownColumns, sMaxColumns));
            UpdatePageButton(context.RowsButton, true, BetterCASText.Format(RowsTooltipKey,
                "Rows: [0] (max [1] on this screen). Click for more.", context.ShownRows, sMaxRows));
        }

        private static void UpdatePageButton(Button button, bool enabled, string tooltip)
        {
            if (button != null)
            {
                button.Visible = true;
                button.Enabled = enabled;
                button.TooltipText = tooltip;
            }
        }

        // ================================================================ pager clicks

        private static readonly BetterCASPageStep WheelStep = new BetterCASPageStep(StepPages);

        // The face panel on screen, in its presets view.
        private static Context Active()
        {
            for (int i = sContexts.Count - 1; i >= 0; i--)
            {
                Context context = sContexts[i];
                if (Shown(context.Root) && Shown(context.Basics) && context.Grid != null && !context.Grid.Disposed)
                {
                    return context;
                }
            }
            return null;
        }

        private static void StepPages(int step)
        {
            try
            {
                Context context = Active();
                if (context == null || step == 0)
                {
                    return;
                }
                int count = Count(context);
                int perPage = Math.Max(1, context.ShownColumns * context.ShownRows);
                int pages = Math.Max(1, (count + perPage - 1) / perPage);
                int page = PageOf(context);
                long wanted = (long)page + step;
                int next = wanted < 0 ? 0 : (wanted > pages - 1 ? pages - 1 : (int)wanted);
                if (next == page)
                {
                    return;
                }
                sPages[PageKey(context)] = next;
                ShowPage(context);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.StepPages", bcError);
            }
        }

        private static void OnFirstPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            StepPages(-100000);
            Handled(eventArgs);
        }

        private static void OnPreviousPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            StepPages(-1);
            Handled(eventArgs);
        }

        private static void OnNextPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            StepPages(1);
            Handled(eventArgs);
        }

        private static void OnLastPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            StepPages(100000);
            Handled(eventArgs);
        }

        // Presets <-> sliders: EA's own click does the switch; the sizes are checked on the
        // very next frame instead of a little later.
        private static void OnViewButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            sWatchFrames = 1000;
        }

        private static void Handled(UIButtonClickEventArgs eventArgs)
        {
            if (eventArgs != null)
            {
                eventArgs.Handled = true;
            }
        }

        // ================================================================ size buttons

        private static void OnColumnsButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            int next = Columns + 1;
            sColumns = next > sMaxColumns ? MinColumns : next;
            BetterCASSettings.Store();   // kept for the next game
            Handled(eventArgs);
            ResizeSoon(BetterCASText.Format(ColumnsMessageKey, "BetterCAS: [0] items per row.", Columns));
        }

        private static void OnRowsButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            int next = Rows + 1;
            sRows = next > sMaxRows ? MinRows : next;
            BetterCASSettings.Store();   // kept for the next game
            Handled(eventArgs);
            ResizeSoon(BetterCASText.Format(RowsMessageKey, "BetterCAS: [0] rows.", Rows));
        }

        // Never inside the click: the rebuild moves the clicked button itself, and a window
        // moved while it holds the mouse can keep it. The rebuild runs on the next frame.
        private static WindowBase sResizeHost;
        private static string sResizeMessage;

        private static void ResizeSoon(string message)
        {
            sResizeMessage = message;
            if (sResizeHost != null)
            {
                return;
            }
            Context context = Active();
            WindowBase host = BetterCASFrame.Host(context != null ? context.Root : null);
            if (host == null)
            {
                return;
            }
            sResizeHost = host;
            host.Tick += OnResizeTick;
        }

        private static void OnResizeTick(WindowBase sender, UIEventArgs args)
        {
            if (sResizeHost != null)
            {
                try
                {
                    sResizeHost.Tick -= OnResizeTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASFacePanels.OnResizeTick", bcError);
                }
                sResizeHost = null;
            }
            try
            {
                sPages.Clear();   // another page size: start at page 1
                Context context = Active();
                if (context != null)
                {
                    if (context.Beard)
                    {
                        context.JumpTo = CurrentBeardIndex(context);  // stay on the beard in use
                    }
                    else if (context.Brows)
                    {
                        context.JumpTo = CurrentBrowIndex(context);   // stay on the eyebrows in use
                    }
                    ShowPage(context);
                }
                if (BetterCASMessages.SizeChanges && sResizeMessage != null)
                {
                    StyledNotification.Show(new StyledNotification.Format(sResizeMessage,
                        StyledNotification.NotificationStyle.kGameMessagePositive));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.OnResizeTick", bcError);
            }
            sResizeMessage = null;
        }

        // ================================================================ room on screen

        private static void UpdateLimits(Context context)
        {
            sMaxColumns = MinColumns;
            sMaxRows = MinRows;
            try
            {
                Window main = UIManager.GetMainWindow();
                if (main == null || main.Area.Width <= 0f || main.Area.Height <= 0f || !Shown(context.Frame))
                {
                    return;
                }
                float pitch = BCScale.S(PitchDesign);
                float right = context.Frame.WindowToScreen(new Vector2(0f, 0f)).x + BCScale.S(FrameWidthDesign);
                float roomRight = main.Area.Width * LeftShareOfScreen - right - BCScale.S(RightWindowDesign);
                sMaxColumns = Math.Min(MaxSizeEver, MinColumns + Math.Max(0, (int)Math.Floor(roomRight / pitch)));

                float bottom = RearBottom(SharedOf(context), IsEyes(context));
                if (bottom > 0f)
                {
                    float roomDown = main.Area.Height - BCScale.S(BottomBarDesign) - bottom - StripSpace(context);
                    sMaxRows = Math.Min(MaxSizeEver, MinRows + Math.Max(0, (int)Math.Floor(roomDown / pitch)));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.UpdateLimits", bcError);
                sMaxColumns = MinColumns;
                sMaxRows = MinRows;
            }
        }

        // Sliders that can be added to the 3 EA shows, on this screen (under the search
        // field's row, searchRoom).
        private static int SliderRowsOnThisScreen(float searchRoom)
        {
            if (!TallSliders)
            {
                return 0;
            }
            try
            {
                Window main = UIManager.GetMainWindow();
                WindowBase facial = HostOf(sFaceShared);
                if (main == null || facial == null || main.Area.Height <= 0f)
                {
                    return 0;
                }
                float bottom = facial.WindowToScreen(new Vector2(0f, 0f)).y + BCScale.S(SlidersPanelHeightDesign);
                float roomDown = main.Area.Height - BCScale.S(BottomBarDesign) - bottom - searchRoom;
                return Clamp((int)Math.Floor(roomDown / BCScale.S(SliderPitchDesign)), 0, SliderRowsMore);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.SliderRowsOnThisScreen", bcError);
                return 0;
            }
        }

        // ================================================================ sizes and places

        // The sliders search field, on the row above the lists (where the lists were).
        private static void PlaceSliderSearch(Context context, bool sliders, float searchRoom)
        {
            if (context.Brows || !(context.Root is CASFacialBlendPanel))
            {
                return;
            }
            try
            {
                WindowBase list = null;
                foreach (Moved moved in context.SliderMoves)
                {
                    if (moved.Alive)
                    {
                        list = moved.Window;
                        break;
                    }
                }
                bool show = sliders && searchRoom > 0f && list != null;
                float left = 0f;
                float top = 0f;
                float width = 0f;
                if (show)
                {
                    Vector2 corner = list.WindowToScreen(new Vector2(0f, 0f));
                    Vector2 right = list.WindowToScreen(new Vector2(list.Area.Width, 0f));
                    left = corner.x;
                    top = corner.y - searchRoom;
                    width = right.x - corner.x;
                }
                BetterCASSliderSearch.Place(context.Root, show, left, top, width);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.PlaceSliderSearch", bcError);
            }
        }

        private static void ApplyGeometry(Context context)
        {
            // The view's own "visible" switch (the panel itself may still be fading in).
            bool presets = Shown(context.Basics);
            bool sliders = !presets && context.Advanced != null && Shown(context.Advanced.Window);

            // Eyebrows is being left for Hair, Beard or Body hair: the white panel behind
            // already has EA's size again (see OnPhysicalTabMouseDown), so the Eyebrows
            // panel takes EA's size too while it fades out - 4 x 3, no pager row. Without
            // this the wide grid hung out of the small panel until Eyebrows was gone.
            bool leaving = Leaving(context);
            bool large = presets && !leaving;
            if (leaving && context.Grid != null && !context.Grid.Disposed)
            {
                if (context.Grid.VisibleColumns != (uint)MinColumns)
                {
                    context.Grid.VisibleColumns = (uint)MinColumns;
                }
                if (context.Grid.VisibleRows != (uint)MinRows)
                {
                    context.Grid.VisibleRows = (uint)MinRows;
                }
            }

            float extraWidth = large ? BCScale.S(PitchDesign * (context.ShownColumns - MinColumns)) : 0f;
            float extraHeight = large ? BCScale.S(PitchDesign * (context.ShownRows - MinRows)) : 0f;
            float half = (float)Math.Floor(extraWidth / 2f);

            // Eyebrows: what EA moved since the last round is taken in first.
            foreach (Follower follower in context.Followers)
            {
                follower.Check();
            }

            // Presets view. The pager row is inside EA's frame, under the grid (like the
            // pagers of Hair, Clothing and Makeup): the frame is taller by the room the row
            // takes, and everything under the frame goes down by the same.
            float push = large ? StripSpace(context) : 0f;
            context.GridSize.Apply(extraWidth, extraHeight);
            context.FrameSize.Apply(extraWidth, extraHeight + push);

            // EA sometimes gives the presets view another height (Eyes, with more or fewer
            // eye colors): what sits under the grid is placed from its bottom and moved
            // with it, so its remembered place moves too.
            float basicsBefore = context.BasicsSize.BaseHeight;
            context.BasicsSize.Apply(extraWidth, extraHeight + push);
            float basicsMoved = context.BasicsSize.BaseHeight - basicsBefore;
            foreach (Moved below in context.Below)
            {
                if (Math.Abs(basicsMoved) > 0.5f)
                {
                    below.Base = new Vector2(below.Base.x, below.Base.y + basicsMoved);
                }
                below.Apply(half, extraHeight + push);
            }
            foreach (Follower follower in context.Followers)
            {
                follower.Apply(half, extraHeight + push);
            }
            foreach (Moved centered in context.Centered)
            {
                centered.Apply(half, 0f);
            }
            PlaceStrip(context);

            // Sliders view. The search field's row first (BetterCASSliderSearch.cs): the lists
            // go down by it, the view and the white panel grow by it.
            float searchRoom = 0f;
            if (!context.Brows && context.Root is CASFacialBlendPanel)
            {
                try
                {
                    searchRoom = BetterCASSliderSearch.Room(context.Root, sliders);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASFacePanels.ApplyGeometry (search)", bcError);
                }
            }
            int moreSliders = sliders ? SliderRowsOnThisScreen(searchRoom) : 0;
            float slidersHeight = moreSliders * BCScale.S(SliderPitchDesign);
            for (int i = 0; i < context.SliderGrids.Count; i++)
            {
                Sized sized = context.SliderGrids[i];
                if (!sized.Alive)
                {
                    continue;
                }
                sized.Apply(0f, slidersHeight);
                ItemGrid sliderGrid = sized.Window as ItemGrid;
                uint wantedRows = context.SliderRows[i] + (uint)moreSliders;
                if (sliderGrid != null && sliderGrid.VisibleRows != wantedRows)
                {
                    sliderGrid.VisibleRows = wantedRows;
                }
            }
            foreach (Sized holder in context.SliderHolders)
            {
                holder.Apply(0f, slidersHeight);
            }
            foreach (Moved moved in context.SliderMoves)
            {
                moved.Apply(0f, searchRoom);
            }
            if (context.Advanced != null)
            {
                context.Advanced.Apply(0f, slidersHeight + searchRoom);
            }

            ApplyShared(SharedOf(context), extraWidth, presets ? extraHeight + push : slidersHeight + searchRoom,
                presets && IsEyes(context));
            PlaceSliderSearch(context, sliders, searchRoom);
            PlaceColumnsButton(context);   // after the X has its place
            PlaceBeardStar(context);       // Beard only: its star, left of that arrow

            // The order button of the sliders view takes the same place (BetterCASSliderTools.cs).
            if (!context.Brows)
            {
                BetterCASSliderTools.Place(context.Root, sliders, HostOf(SharedOf(context)));
            }
        }

        // The Eyebrows panel, from the press on the Hair, Beard or Body hair tab until it
        // is gone.
        private static bool Leaving(Context context)
        {
            return context.Brows && sPhysicalLeaving;
        }

        // The room the pager row takes inside the frame.
        private static float StripSpace(Context context)
        {
            if (context.Strip == null || context.Strip.Disposed)
            {
                return 0f;
            }
            return BCScale.S(StripGapDesign) + context.Strip.Area.Height + BCScale.S(StripBottomGapDesign);
        }

        // The Eyes panel: EA puts its two-part "long" panel behind its presets view.
        private static bool IsEyes(Context context)
        {
            return !context.Brows && context.Region == PresetFacialRegions.Eyes;
        }

        // The pager row: centered at the bottom of the grid's frame, inside it, shown with the
        // presets view.
        private static void PlaceStrip(Context context)
        {
            WindowBase strip = context.Strip;
            if (strip == null || strip.Disposed || context.Frame == null || context.Frame.Disposed)
            {
                return;
            }
            bool presets = Shown(context.Basics) && !Leaving(context);
            if (strip.Visible != presets)
            {
                strip.Visible = presets;
            }
            if (!presets)
            {
                return;
            }
            Rect frame = context.Frame.Area;
            Vector2 corner = context.Frame.WindowToScreen(new Vector2(0f, 0f));
            Vector2 wanted = new Vector2(
                (float)Math.Round(corner.x + (frame.Width - strip.Area.Width) * 0.5f),
                (float)Math.Round(corner.y + frame.Height - BCScale.S(StripBottomGapDesign) - strip.Area.Height));
            Vector2 now = strip.WindowToScreen(new Vector2(0f, 0f));
            if (Math.Abs(now.x - wanted.x) > 0.5f || Math.Abs(now.y - wanted.y) > 0.5f)
            {
                Vector2 position = strip.Position;
                strip.Position = new Vector2(position.x + wanted.x - now.x, position.y + wanted.y - now.y);
            }
        }

        // The "items per row" arrow: just left of the X of the panel behind, centered on its
        // height, like the arrows of Hair, Clothing and Makeup. Shown with the presets view.
        private static void PlaceColumnsButton(Context context)
        {
            try
            {
                Button button = context.ColumnsButton;
                if (button == null || button.Disposed || button.Parent == null)
                {
                    return;
                }
                bool presets = Shown(context.Basics) && !Leaving(context);
                if (button.Visible != presets)
                {
                    button.Visible = presets;
                }
                if (!presets)
                {
                    return;
                }
                WindowBase host = HostOf(SharedOf(context));
                WindowBase done = host != null ? host.GetChildByID(DoneButtonId, true) : null;
                if (done == null || done.Disposed)
                {
                    return;
                }
                Vector2 doneCorner = done.WindowToScreen(new Vector2(0f, 0f));
                Vector2 wanted = new Vector2(
                    (float)Math.Round(doneCorner.x - button.Area.Width - BCScale.S(ArrowGapDesign)),
                    (float)Math.Round(doneCorner.y + (done.Area.Height - button.Area.Height) * 0.5f));
                Vector2 now = button.WindowToScreen(new Vector2(0f, 0f));
                if (Math.Abs(now.x - wanted.x) > 0.5f || Math.Abs(now.y - wanted.y) > 0.5f)
                {
                    Vector2 position = button.Position;
                    button.Position = new Vector2(position.x + wanted.x - now.x, position.y + wanted.y - now.y);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.PlaceColumnsButton", bcError);
            }
        }

        // ================================================================ EA's panel behind (shared)

        // The white panel behind: EA's Face panel (CASFacialDetails, shared with Makeup and
        // Tattoos) for the four face panels, EA's Physical panel (CASPhysical, shared with
        // Hair) for Eyebrows.
        private sealed class Shared
        {
            public readonly bool Physical;
            public WindowBase Host;
            public Sized Root;
            public Sized Short;
            public Sized Long;
            public bool Applied;

            public Shared(bool physical)
            {
                Physical = physical;
            }
        }

        private static readonly Shared sFaceShared = new Shared(false);
        private static readonly Shared sBrowShared = new Shared(true);

        // Eyebrows is being left for Hair, Beard or Body hair: the Physical panel keeps
        // EA's size while Eyebrows fades out.
        private static bool sPhysicalLeaving;
        private static int sLeavingRounds;

        private static Shared SharedOf(Context context)
        {
            return context.Brows ? sBrowShared : sFaceShared;
        }

        private static WindowBase HostOf(Shared shared)
        {
            FieldInfo field = shared.Physical ? PhysicalSingletonField : FacialSingletonField;
            WindowBase host = field != null ? field.GetValue(null) as WindowBase : null;
            return host != null && !host.Disposed ? host : null;
        }

        private static bool MakeupShown()
        {
            try
            {
                WindowBase makeup = MakeupSingletonField != null ? MakeupSingletonField.GetValue(null) as WindowBase : null;
                return Shown(makeup);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool HairShown()
        {
            try
            {
                WindowBase hair = HairSingletonField != null ? HairSingletonField.GetValue(null) as WindowBase : null;
                return Shown(hair);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void BindShared(Shared shared, WindowBase host)
        {
            if (shared.Host != null && shared.Host == host && shared.Root != null)
            {
                return;
            }
            shared.Host = host;
            shared.Applied = false;
            shared.Root = new Sized(host);
            if (shared.Physical)
            {
                // Eyebrows only ever uses the "short" panel; the "long" one is Hair's.
                shared.Short = new Sized(PhysicalShortPanelField != null ? PhysicalShortPanelField.GetValue(host) as WindowBase : null);
                shared.Long = new Sized(null);
            }
            else
            {
                shared.Short = new Sized(FacialShortPanelField != null ? FacialShortPanelField.GetValue(host) as WindowBase : null);
                shared.Long = new Sized(FacialLongPanelField != null ? FacialLongPanelField.GetValue(host) as WindowBase : null);
            }
        }

        // Screen y of the bottom of the white panel, at the size EA gave it (0: unknown).
        // eyes: the Eyes presets view, whose height is the one of EA's "long" panel even
        // while BetterCAS shows the "short" one in its place.
        private static float RearBottom(Shared shared, bool eyes)
        {
            WindowBase host = HostOf(shared);
            if (host == null)
            {
                return 0f;
            }
            BindShared(shared, host);
            Sized rear = (eyes && shared.Long.Alive) || Shown(shared.Long.Window) ? shared.Long : shared.Short;
            if (!rear.Alive)
            {
                return 0f;
            }
            rear.Refresh();
            return rear.Window.WindowToScreen(new Vector2(0f, 0f)).y + rear.BaseHeight;
        }

        // The white panel follows the panel in front: wider and taller by the same amounts.
        // Face: its width before BetterCAS is always EA's 505 (Makeup also widens that
        // panel, and what Makeup left there must never be taken for EA's width).
        // Physical: its width before BetterCAS is the one of its "short" panel, which
        // nothing else widens (Hair widens the window and the "long" panel only).
        // eyesPresets: the Eyes presets view is in front. EA's one-part "short" panel is
        // shown in place of its two-part "long" one, at the long panel's height plus the
        // extra. EA shows its own panels again by itself (each face panel, Makeup and the
        // view buttons of Eyes all choose their panel when they come on screen).
        private static void ApplyShared(Shared shared, float extraWidth, float extraHeight, bool eyesPresets)
        {
            try
            {
                bool wanted = extraWidth > 0.5f || extraHeight > 0.5f;
                if (!wanted && !shared.Applied)
                {
                    return;   // usual size: the shared panel is not touched
                }
                if (wanted && shared.Physical && sPhysicalLeaving)
                {
                    return;
                }
                WindowBase host = HostOf(shared);
                if (host == null)
                {
                    shared.Applied = false;
                    return;
                }
                BindShared(shared, host);

                float baseWidth = BCScale.S(FacialWidthDesign);
                if (shared.Physical)
                {
                    if (!shared.Short.Alive)
                    {
                        return;
                    }
                    shared.Short.Refresh();
                    baseWidth = shared.Short.BaseWidth;
                }

                if (eyesPresets && !shared.Physical && shared.Short.Alive && shared.Long.Alive && !MakeupShown())
                {
                    shared.Short.Refresh();
                    shared.Long.Refresh();
                    float lift = shared.Long.BaseHeight - shared.Short.BaseHeight;
                    if (shared.Long.Window.Visible)
                    {
                        shared.Long.Window.Visible = false;
                    }
                    if (!shared.Short.Window.Visible)
                    {
                        shared.Short.Window.Visible = true;
                    }
                    ApplySharedOne(shared.Short, baseWidth, extraWidth, extraHeight + lift);
                    ApplySharedOne(shared.Long, baseWidth, extraWidth, 0f);
                }
                else
                {
                    ApplySharedOne(shared.Short, baseWidth, extraWidth, extraHeight);
                    ApplySharedOne(shared.Long, baseWidth, extraWidth, extraHeight);
                }

                // The window itself must hold the taller panel.
                if (shared.Root.Alive)
                {
                    shared.Root.Refresh();
                    float rearHeight = Math.Max(
                        shared.Short.Alive && Shown(shared.Short.Window) ? shared.Short.Window.Area.Height : 0f,
                        shared.Long.Alive && Shown(shared.Long.Window) ? shared.Long.Window.Area.Height : 0f);
                    float missing = Math.Max(0f, rearHeight - shared.Root.BaseHeight);
                    shared.Root.BaseWidth = baseWidth;
                    shared.Root.Apply(extraWidth, wanted ? missing : 0f);
                }

                if (wanted)
                {
                    BetterCASCloseButton.Place(host, baseWidth, extraWidth, null, null);
                }
                else
                {
                    BetterCASCloseButton.Restore(host);
                }
                shared.Applied = wanted;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.ApplyShared", bcError);
            }
        }

        private static void ApplySharedOne(Sized rear, float baseWidth, float extraWidth, float extraHeight)
        {
            if (!rear.Alive)
            {
                return;
            }
            rear.Refresh();
            rear.BaseWidth = baseWidth;
            rear.Apply(extraWidth, extraHeight);
        }

        // The panel in front is not on screen any more (Makeup, Tattoos, Hair, another tab,
        // CAS closed).
        private static void RestoreShared(Shared shared)
        {
            if (!shared.Applied)
            {
                return;
            }
            // Another category was pressed: the panel fades out with the screen in front, at
            // the size it has. The watch looks again until it is gone.
            if ((shared.Physical ? BetterCASTabLeave.Physical : BetterCASTabLeave.Facial).FadingOut(shared.Host))
            {
                return;
            }
            if (shared.Physical)
            {
                if (HairShown())
                {
                    // The Physical window and its X are Hair's now. Only the panel that was
                    // behind Eyebrows (hidden under Hair) gets its size back.
                    if (shared.Short != null)
                    {
                        shared.Short.Apply(0f, 0f);
                    }
                    shared.Applied = false;
                    return;
                }
            }
            else if (MakeupShown())
            {
                shared.Applied = false;   // Makeup gave the panel its own size: it is Makeup's now
                shared.Host = null;
                return;
            }
            ApplyShared(shared, 0f, 0f, false);
        }

        // ---------------------------------------------------------------- leaving Eyebrows

        // Hair, Eyebrows, Beard and Body hair buttons of EA's Physical panel. Hair reads the
        // size of that panel as soon as it opens: the size BetterCAS gave it for Eyebrows
        // or Beard goes back when another of the buttons is pressed, before EA starts the
        // switch.
        private static void HookPhysicalTabs()
        {
            try
            {
                sPhysicalLeaving = false;
                WindowBase physical = HostOf(sBrowShared);
                if (physical == null)
                {
                    return;
                }
                foreach (uint id in new uint[] { PhysicalHairTabId, PhysicalEyebrowsTabId, PhysicalBeardTabId, PhysicalBodyHairTabId })
                {
                    WindowBase tab = physical.GetChildByID(id, true);
                    if (tab == null)
                    {
                        continue;
                    }
                    tab.MouseDown -= OnPhysicalTabMouseDown;
                    tab.MouseDown += OnPhysicalTabMouseDown;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.HookPhysicalTabs", bcError);
            }
        }

        private static void OnPhysicalTabMouseDown(WindowBase sender, UIMouseEventArgs eventArgs)
        {
            try
            {
                Context brows = null;
                foreach (Context context in sContexts)
                {
                    if (context.Brows && Shown(context.Root))
                    {
                        brows = context;
                        break;
                    }
                }
                if (brows == null)
                {
                    return;
                }
                // The tab of the panel on screen: nothing is being left.
                if (sender != null && sender.ID == (brows.Beard ? PhysicalBeardTabId : PhysicalEyebrowsTabId))
                {
                    return;
                }
                ApplyShared(sBrowShared, 0f, 0f, false);
                sPhysicalLeaving = true;
                sLeavingRounds = 0;
                // The Eyebrows panel itself, at once: EA's size while it fades out.
                ApplyGeometry(brows);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.OnPhysicalTabMouseDown", bcError);
            }
        }

        // ================================================================ watch

        private static WindowBase sWatchHost;
        private static int sWatchFrames;

        // Runs on a window that always ticks (the scene), not on the panel: a panel of a
        // CAS that was closed never ticks again.
        private static void EnsureWatch(WindowBase fallback)
        {
            WindowBase host = BetterCASFrame.Host(fallback);
            if (sWatchHost != null && !sWatchHost.Disposed && sWatchHost == host)
            {
                return;
            }
            StopWatch();
            if (host != null)
            {
                sWatchHost = host;
                sWatchFrames = 0;
                host.Tick += OnWatchTick;
            }
        }

        private static void StopWatch()
        {
            try
            {
                if (sWatchHost != null && !sWatchHost.Disposed)
                {
                    sWatchHost.Tick -= OnWatchTick;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.StopWatch", bcError);
            }
            sWatchHost = null;
        }

        // Create-a-Sim is closing (BetterCASMemory.Release): its face panels go with it. The
        // game does not mark them as disposed, and the watch runs on a window that outlives
        // Create-a-Sim: it went on in the world, asking for the species of a Sim that was no
        // longer there (seen in a log: IsPetSession, no Sim builder).
        internal static void Release()
        {
            StopWatch();
            RestoreShared(sFaceShared);   // as the last tick did: nothing when they are gone
            RestoreShared(sBrowShared);
            if (sSharedStrip != null && !sSharedStrip.Disposed)
            {
                sSharedStrip.Visible = false;
            }
            sContexts.Clear();
            sPhysicalLeaving = false;
            sLeavingRounds = 0;
        }

        // A few times a second: EA sets the panel heights after the presets are listed and
        // on each view button click, so the sizes are checked again here; and the shared
        // panel gets its size back once the face panels are gone.
        private static void OnWatchTick(WindowBase sender, UIEventArgs args)
        {
            KeepEyesPanel();   // every frame: two cheap checks
            HideSharedStripIfIdle();
            HideSliderSearchIfIdle();
            if (++sWatchFrames < 10)
            {
                return;
            }
            sWatchFrames = 0;
            BetterCASSliderTools.RefreshValues(false);   // the sliders' values (undo, presets...)
            try
            {
                Context onScreen = null;
                for (int i = sContexts.Count - 1; i >= 0; i--)
                {
                    Context context = sContexts[i];
                    if (context.Root == null || context.Root.Disposed || context.Grid == null || context.Grid.Disposed)
                    {
                        sContexts.RemoveAt(i);
                        continue;
                    }
                    if (onScreen == null && Shown(context.Root))
                    {
                        onScreen = context;
                    }
                }
                if (onScreen != null)
                {
                    RestoreShared(onScreen.Brows ? sFaceShared : sBrowShared);   // the other one is not in use
                    // Only when Eyebrows really stayed: while Hair is on screen the Eyebrows
                    // panel is still fading out, however long that takes, and the panel
                    // behind is Hair's.
                    if (sPhysicalLeaving && onScreen.Brows && !HairShown() && ++sLeavingRounds > 30)
                    {
                        sPhysicalLeaving = false;   // the press did not leave Eyebrows after all
                        if (Shown(onScreen.Basics))
                        {
                            ShowPage(onScreen);     // the grid gets its rows and columns back
                            return;
                        }
                    }
                    if (Shown(onScreen.Basics))
                    {
                        UpdateLimits(onScreen);
                        if (Columns != onScreen.ShownColumns || Rows != onScreen.ShownRows)
                        {
                            ShowPage(onScreen);   // more or less room than when it was listed
                            return;
                        }
                    }
                    ApplyGeometry(onScreen);
                    return;
                }
                RestoreShared(sFaceShared);
                RestoreShared(sBrowShared);
                sPhysicalLeaving = false;
                if (sContexts.Count == 0 && !sFaceShared.Applied && !sBrowShared.Applied)
                {
                    StopWatch();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.OnWatchTick", bcError);
            }
        }

        // EA shows its two-part panel again each time the Eyes presets view comes back (the
        // panel's Init, its two view buttons): it is put right at once, not ten frames later.
        private static void KeepEyesPanel()
        {
            try
            {
                if (sFaceShared.Long == null || !Shown(sFaceShared.Long.Window) || MakeupShown())
                {
                    return;
                }
                for (int i = sContexts.Count - 1; i >= 0; i--)
                {
                    Context context = sContexts[i];
                    if (IsEyes(context) && context.Root != null && !context.Root.Disposed && context.Grid != null
                        && !context.Grid.Disposed && Shown(context.Root) && Shown(context.Basics))
                    {
                        ApplyGeometry(context);
                        return;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.KeepEyesPanel", bcError);
            }
        }

        // ================================================================ small helpers

        private static bool Shown(WindowBase window)
        {
            return window != null && !window.Disposed && window.Visible;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (max < min)
            {
                max = min;
            }
            return value < min ? min : (value > max ? max : value);
        }
    }

    /*
     * Only this method: any other method in this class with the name and parameters of
     * an EA CASFacialBlendPanel method would replace it too.
     */
    [TypePatch(typeof(CASFacialBlendPanel))]
    public class CASFacialBlendPanelPresetsPatch
    {
        // Replaces EA CASFacialBlendPanel.PopulatePresetsGrid.
        private void PopulatePresetsGrid(ItemGrid grid, PresetFacialRegions region)
        {
            BetterCASFacePanels.Fill((CASFacialBlendPanel)(object)this, grid, region);
        }
    }

    /*
     * Only this method: any other method in this class with the name and parameters of
     * an EA CASEyebrows method would replace it too.
     */
    [TypePatch(typeof(CASEyebrows))]
    public class CASEyebrowsPresetsPatch
    {
        // Replaces EA CASEyebrows.PopulateEyebrowGrid.
        private void PopulateEyebrowGrid()
        {
            BetterCASFacePanels.FillEyebrows((CASEyebrows)(object)this);
        }
    }
}
