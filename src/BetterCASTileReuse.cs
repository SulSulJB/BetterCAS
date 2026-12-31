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
     * Tile reuse for the paged panels (Eyebrows, Beard), the way the Hair catalog does it.
     *
     * Making a tile (EA's GenericCasItem layout) is what costs time when a page changes:
     * about 12 ms each. When the page on screen and the next one have the same size, the
     * tiles on screen are kept and only what they show changes: the picture, the custom
     * content mark, the name under the mouse and the item behind the tile. A longer page
     * gets its missing tiles made as usual; a shorter page, another number of rows or of
     * columns, or anything unexpected rebuilds the page the way it was done before.
     *
     * Two parts in this file:
     *   - BetterCASTileReuse: the checks and the loop, for any grid of tiles;
     *   - the Eyebrows and Beard part of BetterCASFacePanels (same class, own file): what
     *     an eyebrow tile and a beard tile show, the same steps as EA's own
     *     CASEyebrows.AddPresetGridItem and CASBeard.AddBeardTypeGridItem.
     */
    internal static class BetterCASTileReuse
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const uint ThumbnailId = 32U;      // the picture of a GenericCasItem tile
        private const uint ContentIconId = 35U;    // its content mark

        private static readonly FieldInfo NativeGridField = typeof(ItemGrid).GetField("mGrid", InstanceFlags);
        private static readonly PropertyInfo ColumnsProperty = typeof(ItemGrid).GetProperty("EntriesCountI", InstanceFlags);

        // Shows the entry "index" of the caller's list in an existing tile. tag: the item
        // the grid then gives for that tile. false: the page must be rebuilt.
        internal delegate bool ShowInTile(WindowBase tile, int index, out object tag);

        // The entries from..to go into the tiles already on screen. Returns the place of
        // the first entry that still needs a new tile ("to" when every one found a tile),
        // or -1 when the page must be rebuilt (nothing is then lost: the caller clears the
        // grid and makes the page as before).
        internal static int Reuse(ItemGrid grid, int from, int to, ShowInTile show)
        {
            try
            {
                if (grid == null || grid.Disposed || show == null || to <= from
                    || (object)NativeGridField == null || (object)ColumnsProperty == null
                    || grid.HasTempItem || grid.HorizontalScrolling)
                {
                    return -1;
                }
                Grid nativeGrid = NativeGridField.GetValue(grid) as Grid;
                if (nativeGrid == null)
                {
                    return -1;
                }
                int columns = (int)ColumnsProperty.GetValue(grid, null);
                List<ItemGridCellItem> tiles = grid.Items;
                int count = tiles != null ? tiles.Count : 0;
                if (columns <= 0 || count == 0 || count > to - from || count != grid.Count)
                {
                    return -1;
                }
                for (int k = 0; k < count; k++)
                {
                    // Each tile in the cell its place says: no hole in the page.
                    if (tiles[k].mWin == null || nativeGrid.GetCellWindow(k % columns, k / columns) != tiles[k].mWin)
                    {
                        return -1;
                    }
                }
                for (int k = 0; k < count; k++)
                {
                    object tag;
                    if (!show(tiles[k].mWin, from + k, out tag))
                    {
                        return -1;
                    }
                    nativeGrid.CellTags[k % columns, k / columns] = tag;
                }
                return from + count;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASTileReuse.Reuse", bcError);
                return -1;
            }
        }

        // The picture of a tile. false: the tile is not made the way EA's tiles are.
        internal static bool SetPicture(WindowBase tile, ThumbnailKey key)
        {
            Window thumbnail = tile != null ? tile.GetChildByID(ThumbnailId, true) as Window : null;
            ImageDrawable drawable = thumbnail != null ? thumbnail.Drawable as ImageDrawable : null;
            if (drawable == null)
            {
                return false;
            }
            drawable.Image = UIManager.GetCASThumbnailImage(key);
            thumbnail.Visible = true;
            thumbnail.Invalidate();
            return true;
        }

        // The content mark of a tile (EA's CustomContentIcon), or null.
        internal static CustomContentIcon ContentIcon(WindowBase tile)
        {
            return tile != null ? tile.GetChildByID(ContentIconId, true) as CustomContentIcon : null;
        }
    }

    internal static partial class BetterCASFacePanels
    {
        private sealed partial class Context
        {
            // The size of the page whose tiles are in the grid (0: none yet).
            public int TileColumns;
            public int TileRows;
        }

        // The tiles on screen take the entries from..to of the panel's list. Returns what
        // BetterCASTileReuse.Reuse returns: the first entry still to make, or -1 (rebuild).
        private static int ReusePageTiles(Context context, int columns, int rows, int from, int to)
        {
            try
            {
                ItemGrid grid = context.Grid;
                if (!context.Brows || context.TileColumns != columns || context.TileRows != rows
                    || grid.VisibleColumns != (uint)columns || grid.VisibleRows != (uint)rows)
                {
                    return -1;   // a face panel, or another page size: the page is rebuilt
                }
                if (context.Beard)
                {
                    return ReuseBeardTiles(context, from, to);
                }
                return ReuseBrowTiles(context, from, to);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.ReusePageTiles", bcError);
                return -1;
            }
        }

        // ---------------------------------------------------------------- eyebrows

        private static int ReuseBrowTiles(Context context, int from, int to)
        {
            List<BrowEntry> list = context.BrowList;
            if (list == null || to > list.Count)
            {
                return -1;
            }
            return BetterCASTileReuse.Reuse(context.Grid, from, to,
                delegate(WindowBase tile, int index, out object tag)
                {
                    BrowEntry entry = list[index];
                    tag = entry.Preset;
                    return ShowBrowInTile(tile, entry);
                });
        }

        // What EA's CASEyebrows.AddPresetGridItem puts in a new tile.
        private static bool ShowBrowInTile(WindowBase tile, BrowEntry entry)
        {
            CASPartPreset preset = entry.Preset;
            if (tile == null || preset == null)
            {
                return false;
            }
            if (!BetterCASTileReuse.SetPicture(tile, new ThumbnailKey(preset.mPart.Key,
                preset.mPresetId == uint.MaxValue ? -1 : (int)preset.mPresetId,
                (uint)preset.mPart.BodyType, (uint)preset.mPart.AgeGenderSpecies, (ThumbnailSize)1)))
            {
                return false;
            }
            tile.TooltipText = CASUtils.PartDataGetName(preset.mPart.Key);
            CustomContentIcon mark = BetterCASTileReuse.ContentIcon(tile);
            if (mark != null)
            {
                mark.ContentType = UIUtils.GetCustomContentType(entry.Part.Key, preset.mPresetId);
            }
            return true;
        }

        // ---------------------------------------------------------------- beards

        private static int ReuseBeardTiles(Context context, int from, int to)
        {
            List<CASPart> list = context.BeardList;
            if (list == null || to > list.Count || context.BeardPanel == null)
            {
                return -1;
            }
            // "No beard" keeps the picture of the tile's layout: a page that has it, on
            // screen or next, is rebuilt (it is always the first page).
            ResourceKey none = InvalidBeard(context.BeardPanel).Key;
            for (int i = from; i < to; i++)
            {
                if (list[i].Key == none)
                {
                    return -1;
                }
            }
            foreach (ItemGridCellItem item in context.Grid.Items)
            {
                if (!(item.mTag is CASPart) || ((CASPart)item.mTag).Key == none)
                {
                    return -1;
                }
            }
            return BetterCASTileReuse.Reuse(context.Grid, from, to,
                delegate(WindowBase tile, int index, out object tag)
                {
                    CASPart part = list[index];
                    tag = part;
                    return ShowBeardInTile(tile, part);
                });
        }

        // What EA's CASBeard.AddBeardTypeGridItem puts in a new tile (for a real beard).
        private static bool ShowBeardInTile(WindowBase tile, CASPart part)
        {
            if (tile == null)
            {
                return false;
            }
            if (!BetterCASTileReuse.SetPicture(tile, new ThumbnailKey(part.Key,
                (uint)part.BodyType, (uint)part.AgeGenderSpecies, (ThumbnailSize)1)))
            {
                return false;
            }
            tile.TooltipText = CASUtils.PartDataGetName(part.Key);
            CustomContentIcon mark = BetterCASTileReuse.ContentIcon(tile);
            if (mark != null)
            {
                uint presetId = CASUtils.PartDataGetPresetId(part.Key, 0U);
                mark.ContentType = UIUtils.GetCASCustomContentType(part.Key, presetId);
            }
            return true;
        }
    }
}
