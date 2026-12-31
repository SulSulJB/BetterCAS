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
     * "Outfits" window of Create-a-Sim (human Sims, clothing panel only).
     *
     * A small window on the right of the clothing panel with five numbered round
     * buttons, a "+" and a "-". For the outfit category being edited (Everyday,
     * Formal, ...), it lets you keep up to five different outfits for the Sim, like
     * the wardrobe of a dresser does:
     *   - a numbered button selects that outfit (and the Sim on screen puts it on);
     *   - "+" adds an outfit that starts as a copy of the one on screen, and selects it;
     *   - "-" deletes the outfit on screen (never the last one of the category).
     * Buttons of outfits that do not exist yet are greyed out.
     *
     * Everything goes through EA's own CAS model (ICASModel): RequestAddSelectOutfit,
     * RequestRemoveOutfit and OutfitIndex, the same calls EA's own wardrobe uses, so
     * EA's undo and the Sim save work as usual. The limit of five is only in this window.
     *
     * The window comes from the BetterCASOutfitSlots LAYO in the package.
     *
     * Under it, the "worn accessories" strip (only while the Sim wears accessories):
     * one tile per accessory worn in this outfit, the same width as the window above.
     * A click selects a tile (a second click unselects it); a small frame then shows
     * on its right with two round buttons side by side, the same as the window above:
     * x takes that accessory off, the brush opens Create-a-Style on it. Same calls as the catalog: ICASModel.RequestRemoveCASPart and EA's own
     * CASCompositorController.SetTargetObject (EA's Design button). The strip shows 6
     * tiles at most (5 at the smallest panel size); the others scroll with the mouse wheel
     * or with EA's small scroll arrows, shown above / under the tiles only then, and
     * an accessory just put on is scrolled into view. The strip steps aside while
     * the "copy accessories to other outfits" list is open (same place). Layouts:
     * BetterCASWornAccessories (strip and buttons), BetterCASWornAccessoryTile (tile).
     *
     * The dresser's Create-a-Sim ("Plan Outfit": BetterCAS's Maternity clothes and Edit
     * uniform, EA's dresser and mirror wardrobe) shows the worn accessories strip too, at
     * the place of the Outfits window: there the outfits are EA's own buttons of the
     * dresser panel, so the Outfits window is not shown.
     */
    internal sealed class BetterCASOutfitSlots
    {
        // ================================================================ entry point

        private static BetterCASOutfitSlots sInstance;

        // Called by the clothing catalog each time it is rebuilt (null: hide the window).
        public static void Attach(CASClothingCategory controller)
        {
            if (sInstance == null)
            {
                sInstance = new BetterCASOutfitSlots();
            }
            sInstance.AttachTo(controller);
        }

        // ================================================================ layout

        private const ulong LayoutInstance = 0x1c11b3c47835f84aUL;   // fnv64("BetterCASOutfitSlots")
        private const uint LayoutType = 0x025C95B6U;

        private const uint TitleId = 0x0BCA2502U;
        private const uint PanelId = 0x0BCA2506U;   // the window drawn as the panel
        private const uint AddId = 0x0BCA2521U;
        private const uint RemoveId = 0x0BCA2522U;
        private static readonly uint[] SlotIds = new uint[]
        {
            0x0BCA2511U, 0x0BCA2512U, 0x0BCA2513U, 0x0BCA2514U, 0x0BCA2515U
        };

        private const int MaxOutfits = 5;

        // Worn accessories strip (layout pixels; the loaded strip may be scaled).
        private const ulong WornLayoutInstance = 0x33eeb6a41805189eUL;   // fnv64("BetterCASWornAccessories")
        private const ulong WornTileLayoutInstance = 0x6afca61ab101419aUL;   // fnv64("BetterCASWornAccessoryTile")
        private const uint WornFrameOuterId = 0x0BCA2806U;
        private const uint WornFrameInnerId = 0x0BCA2805U;   // the tiles go in here
        private const uint WornActionsId = 0x0BCA2830U;   // the small frame of the two buttons
        private const uint WornRemoveId = 0x0BCA2821U;
        private const uint WornDesignId = 0x0BCA2822U;
        private const uint WornThumbnailId = 0x0BCA2811U;
        private const uint WornUpId = 0x0BCA2841U;     // EA's small scroll buttons (HUD moodlets)
        private const uint WornDownId = 0x0BCA2842U;
        private const float WornLayoutHeight = 262f;
        private const float WornTileSize = 72f;       // EA's tile art: the visible frame is 6..56 of it
        private const float WornTileLeft = 9f;        // visible frame centered in the 80 px strip
        private const float WornTileTop = 4f;         // visible frame 10 px under the strip's top
        private const float WornTilePitch = 56f;      // 50 px frames, 6 px apart
        private const float WornBottomMargin = 10f;
        private const float WornActionsLeft = 86f;    // 6 px right of the strip
        private const float WornActionsCenter = 31f;  // tile top to the middle of its visible frame
        private const float WornActionButton = 32f;   // the buttons, side by side
        private const float WornActionGap = 4f;
        private const float WornActionPad = 6f;
        private const float WornPanelBottom = 703f;   // 6 px above the white panel's bottom (709 at 4 rows)
        // At most 6 tiles, fewer when the panel is shorter (5 fit at 4 rows of items,
        // 6 from 5 rows); more accessories scroll with the mouse wheel.
        private const int WornMaxTiles = 6;
        // Scroll arrows, only when there are more accessories than tiles: a band above the
        // first tile and one under the last, each arrow 5 px from the strip's edge and
        // 6 px from the tile frames. An arrow shows only when the strip can scroll its
        // way (EA's own art draws nothing for a disabled arrow).
        private const float WornArrowBand = 22f;
        private const float WornArrowEdge = 5f;
        private const float WornArrowWidth = 26f;
        private const float WornArrowHeight = 21f;
        private const float WornStripWidth = 80f;

        // Position in layout pixels, relative to EA's window: just right of the white
        // panel (same column as the "copy to other outfits" list), near the top.
        private const float PanelRight = 441f;
        private const float Gap = 6f;
        private const float Top = 110f;

        // ================================================================ instance

        private WindowBase mHost;
        private WindowBase mParent;   // the window the panels are in (see Host)
        private WindowBase mRoot;
        private readonly Button[] mSlots = new Button[MaxOutfits];
        private Button mAdd;
        private Button mRemove;
        private ICASModel mBoundModel;
        private bool mRemoving;   // a deletion is waiting for EA to select the neighbour outfit

        private WindowBase mWorn;
        private WindowBase mWornTilesParent;
        private WindowBase mWornActions;
        private Button mWornRemove;
        private Button mWornDesign;
        private Button mWornUp;
        private Button mWornDown;
        private float mWornBand;           // the arrows' band (0 when the strip does not scroll)
        private float mWornScale = 1f;
        private readonly List<Button> mWornTiles = new List<Button>();
        private readonly List<CASPart> mWornParts = new List<CASPart>();   // every worn accessory, in order
        private int mWornFirst;            // first accessory shown (the strip scrolls)
        private ResourceKey mWornReveal = ResourceKey.kInvalidResourceKey;   // just put on: scroll to it
        private int mWornShown;            // tiles shown
        private ResourceKey mWornSelected = ResourceKey.kInvalidResourceKey;
        private CASLogic mBoundLogic;
        private bool mWornRefreshQueued;

        // EA's "Filter content" list opens in the same spot as this window: while it is
        // open, this window steps aside (and comes back when the list closes).
        private static readonly FieldInfo ContentTypeFilterField = typeof(CASClothingCategory).GetField("mContentTypeFilter",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private WindowBase mFilter;
        private bool mWanted;   // the window should be shown (unless the filter list is open)
        private bool mDresser;  // the dresser's Create-a-Sim: the worn strip only

        private BetterCASOutfitSlots()
        {
        }

        private void AttachTo(CASClothingCategory controller)
        {
            try
            {
                bool dresser = IsDresser();
                bool show = controller != null && (IsCreateASim() || dresser)
                    && Responder.Instance.CASModel.Species == CASAgeGenderFlags.Human;
                if (!show)
                {
                    HideAll();
                    return;
                }
                mDresser = dresser;
                if (!ReferenceEquals(mHost, controller) || mRoot == null || mRoot.Disposed)
                {
                    Create(controller);
                }
                if (mRoot == null)
                {
                    return;   // old package without the layout: no window, nothing else changes
                }
                Position();
                BindModel();
                BindFilter(controller);
                Refresh();
                mWanted = true;
                mRoot.Visible = !mDresser && !FilterOpen();
                mRoot.MoveToFront();
                if (mWorn != null && !mWorn.Disposed)
                {
                    mWorn.MoveToFront();
                }
                RefreshWorn();
                StartGuard();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.AttachTo", bcError);
                HideAll();
            }
        }

        // ================================================================ guard

        // The windows are not the category window's children (see Host): they follow its
        // VisibilityChange. The game can take the Clothing screen's category window away
        // without one (seen in game: from Clothing to Hair, the Outfits window and the worn
        // accessories strip stayed over the Hair catalog). While either shows, a check every
        // few frames hides them once the category window is no longer on screen (gone, or it
        // or a window above it hidden); the next Attach shows them again.
        private const int GuardFrames = 5;
        private WindowBase mGuardHost;
        private int mGuardCount;

        private void StartGuard()
        {
            if (mGuardHost != null)
            {
                return;
            }
            try
            {
                WindowBase host = BetterCASFrame.Host(null);
                if (host == null)
                {
                    return;
                }
                mGuardHost = host;
                mGuardCount = 0;
                host.Tick += OnGuardTick;
            }
            catch (Exception bcError)
            {
                mGuardHost = null;
                BetterCASLog.Error("BetterCASOutfitSlots.StartGuard", bcError);
            }
        }

        private void StopGuard()
        {
            WindowBase host = mGuardHost;
            mGuardHost = null;
            if (host == null)
            {
                return;
            }
            try
            {
                if (!host.Disposed)
                {
                    host.Tick -= OnGuardTick;
                }
            }
            catch (Exception)
            {
            }
        }

        private void OnGuardTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                if (++mGuardCount % GuardFrames != 0)
                {
                    return;
                }
                bool rootShown = mRoot != null && !mRoot.Disposed && mRoot.Visible;
                bool wornShown = mWorn != null && !mWorn.Disposed && mWorn.Visible;
                if (!rootShown && !wornShown)
                {
                    StopGuard();
                    return;
                }
                if (HostOnScreen())
                {
                    return;
                }
                if (rootShown)
                {
                    mRoot.Visible = false;
                }
                if (wornShown)
                {
                    mWorn.Visible = false;
                    mWornSelected = ResourceKey.kInvalidResourceKey;
                    ShowWornButtons(-1);
                }
                StopGuard();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.OnGuardTick", bcError);
                StopGuard();
            }
        }

        // The category window and every window above it there and shown.
        private bool HostOnScreen()
        {
            if (mHost == null)
            {
                return false;
            }
            for (WindowBase window = mHost; window != null; window = window.Parent)
            {
                if (window.Disposed || !window.Visible)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsCreateASim()
        {
            return TopState() == CASTopState.CreateASim;
        }

        private static bool IsDresser()
        {
            return TopState() == CASTopState.Dresser;
        }

        // The mode the windows were made for is still the one on screen.
        private bool InItsMode()
        {
            return mDresser ? IsDresser() : IsCreateASim();
        }

        private static CASTopState TopState()
        {
            try
            {
                CASController controller = CASController.Singleton;
                return controller != null ? controller.CurrentState.mTopState : CASTopState.None;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.TopState", bcError);
                return CASTopState.None;
            }
        }

        // The clothing panel the windows belong to is on screen.
        private bool HostShown()
        {
            return mHost != null && !mHost.Disposed && mHost.Visible;
        }

        private void OnHostVisibilityChange(WindowBase sender, UIVisibilityChangeEventArgs args)
        {
            try
            {
                bool shown = HostShown();
                if (mRoot != null && !mRoot.Disposed)
                {
                    mRoot.Visible = shown && mWanted && !mDresser && !FilterOpen();
                }
                if (!shown && mWorn != null && !mWorn.Disposed)
                {
                    mWorn.Visible = false;
                }
                else if (shown)
                {
                    RefreshWorn();
                    StartGuard();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.OnHostVisibilityChange", bcError);
            }
        }

        private void HideAll()
        {
            mWanted = false;
            if (mRoot != null && !mRoot.Disposed)
            {
                mRoot.Visible = false;
            }
            RefreshWorn();
        }

        // ================================================================ content filter list

        private bool FilterOpen()
        {
            try
            {
                return mFilter != null && !mFilter.Disposed && mFilter.Visible;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.FilterOpen", bcError);
                return false;
            }
        }

        private void BindFilter(CASClothingCategory controller)
        {
            WindowBase filter = ContentTypeFilterField != null ? ContentTypeFilterField.GetValue(controller) as WindowBase : null;
            if (ReferenceEquals(filter, mFilter))
            {
                return;
            }
            if (mFilter != null)
            {
                try
                {
                    mFilter.VisibilityChange -= OnFilterVisibilityChange;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASOutfitSlots.BindFilter", bcError);
                }
            }
            mFilter = filter;
            if (mFilter != null)
            {
                mFilter.VisibilityChange += OnFilterVisibilityChange;
            }
        }

        private void OnFilterVisibilityChange(WindowBase sender, UIVisibilityChangeEventArgs args)
        {
            try
            {
                // == compares the windows themselves: the game can hand the same window
                // over as another C# object.
                if (mRoot == null || mRoot.Disposed || sender != mFilter)
                {
                    return;
                }
                bool open = args != null ? args.Visible : FilterOpen();
                // Only while the clothing panel itself is shown: EA hides the filter list
                // too when the panel goes away (another tab), and that change can come after
                // the panel is hidden: the window then came back on its own over the Hair
                // screen (found in an audit).
                mRoot.Visible = HostShown() && mWanted && !mDresser && !open;
                RefreshWorn();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.OnFilterVisibilityChange", bcError);
                // Cosmetic only.
            }
        }

        // The window the panels are put in. In the Clothing screen the category window
        // sits inside the screen's own window; put there, the panels were drawn darker
        // than the same panels of the Hair screen (dark blue instead of light blue, and
        // see-through under an interface theme; seen in game). They go in the screen's
        // window itself, next to the category window, like the Hair screen's panels.
        private static WindowBase Host(Window controller)
        {
            try
            {
                WindowBase parent = controller.Parent;
                if (parent != null && !parent.Disposed)
                {
                    return parent;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.Host", bcError);
            }
            return controller;
        }

        // Where the category window is, in its parent: the panels are placed from it.
        private Vector2 HostOffset()
        {
            if (mHost == null || mParent == null || ReferenceEquals(mParent, mHost))
            {
                return new Vector2(0f, 0f);
            }
            try
            {
                return mHost.Area.TopLeft;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.HostOffset", bcError);
                return new Vector2(0f, 0f);
            }
        }

        private void DestroyPanels()
        {
            foreach (WindowBase window in new WindowBase[] { mRoot, mWorn })
            {
                try
                {
                    if (window != null && !window.Disposed)
                    {
                        window.Visible = false;
                        WindowBase parent = window.Parent;
                        if (parent != null && !parent.Disposed)
                        {
                            parent.DestroyChild(window);
                        }
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASOutfitSlots.DestroyPanels", bcError);
                }
            }
        }

        private void Create(Window controller)
        {
            DestroyPanels();
            mRoot = null;
            mWorn = null;
            mWornTiles.Clear();
            mWornParts.Clear();
            mWornSelected = ResourceKey.kInvalidResourceKey;
            mHost = controller;

            Layout layout = UIManager.LoadLayout(new ResourceKey(LayoutInstance, LayoutType, 0U));
            WindowBase root = layout != null ? layout.GetWindowByExportID(1) : null;
            if (root == null)
            {
                return;
            }
            mParent = Host(controller);
            mParent.AddChild(root);   // last child: drawn on top
            mRoot = root;
            BetterCASThemeText.Apply(root);
            if (!ReferenceEquals(mParent, controller))
            {
                // Not the category window's children any more: they are shown and hidden
                // with it (seen in game: they stayed on the Hair screen).
                controller.VisibilityChange -= OnHostVisibilityChange;
                controller.VisibilityChange += OnHostVisibilityChange;
            }
            BetterCASBorrow.ReplacePanel(root.GetChildByID(PanelId, true));

            Text title = root.GetChildByID(TitleId, true) as Text;
            if (title != null)
            {
                title.Caption = BetterCASText.Get("BetterCAS/Slots:Title", "Outfits");
            }
            for (int i = 0; i < MaxOutfits; i++)
            {
                mSlots[i] = root.GetChildByID(SlotIds[i], true) as Button;
                if (mSlots[i] != null)
                {
                    BetterCASStyle.GlyphIcon(mSlots[i], (i + 1).ToString(), (i + 1).ToString());
                    mSlots[i].Click += OnSlotClick;
                }
            }
            mAdd = root.GetChildByID(AddId, true) as Button;
            if (mAdd != null)
            {
                BetterCASStyle.GlyphIcon(mAdd, "Plus", "+");
                mAdd.TooltipText = BetterCASText.Get("BetterCAS/Slots:AddTooltip", "Add an outfit (copy of this one)");
                mAdd.Click += OnAddClick;
            }
            mRemove = root.GetChildByID(RemoveId, true) as Button;
            if (mRemove != null)
            {
                BetterCASStyle.GlyphIcon(mRemove, "Minus", "-");
                mRemove.TooltipText = BetterCASText.Get("BetterCAS/Slots:RemoveTooltip", "Delete this outfit");
                mRemove.Click += OnRemoveClick;
            }
            CreateWorn(controller);
        }

        private void CreateWorn(Window controller)
        {
            Layout layout = UIManager.LoadLayout(new ResourceKey(WornLayoutInstance, LayoutType, 0U));
            WindowBase root = layout != null ? layout.GetWindowByExportID(1) : null;
            if (root == null)
            {
                return;   // older package: no strip
            }
            mParent.AddChild(root);
            root.Visible = false;
            mWorn = root;
            BetterCASThemeText.Apply(root);
            BetterCASBorrow.ReplacePanel(root.GetChildByID(WornFrameOuterId, true));
            BetterCASBorrow.ReplacePanel(root.GetChildByID(WornActionsId, true));
            mWornScale = root.Area.Height > 0f ? root.Area.Height / WornLayoutHeight : 1f;
            mWornTilesParent = root.GetChildByID(WornFrameInnerId, true) ?? root;
            root.MouseWheel += OnWornWheel;

            mWornActions = root.GetChildByID(WornActionsId, true);
            if (mWornActions != null)
            {
                mWornActions.Visible = false;
            }
            mWornUp = root.GetChildByID(WornUpId, true) as Button;
            mWornDown = root.GetChildByID(WornDownId, true) as Button;
            foreach (Button arrow in new Button[] { mWornUp, mWornDown })
            {
                if (arrow != null)
                {
                    arrow.Visible = false;
                    arrow.Click += OnWornArrowClick;
                    arrow.MouseWheel += OnWornWheel;
                }
            }
            mWornRemove = root.GetChildByID(WornRemoveId, true) as Button;
            if (mWornRemove != null)
            {
                mWornRemove.TooltipText = BetterCASText.Get("BetterCAS/Worn:Remove", "Take off");
                mWornRemove.Click += OnWornRemoveClick;
            }
            mWornDesign = root.GetChildByID(WornDesignId, true) as Button;
            if (mWornDesign != null)
            {
                mWornDesign.TooltipText = BetterCASText.Get("Ui/Caption/CAS/Global:Design", "Create a Style");
                mWornDesign.Click += OnWornDesignClick;
            }

            // The two buttons side by side, in a frame one button high.
            if (mWornActions != null)
            {
                float s = mWornScale;
                float pad = WornActionPad * s;
                float button = WornActionButton * s;
                Rect area = mWornActions.Area;
                mWornActions.Area = new Rect(area.TopLeft.x, area.TopLeft.y,
                    area.TopLeft.x + 2f * pad + 2f * button + WornActionGap * s, area.TopLeft.y + 2f * pad + button);
                if (mWornRemove != null)
                {
                    mWornRemove.Position = new Vector2(pad, pad);
                }
                if (mWornDesign != null)
                {
                    mWornDesign.Position = new Vector2(pad + button + WornActionGap * s, pad);
                }
            }
        }

        private void Position()
        {
            // The panel is wider with 5 or 6 items per row.
            Vector2 offset = HostOffset();
            float x = BCScale.S(PanelRight + Gap + BetterCASClothingSize.ExtraDesign) + offset.x;
            float y = BCScale.S(Top) + offset.y;
            mRoot.Position = new Vector2(x, y);
            if (mWorn != null && !mWorn.Disposed)
            {
                // Under the Outfits window, same left edge (at its place in the dresser,
                // where that window is not shown).
                mWorn.Position = mDresser ? new Vector2(x, y) : new Vector2(x, y + mRoot.Area.Height + BCScale.S(Gap));
            }
        }

        // ================================================================ model events

        private void BindModel()
        {
            ICASModel model = Responder.Instance.CASModel;
            if (model == null || ReferenceEquals(model, mBoundModel))
            {
                return;
            }
            UnbindModel();
            model.OnSimOutfitIndexChanged += new SimOutfitIndexChanged(OnIndexChanged);
            model.OnSimOutfitRemoved += new SimOutfitRemoved(OnRemoved);
            model.OnSimOutfitCategoryChanged += new SimOutfitCategoryChanged(OnCategoryChanged);
            mBoundModel = model;
            BindLogic();
        }

        // Accessories put on or taken off (catalog, Quick Remove, Undo, ...).
        private void BindLogic()
        {
            CASLogic logic = null;
            try
            {
                logic = CASLogic.GetSingleton();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.BindLogic", bcError);
            }
            if (logic == null || ReferenceEquals(logic, mBoundLogic))
            {
                return;
            }
            UnbindLogic();
            logic.OnCASPartAdded += OnWornPartAdded;
            logic.OnCASPartRemoved += OnWornPartChanged;
            logic.OnPresetAppliedToPart += OnWornPresetApplied;
            mBoundLogic = logic;
        }

        private void UnbindLogic()
        {
            if (mBoundLogic == null)
            {
                return;
            }
            try
            {
                mBoundLogic.OnCASPartAdded -= OnWornPartAdded;
                mBoundLogic.OnCASPartRemoved -= OnWornPartChanged;
                mBoundLogic.OnPresetAppliedToPart -= OnWornPresetApplied;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.BindLogic", bcError);
            }
            mBoundLogic = null;
        }

        // Create-a-Sim is closing (CASClothingCategoryPatch.BetterStopBackgroundWork, called
        // by BetterCASMemory): the CAS model of this Create-a-Sim is let go, so the closed
        // Create-a-Sim (a new one is made each time) is not kept alive in the world until
        // the next one, with the colors remembered for the tiles. The windows are left to
        // Create(), which replaces them next time.
        internal static void ForgetSession()
        {
            sWornPresetIds.Clear();
            if (sInstance == null)
            {
                return;
            }
            try
            {
                sInstance.StopGuard();
                sInstance.UnbindModel();
                sInstance.UnbindLogic();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.ForgetSession", bcError);
            }
        }

        // Called from inside EA's own add / remove, which is not finished yet: nothing is
        // done here, the strip is refreshed once right after. Many quick clicks still give
        // a single refresh.
        // Another color: the tile shows that color's picture.
        private void OnWornPresetApplied(CASPart part, string preset)
        {
            OnWornPartChanged(part);
        }

        // An accessory put on: the strip scrolls to show it.
        private void OnWornPartAdded(CASPart part)
        {
            if (BodyTypeCategoryUtils.IsTypeAccessory(part.BodyType))
            {
                mWornReveal = part.Key;
            }
            OnWornPartChanged(part);
        }

        private void OnWornPartChanged(CASPart part)
        {
            if (!BodyTypeCategoryUtils.IsTypeAccessory(part.BodyType) || mWornRefreshQueued)
            {
                return;
            }
            mWornRefreshQueued = true;
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                mWornRefreshQueued = false;
                RefreshWorn();
            }));
        }

        private void UnbindModel()
        {
            if (mBoundModel == null)
            {
                return;
            }
            try
            {
                mBoundModel.OnSimOutfitIndexChanged -= new SimOutfitIndexChanged(OnIndexChanged);
                mBoundModel.OnSimOutfitRemoved -= new SimOutfitRemoved(OnRemoved);
                mBoundModel.OnSimOutfitCategoryChanged -= new SimOutfitCategoryChanged(OnCategoryChanged);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.UnbindModel", bcError);
            }
            mBoundModel = null;
        }

        private void OnIndexChanged(int index)
        {
            RefreshSoon();
        }

        private void OnRemoved()
        {
            RefreshSoon();
        }

        private void OnCategoryChanged(OutfitCategories category)
        {
            RefreshSoon();
        }

        // EA fires these while its own operation is still finishing: look again right
        // after, so the buttons always show the final state. A click and the events it
        // causes share that second look (one per frame, not one each).
        private bool mRefreshQueued;

        private void RefreshSoon()
        {
            Refresh();
            if (mRefreshQueued)
            {
                return;
            }
            mRefreshQueued = true;
            try
            {
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    mRefreshQueued = false;
                    Refresh();
                }));
            }
            catch (Exception bcError)
            {
                mRefreshQueued = false;
                BetterCASLog.Error("BetterCASOutfitSlots.RefreshSoon", bcError);
            }
        }

        // ================================================================ state

        private static int OutfitCount(ICASModel model)
        {
            System.Collections.ArrayList outfits = model.GetOutfits(model.OutfitCategory);
            return outfits != null ? outfits.Count : 0;
        }

        private void Refresh()
        {
            try
            {
                if (mRoot == null || mRoot.Disposed)
                {
                    return;
                }
                ICASModel model = Responder.Instance.CASModel;
                if (model == null)
                {
                    return;
                }
                if (!InItsMode() || model.Species != CASAgeGenderFlags.Human)
                {
                    mWanted = false;
                    mRoot.Visible = false;
                    return;
                }
                int count = OutfitCount(model);
                int current = model.OutfitIndex;
                for (int i = 0; i < MaxOutfits; i++)
                {
                    Button slot = mSlots[i];
                    if (slot == null)
                    {
                        continue;
                    }
                    bool exists = i < count;
                    slot.Enabled = exists;
                    slot.Selected = exists && i == current;
                }
                if (mAdd != null)
                {
                    mAdd.Enabled = count < MaxOutfits;
                }
                if (mRemove != null)
                {
                    mRemove.Enabled = count > 1;
                }
                ShowDebugInfo(model, count, current);
                RefreshWorn();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.Refresh", bcError);
                // A cosmetic refresh: never break the CAS for it.
            }
        }

        // Developer timing build only: the title's tooltip lists, for each outfit of the
        // category, the short id of the saved outfit and a short sum of its parts, so a
        // lost or duplicated outfit can be seen right in the CAS.
        private void ShowDebugInfo(ICASModel model, int count, int current)
        {
            if (!BetterCASTiming.Enabled || mRoot == null)
            {
                return;
            }
            Text title = mRoot.GetChildByID(TitleId, true) as Text;
            if (title == null)
            {
                return;
            }
            string text = "cat " + model.OutfitCategory + ", on screen " + (current + 1);
            System.Collections.ArrayList outfits = model.GetOutfits(model.OutfitCategory);
            for (int i = 0; outfits != null && i < outfits.Count; i++)
            {
                SimOutfit outfit = outfits[i] as SimOutfit;
                if (outfit == null)
                {
                    text += "\n" + (i + 1) + ": null";
                    continue;
                }
                ulong sum = 0UL;
                CASPart[] parts = outfit.Parts;
                int length = parts != null ? parts.Length : 0;
                for (int p = 0; p < length; p++)
                {
                    sum += parts[p].Key.InstanceId & 0xFFFFFFUL;
                }
                text += "\n" + (i + 1) + ": id " + (outfit.Key.InstanceId & 0xFFFFFFUL).ToString("x6")
                    + ", " + length + " parts, sum " + (sum & 0xFFFFFFUL).ToString("x6");
            }
            title.TooltipText = text;
        }

        // ================================================================ worn accessories

        private static BodyTypes[] sAccessoryTypes;

        private static BodyTypes[] AccessoryTypes()
        {
            if (sAccessoryTypes == null)
            {
                List<BodyTypes> types = new List<BodyTypes>();
                foreach (BodyTypes type in Enum.GetValues(typeof(BodyTypes)))
                {
                    if (BodyTypeCategoryUtils.IsTypeAccessory(type) && !types.Contains(type))
                    {
                        types.Add(type);
                    }
                }
                sAccessoryTypes = types.ToArray();
            }
            return sAccessoryTypes;
        }

        private static void CollectWornAccessories(ICASModel model, List<CASPart> into)
        {
            into.Clear();
            foreach (BodyTypes type in AccessoryTypes())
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

        // Shows the strip (with the Outfits window, while accessories are worn), one tile
        // per accessory; the tiles are kept and reused, only their picture changes.
        private void RefreshWorn()
        {
            try
            {
                if (mWorn == null || mWorn.Disposed)
                {
                    return;
                }
                ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
                // In the dresser the Outfits window is never shown: the strip follows the
                // clothing panel itself (and steps aside for the filter list, same place).
                bool panel = mDresser ? HostShown() && !FilterOpen()
                    : mRoot != null && !mRoot.Disposed && mRoot.Visible;
                bool shown = mWanted && panel && model != null
                    && !BetterCASOutfitCopy.AccessoriesListOpen;
                if (shown)
                {
                    CollectWornAccessories(model, mWornParts);
                }
                if (!shown || mWornParts.Count == 0)
                {
                    mWorn.Visible = false;
                    mWornSelected = ResourceKey.kInvalidResourceKey;
                    ShowWornButtons(-1);
                    return;
                }
                if (IndexOf(mWornParts, mWornSelected) < 0)
                {
                    mWornSelected = ResourceKey.kInvalidResourceKey;
                }

                // As many tiles as the room under the Outfits window allows, 6 at most;
                // the others scroll (mouse wheel, or the arrows then shown above and under
                // the tiles, which take some of the room).
                float s = mWornScale;
                // Both in the frame of the window the strip is in: its top already holds
                // the place of the clothing panel there (HostOffset), the panel's bottom is
                // given in the panel's own pixels.
                float top = mWorn.Position.y;
                float bottom = BCScale.S(WornPanelBottom + BetterCASClothingSize.ExtraHeightDesign) + HostOffset().y;
                int fit = WornTilesFitting(bottom - top, 0f);
                bool scrolls = mWornParts.Count > fit && mWornUp != null && mWornDown != null;
                if (scrolls)
                {
                    fit = WornTilesFitting(bottom - top, WornArrowBand);
                }
                mWornBand = scrolls ? WornArrowBand : 0f;
                mWornShown = Math.Min(fit, mWornParts.Count);
                // An accessory just put on is scrolled into view.
                int reveal = IndexOf(mWornParts, mWornReveal);
                mWornReveal = ResourceKey.kInvalidResourceKey;
                if (reveal >= 0)
                {
                    if (reveal < mWornFirst)
                    {
                        mWornFirst = reveal;
                    }
                    else if (reveal >= mWornFirst + mWornShown)
                    {
                        mWornFirst = reveal - mWornShown + 1;
                    }
                }
                mWornFirst = Math.Max(0, Math.Min(mWornFirst, mWornParts.Count - mWornShown));

                while (mWornTiles.Count < mWornShown)
                {
                    Button tile = CreateWornTile();
                    if (tile == null)
                    {
                        break;
                    }
                    mWornTiles.Add(tile);
                }
                mWornShown = Math.Min(mWornShown, mWornTiles.Count);
                if (mWornShown == 0)
                {
                    mWorn.Visible = false;
                    return;
                }

                for (int i = 0; i < mWornTiles.Count; i++)
                {
                    Button tile = mWornTiles[i];
                    if (i >= mWornShown)
                    {
                        tile.Visible = false;
                        continue;
                    }
                    CASPart part = mWornParts[mWornFirst + i];
                    tile.Position = new Vector2(WornTileLeft * s, (WornTileTop + mWornBand + WornTilePitch * i) * s);
                    SetWornThumbnail(tile, part);
                    tile.Selected = part.Key == mWornSelected;
                    tile.Visible = true;
                }

                // As high as the tiles shown (and the arrows' bands).
                float height = (WornTileTop + mWornBand + WornTilePitch * mWornShown + WornBottomMargin + mWornBand) * s;
                SetHeight(mWorn, height);
                foreach (uint id in new uint[] { WornFrameOuterId, WornFrameInnerId })
                {
                    SetHeight(mWorn.GetChildByID(id, true), height);
                }
                ShowWornArrows(scrolls, height);

                int selected = IndexOf(mWornParts, mWornSelected) - mWornFirst;
                ShowWornButtons(selected >= 0 && selected < mWornShown ? selected : -1);
                mWorn.Visible = true;
                StartGuard();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.RefreshWorn", bcError);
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

        private Button CreateWornTile()
        {
            Layout layout = UIManager.LoadLayout(new ResourceKey(WornTileLayoutInstance, LayoutType, 0U));
            Button tile = layout != null ? layout.GetWindowByExportID(1) as Button : null;
            if (tile == null)
            {
                return null;
            }
            mWornTilesParent.AddChild(tile);
            float side = WornTileSize * mWornScale;
            Rect area = tile.Area;
            tile.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.TopLeft.x + side, area.TopLeft.y + side);
            tile.Click += OnWornTileClick;
            tile.MouseWheel += OnWornWheel;
            return tile;
        }

        // The catalog's own picture of the accessory, in the color worn: the same key
        // the catalog cell asks for (custom content often has its own picture for each
        // of its presets; the "default" picture is then a plain render by the game).
        internal static void SetWornThumbnail(Button tile, CASPart part)
        {
            Window picture = tile.GetChildByID(WornThumbnailId, true) as Window;
            ImageDrawable drawable = picture != null ? picture.Drawable as ImageDrawable : null;
            if (drawable == null)
            {
                return;
            }
            UIImage image = null;
            try
            {
                image = UIManager.GetCASThumbnailImage(new ThumbnailKey(part.Key, WornPresetId(part),
                    (uint)part.BodyType, (uint)part.AgeGenderSpecies, (ThumbnailSize)2));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.SetWornThumbnail", bcError);
            }
            foreach (ThumbnailSize size in new ThumbnailSize[] { ThumbnailSize.Large, ThumbnailSize.Medium, ThumbnailSize.Small })
            {
                if (image != null)
                {
                    break;
                }
                try
                {
                    image = UIManager.GetCASThumbnailImage(new ThumbnailKey(part.Key, size, (uint)part.BodyType, (uint)part.AgeGenderSpecies));
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASOutfitSlots.SetWornThumbnail", bcError);
                }
            }
            drawable.Image = image;
            picture.Invalidate();
        }

        private const uint PresetXmlType = 53690476U;   // the default preset's XML resource

        // Last answer per accessory (its design string, the preset id): a refresh with
        // the same colors costs nothing.
        private static readonly Dictionary<ResourceKey, KeyValuePair<string, int>> sWornPresetIds =
            new Dictionary<ResourceKey, KeyValuePair<string, int>>();

        // The preset the accessory wears (its catalog id; -1: EA's default preset). Colors
        // made in Create-a-Style match no preset: the first preset's picture then.
        private static int WornPresetId(CASPart part)
        {
            string design = null;
            try
            {
                design = Responder.Instance.CASModel.GetDesignPreset(part);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.WornPresetId", bcError);
            }
            KeyValuePair<string, int> known;
            if (design != null && sWornPresetIds.TryGetValue(part.Key, out known) && known.Key == design)
            {
                return known.Value;
            }

            int id = -1;
            try
            {
                uint count = CASUtils.PartDataNumPresets(part.Key);
                bool found = false;
                if (!string.IsNullOrEmpty(design))
                {
                    string defaultXml = Simulator.LoadXMLString(new ResourceKey(part.Key.InstanceId, PresetXmlType, part.Key.GroupId));
                    if (!string.IsNullOrEmpty(defaultXml) && CASUtils.DesignPresetCompare(design, defaultXml))
                    {
                        found = true;   // EA's default preset: -1
                    }
                    for (uint i = 0U; !found && i < count; i++)
                    {
                        string preset = CASUtils.PartDataGetPreset(part.Key, i);
                        if (!string.IsNullOrEmpty(preset) && CASUtils.DesignPresetCompare(design, preset))
                        {
                            id = (int)CASUtils.PartDataGetPresetId(part.Key, i);
                            found = true;
                        }
                    }
                }
                if (!found && count > 0U)
                {
                    id = (int)CASUtils.PartDataGetPresetId(part.Key, 0U);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.WornPresetId", bcError);
                id = -1;
            }
            if (design != null)
            {
                if (sWornPresetIds.Count > 200)
                {
                    sWornPresetIds.Clear();
                }
                sWornPresetIds[part.Key] = new KeyValuePair<string, int>(design, id);
            }
            return id;
        }

        // The frame of the two buttons, on the right of the selected tile (index among
        // the tiles shown) and centered on it, or hidden (-1).
        // Tiles that fit in that height (with the arrows' bands, if any): 1 to WornMaxTiles.
        private int WornTilesFitting(float room, float band)
        {
            float s = mWornScale;
            int fit = (int)Math.Floor((room - (WornTileTop + WornBottomMargin + 2f * band) * s) / (WornTilePitch * s));
            return Math.Max(1, Math.Min(WornMaxTiles, fit));
        }

        // The arrows, centered in their bands; each one only when the strip can scroll its way.
        private void ShowWornArrows(bool scrolls, float height)
        {
            float s = mWornScale;
            float left = (WornStripWidth - WornArrowWidth) / 2f * s;
            if (mWornUp != null)
            {
                mWornUp.Visible = scrolls && mWornFirst > 0;
                mWornUp.Position = new Vector2(left, WornArrowEdge * s);
            }
            if (mWornDown != null)
            {
                mWornDown.Visible = scrolls && mWornFirst + mWornShown < mWornParts.Count;
                mWornDown.Position = new Vector2(left, height - (WornArrowEdge + WornArrowHeight) * s);
            }
        }

        private void OnWornArrowClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                // == compares the windows themselves (the game can hand the same window
                // over as another C# object).
                ScrollWorn(sender == mWornUp ? -1 : 1);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.OnWornArrowClick", bcError);
            }
        }

        // Moves the strip by one accessory (when it can).
        private void ScrollWorn(int step)
        {
            int first = Math.Max(0, Math.Min(mWornFirst + step, mWornParts.Count - mWornShown));
            if (first != mWornFirst)
            {
                mWornFirst = first;
                RefreshWorn();
            }
        }

        private void ShowWornButtons(int shownIndex)
        {
            if (mWornActions == null)
            {
                return;
            }
            bool show = shownIndex >= 0;
            mWornActions.Visible = show;
            if (!show)
            {
                return;
            }
            float middle = (WornTileTop + mWornBand + WornTilePitch * shownIndex + WornActionsCenter) * mWornScale;
            mWornActions.Position = new Vector2(WornActionsLeft * mWornScale, middle - mWornActions.Area.Height / 2f);
            mWornActions.MoveToFront();
            if (mWornDesign != null)
            {
                CASPart part;
                mWornDesign.Enabled = TryGetSelectedWorn(out part) && CanDesign(part);
            }
        }

        // The accessories copy list opened or closed.
        internal static void CopyListChanged()
        {
            if (sInstance != null)
            {
                sInstance.RefreshWorn();
            }
        }

        private bool TryGetSelectedWorn(out CASPart part)
        {
            int index = IndexOf(mWornParts, mWornSelected);
            part = index >= 0 ? mWornParts[index] : default(CASPart);
            return index >= 0;
        }

        private static bool CanDesign(CASPart part)
        {
            try
            {
                return CompositorUtil.GetNumPatternsInPart(CompositorUtil.GetPatternsFromCASPart(part)) > 0;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.CanDesign", bcError);
                return false;
            }
        }

        private void OnWornTileClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            try
            {
                int shownIndex = mWornTiles.IndexOf(sender as Button);
                if (shownIndex >= 0 && shownIndex < mWornShown)
                {
                    ResourceKey key = mWornParts[mWornFirst + shownIndex].Key;
                    // A second click on the selected tile unselects it.
                    mWornSelected = key == mWornSelected ? ResourceKey.kInvalidResourceKey : key;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.OnWornTileClick", bcError);
            }
            RefreshWorn();   // a clicked toggle flips itself: put every tile back in line
        }

        private void OnWornRemoveClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            try
            {
                CASPart part;
                ICASModel model = Responder.Instance.CASModel;
                if (model == null || !TryGetSelectedWorn(out part))
                {
                    return;
                }
                mWornSelected = ResourceKey.kInvalidResourceKey;
                CASLogicMultiAccessoryPatch.BeforeRemoval(part.BodyType);
                model.RequestRemoveCASPart(part);
                Audio.StartSound("ui_tertiary_button");
                AccessoryArrowRefresh.Request("worn strip");
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.OnWornRemoveClick", bcError);
            }
            RefreshWorn();   // the strip follows when EA has really taken it off
        }

        private void OnWornDesignClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            try
            {
                CASPart part;
                CASCompositorController compositor = CASCompositorController.Instance;
                if (compositor == null || !TryGetSelectedWorn(out part) || !CanDesign(part))
                {
                    return;
                }
                CASClothingCategoryMultiAccessoryPatch.RememberChosenAccessory(part);
                // EA's Design button does exactly this.
                compositor.SetTargetObject((object)part);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.OnWornDesignClick", bcError);
            }
        }

        private void OnWornWheel(WindowBase sender, UIMouseEventArgs args)
        {
            try
            {
                if (mWornParts.Count <= mWornShown || args == null)
                {
                    return;
                }
                ScrollWorn(args.MouseWheelDelta > 0 ? -1 : 1);
                args.Handled = true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.OnWornWheel", bcError);
            }
        }

        // ================================================================ clicks

        private void OnSlotClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                for (int i = 0; i < MaxOutfits; i++)
                {
                    if (sender == mSlots[i])   // the same window, whatever C# object the game hands over
                    {
                        if (i < OutfitCount(model) && i != model.OutfitIndex)
                        {
                            model.OutfitIndex = i;
                        }
                        break;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.OnSlotClick", bcError);
            }
            RefreshSoon();   // a clicked toggle flips itself: put it back in line with the model
        }

        private void OnAddClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                if (OutfitCount(model) >= MaxOutfits)
                {
                    Audio.StartSound("ui_error");
                    return;
                }
                model.RequestAddSelectOutfit(model.OutfitCategory);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.OnAddClick", bcError);
            }
            RefreshSoon();
        }

        private void OnRemoveClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                int count = OutfitCount(model);
                if (count <= 1 || mRemoving)
                {
                    Audio.StartSound("ui_error");
                    return;
                }
                mRemoving = true;
                OutfitCategories category = model.OutfitCategory;
                int index = model.OutfitIndex;
                // Put the neighbour on screen first (the previous outfit, or the second one when
                // deleting the first), then delete the outfit: EA's request renumbers the outfit
                // on screen when an earlier one goes (see RemoveWhenSelected), so what is on
                // screen and the selected outfit always match.
                int neighbour = index > 0 ? index - 1 : 1;
                model.OutfitIndex = neighbour;
                RemoveWhenSelected(category, index, neighbour, 0);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitSlots.OnRemoveClick", bcError);
                mRemoving = false;
            }
            RefreshSoon();
        }

        // EA runs the "select outfit" request through its operation stack: delete only
        // once the neighbour really is the selected outfit (a few frames at most).
        private void RemoveWhenSelected(OutfitCategories category, int index, int neighbour, int attempt)
        {
            ICASModel model = Responder.Instance.CASModel;
            if (model == null || model.OutfitCategory != category)
            {
                mRemoving = false;
                return;
            }
            if (model.OutfitIndex == neighbour)
            {
                mRemoving = false;
                // EA's own undoable request, as the dresser's delete button sends it: the game
                // shifts the outfit on screen when an earlier one goes, and Undo puts the
                // deleted outfit back. (A direct removal left Undo with an index that no
                // longer existed: it put on a copy of another outfit, found in an audit.)
                model.RequestRemoveOutfit(category, index, true);
                RefreshSoon();
                return;
            }
            if (attempt >= 20)
            {
                mRemoving = false;
                return;   // the selection never happened: delete nothing
            }
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                try
                {
                    RemoveWhenSelected(category, index, neighbour, attempt + 1);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASOutfitSlots.RemoveWhenSelected", bcError);
                    mRemoving = false;
                }
            }));
        }
    }
}
