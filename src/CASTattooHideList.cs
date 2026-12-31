// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.SimIFace.CustomContent;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Tattoos: right-click a tattoo in the catalog to hide it (HideList).
     *
     * EA routes clicks on the tattoo catalog through its grid's ItemClicked event
     * (CASTattoo.OnPartsGridSelect). A MouseDown on the tile never arrives, which
     * is why the old version never reacted. Like Makeup, BetterCAS replaces EA's
     * subscriber with its own: left click goes to EA unchanged, right click hides.
     *
     * Layers, colors and EA's selection are not changed.
     */
    [TypePatch(typeof(CASTattoo))]
    public class CASTattooPatch_HideList
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo FilterField = typeof(CASTattoo).GetField("mContentTypeFilter", InstanceFlags);
        private static readonly FieldInfo TattooGridField = typeof(CASTattoo).GetField("mTattooGrid", InstanceFlags);
        private static readonly MethodInfo PopulateMethod = typeof(CASTattoo).GetMethod("PopulateTattooGrid", InstanceFlags, null, new Type[] { typeof(bool), typeof(bool) }, null);
        private static readonly MethodInfo NativeClickMethod = typeof(CASTattoo).GetMethod("OnPartsGridSelect", InstanceFlags, null,
            new Type[] { typeof(ItemGrid), typeof(ItemGridCellClickEvent) }, null);

        // EA's own click delegate, so a left click keeps EA's exact behavior.
        private static CASTattoo sBoundOwner;
        private static ItemGrid sBoundGrid;
        private static Delegate sNativeClickHandler;
        private static bool sIntercepted;

        // Replaces EA CASTattoo.AddPartsGridItem: same tile, minus hidden tattoos.
        private bool AddPartsGridItem(ItemGrid catalog, ResourceKey layoutKey, CASPart part, ResourceKeyContentCategory contentType)
        {
            CASTattoo owner = (CASTattoo)(object)this;
            BindRightClick(owner);

            if (part.Key != ResourceKey.kInvalidResourceKey)
            {
                // Recover saved hidden-item thumbnails, then skip hidden tattoos.
                BetterCASHideListData.ObserveCatalogPart(part);
                if (BetterCASHideListData.IsHiddenInCatalog(part.Key))
                {
                    return false;
                }
            }

            Layout layout = UIManager.LoadLayout(layoutKey);
            WindowBase win = layout != null ? layout.GetWindowByExportID(1) : null;
            if (win == null)
            {
                return false;
            }

            if (part.Key != ResourceKey.kInvalidResourceKey)
            {
                if (UIUtils.IsContentTypeDisabled(contentType))
                {
                    return false;
                }

                CatalogProductFilter filter = FilterField != null ? FilterField.GetValue(owner) as CatalogProductFilter : null;
                bool enableFilter = false;
                if (filter != null && !filter.ObjectMatchesFilter(part, ref enableFilter))
                {
                    catalog.Tag = IsTagTrue(catalog) || enableFilter;
                    return false;
                }

                Window thumbnail = win.GetChildByID(32U, true) as Window;
                ImageDrawable drawable = thumbnail != null ? thumbnail.Drawable as ImageDrawable : null;
                if (drawable != null)
                {
                    ThumbnailKey key = new ThumbnailKey(part.Key, (int)CASUtils.PartDataGetPresetId(part.Key, 0U),
                        (uint)part.BodyType, (uint)part.AgeGenderSpecies, ThumbnailSize.Large);
                    drawable.Image = UIManager.GetCASThumbnailImage(key);
                    thumbnail.Invalidate();
                }

                CustomContentIcon icon = win.GetChildByID(35U, true) as CustomContentIcon;
                if (icon != null)
                {
                    icon.ContentType = contentType;
                }
                win.TooltipText = CASUtils.PartDataGetName(part.Key);

                if (Responder.Instance.CASModel.ActiveWardrobeContains(part))
                {
                    WindowBase wardrobe = win.GetChildByID(41U, true);
                    if (wardrobe != null)
                    {
                        wardrobe.Visible = true;
                    }
                }
                catalog.Tag = IsTagTrue(catalog) || enableFilter;
            }

            catalog.AddItem(new ItemGridCellItem(win, part));
            return true;
        }

        private static bool IsTagTrue(ItemGrid catalog)
        {
            return catalog.Tag is bool && (bool)catalog.Tag;
        }

        // Replaces (never adds next to) EA's click subscriber on the tattoo grid.
        private static void BindRightClick(CASTattoo owner)
        {
            ItemGrid grid = TattooGridField != null ? TattooGridField.GetValue(owner) as ItemGrid : null;
            if (grid == null || NativeClickMethod == null)
            {
                return;
            }

            // A rebuilt CAS may use a new grid: give the old one its EA handler back.
            if (!ReferenceEquals(sBoundGrid, grid))
            {
                if (sBoundGrid != null && sIntercepted)
                {
                    try
                    {
                        sBoundGrid.ItemClicked -= OnTattooGridClicked;
                        EventInfo oldEvent = typeof(ItemGrid).GetEvent("ItemClicked");
                        if (oldEvent != null && sNativeClickHandler != null)
                        {
                            oldEvent.AddEventHandler(sBoundGrid, sNativeClickHandler);
                        }
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("CASTattooHideList.BindRightClick", bcError);
                    }
                }
                sBoundGrid = grid;
                sNativeClickHandler = null;
                sIntercepted = false;
            }
            sBoundOwner = owner;
            if (sIntercepted)
            {
                return;
            }

            // If EA's handler cannot be removed, do nothing: a second subscriber
            // would make a right-click also put the tattoo on.
            EventInfo itemEvent = typeof(ItemGrid).GetEvent("ItemClicked");
            if (itemEvent == null)
            {
                return;
            }
            try
            {
                Delegate handler = Delegate.CreateDelegate(itemEvent.EventHandlerType, owner, NativeClickMethod);
                itemEvent.RemoveEventHandler(grid, handler);
                sNativeClickHandler = handler;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASTattooHideList.BindRightClick", bcError);
                return;
            }

            sIntercepted = true;
            grid.ItemClicked -= OnTattooGridClicked;
            grid.ItemClicked += OnTattooGridClicked;
        }

        // Left click goes to EA only; right click goes to the HideList only.
        private static void OnTattooGridClicked(ItemGrid sender, ItemGridCellClickEvent args)
        {
            if (sender == null)
            {
                return;
            }
            if (args.mButton != MouseKeys.kMouseRight)
            {
                // EA's own handler, called as the grid would call it (not through
                // reflection, which another mod's replacement of that method can make
                // fail). Its errors are written in the error log: EA's handler is off the
                // grid while this one is on it.
                try
                {
                    ItemGrid.ItemGridItemClickedEventHandler native = sNativeClickHandler as ItemGrid.ItemGridItemClickedEventHandler;
                    if (native != null)
                    {
                        native(sender, args);
                    }
                    else if (sNativeClickHandler != null)
                    {
                        sNativeClickHandler.DynamicInvoke(new object[] { sender, args });
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASTattooHideList.OnTattooGridClicked", bcError);
                }
                return;
            }

            if (!(args.mTag is CASPart))
            {
                return;
            }
            CASPart part = (CASPart)args.mTag;
            if (part.Key == ResourceKey.kInvalidResourceKey || BetterCASHideListData.IsHidden(part.Key))
            {
                return;
            }
            BetterCASHideListData.Register(part);
            Audio.StartSound("ui_tertiary_button");

            // Rebuild after the click has finished.
            CASTattoo owner = sBoundOwner;
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                try
                {
                    if (owner != null && PopulateMethod != null)
                    {
                        BetterCASCall.Invoke(PopulateMethod, owner, new object[] { false, false });
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASTattooHideList.OnTattooGridClicked", bcError);
                    // The panel may have closed in the meantime.
                }
            }));
        }
    }
}
