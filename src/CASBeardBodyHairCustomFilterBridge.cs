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
     * Beard / body hair: custom content star.
     *
     * EA's star on these two panels only filters the color presets; it does
     * not filter the main style grid. This bridge keeps EA's click behavior
     * and adds the missing main-grid filter.
     *
     * Call Attach() once from MainClass, after MonoPatcher.PatchAll().
     */
    public static class CASBeardBodyHairCustomFilterBridge
    {
        private const uint BeardStarID = 0x05DBB90FU;
        private const uint BeardGridID = 0x05DBCF21U;
        private const uint BodyHairStarID = 0x05DBB945U;
        private const uint BodyHairGridID = 0x05DBB941U;

        // EA's custom content badge inside each CAS cell.
        private const uint ItemCustomIconID = 35U;

        private static readonly FieldInfo CustomControlLoadField =
            typeof(UIManager).GetField("CustomControlLoad", BindingFlags.Static | BindingFlags.NonPublic);

        private static readonly UIEventHandler<UIEventArgs> CustomControlLoadHandler =
            new UIEventHandler<UIEventArgs>(OnCustomControlLoad);

        private static readonly List<FilterBinding> Bindings = new List<FilterBinding>();

        private static bool sAttached;

        private sealed class FilterBinding
        {
            public WindowBase Root;
            public Button Star;
            public ItemGrid Grid;

            // The full style grid, saved while "custom content only" is on.
            public List<ItemGridCellItem> FullItems;
        }

        public static void Attach()
        {
            if (sAttached || CustomControlLoadField == null)
            {
                return;
            }

            // Remove then add, so we are never subscribed twice.
            Delegate current = CustomControlLoadField.GetValue(null) as Delegate;
            current = Delegate.Remove(current, CustomControlLoadHandler);
            current = Delegate.Combine(current, CustomControlLoadHandler);
            CustomControlLoadField.SetValue(null, current);

            sAttached = true;
        }

        private static void OnCustomControlLoad(WindowBase sender, UIEventArgs args)
        {
            try
            {
                // Only the Beard and Body Hair panels. Hair, the coat panels and Eyebrows have
                // a star and a grid with the same IDs, and were bound too: on Hair, opening the
                // filter list kept the tiles of the page on screen and closing it put those
                // tiles back, even when the pager had gone to another page meanwhile. This
                // event comes for every custom control of the game, so the panel type is
                // checked before anything else is done.
                WindowBase root = args != null ? args.SourceWindow : null;
                if (!(root is CASBeard) && !(root is CASBodyHair))
                {
                    return;
                }

                // Wait one task so EA finishes its own Init before we look for the controls.
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    try
                    {
                        TryBind(root);
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("CASBeardBodyHairCustomFilterBridge.TryBind", bcError);
                    }
                }));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASBeardBodyHairCustomFilterBridge.OnCustomControlLoad", bcError);
            }
        }

        private static void TryBind(WindowBase root)
        {
            if (root == null || root.Disposed)
            {
                return;
            }
            if (root is CASBeard)
            {
                TryBind(root, BeardStarID, BeardGridID);
            }
            else
            {
                TryBind(root, BodyHairStarID, BodyHairGridID);
            }
        }

        private static bool TryBind(WindowBase root, uint starId, uint gridId)
        {
            Button star = root.GetChildByID(starId, true) as Button;
            ItemGrid grid = root.GetChildByID(gridId, true) as ItemGrid;
            if (star == null || grid == null)
            {
                return false;
            }

            FilterBinding existing = FindBinding(star);
            if (existing != null)
            {
                existing.Root = root;
                existing.Grid = grid;
                return true;
            }

            FilterBinding binding = new FilterBinding();
            binding.Root = root;
            binding.Star = star;
            binding.Grid = grid;
            Bindings.Add(binding);

            // EA subscribed during Init, so EA still filters the colors first,
            // then we filter the style grid.
            star.Click -= OnStarClick;
            star.Click += OnStarClick;
            root.Detach -= OnTargetDetach;
            root.Detach += OnTargetDetach;
            return true;
        }

        // Compared with ==, which compares the game's window handles: the game can hand
        // back the same button as a new C# object, so ReferenceEquals could miss it.
        private static FilterBinding FindBinding(WindowBase star)
        {
            foreach (FilterBinding binding in Bindings)
            {
                if (binding != null && binding.Star == star)
                {
                    return binding;
                }
            }
            return null;
        }

        private static void OnStarClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            try
            {
                FilterBinding binding = FindBinding(sender);
                if (binding == null || binding.Grid == null || binding.Star == null)
                {
                    return;
                }

                // Beard in pages (BetterCASBeardPages.cs): the star filters the whole list there,
                // not only the tiles of the page on screen.
                if (BetterCASFacePanels.BeardStarClicked(binding.Grid))
                {
                    binding.FullItems = null;
                    return;
                }

                if (binding.Star.Selected)
                {
                    ApplyCustomOnly(binding);
                }
                else
                {
                    RestoreAll(binding);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASBeardBodyHairCustomFilterBridge.OnStarClick", bcError);
            }
        }

        private static void ApplyCustomOnly(FilterBinding binding)
        {
            List<ItemGridCellItem> current = binding.Grid.Items;
            binding.FullItems = new List<ItemGridCellItem>(current);

            // The first tile is EA's "none" tile (no beard, no body hair): it always stays,
            // as in the Beard pages, so the Sim can still be shaved with the star on.
            List<ItemGridCellItem> custom = new List<ItemGridCellItem>();
            for (int i = 0; i < current.Count; i++)
            {
                if (i == 0 || IsCustomContentCell(current[i]))
                {
                    custom.Add(current[i]);
                }
            }
            RebuildGrid(binding.Grid, custom);
        }

        private static void RestoreAll(FilterBinding binding)
        {
            List<ItemGridCellItem> full = binding.FullItems;
            binding.FullItems = null;
            if (full == null)
            {
                return;
            }
            // Body Hair: EA lists the grid again when another body part is picked, with the
            // star still on. The saved tiles are then those of the other body part, so EA's
            // new list is left as it is. The first tile is always kept by the filter, so it
            // tells whether the grid is still the filtered one.
            List<ItemGridCellItem> now = binding.Grid.Items;
            if (full.Count > 0 && (now.Count == 0 || now[0].mWin != full[0].mWin))
            {
                return;
            }
            RebuildGrid(binding.Grid, full);
        }

        // EA already decides whether a style is custom content and gives it to the badge
        // (child 35, a CustomContentIcon) as its content type. The badge window itself is
        // always visible (EA only shows or hides the small icons inside it), so testing its
        // visibility called every tile custom content and the star kept them all. The
        // badge's content type is judged the way EA's star judges the colors.
        private static bool IsCustomContentCell(ItemGridCellItem item)
        {
            if (item.mWin == null)
            {
                return false;
            }
            CustomContentIcon customIcon = item.mWin.GetChildByID(ItemCustomIconID, true) as CustomContentIcon;
            return customIcon != null && UIUtils.IsCustomFiltered(customIcon.ContentType);
        }

        // Replaces the grid items and keeps the selected item selected.
        private static void RebuildGrid(ItemGrid grid, List<ItemGridCellItem> items)
        {
            if (grid == null || items == null)
            {
                return;
            }

            List<ItemGridCellItem> oldItems = grid.Items;
            int selectedIndex = grid.SelectedItem;
            WindowBase selectedWindow = selectedIndex >= 0 && selectedIndex < oldItems.Count
                ? oldItems[selectedIndex].mWin : null;

            grid.Clear();

            int newSelectedIndex = -1;
            for (int i = 0; i < items.Count; i++)
            {
                grid.AddItem(items[i]);
                if (selectedWindow != null && selectedWindow == items[i].mWin)
                {
                    newSelectedIndex = i;
                }
            }
            grid.SelectedItem = newSelectedIndex;
        }

        private static void OnTargetDetach(WindowBase sender, UIEventArgs args)
        {
            WindowBase root = args != null && args.SourceWindow != null ? args.SourceWindow : sender;
            if (root != null)
            {
                root.Detach -= OnTargetDetach;
            }

            for (int i = Bindings.Count - 1; i >= 0; i--)
            {
                FilterBinding binding = Bindings[i];
                if (binding != null && binding.Root == root)
                {
                    if (binding.Star != null)
                    {
                        binding.Star.Click -= OnStarClick;
                    }
                    Bindings.RemoveAt(i);
                }
            }
        }
    }
}
