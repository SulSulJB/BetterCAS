// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * The Favorites window: the catalog of the favorites, with their pictures and names.
     *
     * The window itself is EA's own (the "Tutorialette" window, the one the BetterCAS guide
     * uses): its frame, title, close button, list on the left and page arrows are the
     * game's, so interface recolours change them with the rest of the game.
     *   - EA's list on the left: the folders ("All favorites" first). A click on a
     *     folder opens it; what can be done with the open folder (rename, move up,
     *     delete) sits right under it, and "+ New folder" ends the list.
     *   - EA's box on the right: a BetterCAS panel (layout "BetterCASFavoritesPanel", made
     *     of EA pieces): a search field, the Options button (hearts on the pictures,
     *     favorites first, favorites only), the pictures with the name given to each, a
     *     status line and four buttons: Wear, Move, Name, Remove.
     *   - EA's page arrows turn the pages of pictures.
     *
     * Using it: click pictures to select them, then a button. "Move" asks for the folder.
     * Typing in the search field shows the favorites whose
     * name holds the text (the name given by the player, or the game's own).
     *
     * Sizes: nothing is assumed about the size of EA's window. The room EA's box gives is
     * measured when the window opens, and as many columns and rows of pictures as fit are
     * shown. The tiles are made once and only change what they show (pages, folders,
     * search).
     *
     * The hidden items use the same window (RunHidden): the categories take the place of
     * the folders, and the buttons are Restore, Select all, XML and "?" (the guide). Both windows of
     * the mod that show items as pictures then look and work the same.
     *
     * The data and every change to it are in BetterCASFavorites.cs. If this window cannot
     * be made (a package without the panel's layout), Run gives back false and
     * BetterCASFavorites says so.
     */
    internal sealed class BetterCASFavoritesDialog : ModalDialog
    {
        private const string Prefix = "BetterCAS/Favorites:";

        // Control IDs of EA's TutorialetteDialog and TutorialetteEntry layouts.
        private const uint CloseButtonId = 0x00000002U;
        private const uint TitleTextId = 0x00000003U;
        private const uint PageNumberTextId = 0x00000004U;
        private const uint NextButtonId = 0x00000005U;
        private const uint PreviousButtonId = 0x00000006U;
        private const uint PagerId = 0x00000007U;
        private const uint PictureId = 0x00000008U;
        private const uint BodyTextId = 0x00000009U;
        private const uint ListId = 0x00000010U;
        private const uint EntryNameId = 0xC0000011U;
        private const uint EntryStripeId = 0xC0000012U;

        // The layout resources/layouts/BetterCASFavoritesPanel.xml.
        private const string PanelLayout = "BetterCASFavoritesPanel";
        private const uint SearchId = 0x0BCA2801U;
        private const uint SearchFrameId = 0x0BCA2802U;
        private const uint StatusId = 0x0BCA2803U;
        private const uint SearchLabelId = 0x0BCA2804U;
        private const uint FirstButtonId = 0x0BCA2810U;
        private const uint FirstLabelId = 0x0BCA2820U;
        private const int LabelCount = 24;
        private const int ButtonCount = 4;        // the buttons under the pictures
        private const uint OptionsButtonId = 0x0BCA2814U;
        private const uint FirstCaptionId = 0x0BCA2840U;   // the texts drawn over the buttons
        private const int OptionsSlot = ButtonCount;       // the Options button, after the four

        // The picture tile of the Hidden items window.
        private const string TileLayout = "BetterCASGridSelectableTile";
        private const uint TileImageId = 0x0BCA7111U;
        private const uint TileMarkId = 0x0BCA7112U;
        private const uint SelectedTint = 0xff9dccffU;
        // Interface recolours (the Cloud UI patch) give the tint of a selected tile in the
        // ShadeColor of a hidden window of the old Hidden items layout: it is read there,
        // as the old window does (BetterCASHideList), so both windows show the same tint.
        private const string TintLayout = "BetterCASHideListGridEA";
        private const uint SelectedTintId = 0x0BCA7113U;
        private static bool sTintRead;
        private static Color sTint = new Color(SelectedTint);

        // Layout pixels (scaled with BCScale).
        private const float TileSide = 78f;
        private const float LargestTile = 104f;
        private const float LabelHeight = 16f;
        private const float CellGapY = 6f;
        private const float SearchHeight = 35f;
        private const float SearchLabelWidth = 96f;
        private const float OptionsWidth = 84f;
        private const uint SearchMaxLength = 40U;
        private const int LabelLetters = 12;      // letters of a name under a picture
        private const float StatusHeight = 32f;   // two lines: a long language wraps
        private const float ButtonHeight = 28f;
        private const float Gap = 4f;

        private const int ButtonWear = 0;
        private const int ButtonMove = 1;
        private const int ButtonName = 2;
        private const int ButtonRemove = 3;

        // Rows of the list on the left.
        private const int RowFolder = 0;
        private const int RowNewFolder = 1;
        private const int RowRenameFolder = 2;
        private const int RowRaiseFolder = 3;
        private const int RowDeleteFolder = 4;
        private const int RowHearts = 5;
        private const int RowOnly = 6;
        private const int RowFirst = 8;

        private sealed class ListRow
        {
            public readonly int Kind;
            public readonly int Folder;

            public ListRow(int kind, int folder)
            {
                Kind = kind;
                Folder = folder;
            }
        }

        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        // EA's windows.
        private Text mTitle;
        private Text mBody;
        private Text mPageNumber;
        private Button mNext;
        private Button mPrevious;
        private Button mClose;
        private WindowBase mPager;
        private WindowBase mPictureFrame;
        private WindowBase mTextFrame;
        private ItemGrid mList;

        // The BetterCAS panel.
        private Window mRoot;
        private WindowBase mSearchFrame;
        private TextEdit mSearch;
        private Text mStatus;
        private Text mSearchLabel;   // null with a package made before it existed
        private readonly Button[] mButtons = new Button[ButtonCount];
        private Button mOptions;     // null with a package made before it existed
        // The text of each button (the four, then Options), and the label that draws it
        // over the button when the package has one.
        private readonly string[] mCaptionTexts = new string[ButtonCount + 1];
        private readonly Text[] mCaptionLabels = new Text[ButtonCount + 1];
        private readonly List<Button> mTiles = new List<Button>();
        private readonly List<Window> mTileImages = new List<Window>();
        private readonly List<WindowBase> mTileMarks = new List<WindowBase>();
        private readonly List<Text> mTileLabels = new List<Text>();
        private readonly List<Layout> mTileLayouts = new List<Layout>();   // kept: the tiles belong to them

        // Windows kept at their place on every frame (EA's layout places some again once
        // the window opens), like the guide does.
        private WindowBase[] mPlaced;
        private Rect[] mPlaces;

        private bool mReady;
        private bool mClosing;
        private bool mBusy;          // a question is open above the window
        private int mPage;
        private int mPageSize = 1;
        private float mGridTop, mGridWidth, mGridHeight, mGridLabelHeight;
        private string mSearchText = string.Empty;
        private List<ResourceKey> mShown = new List<ResourceKey>();
        private readonly List<ResourceKey> mSelected = new List<ResourceKey>();

        // The same window shows the hidden items (BetterCASHideList.cs opens it with
        // RunHidden): the list on the left then holds the categories (All, Hair, Clothing,
        // Makeup, Tattoos) instead of the folders, there is no search and no Options, and
        // the buttons are Restore, Move, Select all, XML and "?" (the guide). The hidden
        // items have folders of their own (BetterCASHideListData).
        private readonly bool mHidden;
        private int mCategory;       // hidden items: the category shown (a tab of BetterCASHideListData)
        private string mNotice;      // shown on the status line until the next click on a picture
        private int mRestored;       // hidden items given back while the window was open

        // Hidden items: three buttons under the pictures, and XML with "?" (the guide, on
        // the Options button) at the top right, where the favorites have their search.
        private const int ButtonRestore = 0;
        private const int ButtonSort = 1;        // into a folder
        private const int ButtonSelectAll = 2;
        private const int ButtonExport = 3;      // top right
        private int mHiddenFolder;   // hidden items: the folder shown (0: the category mCategory)
        private const int RowHiddenFolder = 9;   // a folder of hidden items in the list

        private BetterCASFavoritesDialog(bool hidden)
            : base("TutorialetteDialog", 2, true, ModalDialog.PauseMode.PauseSimulator, "Tutorialette", true, UICategory.Dialogs)
        {
            mHidden = hidden;
            try
            {
                Build();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.Build", bcError);
                mReady = false;
            }
        }

        // The favorites. True when the window was shown; false when it could not be made.
        internal static bool Run()
        {
            return Show(false);
        }

        // The hidden items, in the same window. False: it could not be made (the caller
        // then shows its own window).
        internal static bool RunHidden()
        {
            return Show(true);
        }

        private static bool Show(bool hidden)
        {
            if (!ModalDialog.EnableModalDialogs)
            {
                return true;
            }
            BetterCASFavoritesDialog dialog = null;
            try
            {
                dialog = new BetterCASFavoritesDialog(hidden);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.Run", bcError);
                dialog = null;
            }
            if (dialog == null || !dialog.mReady)
            {
                if (dialog != null)
                {
                    try
                    {
                        dialog.Unbind();
                        dialog.RemoveDarkening();
                        dialog.Dispose();
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("BetterCASFavoritesWindow.Run", bcError);
                    }
                }
                return false;
            }
            try
            {
                dialog.StartModal();
            }
            finally
            {
                // Whatever way the window ended: the screen never stays dark.
                dialog.RemoveDarkening();
            }
            if (hidden && dialog.mRestored > 0)
            {
                SimpleMessageDialog.Show(HideListText.Get("Title", "Hidden items"),
                    HideListText.Format("Restored",
                        "[0] item(s) restored.\nChange CAS category if the thumbnails do not refresh right away.", dialog.mRestored));
            }
            return true;
        }

        // ================================================================ building

        // mReady stays false if anything is missing: Run then disposes the window.
        private void Build()
        {
            if (mModalDialogWindow == null)
            {
                return;
            }
            mEnableBackgroundDarkening = true;
            mModalDialogWindow.CenterInParent();

            mTitle = mModalDialogWindow.GetChildByID(TitleTextId, true) as Text;
            mBody = mModalDialogWindow.GetChildByID(BodyTextId, true) as Text;
            mPageNumber = mModalDialogWindow.GetChildByID(PageNumberTextId, true) as Text;
            mNext = mModalDialogWindow.GetChildByID(NextButtonId, true) as Button;
            mPrevious = mModalDialogWindow.GetChildByID(PreviousButtonId, true) as Button;
            mClose = mModalDialogWindow.GetChildByID(CloseButtonId, true) as Button;
            mPager = mModalDialogWindow.GetChildByID(PagerId, true);
            mList = mModalDialogWindow.GetChildByID(ListId, true) as ItemGrid;
            Window picture = mModalDialogWindow.GetChildByID(PictureId, true) as Window;
            if (mTitle == null || mBody == null || mList == null || picture == null || mPager == null
                || mPrevious == null || mNext == null || mPageNumber == null)
            {
                return;
            }
            mPictureFrame = picture.Parent;
            mTextFrame = FindTextFrame();
            if (mPictureFrame == null || mTextFrame == null)
            {
                return;
            }

            if (!LoadPanel())
            {
                return;
            }
            PlaceEverything();
            if (mTiles.Count == 0)
            {
                return;
            }
            // The dialog's buttons are placed from the edges of their window (see
            // BetterCASBorrow.Put): borrowed once the panel has its size, placed after.
            BorrowButtons();
            PlacePanel(mPanelWidth, mPanelHeight);

            mTitle.Caption = BetterCASText.Get("BetterCAS/Menu:Favorites", "Favorites");
            mBody.Visible = false;
            mPictureFrame.Visible = false;

            mNext.Click += OnNextClick;
            mPrevious.Click += OnPreviousClick;
            if (mClose != null)
            {
                mClose.Click += OnCloseClick;
            }
            mList.ItemClicked += OnListClicked;
            mSearch.TextChange += OnSearchChange;
            mSearch.MouseDown += OnSearchMouseDown;
            if (mOptions != null)
            {
                mOptions.Click += OnOptionsClick;
            }
            for (int i = 0; i < ButtonCount; i++)
            {
                mButtons[i].Click += OnButtonClick;
            }
            mModalDialogWindow.Tick += OnDialogTick;

            FillList();
            ShowFolder();

            DarkenBehind();
            OkayID = CloseButtonId;
            SelectedID = CloseButtonId;
            mModalDialogWindow.Visible = true;
            mReady = true;
        }

        // The window stays in the middle of the screen, where it lies across the catalog
        // and its side windows. So that this reads as one window above the rest, the
        // screen behind it is darkened: one dark, see-through window as large as the
        // screen, put at the back of the layer the dialogs are in (above Create-a-Sim,
        // under this window and under any question it opens). EA's own darkening is
        // asked for too but does not show in Create-a-Sim.
        private const string DimLayout = "BetterCASDim";
        private Layout mDimLayout;
        private WindowBase mDim;

        private void DarkenBehind()
        {
            try
            {
                WindowBase layer = mModalDialogWindow.Parent;
                Window main = UIManager.GetMainWindow();
                if (layer == null || main == null)
                {
                    return;
                }
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(DimLayout, 0U));
                WindowBase dim = layout != null ? layout.GetWindowByExportID(1) : null;
                if (dim == null)
                {
                    return;   // a package without it: no darkening, nothing else changes
                }
                float width = Math.Max(main.Area.Width, layer.Area.Width);
                float height = Math.Max(main.Area.Height, layer.Area.Height);
                dim.Area = new Rect(0f, 0f, width, height);
                IgnoreMouse(dim);
                layer.AddChild(dim);
                dim.Visible = true;
                dim.MoveToBack();
                mDimLayout = layout;
                mDim = dim;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.DarkenBehind", bcError);
            }
        }

        private void RemoveDarkening()
        {
            try
            {
                if (mDim != null && !mDim.Disposed)
                {
                    mDim.Visible = false;
                }
                if (mDimLayout != null)
                {
                    mDimLayout.Shutdown();
                    mDimLayout.Dispose();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.RemoveDarkening", bcError);
            }
            mDim = null;
            mDimLayout = null;
        }

        // The panel and its pieces. False when the package has no such layout.
        private bool LoadPanel()
        {
            Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(PanelLayout, 0U));
            Window root = layout != null ? layout.GetWindowByExportID(1) as Window : null;
            if (root == null)
            {
                BetterCASLog.Note("BetterCASFavoritesWindow.LoadPanel",
                    "The package has no BetterCASFavoritesPanel layout: the Favorites window cannot open.");
                return false;
            }
            BetterCASThemeText.Apply(root);
            mSearchFrame = root.GetChildByID(SearchFrameId, true);
            mSearch = root.GetChildByID(SearchId, true) as TextEdit;
            mStatus = root.GetChildByID(StatusId, true) as Text;
            mSearchLabel = root.GetChildByID(SearchLabelId, true) as Text;
            mOptions = root.GetChildByID(OptionsButtonId, true) as Button;
            for (int i = 0; i < ButtonCount; i++)
            {
                mButtons[i] = root.GetChildByID(FirstButtonId + (uint)i, true) as Button;
                if (mButtons[i] == null)
                {
                    return false;
                }
            }
            if (mSearchFrame == null || mSearch == null || mStatus == null)
            {
                return false;
            }
            mModalDialogWindow.AddChild(root);
            mRoot = root;
            for (int i = 0; i <= ButtonCount; i++)
            {
                mCaptionLabels[i] = root.GetChildByID(FirstCaptionId + (uint)i, true) as Text;
                if (mCaptionLabels[i] != null)
                {
                    mCaptionLabels[i].TextColor = mBody.TextColor;
                    IgnoreMouse(mCaptionLabels[i]);
                }
            }

            // EA's own text color, whatever the interface theme.
            Color ink = mBody.TextColor;
            mStatus.TextColor = ink;
            if (mSearchLabel != null)
            {
                mSearchLabel.TextColor = ink;
                mSearchLabel.Caption = BetterCASText.Get(Prefix + "SearchLabel", "Search:");
                mSearchLabel.Visible = true;
            }

            if (mHidden)
            {
                // Hidden items: no search, no options; the texts are the ones of the
                // Hidden items window (already in every language).
                mSearchFrame.Visible = false;
                if (mSearchLabel != null)
                {
                    mSearchLabel.Visible = false;
                }
                SetCaption(ButtonRestore, HideListText.Get("Restore", "Restore"));
                mButtons[ButtonRestore].TooltipText = HideListText.Get("SelectAtLeastOne", "Select at least one item");
                SetCaption(ButtonSort, BetterCASText.Get(Prefix + "Move", "Move"));
                mButtons[ButtonSort].TooltipText = BetterCASText.Get(Prefix + "MoveTooltipHidden", "Put the selected items in a folder");
                SetCaption(ButtonSelectAll, HideListText.Get("SelectAll", "Select all"));
                mButtons[ButtonSelectAll].TooltipText = string.Empty;
                SetCaption(ButtonExport, "XML");
                mButtons[ButtonExport].TooltipText = HideListText.Get("ExportTooltip", "Save the list of hidden items to an XML file");
                if (mOptions != null)
                {
                    // The Options button of the favorites is the "?" of the hidden items.
                    SetCaption(OptionsSlot, "?");
                    mOptions.TooltipText = HideListText.Get("HelpTooltip", "Show the Hidden items guide again");
                    mOptions.Visible = true;
                    mOptions.Enabled = true;
                }
                return true;
            }

            SetCaption(ButtonWear, BetterCASText.Get(Prefix + "Wear", "Wear"));
            mButtons[ButtonWear].TooltipText = BetterCASText.Get(Prefix + "WearTooltip", "Put the selected favorites on the Sim");
            SetCaption(ButtonMove, BetterCASText.Get(Prefix + "Move", "Move"));
            mButtons[ButtonMove].TooltipText = BetterCASText.Get(Prefix + "MoveTooltip",
                "Put the selected favorites in a folder");
            SetCaption(ButtonName, BetterCASText.Get(Prefix + "Name", "Name"));
            mButtons[ButtonName].TooltipText = BetterCASText.Get(Prefix + "NameTooltip", "Give the selected favorite a name");
            SetCaption(ButtonRemove, BetterCASText.Get(Prefix + "Remove", "Remove"));
            mButtons[ButtonRemove].TooltipText = BetterCASText.Get(Prefix + "RemoveTooltip",
                "Take the selected favorites out of the favorites");
            if (mOptions != null)
            {
                SetCaption(OptionsSlot, BetterCASText.Get(Prefix + "Options", "Options"));
                mOptions.TooltipText = BetterCASText.Get(Prefix + "OptionsTooltip",
                    "Hearts on the pictures, favorites first, favorites only");
                mOptions.Visible = true;
                mOptions.Enabled = true;
            }
            mSearch.TooltipText = BetterCASText.Get(Prefix + "SearchTooltip", "Type a name to search the favorites");
            mSearch.Caption = string.Empty;
            // A text field takes no letter until it is told how many it may hold (EA
            // does the same for its name fields): without this nothing could be typed.
            mSearch.MaxTextLength = SearchMaxLength;
            mSearch.Enabled = true;
            return true;
        }

        // ---------------------------------------------------------------- places

        // Areas of the dialog's own windows are in the dialog's coordinates. A window EA
        // anchors to the dialog's edges keeps its right and bottom edges as distances from
        // the dialog's right and bottom edges (negative values): DialogArea gives the real
        // rectangle, StoredArea turns a real rectangle back into what such a window expects.
        private Rect DialogArea(WindowBase window)
        {
            Rect area = window.Area;
            Rect dialog = mModalDialogWindow.Area;
            float right = area.BottomRight.x;
            float bottom = area.BottomRight.y;
            if (right <= area.TopLeft.x)
            {
                right += dialog.Width;
            }
            if (bottom <= area.TopLeft.y)
            {
                bottom += dialog.Height;
            }
            return new Rect(area.TopLeft.x, area.TopLeft.y, right, bottom);
        }

        private Rect StoredArea(Rect wanted, Rect original)
        {
            Rect dialog = mModalDialogWindow.Area;
            float right = wanted.BottomRight.x;
            float bottom = wanted.BottomRight.y;
            if (original.BottomRight.x <= original.TopLeft.x)
            {
                right -= dialog.Width;
            }
            if (original.BottomRight.y <= original.TopLeft.y)
            {
                bottom -= dialog.Height;
            }
            return new Rect(wanted.TopLeft.x, wanted.TopLeft.y, right, bottom);
        }

        // EA's text box (a plain window without an ID) is the one under the body text.
        private WindowBase FindTextFrame()
        {
            Vector2 center = DialogArea(mBody).Center();
            for (uint i = 0; i < 64U; i++)
            {
                WindowBase child = mModalDialogWindow.GetChildByIndex(i);
                if (child == null)
                {
                    break;
                }
                if (child.ID != 0U || child == mBody || child == mPictureFrame)
                {
                    continue;
                }
                if (DialogArea(child).Contains(center))
                {
                    return child;
                }
            }
            return null;
        }

        // EA's box takes the picture's place and the space under it; the page arrows go on
        // one row under it (the guide's text-only page). The panel fills the box.
        private void PlaceEverything()
        {
            Rect frame = DialogArea(mPictureFrame);
            Rect box = DialogArea(mTextFrame);
            Rect previous = mPrevious.Area;
            Rect next = mNext.Area;
            Rect number = mPageNumber.Area;
            Vector2 pager = mPager.Area.TopLeft;   // the pager's children are placed relative to it

            float left = frame.TopLeft.x;
            float right = frame.BottomRight.x;
            float top = frame.TopLeft.y;
            float arrow = previous.Height;
            float gap = (float)Math.Round(arrow / 4f);
            float rowBottom = box.BottomRight.y;
            float rowTop = rowBottom - arrow;
            float middleY = (rowTop + rowBottom) / 2f;
            float numberRight = right - next.Width - gap;
            Rect content = new Rect(left, top, right, rowTop - gap);
            Rect panel = new Rect(content.TopLeft.x + gap, content.TopLeft.y + gap,
                content.BottomRight.x - gap, content.BottomRight.y - gap);

            mPlaced = new WindowBase[] { mTextFrame, mRoot, mPrevious, mNext, mPageNumber };
            mPlaces = new Rect[]
            {
                StoredArea(content, mTextFrame.Area),
                panel,
                new Rect(left - pager.x, rowTop - pager.y, left + previous.Width - pager.x, rowBottom - pager.y),
                new Rect(right - next.Width - pager.x, rowTop - pager.y, right - pager.x, rowBottom - pager.y),
                new Rect(numberRight - number.Width - pager.x, middleY - number.Height / 2f - pager.y,
                    numberRight - pager.x, middleY + number.Height / 2f - pager.y)
            };
            ApplyPlaces();
            PlacePanel(panel.Width, panel.Height);
        }

        private void ApplyPlaces()
        {
            if (mPlaced == null)
            {
                return;
            }
            bool changed = false;
            for (int i = 0; i < mPlaced.Length; i++)
            {
                if (mPlaced[i] != null && mPlaced[i].Area != mPlaces[i])
                {
                    mPlaced[i].Area = mPlaces[i];
                    changed = true;
                }
            }
            if (changed && mPanelHeight > 0f && mTiles.Count > 0)
            {
                // The borrowed buttons are placed from their window's edges: placed again.
                PlacePanel(mPanelWidth, mPanelHeight);
            }
        }

        // Inside the panel, from the top: search field, pictures with their names, status
        // line, buttons. As many columns and rows of pictures as the room allows.
        private void PlacePanel(float width, float height)
        {
            float searchHeight = BCScale.S(SearchHeight);
            float buttonHeight = BCScale.S(ButtonHeight);
            float statusHeight = BCScale.S(StatusHeight);
            float gap = BCScale.S(Gap);
            float labelHeight = BCScale.S(LabelHeight);

            // EA's field: the frame, the window in it and the text field, at EA's margins.
            // "Search:" in front of the field (a third of the width at most).
            float fieldLeft = 0f;
            if (mSearchLabel != null)
            {
                fieldLeft = Math.Min(Math.Max(BCScale.S(SearchLabelWidth), TextWidth(mSearchLabel.Caption) + gap * 2f), width / 3f);
                mSearchLabel.Area = new Rect(0f, BCScale.S(5f), fieldLeft - gap, BCScale.S(29f));
            }
            // "Options" at the right end of the row.
            float fieldRight = width;
            if (mOptions != null)
            {
                float optionsWidth = Math.Min(Math.Max(BCScale.S(OptionsWidth), TextWidth(CaptionOf(OptionsSlot)) + BCScale.S(ButtonPadding)), width / 3f);
                fieldRight = width - optionsWidth - gap;
                Place(mOptions, OptionsSlot, new Rect(fieldRight + gap, BCScale.S(3f), width, BCScale.S(3f) + buttonHeight));
            }
            float fieldWidth = fieldRight - fieldLeft;
            mSearchFrame.Area = new Rect(fieldLeft, 0f, fieldRight, searchHeight);
            WindowBase inner = mSearch.Parent;
            float innerWidth = fieldWidth - BCScale.S(10f);
            if (inner != null && !(inner == mSearchFrame))
            {
                inner.Area = new Rect(BCScale.S(3f), 0f, BCScale.S(3f) + innerWidth, BCScale.S(26f));
            }
            mSearch.Area = new Rect(BCScale.S(-2f), BCScale.S(6f), innerWidth + BCScale.S(3f), BCScale.S(31f));

            float buttonsTop = height - buttonHeight;
            mPanelWidth = width;
            mPanelHeight = height;
            mButtonsTop = buttonsTop;
            mButtonsBottom = height;
            PlaceButtons();
            float statusTop = buttonsTop - gap - statusHeight;
            mStatus.Area = new Rect(0f, statusTop, width, statusTop + statusHeight);

            float gridTop = searchHeight + gap;
            if (mHidden)
            {
                // Hidden items: no search and no names. XML and "?" take the top right
                // corner, on a row as high as a button.
                labelHeight = 0f;
                float right = width;
                if (mOptions != null)
                {
                    float w = TextWidth(CaptionOf(OptionsSlot)) + BCScale.S(ButtonPadding);
                    Place(mOptions, OptionsSlot, new Rect(right - w, 0f, right, buttonHeight));
                    right -= w + gap;
                }
                // The room of "XML ?" (its caption while it waits for the second click), so
                // the corner does not move when the caption changes.
                float xml = Math.Max(TextWidth(CaptionOf(ButtonExport)), TextWidth("XML ?")) + BCScale.S(ButtonPadding);
                Place(mButtons[ButtonExport], ButtonExport, new Rect(right - xml, 0f, right, buttonHeight));
                mButtons[ButtonExport].Visible = true;
                gridTop = buttonHeight + gap;
            }
            mGridTop = gridTop;
            mGridWidth = width;
            mGridHeight = statusTop - gap - gridTop;
            mGridLabelHeight = labelHeight;

            // The tiles are made once, as many as there are name labels; PlaceTiles then
            // shows as many as the room allows.
            ResourceKey tileKey = ResourceKey.CreateUILayoutKey(TileLayout, 0U);
            Color ink = mBody.TextColor;
            for (int i = mTiles.Count; i < LabelCount; i++)
            {
                Layout tileLayout = UIManager.LoadLayout(tileKey);
                Button tile = tileLayout != null ? tileLayout.GetWindowByExportID(1) as Button : null;
                Window image = tile != null ? tile.GetChildByID(TileImageId, true) as Window : null;
                WindowBase mark = tile != null ? tile.GetChildByID(TileMarkId, true) : null;
                Text label = mRoot.GetChildByID(FirstLabelId + (uint)i, true) as Text;
                if (image == null || mark == null || label == null)
                {
                    break;
                }
                mRoot.AddChild(tile);
                IgnoreMouse(image);
                IgnoreMouse(mark);
                mark.Visible = false;
                mark.MoveToFront();
                label.TextColor = ink;
                label.Visible = false;
                tile.Visible = false;
                tile.Click += OnTileClick;

                mTileLayouts.Add(tileLayout);
                mTiles.Add(tile);
                mTileImages.Add(image);
                mTileMarks.Add(mark);
                mTileLabels.Add(label);
            }
            PlaceTiles();
        }

        // Places the tiles in the room kept for them: squares, as the game's pictures are
        // (drawn taller, clothes came out squeezed; seen in game).
        private void PlaceTiles()
        {
            float gap = BCScale.S(Gap);
            float gapY = BCScale.S(CellGapY);
            float side = BCScale.S(TileSide);
            float width = mGridWidth;
            int columns = Math.Max(1, (int)Math.Floor((width + gap) / (side + gap)));
            // The pictures take the width the columns leave, up to LargestTile.
            float wider = Math.Min(BCScale.S(LargestTile), (float)Math.Floor(width / columns) - gap * 2f);
            int rows = Math.Max(1, (int)Math.Floor((mGridHeight + gapY) / (side + mGridLabelHeight + gapY)));
            if (wider > side
                && (int)Math.Floor((mGridHeight + gapY) / (wider + mGridLabelHeight + gapY)) >= rows)
            {
                side = wider;
            }
            float tileHeight = side;
            float cellHeight = tileHeight + mGridLabelHeight + gapY;
            while (columns * rows > mTiles.Count && rows > 1)
            {
                rows--;
            }
            while (columns * rows > mTiles.Count && columns > 1)
            {
                columns--;
            }
            mPageSize = Math.Max(1, Math.Min(columns * rows, mTiles.Count));
            float pitchX = width / columns;
            for (int i = 0; i < mTiles.Count; i++)
            {
                if (i >= mPageSize)
                {
                    mTiles[i].Visible = false;
                    mTileLabels[i].Visible = false;
                    continue;
                }
                float x = (i % columns) * pitchX + (pitchX - side) / 2f;
                float y = mGridTop + (i / columns) * cellHeight;
                mTiles[i].Area = new Rect(x, y, x + side, y + tileHeight);
                mTileMarks[i].Position = new Vector2(Math.Max(2f, side - BCScale.S(26f)), Math.Max(2f, tileHeight - BCScale.S(26f)));
                mTileLabels[i].Area = new Rect((i % columns) * pitchX + 1f, y + tileHeight,
                    (i % columns + 1) * pitchX - 1f, y + tileHeight + mGridLabelHeight);
            }
        }

        // ---------------------------------------------------------------- texts of any language

        // The text of a button. A button's own caption has colours written in its layout,
        // and the game gives no way to change them: on an interface recolour it could end
        // up dark on dark. So the text is drawn by a label placed over the button, in the
        // colour of the game's own texts (read from EA's window when this one opens); the
        // button itself, EA's picture, keeps no caption. Without the labels (a package
        // made before them), the button's own caption is used, as before.
        private Button ButtonOf(int slot)
        {
            return slot == OptionsSlot ? mOptions : mButtons[slot];
        }

        // The buttons of our own layout are EA's pictures, but pictures an interface theme
        // does not always restyle (seen in game: they stayed the game's blue under a
        // theme). The buttons of the game's own "OK / Cancel" dialog are restyled by every
        // theme, since every dialog shows them: each of our buttons is replaced by the OK
        // button of a copy of that dialog, moved into our panel at the same place. The
        // dialog itself is never shown. If anything fails, our own buttons stay.
        private readonly bool[] mBorrowed = new bool[ButtonCount + 1];

        private float mPanelHeight;
        // Where a button goes (a borrowed one in the convention its anchors expect).
        private void Place(Button button, int slot, Rect area)
        {
            if (mBorrowed[slot])
            {
                BetterCASBorrow.Put(button, area);
            }
            else
            {
                button.Area = area;
            }
        }

        private void BorrowButtons()
        {
            for (int slot = 0; slot <= ButtonCount; slot++)
            {
                Button own = ButtonOf(slot);
                WindowBase parent = own != null ? own.Parent : null;
                if (parent == null)
                {
                    continue;
                }
                Button button = BetterCASBorrow.Button(parent, own.Area);
                if (button == null)
                {
                    return;   // not this game's dialog: keep our own buttons
                }
                button.Visible = own.Visible;
                button.Enabled = own.Enabled;
                button.TooltipText = own.TooltipText;
                button.Caption = CaptionOf(slot);
                own.Visible = false;
                mBorrowed[slot] = true;
                if (mCaptionLabels[slot] != null)
                {
                    // A borrowed button draws its own text, in the colours its theme gives it.
                    mCaptionLabels[slot].Visible = false;
                    mCaptionLabels[slot] = null;
                }
                if (slot == OptionsSlot)
                {
                    mOptions = button;
                }
                else
                {
                    mButtons[slot] = button;
                }
            }
        }

        private void SetCaption(int slot, string text)
        {
            mCaptionTexts[slot] = text != null ? text : string.Empty;
            Button button = ButtonOf(slot);
            if (button == null)
            {
                return;
            }
            Text label = mCaptionLabels[slot];
            if (label == null)
            {
                button.Caption = mCaptionTexts[slot];
                return;
            }
            button.Caption = string.Empty;
            if (label.Caption != mCaptionTexts[slot])
            {
                label.Caption = mCaptionTexts[slot];
                label.Invalidate();
            }
        }

        private string CaptionOf(int slot)
        {
            return mCaptionTexts[slot] != null ? mCaptionTexts[slot] : string.Empty;
        }

        // Each label over its button: same place, shown with it, paler when the button
        // is off.
        private void PlaceCaptions()
        {
            for (int slot = 0; slot <= ButtonCount; slot++)
            {
                Text label = mCaptionLabels[slot];
                Button button = ButtonOf(slot);
                if (label == null || button == null)
                {
                    continue;
                }
                bool shown = button.Visible;
                if (label.Visible != shown)
                {
                    label.Visible = shown;
                }
                if (!shown)
                {
                    continue;
                }
                if (label.Area != button.Area)
                {
                    label.Area = button.Area;
                    label.MoveToFront();
                }
                Color shade = new Color(button.Enabled ? 0xffffffffU : 0x73ffffffU);
                if (label.ShadeColor != shade)
                {
                    label.ShadeColor = shade;
                }
            }
        }

        // The four buttons share the width of the panel by the length of their texts, so
        // a long word in one language gets the room a short one leaves (they all had a
        // quarter of the width, which cut the longer captions). A button whose caption
        // changes with what is selected ("Select all" / "Unselect all") is given the
        // room of the longer one, so the row does not move.
        private const float LetterWidth = 7.2f;     // an average letter of the buttons' font
        private const float ButtonPadding = 22f;    // around a caption, inside its button
        private float mPanelWidth;
        private float mButtonsTop;
        private float mButtonsBottom;

        // About how wide a text is drawn: wide letters (Chinese, Japanese, Korean) count
        // for almost two.
        private static float TextWidth(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }
            float letters = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                letters += text[i] >= 0x2E80 ? 1.8f : 1f;
            }
            return BCScale.S(letters * LetterWidth);
        }

        private float ButtonNeed(int which)
        {
            float need = TextWidth(CaptionOf(which));
            if (mHidden && which == ButtonSelectAll)
            {
                need = Math.Max(TextWidth(HideListText.Get("SelectAll", "Select all")),
                    TextWidth(HideListText.Get("UnselectAll", "Unselect all")));
            }
            return need + BCScale.S(ButtonPadding);
        }

        private void PlaceButtons()
        {
            if (mPanelWidth <= 0f)
            {
                return;
            }
            float gap = BCScale.S(Gap);
            // Hidden items: three buttons here, the fourth (XML) is at the top right.
            int shown = mHidden ? ButtonExport : ButtonCount;
            float room = mPanelWidth - gap * (shown - 1);
            float[] needs = new float[ButtonCount];
            float total = 0f;
            for (int i = 0; i < shown; i++)
            {
                needs[i] = ButtonNeed(i);
                total += needs[i];
            }
            // Room to spare: shared out equally. Not enough: every button gives up the
            // same share (the captions are then cut, the row still fits the panel).
            float spare = (room - total) / shown;
            float scale = total > room && total > 0f ? room / total : 1f;
            float x = 0f;
            for (int i = 0; i < shown; i++)
            {
                float w = total > room ? needs[i] * scale : needs[i] + spare;
                Place(mButtons[i], i, new Rect(x, mButtonsTop, x + w, mButtonsBottom));
                mButtons[i].Visible = true;
                x += w + gap;
            }
        }

        // IgnoreMouse is not exposed by every UI.dll version: set it by reflection. The
        // tile is the click area: its picture and its mark must not take the mouse.
        private static void IgnoreMouse(WindowBase window)
        {
            try
            {
                PropertyInfo property = window.GetType().GetProperty("IgnoreMouse", Flags);
                if (property != null && property.CanWrite && property.PropertyType == typeof(bool))
                {
                    property.SetValue(window, true, null);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.IgnoreMouse", bcError);
            }
        }

        // ================================================================ folders of either kind

        // The favorites and the hidden items each have their folders; the window works
        // with whichever it shows.
        private List<int> FolderIds()
        {
            return mHidden ? BetterCASHideListData.Folders() : BetterCASFavorites.Folders();
        }

        private string FolderText(int folder)
        {
            return mHidden ? BetterCASHideListData.FolderName(folder) : BetterCASFavorites.FolderLabel(folder);
        }

        private int FolderCount(int folder)
        {
            return mHidden ? BetterCASHideListData.GetPartsForFolder(folder).Count : BetterCASFavorites.CountIn(folder);
        }

        private void OpenFolderNow(int folder)
        {
            if (mHidden)
            {
                mHiddenFolder = folder;
            }
            else
            {
                BetterCASFavorites.Open(folder);
            }
        }

        private int FolderAdd(string typed)
        {
            return mHidden ? BetterCASHideListData.AddFolder(typed) : BetterCASFavorites.AddFolder(typed);
        }

        private void FolderPut(List<ResourceKey> keys, int folder)
        {
            if (mHidden)
            {
                BetterCASHideListData.PutInFolder(keys, folder);
            }
            else
            {
                BetterCASFavorites.Put(keys, folder);
            }
        }

        // The open folder with, set back under it, what can be done with it.
        private void AddFolderRows(List<int> folders, int open, int kind, ref int selected)
        {
            string indent = "      - ";
            for (int i = 0; i < folders.Count; i++)
            {
                bool isOpen = folders[i] == open;
                if (isOpen)
                {
                    selected = mList.Count;
                }
                AddListRow(FolderText(folders[i]) + " (" + FolderCount(folders[i]) + ")", new ListRow(kind, folders[i]));
                if (isOpen)
                {
                    AddListRow(indent + BetterCASText.Get(Prefix + "RowRenameFolder", "Rename"), new ListRow(RowRenameFolder, open));
                    if (i > 0)
                    {
                        AddListRow(indent + BetterCASText.Get(Prefix + "RowRaiseFolder", "Move up"), new ListRow(RowRaiseFolder, open));
                    }
                    AddListRow(indent + BetterCASText.Get(Prefix + "RowDeleteFolder", "Delete"), new ListRow(RowDeleteFolder, open));
                }
            }
            AddListRow(BetterCASText.Get(Prefix + "RowNewFolder", "+ New folder"), new ListRow(RowNewFolder, 0));
        }

        // ================================================================ the list on the left

        private void AddListRow(string caption, ListRow row)
        {
            Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey("TutorialetteEntry", 0U));
            WindowBase entry = layout != null ? layout.GetWindowByExportID(1) : null;
            if (entry == null)
            {
                return;
            }
            Text name = entry.GetChildByID(EntryNameId, true) as Text;
            if (name != null)
            {
                name.Caption = caption;
            }
            // EA's alternate row stripes.
            if (mList.Count % 2 == 0)
            {
                WindowBase stripe = entry.GetChildByID(EntryStripeId, true);
                if (stripe != null)
                {
                    stripe.Visible = false;
                }
            }
            mList.AddItem(new ItemGridCellItem(entry, row));
        }

        // Only the folders: "All favorites", then the player's. What can be done with the
        // open folder sits right under it, set back from the edge; "+ New folder" ends
        // the list. The switches are behind the Options button (they were rows of this
        // list, which read as a jumble).
        private void FillList()
        {
            mList.Clear();
            if (mHidden)
            {
                // The categories of the hidden items, each with how many it holds, then
                // the player's folders.
                int chosen = mCategory;
                for (int tab = 0; tab < BetterCASNativeRadioPicker.CategoryCount; tab++)
                {
                    AddListRow(HideListText.TabName(tab) + " (" + BetterCASHideListData.GetPartsForTab(tab).Count + ")",
                        new ListRow(RowFolder, tab));
                }
                List<int> hiddenFolders = BetterCASHideListData.Folders();
                if (mHiddenFolder != 0 && hiddenFolders.IndexOf(mHiddenFolder) < 0)
                {
                    mHiddenFolder = 0;
                }
                AddFolderRows(hiddenFolders, mHiddenFolder, RowHiddenFolder, ref chosen);
                mList.SelectedItem = chosen;
                mTitle.Caption = HideListText.Get("Title", "Hidden items") + " - "
                    + (mHiddenFolder != 0 ? BetterCASHideListData.FolderName(mHiddenFolder) : HideListText.TabName(mCategory));
                return;
            }
            int open = BetterCASFavorites.OpenFolder;
            List<int> folders = BetterCASFavorites.Folders();
            int selected = 0;
            AddListRow(BetterCASFavorites.FolderLabel(0) + " (" + BetterCASFavorites.CountIn(0) + ")", new ListRow(RowFolder, 0));
            AddFolderRows(folders, open, RowFolder, ref selected);

            // A package without the Options button: the switches stay in the list.
            if (mOptions == null)
            {
                string yes = BetterCASText.Get("BetterCAS/Caption/Basics:Yes", "Yes");
                string no = BetterCASText.Get("BetterCAS/Caption/Basics:No", "No");
                AddListRow(BetterCASText.Format(Prefix + "RowHearts", "Hearts on the pictures: [0]",
                    BetterCASFavorites.HeartsShown ? yes : no), new ListRow(RowHearts, 0));
                AddListRow(BetterCASText.Format(Prefix + "RowFirst", "Favorites first: [0]",
                    BetterCASFavorites.FavoritesFirst ? yes : no), new ListRow(RowFirst, 0));
                AddListRow(BetterCASText.Format(Prefix + "RowOnly", "Favorites only: [0]",
                    BetterCASFavorites.OnlyFavorites ? yes : no), new ListRow(RowOnly, 0));
            }

            mList.SelectedItem = selected;

            // The open folder in the title of the window.
            mTitle.Caption = BetterCASText.Get("BetterCAS/Menu:Favorites", "Favorites") + " - " + BetterCASFavorites.FolderLabel(open);
        }

        // ================================================================ the pictures

        // Another folder or another search: the first page, nothing selected.
        private void ShowFolder()
        {
            mSelected.Clear();
            mPage = 0;
            ShowPage();
        }

        private void ShowPage()
        {
            if (mHidden)
            {
                mShown = new List<ResourceKey>();
                List<CASPart> parts = mHiddenFolder != 0
                    ? BetterCASHideListData.GetPartsForFolder(mHiddenFolder)
                    : BetterCASHideListData.GetPartsForTab(mCategory);
                foreach (CASPart part in parts)
                {
                    mShown.Add(part.Key);
                }
            }
            else
            {
                mShown = BetterCASFavorites.KeysIn(BetterCASFavorites.OpenFolder, mSearchText);
            }
            // An item taken out meanwhile is no longer selected. The items shown are looked
            // up in a table: a walk of the whole list for each selected item was slow with
            // thousands of both ("Select all" in a large category).
            if (mSelected.Count > 0)
            {
                Dictionary<ResourceKey, bool> shown = new Dictionary<ResourceKey, bool>();
                foreach (ResourceKey key in mShown)
                {
                    shown[key] = true;
                }
                mSelected.RemoveAll(delegate(ResourceKey key) { return !shown.ContainsKey(key); });
            }
            int pages = Math.Max(1, (mShown.Count + mPageSize - 1) / mPageSize);
            mPage = Math.Max(0, Math.Min(mPage, pages - 1));
            int start = mPage * mPageSize;

            for (int i = 0; i < mTiles.Count; i++)
            {
                int index = start + i;
                bool used = i < mPageSize && index < mShown.Count;
                Button tile = mTiles[i];
                Text label = mTileLabels[i];
                if (!used)
                {
                    tile.Visible = false;
                    label.Visible = false;
                    tile.Tag = null;
                    continue;
                }
                ResourceKey key = mShown[index];
                tile.Tag = key;
                SetPicture(mTileImages[i], key);
                // Only a name the player gave: the game's own names are codes for most
                // custom content. One line: a long name is cut.
                string name = mHidden ? string.Empty : BetterCASFavorites.GivenNameOf(key);
                if (name.Length > LabelLetters)
                {
                    name = name.Substring(0, LabelLetters - 1) + "...";
                }
                label.Caption = name;
                label.Visible = name.Length > 0;
                tile.Visible = true;
            }

            mPageNumber.Caption = (mPage + 1) + "/" + pages;
            mPager.Visible = pages > 1;
            mPageNumber.Visible = pages > 1;
            mNext.Visible = mPage < pages - 1;
            mPrevious.Visible = mPage > 0;
            ShowSelection();
        }

        private static void SetPicture(Window image, ResourceKey key)
        {
            ImageDrawable drawable = image.Drawable as ImageDrawable;
            if (drawable == null)
            {
                return;
            }
            // The tiles are reused from page to page: a tile whose item has no picture (its
            // custom content was removed) must not keep the picture of the item shown before.
            bool shown = false;
            CASPart part;
            if (BetterCASHideListData.TryGetCachedPart(key, out part) || BetterCASFavorites.PartOf(key, out part))
            {
                // The picture the catalogs show first (the item's own design, close on the
                // item), then the one of its first design, then the game's general
                // pictures. The general one was asked first before: for clothes it is a
                // whole body, far too small in a tile (seen in game).
                uint body = (uint)part.BodyType;
                uint who = (uint)part.AgeGenderSpecies;
                ThumbnailKey[] tries = new ThumbnailKey[]
                {
                    new ThumbnailKey(part.Key, -1, body, who, ThumbnailSize.Large),
                    new ThumbnailKey(part.Key, ThumbnailSize.Large, body, who),
                    new ThumbnailKey(part.Key, ThumbnailSize.Medium, body, who)
                };
                foreach (ThumbnailKey attempt in tries)
                {
                    try
                    {
                        drawable.Image = UIManager.GetCASThumbnailImage(attempt);
                        if (drawable.Image != null)
                        {
                            shown = true;
                            break;
                        }
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("BetterCASFavoritesWindow.SetPicture", bcError);
                    }
                }
            }
            if (!shown)
            {
                try
                {
                    drawable.Image = null;   // an empty tile (the game takes null: no image)
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASFavoritesWindow.SetPicture", bcError);
                }
            }
            image.Visible = true;
            image.Invalidate();
        }

        // The tint of a selected tile: the one the package gives (see TintLayout), else the
        // mod's own blue. Read once a game (the packages do not change while it runs): the
        // layout is loaded, the colour read and the layout shut down at once, as
        // BetterCASBorrow.TextColor does.
        private static Color SelectedTileTint()
        {
            if (sTintRead)
            {
                return sTint;
            }
            sTintRead = true;
            Layout layout = null;
            try
            {
                layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(TintLayout, 0U));
                WindowBase root = layout != null ? layout.GetWindowByExportID(1) : null;
                WindowBase holder = root != null ? root.GetChildByID(SelectedTintId, true) : null;
                if (holder != null)
                {
                    sTint = holder.ShadeColor;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.SelectedTileTint", bcError);
            }
            finally
            {
                try
                {
                    if (layout != null)
                    {
                        layout.Shutdown();
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASFavoritesWindow.SelectedTileTint", bcError);
                }
            }
            return sTint;
        }

        // Marks, tooltips, status line and buttons for what is selected now.
        private void ShowSelection()
        {
            ShowSelectionCore();
            PlaceButtons();     // a caption may have changed ("Select all" / "Unselect all")
            PlaceCaptions();
        }

        private void ShowSelectionCore()
        {
            for (int i = 0; i < mTiles.Count; i++)
            {
                Button tile = mTiles[i];
                if (!tile.Visible || !(tile.Tag is ResourceKey))
                {
                    continue;
                }
                ResourceKey key = (ResourceKey)tile.Tag;
                bool selected = mSelected.Contains(key);
                mTileMarks[i].Visible = selected;
                tile.ShadeColor = selected ? SelectedTileTint() : new Color(0xffffffffU);
                string name = mHidden ? string.Empty : BetterCASFavorites.GivenNameOf(key);
                string hint = selected
                    ? HideListText.Get("TileSelected", "Selected (click to unselect)")
                    : HideListText.Get("TileUnselected", "Click to select this item");
                if (!mHidden)
                {
                    hint += "\n" + BetterCASText.Get(Prefix + "TileDoubleClick", "Double-click: put it on the Sim");
                }
                tile.TooltipText = name.Length > 0 ? name + "\n" + hint : hint;
                tile.Invalidate();
            }

            int count = mSelected.Count;
            if (mHidden)
            {
                bool all = mShown.Count > 0 && count >= mShown.Count;
                mStatus.Caption = mNotice != null ? mNotice
                    : (count == 0
                        ? HideListText.Get("NoneSelected", "None selected")
                        : HideListText.Count(count, "SelectedOne", "[0] selected", "SelectedMany", "[0] selected"));
                mStatus.Invalidate();
                mButtons[ButtonRestore].Enabled = count > 0;
                mButtons[ButtonRestore].TooltipText = count == 0
                    ? HideListText.Get("SelectAtLeastOne", "Select at least one item")
                    : HideListText.Count(count, "RestoreOne", "Restore [0] item", "RestoreMany", "Restore [0] items");
                mButtons[ButtonSort].Enabled = count > 0;
                mButtons[ButtonSelectAll].Enabled = mShown.Count > 0;
                SetCaption(ButtonSelectAll, all
                    ? HideListText.Get("UnselectAll", "Unselect all")
                    : HideListText.Get("SelectAll", "Select all"));
                SetCaption(ButtonExport, BetterCASHideListExport.Caption);   // "XML ?" after the first click
                mButtons[ButtonExport].Enabled = true;
                return;
            }
            if (mNotice != null)
            {
                mStatus.Caption = mNotice;
            }
            else if (count > 0)
            {
                mStatus.Caption = BetterCASText.Format(Prefix + "StatusSelected", "[0] selected: choose a button below", count);
            }
            else if (mShown.Count == 0)
            {
                mStatus.Caption = mSearchText.Length > 0
                    ? BetterCASText.Get(Prefix + "StatusNoMatch", "No favorite with this name here")
                    : BetterCASText.Get(Prefix + "StatusEmpty", "No favorite here yet: click the heart of an item in a catalog");
            }
            else
            {
                mStatus.Caption = BetterCASText.Format(Prefix + "StatusCount", "[0] favorites - click a picture to select it", mShown.Count);
            }
            mStatus.Invalidate();

            mButtons[ButtonWear].Enabled = count > 0;
            mButtons[ButtonMove].Enabled = count > 0;
            mButtons[ButtonName].Enabled = count == 1;
            mButtons[ButtonRemove].Enabled = count > 0;
        }

        // ================================================================ events

        private void OnDialogTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                ApplyPlaces();
                // "XML ?" goes back to "XML" once the time to confirm is over.
                if (mHidden && !mClosing && CaptionOf(ButtonExport) != BetterCASHideListExport.Caption)
                {
                    SetCaption(ButtonExport, BetterCASHideListExport.Caption);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.OnDialogTick", bcError);
            }
        }

        private const int DoubleClickMs = 450;
        private ResourceKey mLastClickedKey = ResourceKey.kInvalidResourceKey;
        private int mLastClickTick;

        private void OnTileClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                if (args != null)
                {
                    args.Handled = true;
                }
                if (mClosing || sender == null || !(sender.Tag is ResourceKey))
                {
                    return;
                }
                ResourceKey key = (ResourceKey)sender.Tag;
                int now = System.Environment.TickCount;
                if (!mHidden && key == mLastClickedKey && now - mLastClickTick < DoubleClickMs)
                {
                    // A double-click on a favorite puts it on the Sim at once; the first
                    // click's selection is undone, nothing else changes.
                    mLastClickTick = 0;
                    if (!mSelected.Remove(key))
                    {
                        mSelected.Add(key);
                    }
                    Wear(new List<ResourceKey>(new ResourceKey[] { key }));
                    ShowSelection();
                    return;
                }
                mLastClickedKey = key;
                mLastClickTick = now;
                if (!mSelected.Remove(key))
                {
                    mSelected.Add(key);
                }
                mNotice = null;
                Audio.StartSound("ui_tertiary_button");
                ShowSelection();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.OnTileClick", bcError);
            }
        }

        private void OnNextClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            mPage++;
            ShowPageSafely();
        }

        private void OnPreviousClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            mPage--;
            ShowPageSafely();
        }

        private void ShowPageSafely()
        {
            try
            {
                ShowPage();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.ShowPage", bcError);
            }
        }

        private void OnSearchChange(WindowBase sender, UITextChangeEventArgs args)
        {
            try
            {
                string typed = mSearch.Caption;
                typed = typed != null ? typed.Trim() : string.Empty;
                if (typed == mSearchText)
                {
                    return;
                }
                mSearchText = typed;
                mPage = 0;
                ShowPage();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.OnSearchChange", bcError);
            }
        }

        // A click in the field gives it the keyboard, as EA does for its name fields.
        private void OnSearchMouseDown(WindowBase sender, UIMouseEventArgs args)
        {
            try
            {
                UIManager.SetFocus(InputContext.kICKeyboard, mSearch);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.OnSearchMouseDown", bcError);
            }
        }

        private void OnCloseClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            EndDialog(args.ButtonID);
        }

        // Runs "work" after the click is over: the list is never emptied, and no question
        // is ever opened, from inside the click that asked for it.
        private void Later(Function work)
        {
            if (mBusy || mClosing)
            {
                return;
            }
            mBusy = true;
            try
            {
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    try
                    {
                        if (!mClosing)
                        {
                            work();
                        }
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("BetterCASFavoritesWindow.Later", bcError);
                    }
                    finally
                    {
                        mBusy = false;
                    }
                }));
            }
            catch (Exception bcError)
            {
                mBusy = false;
                BetterCASLog.Error("BetterCASFavoritesWindow.Later", bcError);
            }
        }

        private void Refresh()
        {
            if (mClosing)
            {
                return;
            }
            FillList();
            ShowPage();
        }

        private void OnListClicked(ItemGrid sender, ItemGridCellClickEvent args)
        {
            ListRow row = args.mTag as ListRow;
            if (row == null)
            {
                return;
            }
            Audio.StartSound("ui_tertiary_button");
            Later(delegate { DoListRow(row); });
        }

        private void DoListRow(ListRow row)
        {
            switch (row.Kind)
            {
                case RowFolder:
                    if (mHidden)
                    {
                        mCategory = row.Folder;   // a category of the hidden items
                        mHiddenFolder = 0;
                    }
                    else
                    {
                        BetterCASFavorites.Open(row.Folder);
                    }
                    mSelected.Clear();
                    mNotice = null;
                    mPage = 0;
                    break;
                case RowHiddenFolder:
                    mHiddenFolder = row.Folder;
                    mSelected.Clear();
                    mNotice = null;
                    mPage = 0;
                    break;
                case RowNewFolder:
                    int made = FolderAdd(StringInputDialog.Show(mTitle.Caption,
                        BetterCASText.Get(Prefix + "NewFolderPrompt", "Name of the new folder:"), string.Empty));
                    if (made != 0)
                    {
                        if (mSelected.Count > 0)
                        {
                            // Made with items selected: they go into it.
                            FolderPut(new List<ResourceKey>(mSelected), made);
                        }
                        OpenFolderNow(made);
                        mSelected.Clear();
                        mPage = 0;
                    }
                    break;
                case RowRenameFolder:
                    string renamed = StringInputDialog.Show(mTitle.Caption,
                        BetterCASText.Get(Prefix + "RenamePrompt", "New name of the folder:"), FolderText(row.Folder));
                    if (mHidden)
                    {
                        BetterCASHideListData.RenameFolder(row.Folder, renamed);
                    }
                    else
                    {
                        BetterCASFavorites.RenameFolder(row.Folder, renamed);
                    }
                    break;
                case RowRaiseFolder:
                    if (mHidden)
                    {
                        BetterCASHideListData.RaiseFolder(row.Folder);
                    }
                    else
                    {
                        BetterCASFavorites.RaiseFolder(row.Folder);
                    }
                    break;
                case RowDeleteFolder:
                    string question = mHidden
                        ? BetterCASText.Format(Prefix + "DeleteQuestionHidden",
                            "Delete the folder \"[0]\"? Its items stay hidden.", FolderText(row.Folder))
                        : BetterCASText.Format(Prefix + "DeleteQuestion",
                            "Delete the folder \"[0]\"? Its favorites stay in \"All favorites\".", FolderText(row.Folder));
                    if (TwoButtonDialog.Show(question, HideListText.Get("Yes", "Yes"), HideListText.Get("No", "No")))
                    {
                        if (mHidden)
                        {
                            BetterCASHideListData.RemoveFolder(row.Folder);
                            mHiddenFolder = 0;
                        }
                        else
                        {
                            BetterCASFavorites.RemoveFolder(row.Folder);
                        }
                        mSelected.Clear();
                        mPage = 0;
                    }
                    break;
                case RowHearts:
                    BetterCASFavorites.ToggleHearts();
                    break;
                case RowOnly:
                    BetterCASFavorites.ToggleOnlyFavorites();
                    break;
                case RowFirst:
                    BetterCASFavorites.ToggleFavoritesFirst();
                    break;
            }
            Refresh();
        }

        private void OnButtonClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (args != null)
            {
                args.Handled = true;
            }
            int which = -1;
            for (int i = 0; i < ButtonCount; i++)
            {
                if (ReferenceEquals(sender, mButtons[i]) || (sender != null && sender == mButtons[i]))
                {
                    which = i;
                }
            }
            // Select all and XML (hidden items) need nothing selected.
            bool free = mHidden && (which == ButtonSelectAll || which == ButtonExport);
            if (which < 0 || (mSelected.Count == 0 && !free))
            {
                return;
            }
            Later(delegate { DoButton(which); });
        }

        private void DoButton(int which)
        {
            if (mHidden)
            {
                DoHiddenButton(which);
                return;
            }
            string title = BetterCASText.Get("BetterCAS/Menu:Favorites", "Favorites");
            switch (which)
            {
                case ButtonWear:
                    Wear(mSelected);
                    return;
                case ButtonMove:
                    if (!ChooseFolderForSelection())
                    {
                        return;
                    }
                    break;
                case ButtonName:
                    if (mSelected.Count == 1)
                    {
                        ResourceKey key = mSelected[0];
                        string typed = StringInputDialog.Show(title, BetterCASText.Format(Prefix + "NamePrompt",
                            "Name of this favorite (empty: no name):"),
                            BetterCASFavorites.GivenNameOf(key));
                        BetterCASFavorites.SetGivenName(key, typed);
                    }
                    break;
                case ButtonRemove:
                    BetterCASFavorites.Drop(new List<ResourceKey>(mSelected));
                    mSelected.Clear();
                    break;
            }
            Refresh();
        }

        // The buttons of the hidden items: what the Hidden items window did with its own.
        private void DoHiddenButton(int which)
        {
            switch (which)
            {
                case ButtonRestore:
                    int wanted = mSelected.Count;
                    string prompt = wanted == 1
                        ? HideListText.Get("RestorePromptOne", "Restore this item to the CAS catalog?")
                        : HideListText.Format("RestorePromptMany", "Restore these [0] items to the CAS catalog?", wanted);
                    if (!TwoButtonDialog.Show(prompt, HideListText.Get("Yes", "Yes"), HideListText.Get("No", "No")))
                    {
                        return;
                    }
                    int restored = BetterCASHideListWindow.RestoreAll(mSelected);
                    mSelected.Clear();
                    // The status line says how many came back (the first line of the game
                    // text); the advice about the catalogs is given once, when the window
                    // closes (a CAS category is never reset during a modal window).
                    mRestored += restored;
                    string done = HideListText.Format("Restored",
                        "[0] item(s) restored.\nChange CAS category if the thumbnails do not refresh right away.", restored);
                    int cut = done.IndexOf("\n");
                    mNotice = cut > 0 ? done.Substring(0, cut) : done;
                    break;
                case ButtonSelectAll:
                    bool all = mShown.Count > 0 && mSelected.Count >= mShown.Count;
                    mSelected.Clear();
                    if (!all)
                    {
                        mSelected.AddRange(mShown);
                    }
                    mNotice = null;
                    break;
                case ButtonSort:
                    if (!ChooseFolderForSelection())
                    {
                        return;
                    }
                    mNotice = null;
                    break;
                case ButtonExport:
                    BetterCASHideListExport.OnButton();   // asks with a second click
                    break;
            }
            Refresh();
        }

        private void OnOptionsClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (args != null)
            {
                args.Handled = true;
            }
            if (mHidden)
            {
                Later(delegate { BetterCASHideListWindow.ShowTutorial(); });   // the "?" of the hidden items
                return;
            }
            Later(delegate { ShowOptions(); });
        }

        // The three switches, in EA's list window, like "CAS options": the rows checked
        // are switched when the window is confirmed.
        private void ShowOptions()
        {
            string title = BetterCASText.Get(Prefix + "OptionsTitle", "Favorites: options");
            string yes = BetterCASText.Get("BetterCAS/Caption/Basics:Yes", "Yes");
            string no = BetterCASText.Get("BetterCAS/Caption/Basics:No", "No");
            List<ObjectPicker.RowInfo> rows = new List<ObjectPicker.RowInfo>();
            AddChoice(rows, new ListRow(RowHearts, 0),
                BetterCASText.Get(Prefix + "OptionHearts", "Show a heart on each picture of the catalogs"),
                BetterCASFavorites.HeartsShown ? yes : no);
            AddChoice(rows, new ListRow(RowFirst, 0),
                BetterCASText.Get(Prefix + "OptionFirst", "Favorites first in the catalogs"),
                BetterCASFavorites.FavoritesFirst ? yes : no);
            AddChoice(rows, new ListRow(RowOnly, 0),
                BetterCASText.Get(Prefix + "OptionOnly", "Catalogs show the favorites only"),
                BetterCASFavorites.OnlyFavorites ? yes : no);

            ObjectPicker.TabInfo tab = new ObjectPicker.TabInfo(string.Empty, title, rows);
            tab.MinRowHeight = 44U;
            List<ObjectPicker.TabInfo> tabs = new List<ObjectPicker.TabInfo>();
            tabs.Add(tab);
            List<ObjectPicker.HeaderInfo> headers = new List<ObjectPicker.HeaderInfo>();
            headers.Add(new ObjectPicker.HeaderInfo(string.Empty, BetterCASText.Get("BetterCAS/Options:Column", "Option"), 340));
            headers.Add(new ObjectPicker.HeaderInfo(string.Empty, BetterCASText.Get("BetterCAS/HidePacks:ColumnState", "Status"), 90));
            List<ObjectPicker.RowInfo> chosen = BetterCASPackPicker.Run(title,
                BetterCASText.Get("BetterCAS/Options:OkTooltip", "Switch the checked options"),
                HideListText.Get("Cancel", "Cancel"), tabs, headers, 3);
            if (chosen == null)
            {
                return;
            }
            bool hearts = false;
            bool first = false;
            bool only = false;
            foreach (ObjectPicker.RowInfo info in chosen)
            {
                ListRow row = info != null ? info.Item as ListRow : null;
                if (row == null)
                {
                    continue;
                }
                hearts |= row.Kind == RowHearts;
                first |= row.Kind == RowFirst;
                only |= row.Kind == RowOnly;
            }
            if (hearts)
            {
                BetterCASFavorites.ToggleHearts();
            }
            if (first)
            {
                BetterCASFavorites.ToggleFavoritesFirst();
            }
            if (only)
            {
                BetterCASFavorites.ToggleOnlyFavorites();
            }
            Refresh();
        }

        // "Move": EA's list window with the folders; the one chosen takes the selected
        // favorites. False: closed without a choice.
        private bool ChooseFolderForSelection()
        {
            string title = BetterCASText.Format(Prefix + "MoveTitle", "Put the [0] selected in...", mSelected.Count);
            List<ObjectPicker.RowInfo> rows = new List<ObjectPicker.RowInfo>();
            List<int> folders = FolderIds();
            for (int i = 0; i < folders.Count; i++)
            {
                AddChoice(rows, new ListRow(RowFolder, folders[i]), FolderText(folders[i]), FolderCount(folders[i]).ToString());
            }
            AddChoice(rows, new ListRow(RowNewFolder, 0), BetterCASText.Get(Prefix + "RowNewFolder", "+ New folder"), string.Empty);
            AddChoice(rows, new ListRow(RowFolder, 0), BetterCASText.Get(Prefix + "MoveOut", "No folder"), string.Empty);

            ObjectPicker.TabInfo tab = new ObjectPicker.TabInfo(string.Empty, title, rows);
            tab.MinRowHeight = 44U;
            List<ObjectPicker.TabInfo> tabs = new List<ObjectPicker.TabInfo>();
            tabs.Add(tab);
            List<ObjectPicker.HeaderInfo> headers = new List<ObjectPicker.HeaderInfo>();
            headers.Add(new ObjectPicker.HeaderInfo(string.Empty, string.Empty, 340));
            headers.Add(new ObjectPicker.HeaderInfo(string.Empty, string.Empty, 80));
            List<ObjectPicker.RowInfo> chosen = BetterCASPackPicker.Run(title,
                BetterCASText.Get(Prefix + "MoveOk", "Put them in the chosen folder"),
                HideListText.Get("Cancel", "Cancel"), tabs, headers, 1);
            ListRow row = chosen != null && chosen.Count > 0 && chosen[0] != null ? chosen[0].Item as ListRow : null;
            if (row == null)
            {
                return false;
            }
            int folder = row.Folder;
            if (row.Kind == RowNewFolder)
            {
                folder = FolderAdd(StringInputDialog.Show(mTitle.Caption,
                    BetterCASText.Get(Prefix + "NewFolderPrompt", "Name of the new folder:"), string.Empty));
                if (folder == 0)
                {
                    return false;
                }
            }
            FolderPut(new List<ResourceKey>(mSelected), folder);
            mSelected.Clear();
            return true;
        }

        private static void AddChoice(List<ObjectPicker.RowInfo> rows, ListRow row, string name, string state)
        {
            List<ObjectPicker.ColumnInfo> columns = new List<ObjectPicker.ColumnInfo>();
            columns.Add(new ObjectPicker.ImageAndTextColumn("BetterCAS_HeartEmpty", name, 36f));
            columns.Add(new ObjectPicker.TextColumn(state));
            rows.Add(new ObjectPicker.RowInfo(row, columns));
        }

        // Puts the selected favorites on the Sim being made: what a click in their own
        // catalog does. A favorite made for another age or gender is left out and counted.
        private void Wear(List<ResourceKey> keys)
        {
            ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
            if (model == null)
            {
                return;
            }
            int skipped = 0;
            foreach (ResourceKey key in keys)
            {
                CASPart part;
                if (!BetterCASFavorites.PartOf(key, out part))
                {
                    skipped++;
                    continue;
                }
                // Ages and genders are flags (a part can have several); a species is one
                // value (Human 0x100, Cat 0x300...), so it must be the same, not share a bit.
                if ((part.Age & model.Age) == CASAgeGenderFlags.None || (part.Gender & model.Gender) == CASAgeGenderFlags.None
                    || part.Species != model.Species)
                {
                    skipped++;
                    continue;
                }
                // A hairstyle: put on as a click on its tile in the Hair catalog does (the
                // same design), the game then keeps the Sim's hair colour as it does there.
                string hairPreset = part.BodyType == BodyTypes.Hair ? CASHairPatch_Pagination.BetterCatalogPreset(part) : null;
                if (hairPreset != null)
                {
                    model.RequestAddCASPart(part, hairPreset);
                }
                else
                {
                    model.RequestAddCASPart(part, false);
                }
            }
            Audio.StartSound("ui_tertiary_button");
            if (skipped > 0)
            {
                mNotice = BetterCASText.Format(Prefix + "StatusSkipped",
                    "[0] not put on: made for another age or gender", skipped);
                ShowSelection();
            }
        }

        // ================================================================ closing

        // Enter while typing in the search field must not close the window: the game's
        // "OK" key would press the close button. The X and Escape still close it.
        public override void OnTriggerOk()
        {
        }

        protected override bool OnEnd(uint endID)
        {
            mClosing = true;
            Unbind();
            RemoveDarkening();
            return true;
        }

        private void Unbind()
        {
            try
            {
                if (mNext != null)
                {
                    mNext.Click -= OnNextClick;
                }
                if (mPrevious != null)
                {
                    mPrevious.Click -= OnPreviousClick;
                }
                if (mClose != null)
                {
                    mClose.Click -= OnCloseClick;
                }
                if (mList != null)
                {
                    mList.ItemClicked -= OnListClicked;
                }
                if (mSearch != null)
                {
                    mSearch.TextChange -= OnSearchChange;
                    mSearch.MouseDown -= OnSearchMouseDown;
                }
                if (mOptions != null)
                {
                    mOptions.Click -= OnOptionsClick;
                }
                for (int i = 0; i < ButtonCount; i++)
                {
                    if (mButtons[i] != null)
                    {
                        mButtons[i].Click -= OnButtonClick;
                    }
                }
                foreach (Button tile in mTiles)
                {
                    tile.Click -= OnTileClick;
                }
                if (mModalDialogWindow != null)
                {
                    mModalDialogWindow.Tick -= OnDialogTick;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavoritesWindow.Unbind", bcError);
            }
        }
    }
}
