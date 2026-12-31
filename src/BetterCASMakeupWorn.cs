// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * "Worn makeup" strip of the Makeup screen (human Sims): the same strip as the
     * "worn accessories" of the Clothing screen (see BetterCASOutfitSlots.cs), for the
     * makeup layers.
     *
     * One tile per makeup worn in the outfit on screen (eyeshadow, eyeliner, blush,
     * lipstick, costume makeup, every layer of each), with the catalog's picture and
     * the makeup's name as a tooltip. It only shows while the Sim wears makeup.
     *   - A click selects a tile (a second click unselects it). A small frame then shows
     *     on its right with a round x button: it takes that makeup off, and only that
     *     one (ICASModel.RequestRemoveCASPart, the call the catalog uses).
     *   - When the selected makeup belongs to the tab on screen, it also becomes the
     *     layer being edited (colors, opacity), like a click on its tile in the catalog.
     *   - 6 tiles at most; the others scroll with the mouse wheel or with EA's small
     *     scroll arrows, shown only then. A makeup just put on is scrolled into view.
     *   - The strip steps aside while the "copy this makeup to other outfits" list is
     *     open (it opens over the same place), and while EA's content filter list is
     *     open (the "Outfit" chooser steps aside for it too, and the strip would then
     *     take the chooser's place, over the list).
     *   - While the game's makeup colours window is open, a colour dragged from it (one of
     *     its round colour buttons, as the game drags them between its own buttons) and
     *     dropped on a tile becomes the first colour of that makeup (the game's own
     *     CASMakeup.SetMakeupColors, as the colours window does; it can be undone). The
     *     window covers the screen with an invisible window that sends the mouse to the
     *     camera (its "mouse trap"): the drop lands there, so it is caught there and the
     *     tile under the mouse found from its place on screen.
     *     The window's Cancel takes its own changes back with one single Undo, and a drop
     *     is an Undo step of its own: once the window has changed a colour, a drop would
     *     be the step that Cancel takes back, and the window's changes would stay. So the
     *     drop is refused (the game's "can't" sound) once the window has changed a colour,
     *     and always on the makeup the window is editing.
     *
     * Place: on the right of the Makeup panel, top level with it. When the "Outfit"
     * chooser is there (BetterCASMakeupOutfit.cs), the strip goes under it (and under its
     * outfit numbers), centred on it: one column, as the worn accessories go under the
     * Outfits window of the Clothing screen (the same order on every screen; it stood
     * beside the chooser before). Neither file needs the other. The strip goes down to
     * 6 px above the bottom of the white panel behind the Makeup screen (never under
     * CAS's bottom bar); when not even one tile fits there, it is not shown.
     *
     * The windows come from the package, the ones the worn accessories already use
     * (BetterCASWornAccessories and BetterCASWornAccessoryTile LAYO): nothing new in
     * the package. The brush button of that layout is not used here.
     *
     * Kept in its own file: the accessories strip is not touched. The Makeup panel
     * only calls Attach when it places its controls.
     */
    internal sealed class BetterCASMakeupWorn
    {
        // ================================================================ entry point

        private static BetterCASMakeupWorn sInstance;

        // Called by the Makeup panel each time it places its controls.
        public static void Attach(CASMakeup controller, bool costume)
        {
            if (sInstance == null)
            {
                sInstance = new BetterCASMakeupWorn();
            }
            sInstance.mCostume = costume;
            sInstance.AttachTo(controller);
        }

        // ================================================================ layout

        private const uint LayoutType = 0x025C95B6U;
        private const ulong StripLayoutInstance = 0x33eeb6a41805189eUL;   // fnv64("BetterCASWornAccessories")
        private const ulong TileLayoutInstance = 0x6afca61ab101419aUL;    // fnv64("BetterCASWornAccessoryTile")
        private const uint FrameOuterId = 0x0BCA2806U;
        private const uint FrameInnerId = 0x0BCA2805U;   // the tiles go in here
        private const uint ActionsId = 0x0BCA2830U;      // the small frame of the x button
        private const uint RemoveId = 0x0BCA2821U;
        private const uint DesignId = 0x0BCA2822U;       // Create-a-Style: accessories only
        private const uint ThumbnailId = 0x0BCA2811U;
        private const uint UpId = 0x0BCA2841U;
        private const uint DownId = 0x0BCA2842U;

        // Layout pixels (the loaded strip may be scaled): the same as the accessories strip.
        private const float LayoutHeight = 262f;
        private const float StripWidth = 80f;
        private const float TileSize = 72f;        // EA's tile art: the visible frame is 6..56 of it
        private const float TileLeft = 9f;         // visible frame centered in the 80 px strip
        private const float TileTop = 4f;          // visible frame 10 px under the strip's top
        private const float TilePitch = 56f;       // 50 px frames, 6 px apart
        private const float BottomMargin = 10f;
        private const float ActionsLeft = 86f;     // 6 px right of the strip
        private const float ActionsCenter = 31f;   // tile top to the middle of its visible frame
        private const float ActionButton = 32f;
        private const float ActionPad = 6f;
        private const float ArrowBand = 22f;
        private const float ArrowEdge = 5f;
        private const float ArrowWidth = 26f;
        private const float ArrowHeight = 21f;
        private const int MaxTiles = 6;

        // Position in layout pixels, relative to EA's window: just right of the white
        // panel of the Makeup screen, like the windows of the Hair screen (the Makeup
        // panel has the same footprint), or just right of the "Outfit" chooser.
        private const float PanelRight = 488f;
        private const float Gap = 6f;
        private const float Top = 128f;
        // The strip ends this far above the bottom of the white panel (as the worn
        // accessories of the Clothing screen). The old limit, the panel's icon bar, was
        // meant for the strip's old place beside the chooser: under the chooser it left
        // room for one or two tiles only, and the strip then went past the icon bar.
        private const float BottomGap = 6f;
        private const uint OutfitChooserId = 0x0BCA2600U;   // the "Outfit" chooser's window
        private const uint OutfitNumbersId = 0x0BCA2500U;   // its outfit numbers' window, under it
        private const uint CopyListId = 0x0BCA2402U;        // the list of the copy button

        // Same order as the Makeup panel's own list of makeup types.
        private static readonly BodyTypes[] MakeupTypes = new BodyTypes[]
        {
            BodyTypes.EyeShadow,
            BodyTypes.EyeLiner,
            BodyTypes.Blush,
            BodyTypes.FirstFace,   // lipstick
            BodyTypes.CostumeMakeup
        };

        // ================================================================ instance

        private WindowBase mHost;
        private WindowBase mStrip;
        private WindowBase mTilesParent;
        private WindowBase mActions;
        private Button mRemove;
        private Button mUp;
        private Button mDown;
        private float mBand;            // the arrows' band (0 when the strip does not scroll)
        private float mShift;           // the tiles are moved down by this much (strip made longer)
        private float mScale = 1f;      // loaded size / layout size
        private readonly List<Button> mTiles = new List<Button>();
        // The makeup each tile shows: its picture and name are only set again when it changes.
        private readonly List<ResourceKey> mTileKeys = new List<ResourceKey>();
        private readonly List<CASPart> mParts = new List<CASPart>();   // every worn makeup, in order
        private int mFirst;             // first makeup shown (the strip scrolls)
        private int mShown;             // tiles shown
        private ResourceKey mReveal = ResourceKey.kInvalidResourceKey;     // just put on: scroll to it
        private ResourceKey mSelected = ResourceKey.kInvalidResourceKey;
        private bool mCostume;          // the Costume tab is on screen
        private bool mWanted;           // the strip may show (when makeup is worn)
        private bool mRefreshQueued;
        private CASLogic mBoundLogic;
        private ICASModel mBoundModel;
        private WindowBase mCopyList;
        // The "Outfit" chooser and its outfit numbers, looked up once each time the Makeup
        // panel places its controls (they are made just before, BetterCASMakeupOutfit.cs).
        private WindowBase mChooser;
        private WindowBase mChooserNumbers;

        // EA's content filter list: while it is open, the strip steps aside.
        private static readonly FieldInfo ContentTypeFilterField = typeof(CASMakeup).GetField("mContentTypeFilter",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private WindowBase mFilter;

        private BetterCASMakeupWorn()
        {
        }

        private void AttachTo(CASMakeup controller)
        {
            try
            {
                bool show = controller != null && !controller.Disposed && IsCreateASim()
                    && Responder.Instance.CASModel.Species == CASAgeGenderFlags.Human;
                if (!show)
                {
                    HideAll();
                    return;
                }
                if (!ReferenceEquals(mHost, controller) || mStrip == null || mStrip.Disposed)
                {
                    Create(controller);
                }
                if (mStrip == null)
                {
                    return;   // old package without the layout: no strip, nothing else changes
                }
                BindLogic();
                BindModel();
                BindCopyList(controller);
                BindFilter(controller);
                mChooser = controller.GetChildByID(OutfitChooserId, true);
                mChooserNumbers = controller.GetChildByID(OutfitNumbersId, true);
                mWanted = true;
                mStrip.MoveToFront();
                Refresh();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.AttachTo", bcError);
                HideAll();
            }
        }

        private static bool IsCreateASim()
        {
            try
            {
                CASController controller = CASController.Singleton;
                return controller != null && controller.CurrentState.mTopState == CASTopState.CreateASim;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.IsCreateASim", bcError);
                return false;
            }
        }

        private void HideAll()
        {
            mWanted = false;
            if (mStrip != null && !mStrip.Disposed)
            {
                mStrip.Visible = false;
            }
        }

        private void Create(Window controller)
        {
            mStrip = null;
            mActions = null;
            mRemove = null;
            mUp = null;
            mDown = null;
            mTiles.Clear();
            mTileKeys.Clear();
            mFirst = 0;
            mSelected = ResourceKey.kInvalidResourceKey;
            mHost = controller;

            Layout layout = UIManager.LoadLayout(new ResourceKey(StripLayoutInstance, LayoutType, 0U));
            WindowBase root = layout != null ? layout.GetWindowByExportID(1) : null;
            if (root == null)
            {
                return;
            }
            controller.AddChild(root);   // last child: drawn on top
            root.Visible = false;
            mStrip = root;
            BetterCASThemeText.Apply(root);
            BetterCASBorrow.ReplacePanel(root.GetChildByID(FrameOuterId, true));
            BetterCASBorrow.ReplacePanel(root.GetChildByID(ActionsId, true));
            mScale = root.Area.Height > 0f ? root.Area.Height / LayoutHeight : 1f;
            mTilesParent = root.GetChildByID(FrameInnerId, true) ?? root;
            root.MouseWheel += OnWheel;
            root.Tick += OnStripTick;

            mUp = root.GetChildByID(UpId, true) as Button;
            mDown = root.GetChildByID(DownId, true) as Button;
            foreach (Button arrow in new Button[] { mUp, mDown })
            {
                if (arrow != null)
                {
                    arrow.Visible = false;
                    arrow.Click += OnArrowClick;
                    arrow.MouseWheel += OnWheel;
                }
            }

            mActions = root.GetChildByID(ActionsId, true);
            mRemove = root.GetChildByID(RemoveId, true) as Button;
            if (mRemove != null)
            {
                mRemove.TooltipText = BetterCASText.Get("BetterCAS/Worn:Remove", "Take off");
                mRemove.Click += OnRemoveClick;
            }
            WindowBase design = root.GetChildByID(DesignId, true);
            if (design != null)
            {
                design.Visible = false;
            }
            if (mActions != null)
            {
                // One button, in a frame one button high.
                mActions.Visible = false;
                float pad = ActionPad * mScale;
                float button = ActionButton * mScale;
                Rect area = mActions.Area;
                mActions.Area = new Rect(area.TopLeft.x, area.TopLeft.y,
                    area.TopLeft.x + 2f * pad + button, area.TopLeft.y + 2f * pad + button);
                if (mRemove != null)
                {
                    mRemove.Position = new Vector2(pad, pad);
                }
            }
        }

        // Under the "Outfit" chooser when it shows (centred on it), otherwise right of the
        // panel, top level with it.
        private bool mUnder;

        private void Place()
        {
            mStrip.Position = Wanted(out mUnder);
        }

        private Vector2 Wanted(out bool under)
        {
            float x = BCScale.S(PanelRight + Gap + (mCostume ? 0f : BetterCASMakeupSize.ExtraDesign));
            float y = BCScale.S(Top);
            under = false;
            WindowBase chooser = mChooser;
            if (chooser != null && !chooser.Disposed && chooser.Visible)
            {
                float bottom = NeighborBottom();   // the chooser, and its outfit numbers under it
                x = chooser.Position.x + (float)Math.Round((chooser.Area.Width - mStrip.Area.Width) / 2f);
                y = Math.Max(bottom, chooser.Position.y + chooser.Area.Height) + BCScale.S(Gap);
                under = true;
            }
            return new Vector2(x, y);
        }

        // Where the windows on the left of the strip end ("Outfit" chooser and, under it,
        // its outfit numbers), in the same coordinates as the strip; 0 when there is none.
        private float NeighborBottom()
        {
            float bottom = 0f;
            if (mHost == null || mHost.Disposed)
            {
                return bottom;
            }
            foreach (WindowBase window in new WindowBase[] { mChooser, mChooserNumbers })
            {
                if (window != null && !window.Disposed && window.Visible)
                {
                    bottom = Math.Max(bottom, window.Position.y + window.Area.Height);
                }
            }
            return bottom;
        }

        // ================================================================ events

        // Makeup put on or taken off (catalog, this strip, Undo, ...).
        private void BindLogic()
        {
            CASLogic logic = null;
            try
            {
                logic = CASLogic.GetSingleton();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.BindLogic", bcError);
            }
            if (logic == null || ReferenceEquals(logic, mBoundLogic))
            {
                return;
            }
            if (mBoundLogic != null)
            {
                try
                {
                    mBoundLogic.OnCASPartAdded -= OnPartAdded;
                    mBoundLogic.OnCASPartRemoved -= OnPartChanged;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASMakeupWorn.BindLogic", bcError);
                }
            }
            logic.OnCASPartAdded += OnPartAdded;
            logic.OnCASPartRemoved += OnPartChanged;
            mBoundLogic = logic;
        }

        // Another outfit on the Sim: other makeup.
        private void BindModel()
        {
            ICASModel model = Responder.Instance.CASModel;
            if (model == null || ReferenceEquals(model, mBoundModel))
            {
                return;
            }
            if (mBoundModel != null)
            {
                try
                {
                    mBoundModel.OnSimOutfitCategoryChanged -= new SimOutfitCategoryChanged(OnCategoryChanged);
                    mBoundModel.OnSimOutfitIndexChanged -= new SimOutfitIndexChanged(OnIndexChanged);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASMakeupWorn.BindModel", bcError);
                }
            }
            model.OnSimOutfitCategoryChanged += new SimOutfitCategoryChanged(OnCategoryChanged);
            model.OnSimOutfitIndexChanged += new SimOutfitIndexChanged(OnIndexChanged);
            mBoundModel = model;
        }

        private void BindCopyList(CASMakeup controller)
        {
            WindowBase list = controller.GetChildByID(CopyListId, true);
            if (mCopyList == list)
            {
                return;
            }
            if (mCopyList != null && !mCopyList.Disposed)
            {
                try
                {
                    mCopyList.VisibilityChange -= OnCopyListVisibilityChange;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASMakeupWorn.BindCopyList", bcError);
                }
            }
            mCopyList = list;
            if (mCopyList != null)
            {
                mCopyList.VisibilityChange += OnCopyListVisibilityChange;
            }
        }

        private bool CopyListOpen()
        {
            return mCopyList != null && !mCopyList.Disposed && mCopyList.Visible;
        }

        private void OnCopyListVisibilityChange(WindowBase sender, UIVisibilityChangeEventArgs args)
        {
            Refresh();   // catches its own errors
        }

        private void BindFilter(CASMakeup controller)
        {
            WindowBase filter = ContentTypeFilterField != null ? ContentTypeFilterField.GetValue(controller) as WindowBase : null;
            if (mFilter == filter)
            {
                return;
            }
            if (mFilter != null && !mFilter.Disposed)
            {
                try
                {
                    mFilter.VisibilityChange -= OnFilterVisibilityChange;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASMakeupWorn.BindFilter", bcError);
                }
            }
            mFilter = filter;
            if (mFilter != null)
            {
                mFilter.VisibilityChange += OnFilterVisibilityChange;
            }
        }

        private bool FilterOpen()
        {
            return mFilter != null && !mFilter.Disposed && mFilter.Visible;
        }

        // The list opens where the strip would go once the chooser has stepped aside: the
        // strip goes at once, and comes back (or not) once the list's change is over.
        private void OnFilterVisibilityChange(WindowBase sender, UIVisibilityChangeEventArgs args)
        {
            try
            {
                if (args != null && args.Visible && mStrip != null && !mStrip.Disposed)
                {
                    mStrip.Visible = false;
                }
                RefreshSoon();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.OnFilterVisibilityChange", bcError);
            }
        }

        // A makeup put on: the strip scrolls to show it.
        private void OnPartAdded(CASPart part)
        {
            if (MultiMakeupSlots.IsLayered(part.BodyType))
            {
                mReveal = part.Key;
            }
            OnPartChanged(part);
        }

        // Called from inside EA's own add / remove, which is not finished yet: nothing is
        // done here, the strip is refreshed once right after. Many quick clicks still give
        // a single refresh.
        private void OnPartChanged(CASPart part)
        {
            if (MultiMakeupSlots.IsLayered(part.BodyType))
            {
                RefreshSoon();
            }
        }

        private void OnCategoryChanged(OutfitCategories category)
        {
            RefreshSoon();
        }

        private void OnIndexChanged(int index)
        {
            RefreshSoon();
        }

        private void RefreshSoon()
        {
            if (mRefreshQueued)
            {
                return;
            }
            mRefreshQueued = true;
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                mRefreshQueued = false;
                Refresh();
            }));
        }

        // ================================================================ strip

        private static void CollectWorn(ICASModel model, List<CASPart> into)
        {
            into.Clear();
            foreach (BodyTypes type in MakeupTypes)
            {
                List<CASPart> parts = model.GetWornParts(type);
                if (parts == null)
                {
                    continue;
                }
                foreach (CASPart part in parts)
                {
                    if (part.Key == ResourceKey.kInvalidResourceKey || IndexOf(into, part.Key) >= 0)
                    {
                        continue;
                    }
                    into.Add(part);
                }
            }
        }

        private static int IndexOf(List<CASPart> parts, ResourceKey key)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].Key == key)
                {
                    return i;
                }
            }
            return -1;
        }

        // Shows the strip while makeup is worn, one tile per makeup; the tiles are kept
        // and reused, only their picture changes.
        private void Refresh()
        {
            try
            {
                if (mStrip == null || mStrip.Disposed)
                {
                    return;
                }
                ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
                bool shown = mWanted && model != null && mHost != null && !mHost.Disposed && mHost.Visible
                    && IsCreateASim() && !CopyListOpen() && !FilterOpen();
                if (shown)
                {
                    CollectWorn(model, mParts);
                }
                if (!shown || mParts.Count == 0)
                {
                    mStrip.Visible = false;
                    mSelected = ResourceKey.kInvalidResourceKey;
                    ShowButton(-1);
                    return;
                }
                if (IndexOf(mParts, mSelected) < 0)
                {
                    mSelected = ResourceKey.kInvalidResourceKey;
                }
                Place();

                // As many tiles as the room down to the white panel's bottom allows, 6 at
                // most; the others scroll (mouse wheel, or the arrows then shown above and
                // under the tiles, which take some of the room). No room for the arrows:
                // the tiles without them (the mouse wheel still scrolls). No room for one
                // tile: no strip.
                float s = mScale;
                float top = mStrip.Position.y;
                float bottom = CASMakeupPatch_Pagination_RemoveAll.BetterWhitePanelBottom(mHost, mCostume) - BCScale.S(BottomGap);
                int fit = TilesFitting(bottom - top, 0f);
                bool scrolls = mParts.Count > fit && mUp != null && mDown != null;
                if (scrolls)
                {
                    int withArrows = TilesFitting(bottom - top, ArrowBand);
                    if (withArrows > 0)
                    {
                        fit = withArrows;
                    }
                    else
                    {
                        scrolls = false;
                    }
                }
                mBand = scrolls ? ArrowBand : 0f;
                mShown = Math.Min(fit, mParts.Count);

                // A makeup just put on is scrolled into view.
                int reveal = IndexOf(mParts, mReveal);
                mReveal = ResourceKey.kInvalidResourceKey;
                if (reveal >= 0)
                {
                    if (reveal < mFirst)
                    {
                        mFirst = reveal;
                    }
                    else if (reveal >= mFirst + mShown)
                    {
                        mFirst = reveal - mShown + 1;
                    }
                }
                mFirst = Math.Max(0, Math.Min(mFirst, mParts.Count - mShown));

                while (mTiles.Count < mShown)
                {
                    Button tile = CreateTile();
                    if (tile == null)
                    {
                        break;
                    }
                    mTiles.Add(tile);
                    mTileKeys.Add(ResourceKey.kInvalidResourceKey);
                }
                mShown = Math.Min(mShown, mTiles.Count);
                if (mShown == 0)
                {
                    mStrip.Visible = false;
                    return;
                }

                // As high as the tiles shown (and the arrows' bands). When the windows on
                // its left end a little lower, the strip goes down to the same line, so
                // both columns end level; its tiles stay centered in it.
                float height = (TileTop + mBand + TilePitch * mShown + BottomMargin + mBand) * s;
                float slack = mUnder ? 0f : NeighborBottom() - top - height;
                mShift = 0f;
                if (slack > 0.5f && slack < TilePitch * s)
                {
                    height += slack;
                    mShift = slack / 2f;
                }

                for (int i = 0; i < mTiles.Count; i++)
                {
                    Button tile = mTiles[i];
                    if (i >= mShown)
                    {
                        tile.Visible = false;
                        continue;
                    }
                    CASPart part = mParts[mFirst + i];
                    tile.Position = new Vector2(TileLeft * s, mShift + (TileTop + mBand + TilePitch * i) * s);
                    if (mTileKeys[i] != part.Key)
                    {
                        SetPicture(tile, part);
                        mTileKeys[i] = part.Key;
                    }
                    tile.Selected = part.Key == mSelected;
                    tile.Visible = true;
                }

                SetHeight(mStrip, height);
                SetHeight(mStrip.GetChildByID(FrameOuterId, true), height);
                SetHeight(mStrip.GetChildByID(FrameInnerId, true), height);
                ShowArrows(scrolls, height);

                int selected = IndexOf(mParts, mSelected) - mFirst;
                ShowButton(selected >= 0 && selected < mShown ? selected : -1);
                mStrip.Visible = true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.Refresh", bcError);
                // A cosmetic refresh: never break the CAS for it.
            }
        }

        private static void SetHeight(WindowBase window, float height)
        {
            if (window == null)
            {
                return;
            }
            Rect area = window.Area;
            if (Math.Abs(area.Height - height) > 0.5f)
            {
                window.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.BottomRight.x, area.TopLeft.y + height);
            }
        }

        private Button CreateTile()
        {
            Layout layout = UIManager.LoadLayout(new ResourceKey(TileLayoutInstance, LayoutType, 0U));
            Button tile = layout != null ? layout.GetWindowByExportID(1) as Button : null;
            if (tile == null)
            {
                return null;
            }
            mTilesParent.AddChild(tile);
            float side = TileSize * mScale;
            Rect area = tile.Area;
            tile.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.TopLeft.x + side, area.TopLeft.y + side);
            tile.Click += OnTileClick;
            tile.MouseWheel += OnWheel;
            // No drag events here: a colour can only be dragged while the colours window
            // is open, and its mouse trap then covers the whole screen (see OnStripTick).
            return tile;
        }

        // The picture the makeup catalog shows for this makeup, and its name.
        internal static void SetPicture(Button tile, CASPart part)
        {
            Window picture = tile.GetChildByID(ThumbnailId, true) as Window;
            ImageDrawable drawable = picture != null ? picture.Drawable as ImageDrawable : null;
            if (drawable != null)
            {
                UIImage image = null;
                try
                {
                    if (part.BodyType == BodyTypes.CostumeMakeup)
                    {
                        // Face paints are listed like clothes, one tile per design: their
                        // pictures are kept per design. The plain key of the other makeups
                        // gave a bare face here.
                        image = UIManager.GetCASThumbnailImage(new ThumbnailKey(part.Key,
                            CASMakeupPatch_Pagination_RemoveAll.CostumeFirstPictureIndex(part),
                            (uint)part.BodyType, (uint)part.AgeGenderSpecies, ThumbnailSize.Large));
                    }
                    else
                    {
                        image = UIManager.GetCASThumbnailImage(new ThumbnailKey(part.Key, (uint)part.BodyType,
                            (uint)part.AgeGenderSpecies, ThumbnailSize.Large));
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASMakeupWorn.SetPicture", bcError);
                }
                drawable.Image = image;
                picture.Invalidate();
            }
            try
            {
                tile.TooltipText = CASUtils.PartDataGetName(part.Key);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.SetPicture", bcError);
            }
        }

        // Tiles that fit in that height (with the arrows' bands, if any): 0 to MaxTiles.
        // 0 is kept: one tile forced into a room too short went past the panel.
        private int TilesFitting(float room, float band)
        {
            float s = mScale;
            int fit = (int)Math.Floor((room - (TileTop + BottomMargin + 2f * band) * s) / (TilePitch * s));
            return Math.Max(0, Math.Min(MaxTiles, fit));
        }

        // The arrows, centered in their bands; each one only when the strip can scroll its way.
        private void ShowArrows(bool scrolls, float height)
        {
            float s = mScale;
            float left = (StripWidth - ArrowWidth) / 2f * s;
            if (mUp != null)
            {
                mUp.Visible = scrolls && mFirst > 0;
                mUp.Position = new Vector2(left, ArrowEdge * s);
            }
            if (mDown != null)
            {
                mDown.Visible = scrolls && mFirst + mShown < mParts.Count;
                mDown.Position = new Vector2(left, height - (ArrowEdge + ArrowHeight) * s);
            }
        }

        // The frame of the x button, on the right of the selected tile (index among the
        // tiles shown) and centered on it, or hidden (-1).
        private void ShowButton(int shownIndex)
        {
            if (mActions == null)
            {
                return;
            }
            bool show = shownIndex >= 0;
            mActions.Visible = show;
            if (!show)
            {
                return;
            }
            float middle = mShift + (TileTop + mBand + TilePitch * shownIndex + ActionsCenter) * mScale;
            mActions.Position = new Vector2(ActionsLeft * mScale, middle - mActions.Area.Height / 2f);
            mActions.MoveToFront();
        }

        // Moves the strip by one makeup (when it can).
        private void Scroll(int step)
        {
            int first = Math.Max(0, Math.Min(mFirst + step, mParts.Count - mShown));
            if (first != mFirst)
            {
                mFirst = first;
                Refresh();
            }
        }

        // ================================================================ clicks

        private void OnArrowClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                Scroll(ReferenceEquals(sender, mUp) ? -1 : 1);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.OnArrowClick", bcError);
            }
        }

        // ================================================================ a colour dropped

        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo PickerField = typeof(CASMultiColorPickerDialog).GetField("sDialog", AnyStatic);
        private static readonly FieldInfo PickerColorsField = typeof(CASMultiColorPickerDialog).GetField("mColors", AnyInstance);
        private static readonly FieldInfo PickerTrapField = typeof(CASMultiColorPickerDialog).GetField("mMouseTrap", AnyInstance);
        // true once the window has changed a colour: its Cancel then calls Undo once
        // (it is what the window gives CASMakeup.OnDialogClosed as "colorChanged").
        private static readonly FieldInfo PickerChangedField = typeof(CASMultiColorPickerDialog).GetField("mColorChanged", AnyInstance);
        private static readonly MethodInfo GetColorsMethod = typeof(CASMakeup).GetMethod("GetMakeupVectorColors", AnyInstance,
            null, new Type[] { typeof(CASPart) }, null);
        private static readonly MethodInfo SetColorsMethod = typeof(CASMakeup).GetMethod("SetMakeupColors", AnyInstance,
            null, new Type[] { typeof(CASPart), typeof(Color[]), typeof(bool), typeof(bool) }, null);
        private const uint FirstColorButton = 0x24U;   // the colours window's round buttons (EA ButtonChannel1..4)
        private const uint LastColorButton = 0x27U;
        private const int TrapCheckFrames = 10;

        private WindowBase mTrap;        // the colours window's mouse trap the drop is caught on
        private int mTrapCheck;

        // While the strip shows: the colours window's mouse trap, once per window opened.
        private void OnStripTick(WindowBase sender, UIEventArgs args)
        {
            if (++mTrapCheck < TrapCheckFrames)
            {
                return;
            }
            mTrapCheck = 0;
            try
            {
                // The chooser's outfit numbers come and go under it: the strip follows.
                if (mWanted && mStrip != null && !mStrip.Disposed && mStrip.Visible)
                {
                    bool under;
                    Vector2 wanted = Wanted(out under);
                    Vector2 now = mStrip.Position;
                    if (Math.Abs(wanted.x - now.x) > 0.5f || Math.Abs(wanted.y - now.y) > 0.5f)
                    {
                        Refresh();
                    }
                }
                if (PickerField == null || PickerTrapField == null)
                {
                    return;
                }
                object picker = PickerField.GetValue(null);
                WindowBase trap = picker != null ? PickerTrapField.GetValue(picker) as WindowBase : null;
                if (trap == null || trap.Disposed || ReferenceEquals(trap, mTrap))
                {
                    return;
                }
                mTrap = trap;
                trap.DragEnter += OnColorDragOver;
                trap.DragOver += OnColorDragOver;
                trap.DragDrop += OnColorDrop;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.OnStripTick", bcError);
            }
        }

        // The index of the colour dragged from the colours window (-1: not one of its colours).
        private static int DraggedColor(UIDragEventArgs args)
        {
            Button button = args != null ? args.Data as Button : null;
            if (button == null || button.ID < FirstColorButton || button.ID > LastColorButton)
            {
                return -1;
            }
            return (int)(button.ID - FirstColorButton);
        }

        // The makeup of the tile under the mouse (-1: none).
        private int TileUnderMouse()
        {
            if (mStrip == null || mStrip.Disposed || !mStrip.Visible)
            {
                return -1;
            }
            Vector2 mouse = UIManager.GetCursorPosition();
            for (int i = 0; i < mShown && i < mTiles.Count; i++)
            {
                Button tile = mTiles[i];
                if (tile == null || tile.Disposed || !tile.Visible)
                {
                    continue;
                }
                Vector2 a = tile.WindowToScreen(new Vector2(0f, 0f));
                Vector2 b = tile.WindowToScreen(new Vector2(tile.Area.Width, tile.Area.Height));
                if (mouse.x >= a.x && mouse.x <= b.x && mouse.y >= a.y && mouse.y <= b.y)
                {
                    return mFirst + i;
                }
            }
            return -1;
        }

        private void OnColorDragOver(WindowBase sender, UIDragEventArgs args)
        {
            try
            {
                if (DraggedColor(args) >= 0 && TileUnderMouse() >= 0)
                {
                    args.Result = true;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.OnColorDragOver", bcError);
            }
        }

        // The colour dropped becomes the first colour of the makeup under the mouse.
        private void OnColorDrop(WindowBase sender, UIDragEventArgs args)
        {
            try
            {
                int channel = DraggedColor(args);
                int index = channel >= 0 ? TileUnderMouse() : -1;
                CASMakeup makeup = mHost as CASMakeup;
                if (index < 0 || index >= mParts.Count || makeup == null || PickerField == null || PickerColorsField == null
                    || GetColorsMethod == null || SetColorsMethod == null)
                {
                    return;
                }
                object picker = PickerField.GetValue(null);
                Color[] colors = picker != null ? PickerColorsField.GetValue(picker) as Color[] : null;
                if (colors == null || channel >= colors.Length)
                {
                    return;
                }
                CASPart target = mParts[index];
                if (IsEditedByPicker(target))
                {
                    // The makeup the window is editing: the game's own drag between its
                    // colours does that (a drop here would be undone by its Cancel, or
                    // overwritten by its OK, which keep the window's own colours).
                    Audio.StartSound("ui_error");
                    return;
                }
                if (PickerHasChanges(picker))
                {
                    // The window's Cancel takes its changes back with one Undo: a drop
                    // now would be that Undo step, and the window's changes would stay.
                    Audio.StartSound("ui_error");
                    return;
                }
                Vector3[] now = BetterCASCall.Invoke(GetColorsMethod, makeup, new object[] { target }) as Vector3[];
                if (now == null || now.Length == 0)
                {
                    Audio.StartSound("ui_error");
                    return;
                }
                Color[] result = new Color[now.Length];
                for (int i = 0; i < now.Length; i++)
                {
                    result[i] = new Color(ToByte(now[i].x), ToByte(now[i].y), ToByte(now[i].z));
                }
                result[0] = colors[channel];
                BetterCASCall.Invoke(SetColorsMethod, makeup, new object[] { target, result, true, false });
                Audio.StartSound("ui_tertiary_button");
                args.Result = true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.OnColorDrop", bcError);
            }
        }

        // The makeup the colours window edits: the Makeup panel opens it for the makeup of
        // the tab on screen (CASMakeup.sCategory), and EA's GetWornPart, which picks that
        // makeup, is the active layer (CASMakeupMultiMakeupPatch.GetWornPart). The window's
        // own list of parts is empty for makeup: EA opens it without one.
        private static bool IsEditedByPicker(CASPart part)
        {
            CASPart edited = MultiMakeupSlots.GetActivePart(CASMakeup.sCategory);
            return edited.Key != ResourceKey.kInvalidResourceKey && edited.Key == part.Key;
        }

        // true when the window has changed a colour since it opened (or when that cannot
        // be read: the drop is then refused, which is always safe).
        private static bool PickerHasChanges(object picker)
        {
            object changed = PickerChangedField != null ? PickerChangedField.GetValue(picker) : null;
            return !(changed is bool) || (bool)changed;
        }

        // As the game (CASMultiColorPickerDialog.Vector3ToColor): 0..1 to 0..255.
        private static int ToByte(float value)
        {
            int b = (int)(value * 255f + 0.5f);
            return b < 0 ? 0 : (b > 255 ? 255 : b);
        }

        private void OnWheel(WindowBase sender, UIMouseEventArgs args)
        {
            try
            {
                if (mParts.Count <= mShown || args == null)
                {
                    return;
                }
                Scroll(args.MouseWheelDelta > 0 ? -1 : 1);
                args.Handled = true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.OnWheel", bcError);
            }
        }

        private void OnTileClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            try
            {
                int shownIndex = mTiles.IndexOf(sender as Button);
                if (shownIndex >= 0 && shownIndex < mShown)
                {
                    CASPart part = mParts[mFirst + shownIndex];
                    // A second click on the selected tile unselects it.
                    bool select = part.Key != mSelected;
                    mSelected = select ? part.Key : ResourceKey.kInvalidResourceKey;
                    if (select)
                    {
                        EditLayer(part);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.OnTileClick", bcError);
            }
            Refresh();   // a clicked toggle flips itself: put every tile back in line
        }

        // A makeup of the tab on screen becomes the layer being edited (colors, opacity),
        // like a click on its tile in the catalog. Costume makeup has no such layer.
        private void EditLayer(CASPart part)
        {
            CASMakeup makeup = mHost as CASMakeup;
            if (makeup == null || part.BodyType != CASMakeup.sCategory || part.BodyType == BodyTypes.CostumeMakeup)
            {
                return;
            }
            MultiMakeupSlots.SetActive(part);
            MultiMakeupUI.ShowLayer(makeup, part);
        }

        private void OnRemoveClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                int index = IndexOf(mParts, mSelected);
                if (model == null || index < 0)
                {
                    return;
                }
                CASPart part = mParts[index];
                mSelected = ResourceKey.kInvalidResourceKey;
                model.RequestRemoveCASPart(part);
                Audio.StartSound("ui_tertiary_button");
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupWorn.OnRemoveClick", bcError);
            }
            Refresh();   // the strip follows when EA has really taken it off
        }
    }
}
