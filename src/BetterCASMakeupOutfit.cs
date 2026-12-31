// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * "Outfit" chooser of the Makeup screen (human Sims): the same windows as in the
     * Hair screen (see BetterCASOutfitCategory.cs), for makeup.
     *
     * A small window on the right of the Makeup panel with six round buttons, one per
     * outfit category (Everyday, Formal, Sleepwear, Athletic, Swimwear, Outerwear),
     * with EA's own icons and tooltips. The category being edited is lit. Clicking
     * another one switches to it, so each outfit can get its own makeup without
     * leaving the Makeup screen to pick the category in the Clothing screen.
     *
     * It only sets ICASModel.OutfitCategory, exactly like EA's category buttons of the
     * Clothing screen. EA's Makeup screen does not listen to category changes, so once
     * the model has really changed category, the makeup tab on screen is opened again
     * with EA's own SetCategory: the same path as a click on that tab (worn makeup,
     * colors, opacity, catalog).
     *
     * When the category being edited has two outfits or more, their numbers (1 2 3)
     * show in an "Outfits" window just under the category window. A click puts that
     * outfit on, so each one can get its own makeup. It only sets ICASModel.OutfitIndex.
     *
     * EA's padlock of the Makeup screen still decides: while it is locked, EA puts the
     * makeup on every outfit.
     *
     * Both windows come from the package, the ones the Hair screen already uses
     * (BetterCASOutfitCategory and BetterCASOutfitSlots LAYO): nothing new in the package.
     *
     * Kept in its own file: the Hair chooser is not touched. The Makeup panel only
     * calls Attach when it places its controls.
     */
    internal sealed class BetterCASMakeupOutfit
    {
        // ================================================================ entry point

        private static BetterCASMakeupOutfit sInstance;

        // Called by the Makeup panel each time it places its controls. The Costume tab
        // keeps EA's own panel size.
        public static void Attach(CASMakeup controller, bool costume)
        {
            if (sInstance == null)
            {
                sInstance = new BetterCASMakeupOutfit();
            }
            sInstance.mCostume = costume;
            sInstance.AttachTo(controller);
        }

        // ================================================================ layout

        private const ulong LayoutInstance = 0xca99acb3ce0605e3UL;   // fnv64("BetterCASOutfitCategory")
        private const uint PanelId = 0x0BCA2606U;   // the window drawn as the panel
        private const uint LayoutType = 0x025C95B6U;

        private const uint TitleId = 0x0BCA2602U;

        // Same order as the toggles in the LAYO.
        private static readonly uint[] ToggleIds = new uint[]
        {
            0x0BCA2611U, 0x0BCA2612U, 0x0BCA2613U, 0x0BCA2614U, 0x0BCA2615U, 0x0BCA2616U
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

        // "Outfits" numbers window (the Clothing screen's layout).
        private const ulong NumbersLayoutInstance = 0x1c11b3c47835f84aUL;   // fnv64("BetterCASOutfitSlots")
        private const uint NumbersTitleId = 0x0BCA2502U;
        private const uint NumbersAddId = 0x0BCA2521U;
        private const uint NumbersRemoveId = 0x0BCA2522U;
        private static readonly uint[] NumbersFrameIds = new uint[] { 0x0BCA2506U, 0x0BCA2505U };
        private static readonly uint[] NumberIds = new uint[]
        {
            0x0BCA2511U, 0x0BCA2512U, 0x0BCA2513U, 0x0BCA2514U, 0x0BCA2515U
        };
        // The layout is 262 px high (to know its scale). Like the category window: the
        // title at 8..26, the buttons from 30 down, 6 px under the last one. The numbers:
        // 32 px, 4 px apart, two per row (a row of one is centered).
        private const float NumbersLayoutHeight = 262f;
        private const float NumberSize = 32f;
        private const float NumberGap = 4f;
        private const float NumbersPad = 6f;
        private const float NumbersTop = 30f;
        private const float TitleTop = 8f;
        private const float TitleBottom = 26f;
        private const float TitleSide = 2f;
        private const int NumbersPerRow = 2;

        // Position in layout pixels, relative to EA's window: just right of the white
        // panel of the Makeup screen (same column as the "copy to other outfits" list).
        // The Makeup panel has the same footprint as the Hair panel: the same numbers as
        // the Hair chooser.
        private const float PanelRight = 488f;
        private const float Gap = 6f;
        private const float Top = 128f;

        // ================================================================ instance

        private WindowBase mHost;
        private WindowBase mRoot;
        private readonly Button[] mToggles = new Button[6];
        private ICASModel mBoundModel;
        private OutfitCategories mShownCategory = OutfitCategories.None;   // category the makeup screen was built for
        private int mShownIndex = -1;                                       // outfit the makeup screen was built for
        private bool mCostume;                                              // the Costume tab is on screen

        private WindowBase mNumbers;
        private readonly Button[] mNumberButtons = new Button[5];
        private float mNumbersScale = 1f;   // loaded size / layout size

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        // EA's "Filter content" list (Costume tab): while it is open, this window steps
        // aside (and comes back when the list closes).
        private static readonly FieldInfo ContentTypeFilterField = typeof(CASMakeup).GetField("mContentTypeFilter", InstanceFlags);
        private WindowBase mFilter;

        // EA's own "open this makeup tab": BetterCAS does not replace it, so it can be
        // called this way (a replaced method cannot).
        private static readonly MethodInfo SetCategoryMethod = typeof(CASMakeup).GetMethod("SetCategory",
            InstanceFlags, null, new Type[] { typeof(BodyTypes) }, null);

        // The list of the "copy this makeup to other outfits" button opens in the same
        // column: while it is open, the outfit numbers step aside.
        private const uint CopyListId = 0x0BCA2402U;
        private WindowBase mCopyList;
        private bool mWanted;   // the window should be shown (unless the filter list is open)

        private BetterCASMakeupOutfit()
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
                BindCopyList(controller);
                mShownCategory = Responder.Instance.CASModel.OutfitCategory;
                mShownIndex = Responder.Instance.CASModel.OutfitIndex;
                Refresh();
                mWanted = true;
                mRoot.Visible = !FilterOpen();
                mRoot.MoveToFront();
                if (mNumbers != null && !mNumbers.Disposed)
                {
                    mNumbers.MoveToFront();
                }
                ShowNumbers();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupOutfit.AttachTo", bcError);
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
                BetterCASLog.Error("BetterCASMakeupOutfit.IsCreateASim", bcError);
                return false;
            }
        }

        private void HideAll()
        {
            mWanted = false;
            if (mRoot != null && !mRoot.Disposed)
            {
                mRoot.Visible = false;
            }
            ShowNumbers();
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
                BetterCASLog.Error("BetterCASMakeupOutfit.FilterOpen", bcError);
                return false;
            }
        }

        private void BindFilter(CASMakeup controller)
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
                    BetterCASLog.Error("BetterCASMakeupOutfit.BindFilter", bcError);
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
                if (mRoot == null || mRoot.Disposed || !ReferenceEquals(sender, mFilter))
                {
                    return;
                }
                bool open = args != null ? args.Visible : FilterOpen();
                mRoot.Visible = mWanted && !open;
                ShowNumbers();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupOutfit.OnFilterVisibilityChange", bcError);
                // Cosmetic only.
            }
        }

        // ================================================================ copy list

        private bool CopyListOpen()
        {
            try
            {
                return mCopyList != null && !mCopyList.Disposed && mCopyList.Visible;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupOutfit.CopyListOpen", bcError);
                return false;
            }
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
                    BetterCASLog.Error("BetterCASMakeupOutfit.BindCopyList", bcError);
                }
            }
            mCopyList = list;
            if (mCopyList != null)
            {
                mCopyList.VisibilityChange += OnCopyListVisibilityChange;
            }
        }

        private void OnCopyListVisibilityChange(WindowBase sender, UIVisibilityChangeEventArgs args)
        {
            ShowNumbers();   // catches its own errors
        }

        private void Create(Window controller)
        {
            mRoot = null;
            mNumbers = null;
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
            // The panel: the frame of the game's dialog, in the theme's style (BetterCASBorrow.cs).
            BetterCASBorrow.ReplacePanel(root.GetChildByID(PanelId, true));

            Text title = root.GetChildByID(TitleId, true) as Text;
            if (title != null)
            {
                title.Caption = BetterCASText.Get("BetterCAS/Category:Title", "Outfit");
            }
            for (int i = 0; i < mToggles.Length; i++)
            {
                mToggles[i] = root.GetChildByID(ToggleIds[i], true) as Button;
                if (mToggles[i] != null)
                {
                    mToggles[i].Click += OnToggleClick;
                    // No Seasons, no Outerwear: hidden here, before the window is ever shown.
                    if (ToggleCategories[i] == OutfitCategories.Outerwear && !SeasonsInstalled())
                    {
                        mToggles[i].Visible = false;
                    }
                }
            }
            CreateNumbers(controller);
        }

        // For the report file (bettercas_report): the buttons as they were last set.
        private static string sLastState = "(the window was not shown yet)";

        internal static string LastState
        {
            get { return sLastState; }
        }

        private void NoteState(ICASModel model)
        {
            try
            {
                string state = "Seasons " + (SeasonsInstalled() ? "yes" : "no");
                for (int i = 0; i < mToggles.Length; i++)
                {
                    Button toggle = mToggles[i];
                    state += "; " + ToggleCategories[i] + ": ";
                    if (toggle == null)
                    {
                        state += "no button";
                        continue;
                    }
                    state += "outfits " + OutfitCount(model, ToggleCategories[i])
                        + (toggle.Visible ? ", shown" : ", HIDDEN")
                        + (toggle.Enabled ? ", on" : ", OFF")
                        + (toggle.Selected ? ", selected" : string.Empty);
                }
                sLastState = state;
            }
            catch (Exception bcError)
            {
                sLastState = "(error: " + bcError.Message + ")";
            }
        }

        // true: the category can be opened from this window. Every category, like EA's own
        // Clothing screen: when the Sim has no outfit in it yet (a Sim just made in
        // Create-a-Sim has none until the category is opened once), the game makes one at
        // the click (CASLogic.ExecuteSetCategory -> ExecuteMakeCategoryAppropriate).
        // Outerwear only with Seasons, or when the Sim already has such an outfit.
        private static bool CanOpen(ICASModel model, OutfitCategories category)
        {
            if (category == OutfitCategories.Outerwear && !SeasonsInstalled())
            {
                return OutfitCount(model, category) > 0;
            }
            return true;
        }

        private static bool SeasonsInstalled()
        {
            try
            {
                return GameUtils.IsInstalled(ProductVersion.EP8);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupOutfit.SeasonsInstalled", bcError);
                return true;   // unknown: the button stays, switched off when there is no such outfit
            }
        }

        private void CreateNumbers(Window controller)
        {
            for (int i = 0; i < mNumberButtons.Length; i++)
            {
                mNumberButtons[i] = null;
            }
            Layout layout = UIManager.LoadLayout(new ResourceKey(NumbersLayoutInstance, LayoutType, 0U));
            WindowBase root = layout != null ? layout.GetWindowByExportID(1) : null;
            if (root == null)
            {
                return;
            }
            controller.AddChild(root);
            root.Visible = false;
            mNumbers = root;
            // The panel: the frame of the game's dialog, in the theme's style (BetterCASBorrow.cs).
            BetterCASBorrow.ReplacePanel(root.GetChildByID(NumbersFrameIds[0], true));
            mNumbersScale = root.Area.Height > 0f ? root.Area.Height / NumbersLayoutHeight : 1f;

            for (int i = 0; i < mNumberButtons.Length; i++)
            {
                mNumberButtons[i] = root.GetChildByID(NumberIds[i], true) as Button;
                if (mNumberButtons[i] != null)
                {
                    BetterCASStyle.GlyphIcon(mNumberButtons[i], (i + 1).ToString(), (i + 1).ToString());
                    mNumberButtons[i].Click += OnNumberClick;
                }
            }
            // Outfits are added and deleted in Clothing.
            WindowBase add = root.GetChildByID(NumbersAddId, true);
            if (add != null)
            {
                add.Visible = false;
            }
            WindowBase remove = root.GetChildByID(NumbersRemoveId, true);
            if (remove != null)
            {
                remove.Visible = false;
            }
        }

        private void Position()
        {
            // The Makeup panel is wider with more columns (0 otherwise, and on the Costume tab).
            float x = BCScale.S(PanelRight + Gap + (mCostume ? 0f : BetterCASMakeupSize.ExtraDesign));
            float y = BCScale.S(Top);
            mRoot.Position = new Vector2(x, y);
            // The numbers window sits under it (ShowNumbers).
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
            model.OnSimOutfitCategoryChanged += new SimOutfitCategoryChanged(OnCategoryChanged);
            model.OnSimOutfitIndexChanged += new SimOutfitIndexChanged(OnIndexChanged);
            model.OnSimOutfitRemoved += new SimOutfitRemoved(OnRemoved);
            mBoundModel = model;
        }

        private void UnbindModel()
        {
            if (mBoundModel == null)
            {
                return;
            }
            try
            {
                mBoundModel.OnSimOutfitCategoryChanged -= new SimOutfitCategoryChanged(OnCategoryChanged);
                mBoundModel.OnSimOutfitIndexChanged -= new SimOutfitIndexChanged(OnIndexChanged);
                mBoundModel.OnSimOutfitRemoved -= new SimOutfitRemoved(OnRemoved);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupOutfit.UnbindModel", bcError);
            }
            mBoundModel = null;
        }

        private void OnRemoved()
        {
            RefreshSoon();
        }

        private void OnCategoryChanged(OutfitCategories category)
        {
            RefreshSoon();
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                ReopenTabIfOutfitChanged();
            }));
        }

        private void OnIndexChanged(int index)
        {
            RefreshSoon();
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                ReopenTabIfOutfitChanged();
            }));
        }

        // EA fires these while its own operation is still finishing: look again right
        // after, so the buttons always show the final state.
        private void RefreshSoon()
        {
            Refresh();
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                Refresh();
            }));
        }

        // The Makeup screen does not follow category or outfit changes by itself.
        private void ReopenTabIfOutfitChanged()
        {
            try
            {
                CASMakeup makeup = mHost as CASMakeup;
                ICASModel model = Responder.Instance.CASModel;
                if (makeup == null || model == null || mRoot == null || mRoot.Disposed
                    || !mWanted || !mHost.Visible || !IsCreateASim() || SetCategoryMethod == null)
                {
                    return;
                }
                OutfitCategories category = model.OutfitCategory;
                int index = model.OutfitIndex;
                if (category == mShownCategory && index == mShownIndex)
                {
                    return;
                }
                mShownCategory = category;
                mShownIndex = index;
                // The same as a click on the makeup tab on screen: the Makeup panel then
                // places its controls again, which calls Attach again.
                BetterCASCall.Invoke(SetCategoryMethod, makeup, new object[] { CASMakeup.sCategory });
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupOutfit.ReopenTabIfOutfitChanged", bcError);
            }
        }

        // ================================================================ state

        private static int OutfitCount(ICASModel model, OutfitCategories category)
        {
            System.Collections.ArrayList outfits = model.GetOutfits(category);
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
                if (!IsCreateASim() || model.Species != CASAgeGenderFlags.Human)
                {
                    mWanted = false;
                    mRoot.Visible = false;
                    ShowNumbers();
                    return;
                }
                OutfitCategories current = model.OutfitCategory;
                for (int i = 0; i < mToggles.Length; i++)
                {
                    Button toggle = mToggles[i];
                    if (toggle == null)
                    {
                        continue;
                    }
                    // Every button keeps its place, stays shown and stays usable (see CanOpen).
                    toggle.Enabled = CanOpen(model, ToggleCategories[i]);
                    toggle.Selected = ToggleCategories[i] == current;
                }
                NoteState(model);
                ShowNumbers();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupOutfit.Refresh", bcError);
                // A cosmetic refresh: never break the CAS for it.
            }
        }

        // The numbers window: shown with the category window, when the category being
        // edited has two outfits or more; one number per outfit, the one on screen lit.
        private void ShowNumbers()
        {
            try
            {
                if (mNumbers == null || mNumbers.Disposed)
                {
                    return;
                }
                ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
                // Hidden while the Makeup copy list is open: it opens in the same column.
                bool rootShown = mWanted && mRoot != null && !mRoot.Disposed && mRoot.Visible
                    && !CopyListOpen();
                int count = model != null && rootShown ? OutfitCount(model, model.OutfitCategory) : 0;
                if (count < 2)
                {
                    mNumbers.Visible = false;
                    return;
                }
                int shown = Math.Min(count, mNumberButtons.Length);
                int current = model.OutfitIndex;
                float s = mNumbersScale;
                float size = NumberSize * s;
                float gap = NumberGap * s;
                float pad = NumbersPad * s;
                float width = mRoot.Area.Width;   // as wide as the category window
                int rows = (shown + NumbersPerRow - 1) / NumbersPerRow;
                for (int i = 0; i < mNumberButtons.Length; i++)
                {
                    Button number = mNumberButtons[i];
                    if (number == null)
                    {
                        continue;
                    }
                    number.Visible = i < shown;
                    number.Enabled = true;
                    number.Selected = i == current;
                    if (i < shown)
                    {
                        int row = i / NumbersPerRow;
                        int inRow = Math.Min(NumbersPerRow, shown - row * NumbersPerRow);
                        float rowWidth = inRow * size + (inRow - 1) * gap;
                        float left = (width - rowWidth) / 2f;
                        number.Position = new Vector2(left + (i % NumbersPerRow) * (size + gap),
                            NumbersTop * s + row * (size + gap));
                    }
                }

                // The title, then the rows of numbers, 6 px under the last one.
                float height = NumbersTop * s + rows * size + (rows - 1) * gap + pad;
                SetSize(mNumbers, width, height);
                foreach (uint id in NumbersFrameIds)
                {
                    SetSize(mNumbers.GetChildByID(id, true), width, height);
                }
                WindowBase title = mNumbers.GetChildByID(NumbersTitleId, true);
                if (title != null)
                {
                    title.Area = new Rect(TitleSide * s, TitleTop * s, width - TitleSide * s, TitleBottom * s);
                    title.Visible = true;
                }

                // Just under the category window, same left edge, the same gap as
                // between the Makeup panel and the category window.
                mNumbers.Position = new Vector2(mRoot.Position.x,
                    mRoot.Position.y + mRoot.Area.Height + BCScale.S(Gap));
                mNumbers.Visible = true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupOutfit.ShowNumbers", bcError);
                // Cosmetic only.
            }
        }

        private static void SetSize(WindowBase window, float width, float height)
        {
            if (window == null)
            {
                return;
            }
            Rect area = window.Area;
            if (Math.Abs(area.Width - width) > 0.5f || Math.Abs(area.Height - height) > 0.5f)
            {
                window.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.TopLeft.x + width, area.TopLeft.y + height);
            }
        }

        // ================================================================ clicks

        private void OnToggleClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                for (int i = 0; i < mToggles.Length; i++)
                {
                    if (ReferenceEquals(sender, mToggles[i]))
                    {
                        if (ToggleCategories[i] != model.OutfitCategory && CanOpen(model, ToggleCategories[i]))
                        {
                            model.OutfitCategory = ToggleCategories[i];
                        }
                        break;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupOutfit.OnToggleClick", bcError);
            }
            RefreshSoon();   // a clicked toggle flips itself: put it back in line with the model
        }

        private void OnNumberClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                for (int i = 0; i < mNumberButtons.Length; i++)
                {
                    if (ReferenceEquals(sender, mNumberButtons[i]))
                    {
                        if (i < OutfitCount(model, model.OutfitCategory) && i != model.OutfitIndex)
                        {
                            model.OutfitIndex = i;
                        }
                        break;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeupOutfit.OnNumberClick", bcError);
            }
            RefreshSoon();   // a clicked number flips itself: put it back in line with the model
        }
    }
}
