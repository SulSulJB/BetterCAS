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
     * Copy to other outfits: accessories (Accessories catalog), hairstyle
     * (Hair panel) and makeup (Makeup panel).
     *
     * A small button in the bottom icon bar opens a little list (not a popup),
 * outside the panel on its right: the outfit categories
     * (Everyday, Formal, Sleepwear, Athletic, Swimwear, Outerwear) as toggles,
     * and Apply. Apply copies what is worn right now (with its colors) to
     * every outfit of the checked categories:
     *   - accessories: the accessories of those outfits are REPLACED;
     *   - hair: the hairstyle (or hat) of those outfits is replaced;
     *   - makeup: the eyeshadow, eyeliner, blush and lipstick of those outfits
     *     are replaced.
     * The outfit being edited is never touched, and the Sim on screen does not
     * change. An outfit category the player has not opened yet (a new Sim has no outfit
     * there) can be checked too: its outfit is made first, as the game would.
     *
     * The copy works like EA's own "apply to all outfits" code
     * (SimDescriptionCore.ApplyBodyTypeToAllOutfits): each target outfit is
     * rebuilt in a separate SimBuilder and swapped in place.
     *
     * Hair and makeup: EA's padlock already puts the hairstyle / makeup on every
     * outfit. While it is locked, the list only asks to unlock it (the padlock would
     * win anyway); a copy of the padlock in the list (its bottom left) opens and closes
     * the game's own. Apply closes the list once the copy is done.
     *
     * Accessories and makeup: what is copied can be chosen. Over the outfit categories, a
     * row of tiles shows what the Sim wears (the tiles and pictures of the "worn" strips),
     * all lit when the list opens; a click puts one out (faded: not copied) or back. With
     * every tile lit, the copy is as before: the accessories / makeup of the outfits are
     * replaced. With some put out, only the lit ones are copied: in each outfit, what it
     * wears of the same kinds (the same body types) is replaced, the rest is left as it is.
     * The list grows by the rows of tiles (5 a row, 3 rows at most: past that, the others
     * are always copied). Hair: one hairstyle, no row.
     *
     * The window comes from the BetterCASOutfitCopy LAYO in the package.
     */
    internal sealed class BetterCASOutfitCopy
    {
        // ================================================================ entry points

        private static BetterCASOutfitCopy sAccessories;
        private static BetterCASOutfitCopy sHair;
        private static BetterCASOutfitCopy sMakeup;

        // Called by the clothing catalog each time it is rebuilt.
        public static void AttachAccessories(CASClothingCategory controller)
        {
            if (sAccessories == null)
            {
                sAccessories = new BetterCASOutfitCopy(false, false);
            }
            bool show = controller != null
                && CASClothingCategory.CurrentTypeCategory == CASClothingCategory.Category.Accessories;
            sAccessories.Attach(controller, show);
        }

        // Called by the Hair panel each time its catalog is rebuilt.
        public static void AttachHair(CASHair controller)
        {
            if (sHair == null)
            {
                sHair = new BetterCASOutfitCopy(true, false);
            }
            sHair.Attach(controller, controller != null);
        }

        // Called by the Makeup panel each time its geometry is applied. The Costume tab
        // has no icon bar under its catalog: the button goes on the pager's row there.
        public static void AttachMakeup(CASMakeup controller, bool show, bool costume)
        {
            if (sMakeup == null)
            {
                sMakeup = new BetterCASOutfitCopy(false, true);
            }
            sMakeup.mCostume = costume;
            sMakeup.Attach(controller, controller != null && show);
        }

        // ================================================================ layout

        private const ulong LayoutInstance = 0x54a8dc475b63ab24UL;   // fnv64("BetterCASOutfitCopy")
        private const uint LayoutType = 0x025C95B6U;

        private const uint OpenerId = 0x0BCA2401U;
        private const uint HairOpenerId = 0x0BCA2417U;   // same button with a hair icon
        private const uint MakeupOpenerId = 0x0BCA2418U; // same button with a makeup icon
        private const uint PanelId = 0x0BCA2402U;
        private const uint TitleId = 0x0BCA2403U;
        private const uint ApplyId = 0x0BCA2404U;
        private const uint LockId = 0x0BCA2419U;          // the copy of EA's padlock (hair, makeup)
        private const uint MakeupPadlockId = 0x0CD0E9E0U; // EA's padlocks (CASMakeup, CASHair Init)
        private const uint HairPadlockId = 0x00010005U;

        // Same order as the toggles in the LAYO.
        private static readonly uint[] ToggleIds = new uint[]
        {
            0x0BCA2411U, 0x0BCA2412U, 0x0BCA2413U, 0x0BCA2414U, 0x0BCA2415U, 0x0BCA2416U
        };
        private static readonly OutfitCategories[] ToggleCategories = new OutfitCategories[]
        {
            OutfitCategories.Everyday,
            OutfitCategories.Formalwear,
            OutfitCategories.Sleepwear,
            OutfitCategories.Athletic,
            OutfitCategories.Swimwear,
            OutfitCategories.Outerwear
        };



        // ================================================================ instance

        private readonly bool mHair;
        private readonly bool mMakeup;
        private bool mCostume;   // Makeup panel on its Costume tab

        private string KindName { get { return mHair ? "Hair" : mMakeup ? "Makeup" : "Accessories"; } }
        private WindowBase mHost;
        private WindowBase mRoot;
        private Button mOpener;
        private WindowBase mPanel;
        private Text mTitle;
        private Button mLock;

        // What is copied (accessories, makeup): the row of tiles over the categories.
        private const uint InnerId = 0x0BCA2405U;                    // the panel's content
        private const ulong WhatTileLayout = 0x6afca61ab101419aUL;   // fnv64("BetterCASWornAccessoryTile")
        private const float DesignWidth = 302f;                      // the panel in the layout
        // The tile's art is 72 wide, its visible frame 6 to 56 of it (as in the worn strips):
        // placed by its frame, given its whole size (smaller, its picture shrank to nothing,
        // seen in game).
        private const float WhatTileSize = 72f;
        private const float WhatFrameInset = 6f;
        private const float WhatFrameSize = 50f;
        private const float WhatTop = 32f;           // the frame's top
        private const float WhatPitch = 56f;
        private const float WhatGap = 4f;
        private const int WhatPerRow = 5;
        private const int WhatRowsMost = 3;
        private WindowBase mInner;
        private float mCopyScale = 1f;
        private bool mBaseKnown;
        private Rect mBasePanel;
        private Rect mBaseInner;
        private readonly List<WindowBase> mBelowWindows = new List<WindowBase>();
        private readonly List<Rect> mBelowBase = new List<Rect>();
        private float mWhatDy;
        private readonly List<Button> mWhatTiles = new List<Button>();
        private readonly List<CASPart> mWhatParts = new List<CASPart>();
        private readonly List<bool> mWhatOn = new List<bool>();
        private readonly Button[] mToggles = new Button[6];
        private string mNote = "";        // developer status: package problems

        private BetterCASOutfitCopy(bool hair, bool makeup)
        {
            mHair = hair;
            mMakeup = makeup;
        }

        private string Key(string name)
        {
            return "BetterCAS/Caption/OutfitCopy:" + name + KindName;
        }

        private void Attach(Window controller, bool show)
        {
            try
            {
                show = show && Responder.Instance.CASModel.Species == CASAgeGenderFlags.Human;
                if (!show)
                {
                    HideAll();
                    return;
                }
                if (!ReferenceEquals(mHost, controller) || mRoot == null || mRoot.Disposed)
                {
                    Create(controller);
                }
                if (mRoot == null)
                {
                    Status("layout BetterCASOutfitCopy not found (package?)");
                    return;
                }
                Position(controller);
                mRoot.Visible = true;
                mRoot.MoveToFront();   // above panels EA or BetterCAS brought to the front
                Status("shown at " + mRoot.Position.x + ", " + mRoot.Position.y
                    + " in " + controller.Area.Width + " x " + controller.Area.Height
                    + (mOpener == null ? ", NO OPENER BUTTON IN THE PACKAGE" : "") + mNote);
            }
            catch (Exception e)
            {
                // A missing or older package: no button, nothing else changes.
                Status("error: " + e.GetType().Name + " " + e.Message);
                HideAll();
            }
        }

        // Developer timing build only: why the button is (not) there, in the
        // page-number tooltip.
        private void Status(string text)
        {
            BetterCASTiming.SetLine(mHair ? "hair copy button" : mMakeup ? "makeup copy button" : "accessory copy button", text);
        }

        private void HideAll()
        {
            ClosePanel();
            if (mRoot != null && !mRoot.Disposed)
            {
                mRoot.Visible = false;
            }
        }

        private void Create(Window controller)
        {
            mRoot = null;
            mHost = controller;

            Layout layout = UIManager.LoadLayout(new ResourceKey(LayoutInstance, LayoutType, 0U));
            WindowBase root = layout != null ? layout.GetWindowByExportID(1) : null;
            if (root == null)
            {
                return;
            }
            controller.AddChild(root);   // last child: drawn on top

            mRoot = root;
            BetterCASThemeText.Apply(root);
            // Three round buttons in the layout: the Everyday icon (accessories), the
            // hair icon (hair) and the makeup icon (makeup). Only the one this instance
            // uses stays visible.
            uint wanted = mHair ? HairOpenerId : mMakeup ? MakeupOpenerId : OpenerId;
            foreach (uint id in new uint[] { OpenerId, HairOpenerId, MakeupOpenerId })
            {
                Button candidate = root.GetChildByID(id, true) as Button;
                if (candidate == null)
                {
                    continue;
                }
                if (id == wanted)
                {
                    mOpener = candidate;
                }
                else
                {
                    candidate.Visible = false;
                }
            }
            mNote = "";
            if (mOpener == null && mMakeup)
            {
                // An older BetterCAS.package has no makeup button: borrow the hair one so
                // the feature still shows (the package should be updated).
                Button borrowed = root.GetChildByID(HairOpenerId, true) as Button;
                if (borrowed != null)
                {
                    borrowed.Visible = true;
                    mOpener = borrowed;
                    mNote = ", old package: hair icon used";
                }
            }
            mPanel = root.GetChildByID(PanelId, true);
            Rect panelArea = mPanel != null ? mPanel.Area : new Rect(0f, 0f, 0f, 0f);
            // The panel: the frame of the game's dialog, in the theme's style (BetterCASBorrow.cs).
            WindowBase frame = BetterCASBorrow.ReplacePanel(mPanel);
            if (frame != null)
            {
                mPanel = frame;
            }
            mTitle = root.GetChildByID(TitleId, true) as Text;
            if (mTitle != null && frame != null)
            {
                mTitle.TextColor = BetterCASBorrow.TextColor();   // the theme's text colour, with its frame
            }
            for (int i = 0; i < ToggleIds.Length; i++)
            {
                mToggles[i] = root.GetChildByID(ToggleIds[i], true) as Button;
            }

            if (mOpener != null)
            {
                mOpener.TooltipText = BetterCASText.Get(
                    "BetterCAS/Tooltip/OutfitCopy:Open" + KindName,
                    mHair ? "Copy this hairstyle to other outfits"
                        : mMakeup ? "Copy this makeup to other outfits" : "Copy these accessories to other outfits");
                mOpener.Click += OnOpenerClick;
            }
            Button apply = root.GetChildByID(ApplyId, true) as Button;
            Rect place = apply != null ? apply.Area : new Rect(0f, 0f, 0f, 0f);
            if (apply != null)
            {
                // The Apply button: the button of the game's dialog, in the theme's style.
                WindowBase into = apply.Parent;
                Button borrowedApply = into != null ? BetterCASBorrow.Button(into, place) : null;
                if (borrowedApply != null)
                {
                    borrowedApply.Caption = apply.Caption;
                    borrowedApply.TooltipText = apply.TooltipText;
                    apply.Visible = false;
                    apply = borrowedApply;
                }
                apply.Click += OnApplyClick;
            }
            // Hair and makeup: the game's padlock, in the list too (it must be open to choose).
            mLock = root.GetChildByID(LockId, true) as Button;
            if (mLock != null)
            {
                mLock.Visible = mHair || mMakeup;
                mLock.Click += OnLockClick;
                // In the theme's text colour, as the other icons Better CAS adds: the game's
                // padlock is drawn for its own panel (an interface theme drew it white, on the
                // white list it could not be seen; seen in game).
                Color ink = BetterCASBorrow.TextColor();
                if (ink.ARGB != 0U)
                {
                    mLock.ShadeColor = new Color(ink.ARGB | 0xFF000000U);
                }
            }

            // Accessories and makeup: the windows under the row of what is copied, and
            // their places without it.
            mWhatTiles.Clear();
            mWhatParts.Clear();
            mWhatOn.Clear();
            mBelowWindows.Clear();
            mBelowBase.Clear();
            mWhatDy = 0f;
            mBaseKnown = false;
            mInner = !mHair ? root.GetChildByID(InnerId, true) : null;
            if (mInner != null && mPanel != null)
            {
                mCopyScale = mInner.Area.Width > 0f ? mInner.Area.Width / DesignWidth : 1f;
                mBasePanel = panelArea;
                mBaseInner = mInner.Area;
                mBaseKnown = true;
                foreach (Button toggle in mToggles)
                {
                    if (toggle != null)
                    {
                        mBelowWindows.Add(toggle);
                        mBelowBase.Add(toggle.Area);
                    }
                }
                if (apply != null)
                {
                    mBelowWindows.Add(apply);
                    mBelowBase.Add(place);   // ordinary values (a borrowed button reads back in its own)
                }
                if (mLock != null)
                {
                    mBelowWindows.Add(mLock);
                    mBelowBase.Add(mLock.Area);
                }
            }
            ClosePanel();
        }

        // ================================================================ what is copied

        // The worn accessories / makeup, all lit, in rows over the categories; the list
        // grows by those rows.
        private void ShowWhat(bool locked)
        {
            if (mHair || !mBaseKnown || mInner == null || mInner.Disposed)
            {
                return;
            }
            mWhatParts.Clear();
            mWhatOn.Clear();
            foreach (WornPart item in WornNow(mMakeup ? BodyTypesFor.Makeup : BodyTypesFor.Accessories))
            {
                mWhatParts.Add(item.Part);
                mWhatOn.Add(true);
            }
            int shown = Math.Min(mWhatParts.Count, WhatPerRow * WhatRowsMost);
            while (mWhatTiles.Count < shown)
            {
                Layout layout = UIManager.LoadLayout(new ResourceKey(WhatTileLayout, LayoutType, 0U));
                Button tile = layout != null ? layout.GetWindowByExportID(1) as Button : null;
                if (tile == null)
                {
                    shown = mWhatTiles.Count;   // an older package: no row
                    break;
                }
                mInner.AddChild(tile);
                tile.Click += OnWhatClick;
                mWhatTiles.Add(tile);
            }

            float s = mCopyScale;
            int rows = shown == 0 ? 0 : (shown + WhatPerRow - 1) / WhatPerRow;
            int perRow = Math.Min(shown, WhatPerRow);
            float rowWidth = perRow > 0 ? (perRow - 1) * WhatPitch + WhatFrameSize : 0f;
            float firstLeft = (DesignWidth - rowWidth) / 2f;   // the row centred
            float dy = rows == 0 ? 0f : (rows * WhatPitch + WhatGap) * s;
            if (Math.Abs(dy - mWhatDy) > 0.5f)
            {
                mWhatDy = dy;
                BetterCASBorrow.Put(mPanel, Lower(mBasePanel, 0f, dy));
                BetterCASBorrow.Put(mInner, Lower(mBaseInner, 0f, dy));
                for (int i = 0; i < mBelowWindows.Count; i++)
                {
                    BetterCASBorrow.Put(mBelowWindows[i], Lower(mBelowBase[i], dy, dy));
                }
            }

            string hint = BetterCASText.Get("BetterCAS/Tooltip/OutfitCopy:Choose", "Click: copy it, or not.");
            for (int i = 0; i < mWhatTiles.Count; i++)
            {
                Button tile = mWhatTiles[i];
                if (i >= shown)
                {
                    tile.Visible = false;
                    continue;
                }
                float x = (firstLeft - WhatFrameInset + (i % WhatPerRow) * WhatPitch) * s;
                float y = (WhatTop - WhatFrameInset + (i / WhatPerRow) * WhatPitch) * s;
                tile.Area = new Rect(x, y, x + WhatTileSize * s, y + WhatTileSize * s);
                CASPart part = mWhatParts[i];
                if (mMakeup)
                {
                    BetterCASMakeupWorn.SetPicture(tile, part);
                }
                else
                {
                    BetterCASOutfitSlots.SetWornThumbnail(tile, part);
                }
                // Only what a click does: the part's name is often a number (custom content).
                tile.TooltipText = hint;
                tile.Enabled = !locked;
                Look(tile, true);
                tile.Visible = true;
            }
        }

        private static Rect Lower(Rect area, float top, float bottom)
        {
            return new Rect(area.TopLeft.x, area.TopLeft.y + top, area.BottomRight.x, area.BottomRight.y + bottom);
        }

        // Lit: copied; faded: not.
        private static void Look(Button tile, bool on)
        {
            if (tile.Selected != on)
            {
                tile.Selected = on;
            }
            tile.ShadeColor = new Color(on ? 0xFFFFFFFFU : 0x66FFFFFFU);
        }

        private void OnWhatClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            try
            {
                int i = mWhatTiles.IndexOf(sender as Button);
                if (i < 0 || i >= mWhatOn.Count)
                {
                    return;
                }
                mWhatOn[i] = !mWhatOn[i];
                Look(mWhatTiles[i], mWhatOn[i]);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitCopy.OnWhatClick", bcError);
            }
        }

        // The worn things chosen (null: all of them, as before the choice existed).
        private Dictionary<ResourceKey, bool> Chosen()
        {
            if (mHair || mWhatParts.Count == 0)
            {
                return null;
            }
            Dictionary<ResourceKey, bool> chosen = new Dictionary<ResourceKey, bool>();
            bool all = true;
            for (int i = 0; i < mWhatParts.Count; i++)
            {
                // Past the tiles shown: always copied.
                bool on = i >= mWhatTiles.Count || mWhatOn[i];
                if (on)
                {
                    chosen[mWhatParts[i].Key] = true;
                }
                else
                {
                    all = false;
                }
            }
            return all ? null : chosen;
        }

        /*
         * The button sits in the small icon bar at the bottom of the panel, on
         * its right side (Accessories: left of EA's Design button; Hair: right
         * end of the bar, clear of EA's 2 to 4 centered icons). The list opens
         * outside the panel, on its right, level with the button.
         * Positions in layout pixels, relative to EA's window (which is wider
         * than the white panel it draws).
         */
        private const float ButtonSize = 30f;
        private const float Gap = 6f;
        private const float ClothingButtonCenterX = 326f;
        private const float ClothingButtonCenterY = 680f;
        private const float ClothingPanelRight = 441f;
        private const float HairButtonCenterX = 429f;
        private const float HairButtonCenterY = 550f;
        private const float HairPanelRight = 488f;   // was 499: now as close to the panel as in Clothing
        // The Makeup panel has the same footprint as Hair; its icon bar is placed at the
        // same height as Hair's (see CASMakeup), so the button lines up with it.
        private const float MakeupButtonCenterY = 549f;
        // Costume tab: on the pager's row (its pager is at 584..616 in the costume window,
        // which starts at 92), same x as on the other makeup tabs.
        private const float CostumeButtonCenterY = 692f;

        private void Position(Window controller)
        {
            float size = BCScale.S(ButtonSize);
            bool hairLike = mHair || mMakeup;
            // The panel grows with the items per row and the rows (Clothing, Hair, Makeup).
            float clothingExtra = mMakeup ? BetterCASMakeupSize.ExtraDesign
                : (mHair ? BetterCASHairSize.ExtraDesign : BetterCASClothingSize.ExtraDesign);
            float clothingDown = mMakeup ? BetterCASMakeupSize.ExtraHeightDesign
                : (mHair ? BetterCASHairSize.ExtraHeightDesign : BetterCASClothingSize.ExtraHeightDesign);
            if (mCostume)
            {
                clothingExtra = 0f;   // the Costume tab keeps EA's own width
                // Fewer rows on a short screen: the button follows the pager row up.
                clothingDown = -CASMakeupPatch_Pagination_RemoveAll.CostumeShiftDesign;
            }
            float x = BCScale.S((hairLike ? HairButtonCenterX : ClothingButtonCenterX) + clothingExtra) - size / 2f;
            float centerY = mMakeup ? (mCostume ? CostumeButtonCenterY : MakeupButtonCenterY)
                : mHair ? HairButtonCenterY : ClothingButtonCenterY;
            float y = BCScale.S(centerY + clothingDown) - size / 2f;

            mRoot.Area = new Rect(x, y, x + size, y + size);
            if (mOpener != null)
            {
                mOpener.Area = new Rect(0f, 0f, size, size);
            }
            if (mPanel != null)
            {
                // Bottom of the list level with the bottom of the button.
                float left = BCScale.S((hairLike ? HairPanelRight : ClothingPanelRight) + Gap + clothingExtra);
                float top = y + size - mPanel.Area.Height;
                top = BelowSideWindows(controller, left, left + mPanel.Area.Width, top);
                mPanel.Position = new Vector2(left - x, top - y);
            }
        }

        // The side window in the list's column (the "Category" chooser of Hair and Makeup):
        // the list, made taller by its row of what is copied, came over the chooser's bottom
        // (Makeup, seen in game). Its top goes under it. The chooser's outfit numbers step
        // aside while the list is open (BetterCASOutfitCategory, BetterCASMakeupOutfit).
        private const uint ChooserId = 0x0BCA2600U;

        private float BelowSideWindows(Window controller, float left, float right, float top)
        {
            try
            {
                if (controller == null || controller.Disposed)
                {
                    return top;
                }
                foreach (uint id in new uint[] { ChooserId })
                {
                    WindowBase window = controller.GetChildByID(id, true);
                    if (window == null || window.Disposed || !window.Visible)
                    {
                        continue;
                    }
                    Vector2 a = controller.ScreenToWindow(window.WindowToScreen(new Vector2(0f, 0f)));
                    Vector2 b = controller.ScreenToWindow(window.WindowToScreen(new Vector2(window.Area.Width, window.Area.Height)));
                    if (b.x <= left || a.x >= right)
                    {
                        continue;   // not in the list's column
                    }
                    top = Math.Max(top, b.y + BCScale.S(Gap));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitCopy.BelowSideWindows", bcError);
            }
            return top;
        }

        // ================================================================ panel

        // The click handlers never let an error reach the game's click code.
        private void OnOpenerClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                OpenerClicked(args);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitCopy.OnOpenerClick", bcError);
            }
        }

        private void OnApplyClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                ApplyClicked(args);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitCopy.OnApplyClick", bcError);
            }
        }

        private void OnLockClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                args.Handled = true;
                ICASModel model = Responder.Instance.CASModel;
                if (model == null || (!mHair && !mMakeup))
                {
                    return;
                }
                if (mHair && model.CurrentlyEditingTransformedWerewolf())
                {
                    // The game's Hair padlock is shut and switched off while a transformed
                    // werewolf is edited (CASHair.OnEditWerewolfTransformed), and its click
                    // does nothing then (OnLockCategoryButtonClick): the copy does the same.
                    // A clicked toggle flips itself: it takes the game's padlock's look back.
                    if (mLock != null)
                    {
                        Button game = mHost != null && !mHost.Disposed ? mHost.GetChildByID(HairPadlockId, true) as Button : null;
                        mLock.Selected = game != null ? game.Selected : IsLocked(model);
                    }
                    return;
                }
                SetPadlock(!IsLocked(model));
                if (mPanel != null && mPanel.Visible)
                {
                    OpenPanel();   // the title and the toggles follow
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitCopy.OnLockClick", bcError);
            }
        }

        // As the game's padlock does when clicked (CASHair / CASMakeup.OnLockCategoryButtonClick):
        // the model told, the padlock's state and its tooltip; the game's padlock follows.
        private void SetPadlock(bool locked)
        {
            ICASModel model = Responder.Instance.CASModel;
            if (mHair)
            {
                model.PropagateHairStyles = locked;
            }
            else
            {
                model.PropagateMakeUpStyles = locked;
            }
            string tip = Responder.Instance.LocalizationModel.LocalizeString(mHair
                ? (locked ? "Ui/Caption/CAS:ApplyToAll" : "Ui/Caption/CAS:PerCategory")
                : (locked ? "Ui/Caption/CAS:ApplyToAllMakeup" : "Ui/Caption/CAS:PerCategoryMakeup"));
            Button game = mHost != null && !mHost.Disposed
                ? mHost.GetChildByID(mHair ? HairPadlockId : MakeupPadlockId, true) as Button : null;
            if (game != null)
            {
                game.Selected = locked;
                game.TooltipText = tip;
            }
            if (mLock != null)
            {
                mLock.Selected = locked;
                mLock.TooltipText = tip;
            }
        }

        private void OpenerClicked(UIButtonClickEventArgs args)
        {
            args.Handled = true;
            if (mPanel == null)
            {
                return;
            }
            if (mPanel.Visible)
            {
                ClosePanel();
            }
            else
            {
                OpenPanel();
            }
        }

        private void OpenPanel()
        {
            ICASModel model = Responder.Instance.CASModel;
            bool locked = IsLocked(model);
            SetTitle(locked
                ? BetterCASText.Get("BetterCAS/Caption/OutfitCopy:Locked", "Unlock the padlock to choose.")
                : BetterCASText.Get(Key("Title"),
                    mHair ? "Copy this hairstyle to:" : mMakeup ? "Copy this makeup to:" : "Copy worn accessories to:"));

            SimDescriptionCore sim = CurrentSim();
            for (int i = 0; i < mToggles.Length; i++)
            {
                Button toggle = mToggles[i];
                if (toggle == null)
                {
                    continue;
                }
                int count = sim != null ? sim.GetOutfitCount(ToggleCategories[i]) : 0;
                if (ToggleCategories[i] == model.OutfitCategory)
                {
                    count--;   // the outfit being edited is never a target
                }
                else if (count == 0 && sim != null && CanMake(model, ToggleCategories[i]))
                {
                    count = 1;   // not opened yet in Create-a-Sim: made by Apply (MakeOutfit)
                }
                toggle.Selected = false;
                toggle.Visible = ToggleCategories[i] != OutfitCategories.Outerwear || count > 0;
                toggle.Enabled = count > 0 && !locked;
            }
            if (mLock != null && (mHair || mMakeup))
            {
                mLock.Selected = locked;
            }
            mPanel.Visible = true;
            try
            {
                ShowWhat(locked);
                Position(mHost as Window);   // the list may have grown: placed again
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOutfitCopy.ShowWhat", bcError);
            }
            if (mOpener != null)
            {
                mOpener.Selected = true;
            }
            if (!mHair && !mMakeup)
            {
                BetterCASOutfitSlots.CopyListChanged();   // the worn accessories strip steps aside
            }
            if (mHair)
            {
                BetterCASOutfitCategory.CopyListChanged();   // the Hair outfit numbers step aside
            }
        }

        // The accessories copy list is open (it opens where the worn accessories strip is).
        internal static bool AccessoriesListOpen
        {
            get
            {
                try
                {
                    return sAccessories != null && sAccessories.mPanel != null && !sAccessories.mPanel.Disposed
                        && sAccessories.mPanel.Visible
                        && sAccessories.mRoot != null && !sAccessories.mRoot.Disposed && sAccessories.mRoot.Visible;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASOutfitCopy.OpenPanel", bcError);
                    return false;
                }
            }
        }

        // The Hair copy list is open (it can reach the Hair outfit numbers' window).
        internal static bool HairListOpen
        {
            get
            {
                try
                {
                    return sHair != null && sHair.mPanel != null && !sHair.mPanel.Disposed
                        && sHair.mPanel.Visible
                        && sHair.mRoot != null && !sHair.mRoot.Disposed && sHair.mRoot.Visible;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASOutfitCopy.OpenPanel", bcError);
                    return false;
                }
            }
        }

        // EA's padlock already copies hair / makeup to every outfit while it is closed.
        private bool IsLocked(ICASModel model)
        {
            return (mHair && model.PropagateHairStyles) || (mMakeup && model.PropagateMakeUpStyles);
        }

        private void ClosePanel()
        {
            if (mPanel != null && !mPanel.Disposed)
            {
                mPanel.Visible = false;
            }
            if (mOpener != null && !mOpener.Disposed)
            {
                mOpener.Selected = false;
            }
            if (!mHair && !mMakeup)
            {
                BetterCASOutfitSlots.CopyListChanged();   // the worn accessories strip comes back
            }
            if (mHair)
            {
                BetterCASOutfitCategory.CopyListChanged();   // the Hair outfit numbers come back
            }
        }

        private void SetTitle(string text)
        {
            if (mTitle != null)
            {
                mTitle.Caption = text;
            }
        }

        private void ApplyClicked(UIButtonClickEventArgs args)
        {
            args.Handled = true;
            if (IsLocked(Responder.Instance.CASModel))
            {
                Audio.StartSound("ui_error");
                return;
            }

            List<OutfitCategories> targets = new List<OutfitCategories>();
            for (int i = 0; i < mToggles.Length; i++)
            {
                Button toggle = mToggles[i];
                if (toggle != null && toggle.Visible && toggle.Enabled && toggle.Selected)
                {
                    targets.Add(ToggleCategories[i]);
                }
            }
            if (targets.Count == 0)
            {
                SetTitle(BetterCASText.Get("BetterCAS/Caption/OutfitCopy:PickOne", "Pick at least one outfit."));
                Audio.StartSound("ui_error");
                return;
            }

            Dictionary<ResourceKey, bool> chosen = Chosen();
            if (chosen != null && chosen.Count == 0)
            {
                SetTitle(BetterCASText.Get("BetterCAS/Caption/OutfitCopy:PickItem", "Pick at least one thing to copy."));
                Audio.StartSound("ui_error");
                return;
            }
            int copied = CopyWorn(mHair ? BodyTypesFor.Hair : mMakeup ? BodyTypesFor.Makeup : BodyTypesFor.Accessories,
                targets, chosen);
            if (copied > 0)
            {
                // No "copied to N outfits" title: the list closes right away, so it was never
                // seen (the next opening writes its own title).
                Audio.StartSound("ui_tertiary_button");
                foreach (Button toggle in mToggles)
                {
                    if (toggle != null)
                    {
                        toggle.Selected = false;
                    }
                }
                ClosePanel();   // done: the list goes (the sound says it worked)
            }
            else
            {
                Audio.StartSound("ui_error");
            }
        }

        // ================================================================ copy

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo CurrentSimDataField = typeof(CASLogic).GetField("mCurrentSimData", InstanceFlags);
        private static readonly FieldInfo BuilderField = typeof(CASLogic).GetField("mBuilder", InstanceFlags);

        // CASLogic.Instance, not GetSingleton(): GetSingleton makes a new CASLogic when
        // Create-a-Sim is not open. Instance is only read (null outside it).
        private static SimDescriptionCore CurrentSim()
        {
            CASLogic logic = CASLogic.Instance;
            return logic != null && CurrentSimDataField != null ? CurrentSimDataField.GetValue(logic) as SimDescriptionCore : null;
        }

        private static SimBuilder CurrentBuilder()
        {
            CASLogic logic = CASLogic.Instance;
            return logic != null && BuilderField != null ? BuilderField.GetValue(logic) as SimBuilder : null;
        }

        private static BodyTypes[] sAccessoryTypes;
        private static readonly BodyTypes[] HairTypes = new BodyTypes[] { BodyTypes.Hair };

        // Same list as the Makeup panel's "remove all makeup".
        private static readonly BodyTypes[] MakeupTypes = new BodyTypes[]
        {
            BodyTypes.EyeShadow, BodyTypes.EyeLiner, BodyTypes.Blush, BodyTypes.FirstFace, BodyTypes.CostumeMakeup
        };

        private enum BodyTypesFor { Accessories, Hair, Makeup }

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

        private struct WornPart
        {
            public CASPart Part;
            public string Preset;
        }

        private struct HairColors
        {
            public bool Valid;
            public Vector3 Base;
            public Vector3 HaloLow;
            public Vector3 HaloHigh;
        }

        // Returns the number of outfits changed.
        // What the Sim wears now of this kind (the CAS state, saved or not).
        private static List<WornPart> WornNow(BodyTypesFor kind)
        {
            List<WornPart> worn = new List<WornPart>();
            ICASModel model = Responder.Instance.CASModel;
            if (model == null)
            {
                return worn;
            }
            BodyTypes[] types = kind == BodyTypesFor.Hair ? HairTypes : kind == BodyTypesFor.Makeup ? MakeupTypes : AccessoryTypes();
            foreach (BodyTypes type in types)
            {
                List<CASPart> parts = model.GetWornParts(type);
                if (parts == null)
                {
                    continue;
                }
                foreach (CASPart part in parts)
                {
                    if (part.Key == ResourceKey.kInvalidResourceKey || HasPart(worn, part))
                    {
                        continue;   // each accessory once, even if the game lists it twice
                    }
                    WornPart item = new WornPart();
                    item.Part = part;
                    item.Preset = model.GetDesignPreset(part);
                    worn.Add(item);
                }
            }
            return worn;
        }

        // chosen: the worn things to copy (null: all of them, and the outfits' things of
        // the kind are replaced); else only those, and in each outfit only its things of
        // the same body types are replaced.
        private static int CopyWorn(BodyTypesFor kind, List<OutfitCategories> targets, Dictionary<ResourceKey, bool> chosen)
        {
            bool hair = kind == BodyTypesFor.Hair;
            SimDescriptionCore sim = CurrentSim();
            ICASModel model = Responder.Instance.CASModel;
            if (sim == null || model == null)
            {
                return 0;
            }
            BodyTypes[] types = hair ? HairTypes : kind == BodyTypesFor.Makeup ? MakeupTypes : AccessoryTypes();

            List<WornPart> worn = WornNow(kind);
            if (chosen != null)
            {
                List<WornPart> kept = new List<WornPart>();
                List<BodyTypes> kinds = new List<BodyTypes>();
                foreach (WornPart item in worn)
                {
                    if (chosen.ContainsKey(item.Part.Key))
                    {
                        kept.Add(item);
                        if (!kinds.Contains(item.Part.BodyType))
                        {
                            kinds.Add(item.Part.BodyType);
                        }
                    }
                }
                worn = kept;
                types = kinds.ToArray();
                if (worn.Count == 0)
                {
                    return 0;
                }
            }
            if (hair && worn.Count == 0)
            {
                return 0;   // never leave other outfits bald
            }

            // The hair color lives on the outfit too: copy it with the style.
            HairColors colors = new HairColors();
            if (hair)
            {
                SimBuilder current = CurrentBuilder();
                if (current != null)
                {
                    colors.Valid = true;
                    colors.Base = current.HairBaseColor;
                    colors.HaloLow = current.HairHaloLowColor;
                    colors.HaloHigh = current.HairHaloHighColor;
                }
            }

            OutfitCategories editedCategory = model.OutfitCategory;
            int editedIndex = model.OutfitIndex;
            int changed = 0;

            foreach (OutfitCategories category in targets)
            {
                if (category != editedCategory && sim.GetOutfitCount(category) == 0)
                {
                    try
                    {
                        MakeOutfit(sim, model, category);
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("BetterCASOutfitCopy.MakeOutfit (" + category + ")", bcError);
                    }
                }
                int count = sim.GetOutfitCount(category);
                for (int index = 0; index < count; index++)
                {
                    if (category == editedCategory && index == editedIndex)
                    {
                        continue;
                    }
                    try
                    {
                        if (CopyIntoOutfit(sim, category, index, types, worn, colors))
                        {
                            changed++;
                        }
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("BetterCASOutfitCopy.CopyWorn", bcError);
                        // Leave this outfit as it was.
                    }
                }
            }
            return changed;
        }

        // Create-a-Sim makes the outfit of a category the first time the player opens it: a
        // new Sim has none before, and its button in the list was off until then (reported
        // in game). Outerwear needs Seasons, and a toddler has no athletic nor swim outfit
        // (CASClothing.Init hides the two).
        private static bool CanMake(ICASModel model, OutfitCategories category)
        {
            if (model.Age == CASAgeGenderFlags.Toddler
                && (category == OutfitCategories.Athletic || category == OutfitCategories.Swimwear))
            {
                return false;
            }
            return category != OutfitCategories.Outerwear || GameUtils.IsInstalled(ProductVersion.EP8);
        }

        // The outfit of a category never opened, made as the game makes it at that first
        // opening (CASLogic.ExecuteSetCategory: the outfit on screen, its clothes changed for
        // ones of the category), in a builder of its own: the Sim on screen does not change.
        private static void MakeOutfit(SimDescriptionCore sim, ICASModel model, OutfitCategories category)
        {
            SimOutfit shown = model.GetCurrentCachedOutfit("BetterCAS_OutfitCopy_shown");
            if (shown == null || !shown.IsValid)
            {
                return;
            }
            SimBuilder builder = new SimBuilder();
            builder.UseCompression = true;
            OutfitUtils.SetOutfit(builder, shown, null);
            OutfitUtils.MakeCategoryAppropriate(builder, category, sim);
            SimOutfit made = new SimOutfit(builder.CacheOutfit("BetterCAS_OutfitCopy_" + category + "_0"));
            if (made.IsValid)
            {
                sim.AddOutfit(made, category, false);
            }
        }

        private static bool HasPart(List<WornPart> worn, CASPart part)
        {
            foreach (WornPart item in worn)
            {
                if (item.Part.Key == part.Key)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool CopyIntoOutfit(SimDescriptionCore sim, OutfitCategories category, int index,
            BodyTypes[] types, List<WornPart> worn, HairColors colors)
        {
            SimOutfit target = sim.GetOutfit(category, index);
            if (target == null || !target.IsValid)
            {
                return false;
            }

            SimBuilder builder = new SimBuilder();
            builder.UseCompression = true;
            OutfitUtils.SetOutfit(builder, target, null);

            // Replace: the target's parts of these types go, the worn ones come in.
            builder.RemoveParts(types);
            foreach (WornPart item in worn)
            {
                builder.AddPart(item.Part);
                if (!string.IsNullOrEmpty(item.Preset))
                {
                    if (CASUtils.ApplyPresetToPart(builder, item.Part, item.Preset))
                    {
                        builder.SetPartPreset(item.Part.Key, null, item.Preset);
                    }
                }
                else
                {
                    builder.SetPartPreset(item.Part.Key, null, string.Empty);
                }
            }
            if (colors.Valid)
            {
                builder.HairBaseColor = colors.Base;
                builder.HairHaloLowColor = colors.HaloLow;
                builder.HairHaloHighColor = colors.HaloHigh;
            }

            ResourceKey key = builder.CacheOutfit("BetterCAS_OutfitCopy_" + category + "_" + index);
            SimOutfit result = new SimOutfit(key);
            if (!result.IsValid)
            {
                return false;
            }
            // Same as EA's ApplyBodyTypeToAllOutfits: swap the outfit in place.
            sim.RemoveOutfit(category, index, true);
            sim.AddOutfit(result, category, index);
            return true;
        }
    }
}
