// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * The BetterCAS menu: one round button in the bottom-right corner of the screen,
     * visible ONLY in Create-a-Sim, in the stylist career's CAS and in the dresser's
     * Create-a-Sim (Maternity clothes, Edit uniform, EA's "Plan Outfit"). A click opens a
     * small menu above it:
     *   - Hidden items (the HideList gallery);
     *   - Hide by pack;
     *   - Favorites (BetterCASFavorites.cs);
     *   - BetterCAS guide.
     * The menu closes when a row is chosen, when the button is clicked again, when
     * the mouse stays away from it for a moment, or when the CAS side panel goes away.
     *
     * Everything comes from one small LAYO (BetterCASMenu), added to the scene window
     * (which outlives the CAS), so it is hidden as soon as the CAS side panel
     * (CASCharacterSheet, CASStylistSheet for the stylist, CASDresserSheet for the
     * dresser) is hidden or closed.
     *
     * Attach(sheet) is called when one of those panels is created
     * (see BetterCASHideList.cs).
     */
    public static class BetterCASHideListCornerButton
    {
        private const ulong LayoutInstance = 0x5F328B3A87613277UL;   // fnv64("BetterCASMenu")
        private const uint LayoutType = 0x025C95B6U;
        private const uint MenuButtonId = 0x0BCA2501U;
        private const uint PanelId = 0x0BCA2502U;
        private const uint RowLabelOffset = 0x30U;   // the text over a row: the row's ID + this
        private static Color sInk = new Color(0U);
        private const uint TitleId = 0x0BCA2503U;
        private const uint HiddenRowId = 0x0BCA2521U;
        private const uint PackRowId = 0x0BCA2522U;
        private const uint FavoritesRowId = 0x0BCA2523U;
        private const uint GuideRowId = 0x0BCA2524U;
        private const uint OptionsRowId = 0x0BCA2525U;   // "CAS options" (BetterCASOptions.cs)
        private const uint SoonTextId = 0x0BCA2531U;
        private const int MaxAttempts = 12;

        // The menu closes once the mouse has been away from it (and from the button) this long.
        private const int CloseAfterMs = 900;

        private static float ButtonSize { get { return BCScale.S(44f); } }
        private static float Margin { get { return BCScale.S(4f); } }
        private static float PanelGap { get { return BCScale.S(8f); } }
        private static float HoverMargin { get { return BCScale.S(6f); } }

        private static WindowBase sSheet;
        private static WindowBase sRoot;
        private static Button sButton;
        private static WindowBase sPanel;
        private static Button sHiddenRow;
        private static Button sPackRow;
        private static Button sGuideRow;
        private static Button sOptionsRow;
        private static bool sQueued;
        private static int sAttempts;
        private static bool sSheetEventsBound;
        private static bool sMenuOpen;
        private static bool sTickBound;
        private static bool sMouseAway;
        private static int sMouseAwaySince;
        private static bool sGuideQueued;

        public static void Attach(WindowBase sheet)
        {
            if (sheet == null)
            {
                return;
            }

            if (!ReferenceEquals(sSheet, sheet))
            {
                UnbindSheetEvents();
                ReleaseCornerWindow();
                sSheet = sheet;
                sAttempts = 0;
                sQueued = false;
                WarmThemePictures();
            }

            BindSheetEvents();
            if (sButton != null)
            {
                Position();
            }
            else
            {
                QueueCreate();
            }
        }

        // ---------------------------------------------------------------- CAS sheet events

        private static void BindSheetEvents()
        {
            if (sSheet == null || sSheetEventsBound)
            {
                return;
            }
            sSheet.VisibilityChange += OnCASVisibilityChange;
            sSheet.Detach += OnCASDetached;
            sSheetEventsBound = true;
        }

        private static void UnbindSheetEvents()
        {
            if (sSheet != null && sSheetEventsBound)
            {
                try
                {
                    sSheet.VisibilityChange -= OnCASVisibilityChange;
                    sSheet.Detach -= OnCASDetached;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASHideListCornerButton.UnbindSheetEvents", bcError);
                }
            }
            sSheetEventsBound = false;
        }

        private static void OnCASVisibilityChange(WindowBase sender, UIVisibilityChangeEventArgs args)
        {
            if (!ReferenceEquals(sender, sSheet))
            {
                return;
            }

            // Our window lives on the scene window, which outlives the CAS:
            // hide it as soon as CASCharacterSheet disappears.
            if (args == null || !args.Visible)
            {
                CloseMenu();
                if (sRoot != null)
                {
                    sRoot.Visible = false;
                }
                return;
            }

            if (sButton == null)
            {
                QueueCreate();
            }
            else
            {
                Position();
            }

            // Check again once EA has finished its own state change.
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                if (sSheet != null && sButton != null)
                {
                    Position();
                }
            }));
        }

        private static void OnCASDetached(WindowBase sender, UIEventArgs args)
        {
            if (!ReferenceEquals(sender, sSheet))
            {
                return;
            }
            UnbindSheetEvents();
            ReleaseCornerWindow();
            sSheet = null;
            sQueued = false;
            sAttempts = 0;
            ReleaseWarmLayouts();   // the sheets held for the session are let go
            BetterCASFavorites.StopWatch();   // the catalogs' watch and the theme passes stop with Create-a-Sim
            BetterCASThemeText.Forget();
            BetterCASStyle.Reset();           // the native layout copies of this Create-a-Sim are let go
            BetterCASUiProbe.EndSession();
            BetterCASUiDelta.EndSession();
        }

        private static void ReleaseCornerWindow()
        {
            CloseMenu();
            try
            {
                if (sButton != null)
                {
                    sButton.Click -= OnMenuButtonClick;
                }
                if (sHiddenRow != null)
                {
                    sHiddenRow.Click -= OnHiddenRowClick;
                }
                if (sPackRow != null)
                {
                    sPackRow.Click -= OnPackRowClick;
                }
                if (sGuideRow != null)
                {
                    sGuideRow.Click -= OnGuideRowClick;
                }
                if (sOptionsRow != null)
                {
                    sOptionsRow.Click -= OnOptionsRowClick;
                }
                if (sRoot != null)
                {
                    sRoot.Visible = false;
                    sRoot.Dispose();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListCornerButton.ReleaseCornerWindow", bcError);
            }
            sButton = null;
            sPanel = null;
            sHiddenRow = null;
            sPackRow = null;
            sGuideRow = null;
            sOptionsRow = null;
            sRoot = null;
        }

        // An interface theme does not ship the game's pictures one by one: it ships, for
        // each layout of the game, the "atlas" (the sheet) the game packs that layout's
        // pictures into, under the name ATLAS_<layout>_NN (seen in two themes). A picture
        // of one of our layouts is drawn from a theme's sheet when a sheet that holds it
        // is loaded; otherwise the game loads the picture itself, in its own colours.
        // The screens of Create-a-Sim bring their sheets; a few pictures we use come from
        // other layouts of the game (the page arrows: a wizard dialog; a few frames: the
        // "do not show again" dialog; the Load Sim tiles; the frame and the marks of the
        // catalog tiles, which our tiles copy; the sheet frames). Those layouts are loaded here,
        // never shown, and kept for the whole Create-a-Sim session, so that their sheets
        // stay loaded. Seen in game before this: the arrows of a panel came out in the
        // theme's colours only after another screen holding them had been opened.
        private static readonly string[] WarmLayouts = new string[]
        {
            "OnlineGiftingWizard", "TwoButtonDialogNoShowAgain", "CASLoadSimGridItem", "CASHair",
            "GenericCasItem", "CASCharacterSheet"
        };
        private static List<Layout> sWarmLayouts;

        private static void WarmThemePictures()
        {
            ReleaseWarmLayouts();
            sWarmLayouts = new List<Layout>();
            foreach (string name in WarmLayouts)
            {
                try
                {
                    Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(name, 0U));
                    if (layout != null)
                    {
                        WindowBase root = layout.GetWindowByExportID(1);
                        if (root != null)
                        {
                            root.Visible = false;
                        }
                        sWarmLayouts.Add(layout);
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASHideListCornerButton.WarmThemePictures " + name, bcError);
                }
            }
        }

        private static void ReleaseWarmLayouts()
        {
            if (sWarmLayouts == null)
            {
                return;
            }
            foreach (Layout layout in sWarmLayouts)
            {
                try
                {
                    layout.Shutdown();
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASHideListCornerButton.ReleaseWarmLayouts", bcError);
                }
            }
            sWarmLayouts = null;
        }

        // ---------------------------------------------------------------- creation

        private static void QueueCreate()
        {
            if (sQueued)
            {
                return;
            }
            sQueued = true;
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                sQueued = false;
                CreateWhenSceneReady();
            }));
        }

        private static void CreateWhenSceneReady()
        {
            if (sSheet == null || sButton != null)
            {
                return;
            }
            try
            {
                // The CAS scene may still be in transition: try again a few frames later.
                SceneMgrWindow scene = UIManager.GetSceneWindow();
                if (scene == null || scene.Area.Width < 600f || scene.Area.Height < 400f)
                {
                    sAttempts++;
                    if (sAttempts < MaxAttempts)
                    {
                        QueueCreate();
                    }
                    return;
                }

                Layout layout = UIManager.LoadLayout(new ResourceKey(LayoutInstance, LayoutType, 0U));
                if (layout == null)
                {
                    return;
                }
                WindowBase root = layout.GetWindowByExportID(1) ?? layout.GetWindowByExportID(0);
                Button button = root != null ? root.GetChildByID(MenuButtonId, true) as Button : null;
                WindowBase panel = root != null ? root.GetChildByID(PanelId, true) : null;
                if (button == null || panel == null)
                {
                    DropLayout(layout);   // not used: each later try would load another copy
                    return;
                }

                if (!ReferenceEquals(root.Parent, scene) && !AddToScene(scene, root))
                {
                    DropLayout(layout);
                    return;
                }

                sRoot = root;
                sButton = button;
                // The panel: the frame of the game's dialog, in the theme's style.
                WindowBase frame = BetterCASBorrow.ReplacePanel(panel);
                sPanel = frame != null ? frame : panel;
                sPanel.Visible = false;
                // The texts of the menu in the colour the game gives its dialogs' text,
                // the one an interface theme sets (alpha 0: the layout's own colour).
                sInk = frame != null ? BetterCASBorrow.TextColor() : new Color(0U);

                sButton.Click -= OnMenuButtonClick;
                sButton.Click += OnMenuButtonClick;
                string menuTip = BetterCASText.Get("BetterCAS/Tooltip/Menu:Open", "BetterCAS menu");
                if (BetterCASReport.StampInMenu)
                {
                    // Test builds: which script and which package the game really loaded.
                    menuTip += "\n" + BetterCASReport.BuildStamp + " / "
                        + BetterCASText.Get("BetterCAS/Package:Stamp", "package without a stamp");
                }
                sButton.TooltipText = menuTip;
                sButton.Visible = true;
                sButton.Enabled = true;

                SetCaption(root.GetChildByID(TitleId, true), "BetterCAS");
                // The "Soon" mark next to Favorites: Favorites is there now.
                WindowBase soon = root.GetChildByID(SoonTextId, true);
                if (soon != null)
                {
                    soon.Visible = false;
                }

                sHiddenRow = BindRow(root, HiddenRowId, OnHiddenRowClick,
                    BetterCASText.Get("BetterCAS/Menu:HiddenItems", "Hidden items"),
                    BetterCASText.Get("BetterCAS/Tooltip/Menu:HiddenItems", "See and restore the items you hid"));
                sPackRow = BindRow(root, PackRowId, OnPackRowClick,
                    BetterCASText.Get("BetterCAS/Menu:HideByPack", "Hide by pack"),
                    BetterCASText.Get("BetterCAS/HidePacks:Tooltip", "Hide by pack - hide all the content of a pack at once"));
                sGuideRow = BindRow(root, GuideRowId, OnGuideRowClick,
                    BetterCASText.Get("BetterCAS/Menu:Guide", "BetterCAS guide"),
                    BetterCASText.Get("BetterCAS/Tooltip/Menu:Guide", "What BetterCAS adds and where to find it"));

                // A menu layout without this row (an older package): no row, nothing else changes.
                sOptionsRow = BindRow(root, OptionsRowId, OnOptionsRowClick,
                    BetterCASText.Get("BetterCAS/Menu:Options", "CAS options"),
                    BetterCASText.Get("BetterCAS/Tooltip/Menu:Options", "Switch BetterCAS options on or off"));

                // The work outfit of the Sim, when it has one, can be changed in the Clothing
                // screen of this Create-a-Sim (BetterCASCareerOutfit.cs).
                BetterCASCareerOutfit.KeepInStep();

                // Favorites: hearts on the pictures, folders, favorites-only catalogs
                // (BetterCASFavorites.cs). Bound like the other rows; the click handler is
                // taken off again by the next BindRow, never twice on a row.
                BindRow(root, FavoritesRowId, OnFavoritesRowClick,
                    BetterCASText.Get("BetterCAS/Menu:Favorites", "Favorites"),
                    BetterCASText.Get("BetterCAS/Tooltip/Menu:FavoritesOpen", "Catalog of favorites: pictures, folders, names, search"));
                // The icons of the rows are white pictures (the package's), tinted with the
                // theme's text colour like the texts: a dark blue picture stayed dark blue
                // on a dark theme (seen in game).
                TintRowIcons(root);
                TintRowBackgrounds(root);
                BetterCASThemeText.Apply(root);   // the star of the menu button too (BetterCASOwnIcons)
                // The hearts follow the tiles of the catalogs of this Create-a-Sim.
                BetterCASFavorites.Watch();
                // The texts of the screens made at the entry: the theme's text colour.
                BetterCASThemeText.ApplyToScreens();

                Position();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListCornerButton.CreateWhenSceneReady", bcError);
                // The menu is a shortcut: never break the CAS for it.
            }
        }

        // For the report file (bettercas_report).
        internal static string DescribeRows()
        {
            return "CAS options: " + DescribeRow(sOptionsRow);
        }

        private static string DescribeRow(Button row)
        {
            if (row == null)
            {
                return "not found (or the menu was not made yet)";
            }
            if (row.Disposed)
            {
                return "gone";
            }
            Rect area = row.Area;
            return "text \"" + row.Caption + "\", " + (row.Visible ? "shown" : "HIDDEN") + ", "
                + (row.Enabled ? "usable" : "greyed") + ", at " + (int)row.Position.x + "," + (int)row.Position.y
                + ", size " + (int)area.Width + "x" + (int)area.Height;
        }

        private static Button BindRow(WindowBase root, uint id, UIEventHandler<UIButtonClickEventArgs> handler,
            string caption, string tooltip)
        {
            Button row = root.GetChildByID(id, true) as Button;
            if (row == null)
            {
                return null;
            }
            // The row's text is a label over the button (a button's text colour cannot
            // change, a label's can): the theme's text colour. A layout without the
            // label (an older package) keeps the button's own caption.
            Text label = root.GetChildByID(id + RowLabelOffset, true) as Text;
            if (label != null)
            {
                row.Caption = string.Empty;
                SetCaption(label, caption);
                label.Visible = true;
                BetterCASBorrow.IgnoreMouse(label);
            }
            else
            {
                row.Caption = caption;
            }
            row.TooltipText = tooltip;
            row.Enabled = true;
            row.Click -= handler;
            row.Click += handler;
            return row;
        }

        private static readonly uint[] RowIconIds = new uint[] { 0x0BCA2511U, 0x0BCA2512U, 0x0BCA2513U, 0x0BCA2514U, 0x0BCA2515U };

        private static readonly uint[] RowIds = new uint[] { HiddenRowId, PackRowId, FavoritesRowId, GuideRowId, OptionsRowId };

        // The row under the mouse (and pressed) is drawn with a white picture of the
        // package, tinted here with the colour the installed interface gives a list's
        // hovered cell (read on the game's own catalogue grid: BetterCASStyle.GridColors),
        // so the theme's colour, the game's light blue without a theme. A fixed colour
        // stayed dark blue under a dark pink theme (test 2b).
        private static void TintRowBackgrounds(WindowBase root)
        {
            try
            {
                Color highlight;
                Color selected;
                if (!BetterCASStyle.GridColors(out highlight, out selected))
                {
                    Color ink = BetterCASThemeText.Ink();
                    if (ink.Alpha == 0)
                    {
                        return;
                    }
                    highlight = new Color((ink.ARGB & 0x00FFFFFFU) | 0x40000000U);   // the text colour, faint
                }
                foreach (uint id in RowIds)
                {
                    WindowBase row = root.GetChildByID(id, true);
                    if (row != null)
                    {
                        row.ShadeColor = highlight;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListCornerButton.TintRowBackgrounds", bcError);
            }
        }

        private static void TintRowIcons(WindowBase root)
        {
            try
            {
                Color ink = BetterCASThemeText.Ink();
                if (ink.Alpha == 0)
                {
                    return;
                }
                foreach (uint id in RowIconIds)
                {
                    WindowBase icon = root.GetChildByID(id, true);
                    if (icon != null)
                    {
                        icon.ShadeColor = ink;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListCornerButton.TintRowIcons", bcError);
            }
        }

        private static void SetCaption(WindowBase window, string caption)
        {
            if (window != null)
            {
                window.Caption = caption;
                Text text = window as Text;
                if (text != null && sInk.Alpha != 0U)
                {
                    text.TextColor = sInk;
                }
            }
        }

        // A layout loaded for nothing (the menu could not be made from it) is shut down.
        private static void DropLayout(Layout layout)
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
                BetterCASLog.Error("BetterCASHideListCornerButton.DropLayout", bcError);
            }
        }

        // SceneMgrWindow.AddChild is not public in every UI.dll version: found by reflection.
        // False when no such method exists or the call was refused (BetterCASCall: another
        // script mod replaced it), so that the caller does not use a menu that is nowhere.
        private static bool AddToScene(SceneMgrWindow scene, WindowBase root)
        {
            foreach (MethodInfo candidate in scene.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (candidate.Name != "AddChild")
                {
                    continue;
                }
                ParameterInfo[] parameters = candidate.GetParameters();
                if (parameters.Length == 1 && parameters[0].ParameterType.IsAssignableFrom(root.GetType()))
                {
                    BetterCASCall.Invoke(candidate, scene, new object[] { root });
                    return !BetterCASCall.Refused(candidate);
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- position

        private static bool IsInCAS()
        {
            try
            {
                CASController controller = CASController.Singleton;
                if (controller == null)
                {
                    return false;
                }
                CASTopState state = controller.CurrentState.mTopState;
                return state == CASTopState.CreateASim || state == CASTopState.Stylist || state == CASTopState.Dresser;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListCornerButton.IsInCAS", bcError);
                return false;
            }
        }

        private static bool CanShow()
        {
            return IsInCAS() && sSheet != null && !sSheet.Disposed && sSheet.Visible;
        }

        private static void Position()
        {
            if (sRoot == null || sButton == null)
            {
                return;
            }
            SceneMgrWindow scene = UIManager.GetSceneWindow();
            if (scene == null)
            {
                return;
            }

            if (!CanShow())
            {
                CloseMenu();
                sRoot.Visible = false;
                return;
            }

            float size = ButtonSize;
            float x = scene.Area.Width - size - Margin;
            float y = scene.Area.Height - size - Margin;
            sRoot.Area = new Rect(x, y, x + size, y + size);
            sButton.Area = new Rect(0f, 0f, size, size);
            PlacePanel();
            sRoot.Visible = true;
            sRoot.MoveToFront();
            sButton.Visible = true;
            sButton.MoveToFront();
        }

        // Above the button, right edges aligned.
        private static void PlacePanel()
        {
            if (sPanel == null)
            {
                return;
            }
            Rect area = sPanel.Area;
            sPanel.Position = new Vector2(ButtonSize - area.Width, -area.Height - PanelGap);
        }

        // ---------------------------------------------------------------- open / close

        private static void OnMenuButtonClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (args != null)
            {
                args.Handled = true;
            }
            if (sMenuOpen)
            {
                CloseMenu();
            }
            else
            {
                OpenMenu();
            }
        }

        private static void OpenMenu()
        {
            // Safety: never open the menu outside Create-a-Sim / the stylist CAS.
            if (sRoot == null || sPanel == null || !CanShow())
            {
                return;
            }
            PlacePanel();
            sPanel.Visible = true;
            sPanel.MoveToFront();
            sRoot.MoveToFront();
            sMenuOpen = true;
            sMouseAway = false;
            if (!sTickBound)
            {
                sRoot.Tick += OnMenuTick;
                sTickBound = true;
            }
        }

        private static void CloseMenu()
        {
            sMenuOpen = false;
            sMouseAway = false;
            try
            {
                if (sPanel != null)
                {
                    sPanel.Visible = false;
                }
                if (sTickBound && sRoot != null)
                {
                    sRoot.Tick -= OnMenuTick;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListCornerButton.CloseMenu", bcError);
            }
            sTickBound = false;
        }

        // While the menu is open: closes it once the mouse has been away for a moment.
        private static void OnMenuTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                if (!sMenuOpen || !CanShow())
                {
                    CloseMenu();
                    return;
                }
                Vector2 cursor = UIManager.GetCursorPosition();
                if (IsOver(sPanel, cursor) || IsOver(sRoot, cursor))
                {
                    sMouseAway = false;
                    return;
                }
                int now = System.Environment.TickCount;
                if (!sMouseAway)
                {
                    sMouseAway = true;
                    sMouseAwaySince = now;
                }
                else if (now - sMouseAwaySince > CloseAfterMs)
                {
                    CloseMenu();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListCornerButton.OnMenuTick", bcError);
                CloseMenu();
            }
        }

        private static bool IsOver(WindowBase window, Vector2 cursor)
        {
            if (window == null || !window.Visible)
            {
                return false;
            }
            Rect area = window.Area;
            Vector2 topLeft = window.WindowToScreen(new Vector2(0f, 0f));
            float m = HoverMargin;
            return cursor.x >= topLeft.x - m && cursor.x <= topLeft.x + area.Width + m
                && cursor.y >= topLeft.y - m && cursor.y <= topLeft.y + area.Height + m;
        }

        // ---------------------------------------------------------------- menu rows

        private static void OnHiddenRowClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            CloseMenu();
            // Safety: never open the HideList outside Create-a-Sim / the stylist CAS.
            if (!CanShow())
            {
                return;
            }
            try
            {
                BetterCASHideListWindow.OnOpenClicked(sender, args);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListCornerButton.OnHiddenRowClick", bcError);
            }
        }

        private static void OnPackRowClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (args != null)
            {
                args.Handled = true;
            }
            CloseMenu();
            if (CanShow())
            {
                BetterCASHidePacks.RequestOpen();
            }
        }

        private static void OnFavoritesRowClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (args != null)
            {
                args.Handled = true;
            }
            CloseMenu();
            if (CanShow())
            {
                BetterCASFavorites.RequestOpen();
            }
        }

        private static void OnOptionsRowClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (args != null)
            {
                args.Handled = true;
            }
            CloseMenu();
            if (CanShow())
            {
                BetterCASOptions.RequestOpen();
            }
        }

        private static void OnGuideRowClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (args != null)
            {
                args.Handled = true;
            }
            CloseMenu();
            if (!CanShow() || sGuideQueued)
            {
                return;
            }
            sGuideQueued = true;
            try
            {
                // The dialog is modal: never open it inside the click dispatch.
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    sGuideQueued = false;
                    ShowGuide();
                }));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListCornerButton.OnGuideRowClick", bcError);
                sGuideQueued = false;
            }
        }

        // The BetterCAS guide (EA's lessons window, see BetterCASGuide.cs).
        private static void ShowGuide()
        {
            try
            {
                BetterCASGuide.Show(BetterCASGuide.TopicWelcome);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListCornerButton.ShowGuide", bcError);
            }
        }
    }
}
