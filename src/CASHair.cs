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
using Sims3.SimIFace.CustomContent;
using Sims3.UI;
using Sims3.UI.CAS;
using Sims3.UI.Store;

namespace BetterCAS
{
    /*
     * Hair screen: pagination of the hairstyle / hat catalog.
     *
     * - Only mHairTypesGrid (hairstyles / hats) is paginated: 4 x 4 = 16 per page,
     *   and only the current page's windows and thumbnails are created.
     * - mHairStylesGrid (EA's hair COLOR presets) and the advanced hair color
     *   dialog are never touched.
     * - Opens on the page of the worn hairstyle / hat.
     * - Hats: optional compact mode (one tile per hat model).
     * - Right-click hides an item (HideList).
     * - Each hairstyle / hat is read once and kept in memory, so reopening
     *   Hair or Hats does not read everything again.
     * - Shortly after a page is shown, the thumbnails of the next and previous
     *   pages are requested, so turning the page is faster.
     *
     * Helper names must never match an EA CASHair method with the same
     * parameters: MonoPatcher would replace EA's method with ours.
     */
    [TypePatch(typeof(CASHair))]
    public class CASHairPatch_Pagination
    {
        // Catalog size, chosen by the player with two buttons and capped by what fits on
        // the screen (BetterCASHairSize.MaxColumns / MaxRows):
        //   - columns, button 0x0BCA2008 at the top right of the panel;
        //   - rows, button 0x0BCA2009 left of the pager.
        // Both choices are kept for every game (BetterCASSettings), and saved with the game.
        // 4 x 4 = EA's layout.
        private const int MinSize = 4;
        private const uint ColumnsButtonControlID = 0x0BCA2008U;
        private const uint RowsButtonControlID = 0x0BCA2009U;
        [PersistableStatic]
        private static int sHairColumns = MinSize;
        [PersistableStatic]
        private static int sHairRows = MinSize;
        private static int HairColumns { get { return ClampSize(sHairColumns, BetterCASHairSize.MaxColumns); } }
        private static int HairRows
        {
            get
            {
                int max = BetterCASHairSize.MaxRows;
                if (max < MinSize)
                {
                    // A screen too short for 4 rows: as many as fit (see FewestRows).
                    return max;
                }
                return ClampSize(sHairRows, max);
            }
        }

        // The fewest rows: 4, or less on a screen too short for 4 (the panel then stays
        // above CAS's bottom bar, as in Clothing). The player's choice is kept for a
        // taller screen.
        private static int FewestRows { get { return Math.Min(MinSize, BetterCASHairSize.MaxRows); } }
        private static int ItemsPerPage { get { return HairColumns * HairRows; } }

        // The sizes the player chose, whatever the screen shows: BetterCASSettings keeps
        // them for every game.
        internal static int ChosenColumns
        {
            get { return sHairColumns; }
            set { sHairColumns = value; }
        }

        internal static int ChosenRows
        {
            get { return sHairRows; }
            set { sHairRows = value; }
        }

        // The page size the player chose, for the warm-up before Hair has ever opened
        // (the screen limits are only known then): the saved choice, at most 8 x 8.
        internal static int WarmupPageSize
        {
            get { return Math.Min(8, Math.Max(MinSize, sHairColumns)) * Math.Min(8, Math.Max(MinSize, sHairRows)); }
        }

        private static int ClampSize(int value, int max)
        {
            if (max < MinSize)
            {
                max = MinSize;
            }
            return value < MinSize ? MinSize : (value > max ? max : value);
        }

        // ---------------------------------------------------------------- geometry (scaled for UI-scale mods)

        // The white catalog frame ends 8 px under the pager (456 -> 434 in the LAYO);
        // everything under it moves up by the same amount. The rear CASPhysical
        // "Long" panel has its divider in its fixed bottom part, so shortening the
        // panel by 22 px moves the divider up by 22 px too.
        private const float CatalogTrimBase = 22f;

        // Hats use exactly the same heights as Hair, so nothing jumps when switching.
        private const float HatMatchNormalBase = 30f;

        private static float HairColorPanelY { get { return BCScale.S(606f - CatalogTrimBase); } }
        private static float HatColorPanelY { get { return BCScale.S(576f - CatalogTrimBase + HatMatchNormalBase); } }

        // Hat custom window height (EA uses 642 / 621; BetterCAS adds the taller catalog).
        private static float HatPanelHeightWithScrollbars { get { return BCScale.S(754f - CatalogTrimBase + HatMatchNormalBase); } }
        private static float HatPanelHeightWithoutScrollbars { get { return BCScale.S(733f - CatalogTrimBase + HatMatchNormalBase); } }

        private static float HairPhysicalPanelHeight { get { return BCScale.S(783f - CatalogTrimBase); } }
        private static float HairCategoryButtonsCenterX { get { return BCScale.S(263f); } }

        // ---------------------------------------------------------------- control ids

        private const uint FirstPageButtonControlID = 0x0BCA2002U;
        private const uint PreviousPageButtonControlID = 0x0BCA2003U;
        private const uint NextPageButtonControlID = 0x0BCA2004U;
        private const uint LastPageButtonControlID = 0x0BCA2005U;
        private const uint PageTextControlID = 0x0BCA2006U;
        private const uint CompactHatButtonControlID = 0x0BCA2007U;

        // Old divider overlays, kept in the LAYO but always hidden.
        private static readonly uint[] LegacyDividerIds = new uint[] { 0x0BCA2101U, 0x0BCA2102U, 0x0BCA2103U };

        private const uint CatalogPanelControlID = 0x05DBCF23U;
        private const uint PhysicalLongPanelControlID = 0x05DB9D00U;
        private const uint PhysicalShortPanelControlID = 0x05DB9D01U;
        private const uint HairCategoryButtonControlID = 0x05DBB905U;
        private const uint HatCategoryButtonControlID = 0x05DBB906U;

        // EA hair color action buttons.
        private const uint ColorDeleteButtonControlID = 0x05DBB903U;
        private const uint ColorShareButtonControlID = 0x05DBB90EU;
        private const uint ColorButtonControlID = 0x05DBB950U;

        // ---------------------------------------------------------------- text

        private const string CompactHatsOnKey = "BetterCAS/Tooltip/Hair:CompactHatsOn";
        private const string CompactHatsOffKey = "BetterCAS/Tooltip/Hair:CompactHatsOff";
        // Same texts as the Clothing catalog.
        private const string ColumnsTooltipKey = "BetterCAS/Tooltip/Clothing:ItemsPerRow";
        private const string ColumnsMessageKey = "BetterCAS/Notification/Clothing:ItemsPerRow";
        private const string RowsTooltipKey = "BetterCAS/Tooltip/Clothing:Rows";
        private const string RowsMessageKey = "BetterCAS/Notification/Clothing:Rows";

        // ---------------------------------------------------------------- EA members

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo HairTypesGridField = typeof(CASHair).GetField("mHairTypesGrid", InstanceFlags);
        private static readonly FieldInfo HairStylesGridField = typeof(CASHair).GetField("mHairStylesGrid", InstanceFlags);
        private static readonly FieldInfo HairColorPanelField = typeof(CASHair).GetField("mHairColorPanel", InstanceFlags);
        private static readonly FieldInfo HatsCustomWindowField = typeof(CASHair).GetField("mHatsCustomWindow", InstanceFlags);
        private static readonly FieldInfo PartsListField = typeof(CASHair).GetField("mPartsList", InstanceFlags);
        private static readonly FieldInfo HairTypeField = typeof(CASHair).GetField("mHairType", InstanceFlags);
        private static readonly FieldInfo ContentTypeFilterField = typeof(CASHair).GetField("mContentTypeFilter", InstanceFlags);
        private static readonly FieldInfo SortButtonField = typeof(CASHair).GetField("mSortButton", InstanceFlags);
        private static readonly FieldInfo SaveButtonField = typeof(CASHair).GetField("mSaveButton", InstanceFlags);
        private static readonly FieldInfo DesignButtonField = typeof(CASHair).GetField("mDesignButton", InstanceFlags);
        private static readonly FieldInfo HatsShareButtonField = typeof(CASHair).GetField("mHatsShareButton", InstanceFlags);
        private static readonly FieldInfo HatsDeleteButtonField = typeof(CASHair).GetField("mHatsDeleteButton", InstanceFlags);
        private static readonly FieldInfo SavedPresetIdField = typeof(CASHair).GetField("mSavedPresetId", InstanceFlags);
        private static readonly FieldInfo UndoOnDeleteField = typeof(CASHair).GetField("mUndoOnDelete", InstanceFlags);

        private static readonly MethodInfo GetWornPartMethod = typeof(CASHair).GetMethod("GetWornPart", InstanceFlags);
        private static readonly MethodInfo AddHairTypeGridItemMethod = typeof(CASHair).GetMethod("AddHairTypeGridItem", InstanceFlags);
        private static readonly MethodInfo OriginalBuyButtonClickMethod = typeof(CASHair).GetMethod("OnBuyButtonClick", InstanceFlags);
        private static readonly MethodInfo OriginalBuyFocusAcquiredMethod = typeof(CASHair).GetMethod("OnBuyButtonFocusAcquired", InstanceFlags);
        private static readonly MethodInfo OriginalBuyFocusLostMethod = typeof(CASHair).GetMethod("OnBuyButtonFocusLost", InstanceFlags);
        private static readonly MethodInfo StoreTooltipMethod = typeof(CASHair).GetMethod("StoreItemCreateTooltip", InstanceFlags);

        private static readonly FieldInfo PhysicalSingletonField = typeof(CASPhysical).GetField("gSingleton", StaticFlags);
        private static readonly MethodInfo SetShortPanelHeightMethod = typeof(CASPhysical).GetMethod(
            "SetShortPanelHeight", InstanceFlags, null, new Type[] { typeof(float) }, null);

        // ItemGrid wraps a native Grid that must be refreshed when the visible
        // catalog is rebuilt in place.
        private static readonly FieldInfo NativeGridField = typeof(ItemGrid).GetField("mGrid", InstanceFlags);

        // ---------------------------------------------------------------- catalog entries

        private enum EntryKind
        {
            Preset,
            FeaturedStore,
            TempHat
        }

        // Lightweight entry: the window is only created when its page is shown.
        private sealed class HairCatalogEntry
        {
            public EntryKind Kind;
            public CASPartPreset Preset;
            public IFeaturedStoreItem FeaturedStoreItem;

            // "In the Sim's wardrobe" icon: checked only for the tiles really shown.
            private bool mWardrobeKnown;
            private bool mIsWardrobePart;

            public bool IsWardrobePart
            {
                get
                {
                    if (!mWardrobeKnown)
                    {
                        mWardrobeKnown = true;
                        mIsWardrobePart = Responder.Instance.CASModel.ActiveWardrobeContains(Preset.mPart);
                    }
                    return mIsWardrobePart;
                }
            }

            public static HairCatalogEntry FromPreset(CASPartPreset preset)
            {
                HairCatalogEntry result = new HairCatalogEntry();
                result.Kind = EntryKind.Preset;
                result.Preset = preset;
                return result;
            }

            public static HairCatalogEntry FromFeatured(IFeaturedStoreItem item)
            {
                HairCatalogEntry result = new HairCatalogEntry();
                result.Kind = EntryKind.FeaturedStore;
                result.FeaturedStoreItem = item;
                return result;
            }

            public static HairCatalogEntry TempHat()
            {
                HairCatalogEntry result = new HairCatalogEntry();
                result.Kind = EntryKind.TempHat;
                return result;
            }
        }

        // ---------------------------------------------------------------- paging state

        private static CASHair sBoundController;
        private static ItemGrid sBoundGrid;

        // The catalog's grid, for the hearts of the favorites (BetterCASFavorites.cs).
        internal static ItemGrid FavoritesGrid
        {
            get { return sBoundGrid; }
        }

        private static Button sFirstPageButton;
        private static Button sPreviousPageButton;
        private static Button sNextPageButton;
        private static Button sLastPageButton;
        private static Text sPageText;

        private static List<HairCatalogEntry> sEntries = new List<HairCatalogEntry>();
        private static int sCurrentPage;
        private static int sTotalPages;
        private static int sWornEntryIndex = -1;

        private static bool sCompactHats = true;
        private static Button sCompactHatButton;
        private static Button sColumnsButton;
        private static Button sRowsButton;

        // ================================================================ hairstyle data cache (Hair mode)

        private sealed class HairPartInfo
        {
            public ResourceKeyContentCategory ContentType;
            public string DefaultPreset;
            public bool DefaultIsNative;
            public CASPartPreset Candidate;

            // Hats only: their variants, read again when their number changes
            // (a style saved or deleted in Create-a-Style).
            public List<HatVariant> Variants;
            public uint VariantSourceCount;
        }

        private sealed class HatVariant
        {
            public uint Index;
            public CASPartPreset Preset;
            public ResourceKeyContentCategory ContentType;
        }

        private static List<HatVariant> GetHatVariants(CASPart part, HairPartInfo info)
        {
            uint count = CASUtils.PartDataNumPresets(part.Key);
            if (info.Variants != null && info.VariantSourceCount == count)
            {
                return info.Variants;
            }

            List<HatVariant> variants = new List<HatVariant>();
            for (uint index = 0U; index < count; index++)
            {
                uint presetId = CASUtils.PartDataGetPresetId(part.Key, index);
                CASPartPreset preset = new CASPartPreset(part, presetId, CASUtils.PartDataGetPreset(part.Key, index));
                if (!preset.Valid)
                {
                    continue;
                }
                HatVariant variant = new HatVariant();
                variant.Index = index;
                variant.Preset = preset;
                variant.ContentType = UIUtils.GetCustomContentType(part.Key, presetId);
                variants.Add(variant);
            }
            info.Variants = variants;
            info.VariantSourceCount = count;
            return variants;
        }

        private const int MaxHairPartCache = 6000;

        private static readonly Dictionary<ResourceKey, HairPartInfo> sHairPartCache = new Dictionary<ResourceKey, HairPartInfo>();

        // The design texts kept for the next Create-a-Sim, at the most (characters, two bytes
        // each: 16 MB). Above that they are let go when Create-a-Sim closes.
        private const int MaxKeptDesignText = 8000000;

        // Create-a-Sim is closing: what was read of the hairstyles stays only while it is small
        // (the next Create-a-Sim opens faster). With thousands of custom hairstyles and hats,
        // their texts filled the game's script memory for the rest of the session (2.2.1).
        internal static void BetterTrimHairTexts()
        {
            long length = 0L;
            foreach (KeyValuePair<ResourceKey, HairPartInfo> pair in sHairPartCache)
            {
                HairPartInfo info = pair.Value;
                if (info.DefaultPreset != null)
                {
                    length += info.DefaultPreset.Length;
                }
                if (info.Variants != null)
                {
                    foreach (HatVariant variant in info.Variants)
                    {
                        if (variant.Preset != null && variant.Preset.mPresetString != null)
                        {
                            length += variant.Preset.mPresetString.Length;
                        }
                    }
                }
                if (length > MaxKeptDesignText)
                {
                    sHairPartCache.Clear();
                    return;
                }
            }
        }

        // Same reads as EA's code, done once per hairstyle.
        // The design a hairstyle is put on with from the catalog (what a click on its tile
        // sends): the Favorites window's Wear does the same, so that the game treats both
        // alike (the hair colour). Null when it cannot be read.
        internal static string BetterCatalogPreset(CASPart part)
        {
            try
            {
                CASPartPreset preset = GetHairPartInfo(part).Candidate;
                return preset != null && preset.Valid ? preset.mPresetString : null;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.BetterCatalogPreset", bcError);
                return null;
            }
        }

        private static HairPartInfo GetHairPartInfo(CASPart part)
        {
            HairPartInfo info;
            if (sHairPartCache.TryGetValue(part.Key, out info))
            {
                return info;
            }

            info = new HairPartInfo();
            info.ContentType = UIUtils.GetCustomContentType(part.Key);

            ObjectDesigner.SetCASPart(part.Key);
            uint defaultPresetId = ObjectDesigner.DefaultPresetId;
            info.DefaultIsNative = defaultPresetId == uint.MaxValue;
            info.DefaultPreset = ReadDefaultPreset(part, defaultPresetId);
            info.Candidate = new CASPartPreset(part, info.DefaultPreset);

            if (sHairPartCache.Count >= MaxHairPartCache)
            {
                sHairPartCache.Clear();
            }
            sHairPartCache[part.Key] = info;
            return info;
        }

        // ObjectDesigner must already be set on this part.
        private static string ReadDefaultPreset(CASPart part, uint defaultPresetId)
        {
            string preset = ObjectDesigner.GetDesignPreset(ObjectDesigner.GetDesignPresetIndexFromId(defaultPresetId));
            if (string.IsNullOrEmpty(preset))
            {
                preset = Simulator.LoadXMLString(new ResourceKey(part.Key.InstanceId, 53690476U, part.Key.GroupId));
            }
            return preset;
        }

        // Warm-up: asks the game to draw the thumbnail this hairstyle's tile will use.
        internal static UIImage WarmupHairThumbnail(CASPart part)
        {
            CASPartPreset preset = GetHairPartInfo(part).Candidate;
            if (preset == null || !preset.Valid)
            {
                return null;
            }
            return UIManager.GetCASThumbnailImage(new ThumbnailKey(preset.mPart.Key,
                preset.mPresetId == uint.MaxValue ? -1 : (int)preset.mPresetId,
                (uint)preset.mPart.BodyType, (uint)preset.mPart.AgeGenderSpecies, (ThumbnailSize)2));
        }

        // Warm-up for a hat: its data and all its variants. False if already in memory.
        internal static bool WarmupHatPart(CASPart part)
        {
            HairPartInfo info;
            if (sHairPartCache.TryGetValue(part.Key, out info) && info.Variants != null)
            {
                return false;
            }
            GetHatVariants(part, GetHairPartInfo(part));
            return true;
        }

        // Warm-up for a hat tile: the thumbnail its compact tile will use
        // (the default preset if EA shows it, otherwise the first variant).
        internal static UIImage WarmupHatThumbnail(CASPart part)
        {
            HairPartInfo info = GetHairPartInfo(part);
            CASPartPreset preset = null;
            if (info.DefaultIsNative && info.Candidate != null && info.Candidate.Valid)
            {
                preset = info.Candidate;
            }
            else
            {
                List<HatVariant> variants = GetHatVariants(part, info);
                if (variants.Count > 0)
                {
                    preset = variants[0].Preset;
                }
            }
            if (preset == null || !preset.Valid)
            {
                return null;
            }
            return UIManager.GetCASThumbnailImage(new ThumbnailKey(preset.mPart.Key,
                preset.mPresetId == uint.MaxValue ? -1 : (int)preset.mPresetId,
                (uint)preset.mPart.BodyType, (uint)preset.mPart.AgeGenderSpecies, (ThumbnailSize)2));
        }

        // Warm-up, called a few hairstyles per frame from the first CAS screen
        // (see CASClothingCategoryPatch), so the first opening of Hair is fast.
        // Returns false if the hairstyle was already in memory.
        internal static bool WarmupHairPart(CASPart part)
        {
            if (sHairPartCache.ContainsKey(part.Key))
            {
                return false;
            }
            GetHairPartInfo(part);
            return true;
        }

        // ================================================================ hair colors (the strip under the catalog)

        /*
         * Every time Hair opens, EA rebuilds the hair color strip and reads the
         * color file of EVERY hair color preset again (game + custom colors).
         * With many custom colors this is a big part of the opening freeze.
         * The 4 colors of each preset are now read once and kept in memory.
         */
        private static readonly Dictionary<ResourceKey, Color[]> sHairColorCache = new Dictionary<ResourceKey, Color[]>();
        private static List<object> sHairColorWarmList;
        private static int sHairColorWarmIndex;

        private static Color[] GetHairPresetColors(ResourceKey colorKey)
        {
            Color[] colors;
            if (sHairColorCache.TryGetValue(colorKey, out colors))
            {
                return colors;
            }
            Sims3.Metadata.ColorInfo info = Sims3.Metadata.ColorInfo.FromResourceKey(colorKey);
            colors = info != null && info.Colors != null ? info.Colors : new Color[0];
            sHairColorCache[colorKey] = colors;
            return colors;
        }

        // EA's AddHairColorGridItem, colors from memory. EA's own method is not replaced: its
        // only caller is PopulateHairPresetsInternal, which BetterCAS replaces (see below).
        private static void AddHairColorTile(ItemGrid grid, ResourceKey layoutKey, ResourceKey colorKey, ResourceKeyContentCategory contentType)
        {
            Layout layout = UIManager.LoadLayout(layoutKey);
            WindowBase win = layout != null ? layout.GetWindowByExportID(1) : null;
            if (win == null)
            {
                return;
            }

            WindowBase swatches = win.GetChildByID(32U, true);
            Color[] colors = GetHairPresetColors(colorKey);
            if (swatches != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    WindowBase swatch = swatches.GetChildByID((uint)(48 + i), false);
                    if (swatch == null)
                    {
                        continue;
                    }
                    if (i < colors.Length)
                    {
                        swatch.Visible = true;
                        swatch.ShadeColor = colors[i];
                    }
                    else
                    {
                        swatch.Visible = false;
                    }
                }
            }

            CustomContentIcon icon = win.GetChildByID(35U, true) as CustomContentIcon;
            if (icon != null)
            {
                icon.ContentType = contentType;
            }
            grid.AddItem(new ItemGridCellItem(win, colorKey));
        }

        // ================================================================ first creation of the Hair panel

        /*
         * EA creates the Hair panel only the FIRST time Hair is clicked
         * (CASPhysical.SetState: "if the panel does not exist, Load()"). Creating it
         * loads its layout and builds the hair color strip, one tile window per hair
         * color (hundreds with custom colors): this is the freeze that happens
         * BEFORE the catalog code runs.
         *
         * - Load() below is EA's own Load, only timed.
         * - PopulateHairPresetsInternal() below builds the first color tiles at once
         *   and the rest a few per frame in the background (the strip scrolls, and
         *   the worn color is selected again when the last tile is added).
         */
        private static readonly FieldInfo HairLayoutField = typeof(CASHair).GetField("sHairLayout", StaticFlags);
        private static readonly FieldInfo HairSingletonField = typeof(CASHair).GetField("gSingleton", StaticFlags);
        private static readonly MethodInfo ReselectHairPresetMethod = typeof(CASHair).GetMethod("ReselectCurrentHairPresetItem", InstanceFlags);
        private static readonly MethodInfo SetLongPanelHeightMethod = typeof(CASPhysical).GetMethod(
            "SetLongPanelHeight", InstanceFlags, null, new Type[] { typeof(bool) }, null);

        // Replaces EA CASHair.Load: same loading, timed.
        private static void Load()
        {
            int started = System.Environment.TickCount;
            Layout layout = UIManager.LoadLayoutAndAddToWindow(ResourceKey.CreateUILayoutKey("CASHair", 0U), (UICategory)57857285);
            if (HairLayoutField != null)
            {
                HairLayoutField.SetValue(null, layout);
            }
            CASHair panel = layout != null ? layout.GetWindowByExportID(1) as CASHair : null;
            if (HairSingletonField != null)
            {
                HairSingletonField.SetValue(null, panel);
            }
            BetterCASTiming.SetStickyLine("Hair panel creation",
                unchecked(System.Environment.TickCount - started) + " ms");
        }

        // Called by the CAS loading screen: creates the Hair panel NOW (hidden, like
        // EA's own first creation) and plugs it in exactly like CASPhysical.SetState
        // does at the first Hair click (the UINodeShutdown hand-over). The first click
        // on Hair then finds the panel ready. If anything is missing, nothing is
        // created and EA's own first-click path stays as it was.
        internal static void PrecreateHairPanel()
        {
            try
            {
                if (HairSingletonField == null || PhysicalSingletonField == null)
                {
                    return;
                }
                CASPhysical physical = PhysicalSingletonField.GetValue(null) as CASPhysical;
                if (physical == null || physical.Disposed)
                {
                    return;
                }
                CASHair existing = HairSingletonField.GetValue(null) as CASHair;
                if (existing != null && !existing.Disposed)
                {
                    return;
                }
                MethodInfo setState = typeof(CASPhysical).GetMethod("SetState", InstanceFlags, null,
                    new Type[] { typeof(CASState) }, null);
                if (setState == null)
                {
                    return;
                }
                UINodeShutdownCallback handOver = (UINodeShutdownCallback)Delegate.CreateDelegate(
                    typeof(UINodeShutdownCallback), physical, setState);

                Load();
                CASHair panel = HairSingletonField.GetValue(null) as CASHair;
                if (panel != null)
                {
                    panel.UINodeShutdown += handOver;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.PrecreateHairPanel", bcError);
                // A bonus step: EA creates the panel at the first click if this failed.
            }
        }

        private const int ColorTilesFirstBatch = 12;
        private const int ColorTilesPerTick = 10;

        private static WindowBase sColorBatchHost;
        private static CASHair sColorBatchOwner;
        private static ItemGrid sColorBatchGrid;
        private static List<object> sColorBatchList;
        private static int sColorBatchIndex;
        private static ResourceKey sColorBatchLayout;

        private static void CancelColorBatch()
        {
            if (sColorBatchHost != null)
            {
                try
                {
                    sColorBatchHost.Tick -= OnColorBatchTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASHair.CancelColorBatch", bcError);
                }
            }
            sColorBatchHost = null;
            sColorBatchOwner = null;
            sColorBatchGrid = null;
            sColorBatchList = null;
        }

        // Replaces EA CASHair.PopulateHairPresetsInternal (the hair color strip).
        private void PopulateHairPresetsInternal()
        {
            CASHair owner = (CASHair)(object)this;
            ItemGrid stylesGrid = GetItemGrid(HairStylesGridField, owner);
            if (stylesGrid == null)
            {
                return;
            }

            int started = System.Environment.TickCount;
            CancelColorBatch();
            ResourceKey layoutKey = ResourceKey.CreateUILayoutKey("HairColorPresetGridItem", 0U);
            stylesGrid.Clear();

            List<object> presets = Responder.Instance.CASModel.GetHairColorPresets();
            int total = presets != null ? presets.Count : 0;
            int first = Math.Min(total, ColorTilesFirstBatch);
            for (int i = 0; i < first; i++)
            {
                AddHairColorTileAt(stylesGrid, layoutKey, presets[i]);
            }

            FinishHairColorStrip(owner, total);
            BetterCASTiming.SetStickyLine("hair color strip", total + " colors, first " + first + " in "
                + unchecked(System.Environment.TickCount - started) + " ms");

            if (first < total)
            {
                sColorBatchOwner = owner;
                sColorBatchGrid = stylesGrid;
                sColorBatchList = presets;
                sColorBatchIndex = first;
                sColorBatchLayout = layoutKey;
                sColorBatchHost = BetterCASFrame.Host(stylesGrid);
                sColorBatchHost.Tick += OnColorBatchTick;
            }
        }

        private static void AddHairColorTileAt(ItemGrid grid, ResourceKey layoutKey, object item)
        {
            if (!(item is ResourceKey))
            {
                return;
            }
            ResourceKey colorKey = (ResourceKey)item;
            AddHairColorTile(grid, layoutKey, colorKey, UIUtils.GetCustomContentType(colorKey));
        }

        private static void OnColorBatchTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                if (sColorBatchGrid == null || sColorBatchList == null)
                {
                    CancelColorBatch();
                    return;
                }
                int end = Math.Min(sColorBatchIndex + ColorTilesPerTick, sColorBatchList.Count);
                while (sColorBatchIndex < end)
                {
                    AddHairColorTileAt(sColorBatchGrid, sColorBatchLayout, sColorBatchList[sColorBatchIndex]);
                    sColorBatchIndex++;
                }
                if (sColorBatchIndex >= sColorBatchList.Count)
                {
                    CASHair owner = sColorBatchOwner;
                    CancelColorBatch();
                    if (owner != null && ReselectHairPresetMethod != null)
                    {
                        BetterCASCall.Invoke(ReselectHairPresetMethod, owner, null);   // the worn color may be in the last tiles
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.OnColorBatchTick", bcError);
                CancelColorBatch();   // a bonus step: never break the CAS
            }
        }

        // The end of EA's PopulateHairPresetsInternal: same state, same panel heights.
        private static void FinishHairColorStrip(CASHair owner, int totalColors)
        {
            ItemGrid stylesGrid = GetItemGrid(HairStylesGridField, owner);
            ItemGrid typesGrid = GetItemGrid(HairTypesGridField, owner);
            stylesGrid.Tag = false;
            if (ReselectHairPresetMethod != null)
            {
                BetterCASCall.Invoke(ReselectHairPresetMethod, owner, null);
            }

            Button sortButton = GetButton(SortButtonField, owner);
            if (sortButton != null)
            {
                bool typesFilterable = typesGrid != null && typesGrid.Tag is bool && (bool)typesGrid.Tag;
                sortButton.Tag = typesFilterable ? true : (stylesGrid.Tag is bool && (bool)stylesGrid.Tag);
            }

            bool needsScrollbar = (long)totalColors > (long)(stylesGrid.VisibleRows * stylesGrid.VisibleColumns);
            object physical = PhysicalSingletonField != null ? PhysicalSingletonField.GetValue(null) : null;
            if (physical != null && SetLongPanelHeightMethod != null)
            {
                BetterCASCall.Invoke(SetLongPanelHeightMethod, physical, new object[] { needsScrollbar });
            }

            // The Delete / Share / Color buttons are anchored to the bottom of this panel.
            // Hair: they sit above the swatches, so the panel keeps one fixed height. EA's shorter
            // height for a short color list (161, no scrollbar) moved them 21 px up, under the
            // catalog: cut and not clickable. Hats: EA's own row below the swatches, EA's heights.
            // Scaled like the rest of the panel (UI scale other than 1, interface-scaling mods...).
            Window colorPanel = HairColorPanelField != null ? HairColorPanelField.GetValue(owner) as Window : null;
            if (colorPanel != null)
            {
                bool hatMode = HairTypeField != null && CurrentHairType(owner) == CASHair.HairType.Hat;
                Rect colorArea = colorPanel.Area;
                colorArea.Height = (needsScrollbar || !hatMode) ? BCScale.S(182f) : BCScale.S(161f);
                colorPanel.Area = colorArea;
            }
            Window hatsWindow = HatsCustomWindowField != null ? HatsCustomWindowField.GetValue(owner) as Window : null;
            if (hatsWindow != null)
            {
                Rect hatsArea = hatsWindow.Area;
                hatsArea.Height = needsScrollbar ? BCScale.S(642f) : BCScale.S(621f);
                hatsWindow.Area = hatsArea;
                if (physical != null && SetShortPanelHeightMethod != null)
                {
                    BetterCASCall.Invoke(SetShortPanelHeightMethod, physical, new object[] { hatsWindow.Area.Height });
                }
            }

            // The heights above are EA's, for EA's catalog. The game also refills the colors
            // AFTER the BetterCAS catalog is on screen (the Sim finishes loading a moment
            // after Create-a-Sim opens, an undo, a new hair color...): the panel behind the
            // catalog then went back to EA's size and the catalog hung out of it, most often
            // the first time Hair was opened. The catalog's own heights are put back at once.
            // Only while Hair is on screen: the panel behind it is shared with Eyebrows and Beard.
            try
            {
                if (sBoundController != null && ReferenceEquals(owner, sBoundController) && !owner.Disposed && owner.Visible)
                {
                    bool hats = HairTypeField != null && CurrentHairType(owner) == CASHair.HairType.Hat;
                    if (hats && hatsWindow != null)
                    {
                        Rect tallArea = hatsWindow.Area;
                        tallArea.Height = needsScrollbar ? HatPanelHeightWithScrollbars : HatPanelHeightWithoutScrollbars;
                        hatsWindow.Area = tallArea;
                        SetNativeShortPanelHeight(tallArea.Height);
                    }
                    UseLongPanel(hats);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.FinishHairColorStrip (catalog heights)", bcError);
            }
        }

        // Warm-up: reads a few hair color presets per frame from the first CAS
        // screen. Returns true when every preset is in memory.
        internal static bool WarmupHairColorsStep(int maxReads)
        {
            if (sHairColorWarmList == null)
            {
                sHairColorWarmList = Responder.Instance.CASModel.GetHairColorPresets();
                sHairColorWarmIndex = 0;
                if (sHairColorWarmList == null)
                {
                    return true;
                }
            }

            int reads = 0;
            while (sHairColorWarmIndex < sHairColorWarmList.Count && reads < maxReads)
            {
                object item = sHairColorWarmList[sHairColorWarmIndex];
                sHairColorWarmIndex++;
                if (item is ResourceKey && !sHairColorCache.ContainsKey((ResourceKey)item))
                {
                    GetHairPresetColors((ResourceKey)item);
                    reads++;
                }
            }

            if (sHairColorWarmIndex >= sHairColorWarmList.Count)
            {
                sHairColorWarmList = null;
                return true;
            }
            return false;
        }

        // ================================================================ EA replacements

        // Replaces EA CASHair.LoadParts: same list, timed (developer timing only).
        // EA's private PartMatchesHairType is done here, not called through reflection: it is
        // one line (CASHair.PartIsHat(part) == (mHairType == Hat)), a reflected call per
        // hairstyle was slow with a lot of custom content, and another mod replacing that
        // method would have had every call refused (no hairstyle at all).
        private void LoadParts()
        {
            FillPartsList((CASHair)(object)this);
        }

        private static void FillPartsList(CASHair owner)
        {
            BetterCASTiming.StartIfIdle(1000);
            ArrayList list = PartsListField != null ? PartsListField.GetValue(owner) as ArrayList : null;
            if (list == null || HairTypeField == null)
            {
                return;
            }
            list.Clear();
            // In a Create-a-Sim opened by NRaas MasterController the game has no hairstyle: they
            // are in MasterController's own list (BetterCASMasterController).
            ArrayList visible = BetterCASMasterController.WithHair(
                Responder.Instance.CASModel.GetVisibleCASParts(BodyTypes.Hair), 0U);
            if (BetterCASTiming.Enabled)
            {
                BetterCASTiming.Mark("EA hair list (" + (visible != null ? visible.Count : 0) + ")");
            }
            if (visible == null)
            {
                return;
            }
            bool hats = CurrentHairType(owner) == CASHair.HairType.Hat;
            foreach (object item in visible)
            {
                if (item is CASPart && CASHair.PartIsHat((CASPart)item) == hats)
                {
                    list.Add(item);
                }
            }
            if (BetterCASTiming.Enabled)
            {
                BetterCASTiming.Mark("EA hair type filter (" + list.Count + ")");
            }
        }

        // Replaces EA CASHair.PopulateTypesGrid(bool). EA creates every tile and
        // thumbnail here; BetterCAS builds a light list and creates only one page.
        //
        // The game asks for it while the panel is not shown yet (inside CASHair.SetState). The
        // first time in a session that build could stop half-way (custom content not ready yet,
        // the screen's limits read before the panel is placed...) with nothing written: the
        // pager read "0/0", the catalog kept EA's sizes, and only the columns button, which
        // builds again once Hair is on screen, put it right (seen in game). Now an error is
        // written with the step it stopped at, and the build is done once more as soon as the
        // panel is on screen, as the columns button does.
        private void PopulateTypesGrid(bool isHat)
        {
            CASHair controller = (CASHair)(object)this;
            sBuildStep = "start";
            try
            {
                RebuildHairCatalog(controller, isHat, false);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.PopulateTypesGrid (" + sBuildStep + ")", bcError);
            }
            RebuildWhenShown(controller);
        }

        // Where the last build of the catalog was (written with an error).
        private static string sBuildStep = string.Empty;

        private static WindowBase sShownHost;
        private static CASHair sShownController;
        private static int sShownFrames;
        private const int ShownWaitFrames = 180;   // about 3 seconds: then nothing more is waited for

        private static void RebuildWhenShown(CASHair controller)
        {
            try
            {
                if (controller == null || controller.Disposed || controller.Visible || sShownHost != null)
                {
                    return;   // on screen already: the build just done is the one shown
                }
                sShownController = controller;
                sShownFrames = 0;
                sShownHost = BetterCASFrame.Host(controller);
                sShownHost.Tick += OnShownTick;
            }
            catch (Exception bcError)
            {
                sShownHost = null;
                BetterCASLog.Error("CASHair.RebuildWhenShown", bcError);
            }
        }

        private static void OnShownTick(WindowBase sender, UIEventArgs args)
        {
            CASHair controller = sShownController;
            bool alive = controller != null && !controller.Disposed;
            if (alive && !controller.Visible && ++sShownFrames < ShownWaitFrames)
            {
                return;
            }
            try
            {
                sender.Tick -= OnShownTick;
            }
            catch (Exception)
            {
            }
            sShownHost = null;
            sShownController = null;
            if (!alive || !controller.Visible || HairTypeField == null)
            {
                return;
            }
            sBuildStep = "start";
            try
            {
                RebuildHairCatalog(controller, CurrentHairType(controller) == CASHair.HairType.Hat, true);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.OnShownTick (" + sBuildStep + ")", bcError);
            }
        }

        // Replaces EA CASHair.OnTypesGridItemClicked: right-click hides the item,
        // left click keeps EA's exact behavior.
        private void OnTypesGridItemClicked(ItemGrid sender, ItemGridCellClickEvent itemClicked)
        {
            ClickTile((CASHair)(object)this, sender, itemClicked);
        }

        // Another mod's hairstyle list (NRaas MasterController, BetterCASMasterController):
        // Better CAS's catalog is built instead, in the hair type on screen.
        internal static void RebuildForOtherMod(CASHair controller)
        {
            if (controller == null)
            {
                return;
            }
            sBuildStep = "start";
            try
            {
                RebuildHairCatalog(controller, CurrentHairType(controller) == CASHair.HairType.Hat, false);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.RebuildForOtherMod (" + sBuildStep + ")", bcError);
            }
            RebuildWhenShown(controller);
        }

        // Another mod just showed the Hair / Hats buttons again (NRaas MasterController):
        // centered on Better CAS's header, and the catalog is filled if it was built while the
        // game had no hairstyle to give.
        internal static void AfterOtherModButtons(CASHair controller)
        {
            if (controller == null || controller.Disposed)
            {
                return;
            }
            CenterHairCategoryButtons(controller);
            ArrayList list = PartsListField != null ? PartsListField.GetValue(controller) as ArrayList : null;
            if (list == null || list.Count > 0 || !controller.Visible)
            {
                return;   // filled already, or not on screen: the game fills it when Hair is opened
            }
            FillPartsList(controller);
            if (list.Count > 0)
            {
                RebuildForOtherMod(controller);
            }
        }

        // A click on a tile, from the game's grid or another mod's handler of it.
        internal static void ClickTile(CASHair controller, ItemGrid sender, ItemGridCellClickEvent itemClicked)
        {
            if (controller == null)
            {
                return;
            }
            if (sender == null)
            {
                sender = GetItemGrid(HairTypesGridField, controller);
            }
            if (itemClicked.mWin == null)
            {
                if (sender != null)
                {
                    sender.SelectedItem = -1;
                }
                return;
            }

            CASPartPreset preset = itemClicked.mTag as CASPartPreset;

            if (itemClicked.mButton == MouseKeys.kMouseRight)
            {
                // Inside the game's click: an error here must not reach it.
                sBuildStep = "start";
                try
                {
                    if (preset != null && !BetterCASHideListData.IsHidden(preset.mPart.Key))
                    {
                        BetterCASHideListData.Register(preset.mPart);
                        RebuildHairCatalog(controller, CurrentHairType(controller) == CASHair.HairType.Hat, true);
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASHair.OnTypesGridItemClicked (hide, " + sBuildStep + ")", bcError);
                }
                return;
            }

            if (preset != null)
            {
                if (SavedPresetIdField != null)
                {
                    SavedPresetIdField.SetValue(controller, preset.mPresetId);
                }

                if (preset.mPresetString != null)
                {
                    if (preset.mPart.Key != BetterGetWornPart(controller).Key)
                    {
                        Responder.Instance.CASModel.RequestAddCASPart(preset.mPart, preset.mPresetString);
                    }
                    else
                    {
                        Responder.Instance.CASModel.RequestCommitPresetToPart(preset.mPart, preset.mPresetString);
                    }
                }

                ItemGrid hairStylesGrid = GetItemGrid(HairStylesGridField, controller);
                if (hairStylesGrid != null)
                {
                    hairStylesGrid.SelectedItem = -1;
                }

                SetEnabled(GetButton(DesignButtonField, controller), CASHair.PartIsHat(preset.mPart));

                ItemGrid hairTypesGrid = GetItemGrid(HairTypesGridField, controller);
                if (hairTypesGrid != null)
                {
                    hairTypesGrid.RemoveTempItem();
                }

                SetEnabled(GetButton(SaveButtonField, controller), false);

                ObjectDesigner.SetCASPart(preset.mPart.Key);
                bool userCreated = UIUtils.ExtractCustomContentType(
                    UIUtils.GetCustomContentType(preset.mPart.Key, preset.mPresetId))
                    == ResourceKeyContentCategory.kLocalUserCreated;

                SetEnabled(GetButton(HatsDeleteButtonField, controller), userCreated);
                SetEnabled(GetButton(HatsShareButtonField, controller), userCreated);
                if (UndoOnDeleteField != null)
                {
                    UndoOnDeleteField.SetValue(controller, userCreated);
                }
            }

            if (HairTypeField != null)
            {
                SyncHatActionButtonsVisibility(controller, CurrentHairType(controller));
            }

            Audio.StartSound("ui_tertiary_button");
        }

        // ================================================================ catalog rebuild

        private static readonly MethodInfo UpdateCategoryIconMethod = typeof(CASHair).GetMethod(
            "UpdateCategoryIcon", InstanceFlags, null, new Type[] { typeof(OutfitCategories) }, null);

        // Called by the outfit category chooser after the model changed category: EA's Hair
        // screen does not follow that by itself. Updates EA's category icon, then rebuilds the list
        // (worn hairstyle of the new outfit, featured items of the category).
        internal static void RefreshForOutfitCategory(CASHair controller)
        {
            if (controller == null || HairTypeField == null)
            {
                return;
            }
            try
            {
                if (UpdateCategoryIconMethod != null)
                {
                    BetterCASCall.Invoke(UpdateCategoryIconMethod, controller,
                        new object[] { Responder.Instance.CASModel.OutfitCategory });
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.RefreshForOutfitCategory", bcError);
            }
            RebuildHairCatalog(controller, CurrentHairType(controller) == CASHair.HairType.Hat, false);
        }

        // EA's SetHairTypeCategory reloads mPartsList, then calls PopulateTypesGrid.
        private static void RebuildHairCatalog(CASHair controller, bool isHat, bool preserveCurrentPage)
        {
            BetterCASTiming.StartIfIdle(1000);
            BetterCASTiming.SetLine("background warm-up", CASClothingCategoryPatch.HairWarmupState);
            int pageBeforeRebuild = sCurrentPage;

            if (controller == null || HairTypesGridField == null || PartsListField == null
                || HairTypeField == null || ContentTypeFilterField == null)
            {
                return;
            }

            EndPageTransition();   // a rebuilt catalog shows its pictures fully opaque

            ItemGrid hairTypesGrid = GetItemGrid(HairTypesGridField, controller);
            ItemGrid hairStylesGrid = GetItemGrid(HairStylesGridField, controller);
            ArrayList partsList = PartsListField.GetValue(controller) as ArrayList;
            CatalogProductFilter contentTypeFilter = ContentTypeFilterField.GetValue(controller) as CatalogProductFilter;
            if (hairTypesGrid == null || partsList == null || contentTypeFilter == null)
            {
                return;
            }

            sBoundController = controller;
            sBoundGrid = hairTypesGrid;
            sBuildStep = "bind";
            BindPagingControls(controller);

            // How many columns / rows fit on this screen: the pages depend on it.
            BetterCASHairSize.UpdateLimits(controller);
            BetterCASHairSize.SetSize(HairColumns, HairRows);

            // EA's HideUnusedIcons() re-centers these on the old, narrower header.
            CenterHairCategoryButtons(controller);

            hairTypesGrid.VisibleColumns = (uint)HairColumns;
            hairTypesGrid.VisibleRows = (uint)HairRows;
            HideNativeScrolling(hairTypesGrid);
            BindSizeButtons(controller);

            CASHair.HairType hairType = CurrentHairType(controller);
            bool hatMode = hairType == CASHair.HairType.Hat;

            BindCompactHatButton(controller, hatMode);
            BindHairColorButton(controller, hatMode);
            WatchHairColorRow(controller);
            HideLegacyDividers(controller);
            sBuildStep = "geometry";
            ApplyModeGeometry(controller, hatMode, hairStylesGrid);
            // Wider / taller catalog: the panel, the frame and what is around them follow.
            BetterCASHairSize.Apply(controller, hairTypesGrid);

            ICASModel model = Responder.Instance.CASModel;
            CASPart wornPart = BetterGetWornPart(controller);
            ResourceKey genericItemLayout = ResourceKey.CreateUILayoutKey("GenericCasItem", 0U);

            List<HairCatalogEntry> entries = new List<HairCatalogEntry>();
            bool shouldEnableFilter = false;
            int wornEntryIndex = -1;

            Button hatsShareButton = GetButton(HatsShareButtonField, controller);
            Button hatsDeleteButton = GetButton(HatsDeleteButtonField, controller);
            Button saveButton = GetButton(SaveButtonField, controller);

            if (hatMode)
            {
                SetEnabled(hatsShareButton, false);
                SetEnabled(hatsDeleteButton, false);
                SetEnabled(GetButton(DesignButtonField, controller), CASHair.PartIsHat(wornPart));
            }

            // Featured store items keep EA's order; their windows are created later.
            BetterCASTiming.Mark("setup");
            sBuildStep = "store";
            List<object> featuredItems = Responder.Instance.StoreUI.GetCASFeaturedStoreItems(
                BodyTypes.Hair, model.OutfitCategory, model.Age | model.Species | model.Gender, isHat);
            if (featuredItems != null)
            {
                bool featuredFilterable = false;
                contentTypeFilter.FilterObjects(featuredItems, out featuredFilterable);
                if (featuredFilterable)
                {
                    shouldEnableFilter = true;
                }

                foreach (object item in featuredItems)
                {
                    IFeaturedStoreItem featured = item as IFeaturedStoreItem;
                    if (featured == null)
                    {
                        continue;
                    }
                    bool featuredIsHat = (featured.CategoryFlags & 0x400000) != 0;
                    if (hatMode == featuredIsHat)
                    {
                        entries.Add(HairCatalogEntry.FromFeatured(featured));
                    }
                }
            }

            BetterCASTiming.Mark("store");

            // Light candidates only: no tile window and no thumbnail here.
            Color[] blankHairColors = new Color[] { new Color(0U), new Color(0U), new Color(0U), new Color(0U) };

            bool onlyFavorites = BetterCASFavorites.OnlyFavoritesIn(partsList);
            sBuildStep = "list";
            foreach (CASPart part in partsList)
            {
                // Recover saved hidden-item thumbnails, then filter hidden items.
                BetterCASHideListData.ObserveCatalogPart(part);
                if (BetterCASHideListData.IsHiddenInCatalog(part.Key) || (onlyFavorites && BetterCASFavorites.FilteredOut(part.Key)))
                {
                    continue;
                }

                // Each hairstyle / hat is read once and kept in memory.
                HairPartInfo info = GetHairPartInfo(part);
                if (UIUtils.IsContentTypeDisabled(info.ContentType))
                {
                    continue;
                }
                string defaultPreset = info.DefaultPreset;
                CASPartPreset candidate = info.Candidate;
                bool defaultIsNative = info.DefaultIsNative;

                string wornPreset = string.Empty;
                string wornPresetNoColors = string.Empty;
                if (wornPart.Key == candidate.mPart.Key)
                {
                    wornPreset = model.GetDesignPreset(wornPart);
                    wornPresetNoColors = CASUtils.ReplaceHairColors(wornPreset, blankHairColors);
                }

                if (candidate.Valid && (!hatMode || defaultIsNative))
                {
                    bool filterable = shouldEnableFilter;
                    bool matches = contentTypeFilter.ObjectMatchesFilter(candidate, ref filterable);
                    if (filterable)
                    {
                        shouldEnableFilter = true;
                    }
                    if (matches)
                    {
                        if (candidate.mPart.Key == wornPart.Key
                            && (!hatMode || CASUtils.DesignPresetCompare(wornPreset, defaultPreset)))
                        {
                            wornEntryIndex = entries.Count;
                        }
                        entries.Add(HairCatalogEntry.FromPreset(candidate));
                    }
                }

                if (!hatMode)
                {
                    continue;
                }

                // Hat variants (kept in memory too).
                foreach (HatVariant variant in GetHatVariants(part, info))
                {
                    if (UIUtils.IsContentTypeDisabled(variant.ContentType))
                    {
                        continue;
                    }
                    CASPartPreset hatPreset = variant.Preset;
                    uint presetIndex = variant.Index;

                    bool filterable = shouldEnableFilter;
                    bool matches = contentTypeFilter.ObjectMatchesFilter(hatPreset, ref filterable);
                    if (filterable)
                    {
                        shouldEnableFilter = true;
                    }

                    bool isCurrentHatPreset = wornPart.Key == hatPreset.mPart.Key
                        && CASUtils.DesignPresetCompare(wornPresetNoColors,
                            CASUtils.ReplaceHairColors(hatPreset.mPresetString, blankHairColors));

                    if (isCurrentHatPreset && SavedPresetIdField != null)
                    {
                        SavedPresetIdField.SetValue(controller, hatPreset.mPresetId);
                    }
                    if (!matches)
                    {
                        continue;
                    }

                    if (isCurrentHatPreset)
                    {
                        wornEntryIndex = entries.Count;
                        ObjectDesigner.SetCASPart(part.Key);
                        if (ObjectDesigner.IsUserDesignPreset(presetIndex))
                        {
                            SetEnabled(hatsShareButton, true);
                            SetEnabled(hatsDeleteButton, true);
                        }
                    }
                    entries.Add(HairCatalogEntry.FromPreset(hatPreset));
                }
            }

            // A worn custom hat with no matching catalog preset keeps EA's
            // "unknown" tile, as a paged entry so the opening page contains it.
            bool hasTempHat = wornEntryIndex < 0
                && hatMode
                && !BetterCASHideListData.IsHidden(wornPart.Key)
                && CASHair.PartIsHat(wornPart);
            if (hasTempHat)
            {
                wornEntryIndex = entries.Count;
                entries.Add(HairCatalogEntry.TempHat());
            }

            // "Custom content first" (Hide by pack window).
            MoveCustomEntriesFirst(entries, ref wornEntryIndex);
            MoveFavoriteEntriesFirst(entries, ref wornEntryIndex);

            // One tile per hat model; variants come back when compact mode is off.
            if (hatMode && sCompactHats)
            {
                entries = CompactHatEntries(entries, ref wornEntryIndex);
            }

            sEntries = entries;
            sWarmPages.Clear();   // new catalog: page numbers mean other items now
            sEdgeImages.Clear();
            sEdgePagesHeld.Clear();
            sWornEntryIndex = wornEntryIndex;
            sTotalPages = (entries.Count + ItemsPerPage - 1) / ItemsPerPage;
            sCurrentPage = preserveCurrentPage
                ? pageBeforeRebuild
                : (wornEntryIndex >= 0 ? wornEntryIndex / ItemsPerPage : 0);
            ClampCurrentPage();

            // Keep EA's filter-button state.
            hairTypesGrid.Tag = shouldEnableFilter;
            if (hairStylesGrid != null && hairStylesGrid.Tag == null)
            {
                hairStylesGrid.Tag = false;
            }
            Button sortButton = GetButton(SortButtonField, controller);
            if (sortButton != null)
            {
                bool colorGridFilterable = hairStylesGrid != null && hairStylesGrid.Tag is bool && (bool)hairStylesGrid.Tag;
                sortButton.Tag = shouldEnableFilter || colorGridFilterable;
            }

            // EA disables Save when the worn item is in the catalog; a temporary custom hat stays saveable.
            SetEnabled(saveButton, hasTempHat);
            if (UndoOnDeleteField != null)
            {
                UndoOnDeleteField.SetValue(controller, false);
            }

            if (BetterCASTiming.Enabled)
            {
                BetterCASTiming.Mark("list (" + entries.Count + ")");
            }
            sBuildStep = "page";
            RenderCurrentPage(controller, genericItemLayout);
            sBuildStep = "after page";
            contentTypeFilter.UpdateFilterButtonState();
            SyncHatActionButtonsVisibility(controller, hairType);
            // The row (hats: under the pager; hair: over the swatches) is placed from where
            // the windows are on screen. After a rebuild (a new width above all) the game can
            // still move or show some of them on the next frames: the row is placed again then.
            PlaceHatRowAgainSoon(controller);
            BetterCASTiming.Mark("page");
            // "Copy this hairstyle to other outfits" button (bottom icon bar).
            BetterCASOutfitCopy.AttachHair(controller);
            // Outfit category chooser (right of the panel).
            BetterCASOutfitCategory.Attach(controller);
            BetterCASThemeText.Apply(controller);   // the theme's colours before the first frame
            BetterCASTiming.Show(sLastPageButton, hatMode ? "Hats open" : "Hair open");
        }

        // Custom hairstyles / hats before EA's (and the Store's), each group in its own order.
        // The index of the worn entry follows its entry.
        private static void MoveCustomEntriesFirst(List<HairCatalogEntry> entries, ref int wornEntryIndex)
        {
            if (!BetterCASCustomFirst.Enabled || entries.Count < 2)
            {
                return;
            }
            List<HairCatalogEntry> custom = new List<HairCatalogEntry>();
            List<HairCatalogEntry> rest = new List<HairCatalogEntry>();
            bool wornIsCustom = false;
            int wornPosition = -1;   // position in its own group
            for (int i = 0; i < entries.Count; i++)
            {
                HairCatalogEntry entry = entries[i];
                bool isCustom = entry != null && entry.Kind == EntryKind.Preset && entry.Preset != null
                    && BetterCASCustomFirst.IsCustom(entry.Preset.mPart.Key);
                if (i == wornEntryIndex)
                {
                    wornIsCustom = isCustom;
                    wornPosition = isCustom ? custom.Count : rest.Count;
                }
                if (isCustom)
                {
                    custom.Add(entry);
                }
                else
                {
                    rest.Add(entry);
                }
            }
            if (custom.Count == 0 || rest.Count == 0)
            {
                return;
            }
            if (wornPosition >= 0)
            {
                wornEntryIndex = wornIsCustom ? wornPosition : custom.Count + wornPosition;
            }
            entries.Clear();
            entries.AddRange(custom);
            entries.AddRange(rest);
        }

        // "Favorites first" (Favorites window): the favorite hairstyles / hats before the
        // others, each group in its own order.
        // The index of the worn entry follows its entry.
        private static void MoveFavoriteEntriesFirst(List<HairCatalogEntry> entries, ref int wornEntryIndex)
        {
            if (!BetterCASFavorites.FavoritesFirst || entries.Count < 2)
            {
                return;
            }
            List<HairCatalogEntry> custom = new List<HairCatalogEntry>();
            List<HairCatalogEntry> rest = new List<HairCatalogEntry>();
            bool wornIsCustom = false;
            int wornPosition = -1;   // position in its own group
            for (int i = 0; i < entries.Count; i++)
            {
                HairCatalogEntry entry = entries[i];
                bool isCustom = entry != null && entry.Kind == EntryKind.Preset && entry.Preset != null
                    && BetterCASFavorites.LeadsCatalog(entry.Preset.mPart.Key);
                if (i == wornEntryIndex)
                {
                    wornIsCustom = isCustom;
                    wornPosition = isCustom ? custom.Count : rest.Count;
                }
                if (isCustom)
                {
                    custom.Add(entry);
                }
                else
                {
                    rest.Add(entry);
                }
            }
            if (custom.Count == 0 || rest.Count == 0)
            {
                return;
            }
            if (wornPosition >= 0)
            {
                wornEntryIndex = wornIsCustom ? wornPosition : custom.Count + wornPosition;
            }
            entries.Clear();
            entries.AddRange(custom);
            entries.AddRange(rest);
        }

        private static List<HairCatalogEntry> CompactHatEntries(List<HairCatalogEntry> source, ref int wornEntryIndex)
        {
            List<HairCatalogEntry> grouped = new List<HairCatalogEntry>();
            Dictionary<ResourceKey, int> positions = new Dictionary<ResourceKey, int>();
            int mappedWornIndex = -1;

            for (int i = 0; i < source.Count; i++)
            {
                HairCatalogEntry entry = source[i];
                if (entry == null || entry.Kind != EntryKind.Preset || entry.Preset == null)
                {
                    if (i == wornEntryIndex)
                    {
                        mappedWornIndex = grouped.Count;
                    }
                    grouped.Add(entry);
                    continue;
                }

                ResourceKey key = entry.Preset.mPart.Key;
                int groupIndex;
                if (positions.TryGetValue(key, out groupIndex))
                {
                    // The worn variant replaces the first variant of its model.
                    if (i == wornEntryIndex)
                    {
                        grouped[groupIndex] = entry;
                        mappedWornIndex = groupIndex;
                    }
                }
                else
                {
                    groupIndex = grouped.Count;
                    positions.Add(key, groupIndex);
                    grouped.Add(entry);
                    if (i == wornEntryIndex)
                    {
                        mappedWornIndex = groupIndex;
                    }
                }
            }

            wornEntryIndex = mappedWornIndex;
            return grouped;
        }

        // ================================================================ catalog size buttons

        private static void BindSizeButtons(CASHair controller)
        {
            sColumnsButton = BindSizeButton(sColumnsButton, controller.GetChildByID(ColumnsButtonControlID, true) as Button,
                OnColumnsButtonClick, BetterCASText.Format(ColumnsTooltipKey,
                    "Items per row: [0] (max [1] on this screen). Click for more.", HairColumns, BetterCASHairSize.MaxColumns));
            sRowsButton = BindSizeButton(sRowsButton, controller.GetChildByID(RowsButtonControlID, true) as Button,
                OnRowsButtonClick, BetterCASText.Format(RowsTooltipKey,
                    "Rows: [0] (max [1] on this screen). Click for more.", HairRows, BetterCASHairSize.MaxRows));
        }

        private static Button BindSizeButton(Button old, Button button, UIEventHandler<UIButtonClickEventArgs> handler, string tooltip)
        {
            if (old != null && !ReferenceEquals(old, button))
            {
                old.Click -= handler;
            }
            if (button == null)
            {
                return null;
            }
            button.Click -= handler;
            button.Click += handler;
            button.Selected = false;
            button.Enabled = true;
            button.Visible = true;
            button.TooltipText = tooltip;
            button.MoveToFront();
            return button;
        }

        private static void OnColumnsButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            int next = HairColumns + 1;
            sHairColumns = next > BetterCASHairSize.MaxColumns ? MinSize : next;
            BetterCASSettings.Store();   // kept for the next game
            if (eventArgs != null)
            {
                eventArgs.Handled = true;
            }
            ResizeHairCatalog(BetterCASText.Format(ColumnsMessageKey, "BetterCAS: [0] items per row.", HairColumns));
        }

        private static void OnRowsButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            int next = HairRows + 1;
            if (BetterCASHairSize.MaxRows < MinSize)
            {
                // A screen too short for 4 rows shows as many as fit: nothing to choose,
                // and the choice saved for a taller screen is left alone.
                if (eventArgs != null)
                {
                    eventArgs.Handled = true;
                }
                return;
            }
            sHairRows = next > BetterCASHairSize.MaxRows ? FewestRows : next;
            BetterCASSettings.Store();   // kept for the next game
            if (eventArgs != null)
            {
                eventArgs.Handled = true;
            }
            ResizeHairCatalog(BetterCASText.Format(RowsMessageKey, "BetterCAS: [0] rows.", HairRows));
        }

        // Never inside the click: the rebuild moves the clicked button itself, and a
        // window moved while it holds the mouse can keep it (no clicks on the Sim). The
        // rebuild runs on the next frame instead.
        private static WindowBase sResizeHost;
        private static string sResizeMessage;

        private static void ResizeHairCatalog(string message)
        {
            sResizeMessage = message;
            WindowBase host = sBoundController;
            if (host == null)
            {
                return;
            }
            if (sResizeHost != null)
            {
                if (sResizeHost == host)
                {
                    return;   // already planned for the next frame
                }
                // Planned on a Hair screen that closed before its next frame: that tick never
                // came, and every later click was waiting for it. Planned again here.
                CancelResize();
            }
            sResizeHost = host;
            host.Tick += OnResizeTick;
        }

        private static void CancelResize()
        {
            if (sResizeHost != null)
            {
                try
                {
                    sResizeHost.Tick -= OnResizeTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASHair.OnResizeTick", bcError);
                }
                sResizeHost = null;
            }
        }

        private static void OnResizeTick(WindowBase sender, UIEventArgs args)
        {
            CancelResize();
            sCurrentPage = 0;
            if (sBoundController != null && HairTypeField != null)
            {
                sBuildStep = "start";
                try
                {
                    RebuildHairCatalog(sBoundController, CurrentHairType(sBoundController) == CASHair.HairType.Hat, false);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASHair.OnResizeTick (" + sBuildStep + ")", bcError);
                }
            }
            if (sResizeMessage != null)
            {
                try
                {
                    if (BetterCASMessages.SizeChanges)
                    {
                        StyledNotification.Show(new StyledNotification.Format(sResizeMessage,
                            StyledNotification.NotificationStyle.kGameMessagePositive));
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASHair.OnResizeTick", bcError);
                }
                sResizeMessage = null;
            }
        }

        private static void BindCompactHatButton(CASHair controller, bool isHat)
        {
            Button button = controller.GetChildByID(CompactHatButtonControlID, true) as Button;
            if (sCompactHatButton != null && !ReferenceEquals(sCompactHatButton, button))
            {
                sCompactHatButton.Click -= OnCompactHatButtonClick;
            }
            sCompactHatButton = button;
            if (button == null)
            {
                return;
            }

            button.Click -= OnCompactHatButtonClick;
            button.Click += OnCompactHatButtonClick;
            button.Selected = false;
            button.Enabled = isHat;
            button.Visible = isHat;
            button.TooltipText = sCompactHats
                ? BetterCASText.Get(CompactHatsOnKey, "Hats: compact mode (one hat per model)")
                : BetterCASText.Get(CompactHatsOffKey, "Hats: all variants");
            if (isHat)
            {
                button.MoveToFront();
            }
        }

        /*
         * "One hair colour per outfit" (BetterCASHairColors.cs): a button left of the game's
         * padlock, for the hairstyles page. On the hats page that place is the compact hats
         * button's: this one is hidden there.
         *
         * The button comes from its own small layout (BetterCASHairColorButton, a copy of
         * the compact hats button with the game's colour icon) and is added by code: the
         * Hair screen's layout is left as it was. Test 19 put a copy of the game's colour
         * button in it; seen in game under a theme: the copy could not be clicked, and the
         * Delete / Share / Colour buttons at the bottom were off-centre, the Colour one
         * opening nothing. Likely: that theme draws the copy's round picture empty, and a
         * button takes the mouse where its picture is.
         */
        private const uint HairColorButtonControlID = 0x0BCA200AU;
        private const string HairColorButtonLayout = "BetterCASHairColorButton";
        private const uint PadlockControlID = 0x00010005U;
        private const float HairColorButtonDesign = 28f;   // as the compact hats button
        private const float HairColorButtonGapDesign = 6f; // compact hats: 352..380, padlock from 386
        private const string HairColorOnKey = "BetterCAS/Tooltip/Hair:ColorPerStyleOn";
        private const string HairColorOffKey = "BetterCAS/Tooltip/Hair:ColorPerStyleOff";
        private static Button sHairColorButton;

        private static void BindHairColorButton(CASHair controller, bool isHat)
        {
            try
            {
                Button button = HairColorButtonOf(controller);
                if (button == null)
                {
                    return;   // no padlock, or an older package: no button
                }
                button.Visible = !isHat;
                PlaceHairColorButton(controller);
                ShowHairColorButton(button);
                if (!isHat)
                {
                    BetterCASHairColors.ShowOwn();   // the colour of the hair on screen
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.BindHairColorButton", bcError);
            }
        }

        // The button of this Hair screen: made once, in the padlock's window (the last child:
        // drawn above the game's).
        private static Button HairColorButtonOf(CASHair controller)
        {
            Button button = controller.GetChildByID(HairColorButtonControlID, true) as Button;
            if (button == null)
            {
                WindowBase padlock = controller.GetChildByID(PadlockControlID, true);
                WindowBase parent = padlock != null ? padlock.Parent : null;
                if (parent == null)
                {
                    return null;
                }
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(HairColorButtonLayout, 0U));
                button = layout != null ? layout.GetWindowByExportID(1) as Button : null;
                if (button == null)
                {
                    return null;
                }
                parent.AddChild(button);
            }
            if (!ReferenceEquals(sHairColorButton, button))
            {
                if (sHairColorButton != null)
                {
                    sHairColorButton.Click -= OnHairColorButtonClick;
                }
                sHairColorButton = button;
            }
            button.Click -= OnHairColorButtonClick;
            button.Click += OnHairColorButtonClick;
            return button;
        }

        // Left of the padlock, wherever the padlock is (it moves with a wider catalog).
        internal static void PlaceHairColorButton(WindowBase controller)
        {
            try
            {
                WindowBase button = controller != null ? controller.GetChildByID(HairColorButtonControlID, true) : null;
                WindowBase padlock = controller != null ? controller.GetChildByID(PadlockControlID, true) : null;
                if (button == null || padlock == null)
                {
                    return;
                }
                float size = BCScale.S(HairColorButtonDesign);
                Rect lockArea = padlock.Area;
                float x = lockArea.TopLeft.x - BCScale.S(HairColorButtonGapDesign) - size;
                float y = lockArea.TopLeft.y + (float)Math.Floor((lockArea.Height - size) * 0.5f);
                Rect area = button.Area;
                if (Math.Abs(area.TopLeft.x - x) > 0.5f || Math.Abs(area.TopLeft.y - y) > 0.5f
                    || Math.Abs(area.Width - size) > 0.5f || Math.Abs(area.Height - size) > 0.5f)
                {
                    button.Area = new Rect(x, y, x + size, y + size);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.PlaceHairColorButton", bcError);
            }
        }

        // On: the button lit (the pressed look of the game's buttons), off: as the others.
        private static void ShowHairColorButton(Button button)
        {
            bool on = BetterCASHairColors.Enabled;
            if (button.Selected != on)
            {
                button.Selected = on;
            }
            button.TooltipText = on
                ? BetterCASText.Get(HairColorOnKey, "One hair colour per outfit: on. Each outfit keeps its own hair colour; a colour chosen goes to this outfit only.")
                : BetterCASText.Get(HairColorOffKey, "One hair colour per outfit: off (the game: one hair colour on every outfit). Click to give each outfit its own hair colour.");
        }

        private static void OnHairColorButtonClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                BetterCASHairColors.Toggle();
                BetterCASSettings.Store();   // kept for the next game
                Button button = sender as Button;
                if (button != null)
                {
                    ShowHairColorButton(button);   // a toggle flips itself: put it in line
                }
                BetterCASHairColors.ShowOwn();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.OnHairColorButtonClick", bcError);
            }
            args.Handled = true;
        }

        private static void OnCompactHatButtonClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (sBoundController == null || HairTypeField == null
                || CurrentHairType(sBoundController) != CASHair.HairType.Hat)
            {
                return;
            }
            sCompactHats = !sCompactHats;
            sCurrentPage = 0;
            sBuildStep = "start";
            try
            {
                RebuildHairCatalog(sBoundController, true, false);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.OnCompactHatButtonClick (" + sBuildStep + ")", bcError);
            }
        }

        // ================================================================ page rendering

        // A page whose thumbnails are not drawn yet costs ~12 ms per tile: all 16 at once
        // is one ~200 ms freeze. Such a page shows its first row at once and the other
        // tiles follow a few per frame. A "warm" page (its thumbnails were prefetched or
        // it was just shown) is cheap, so it is built whole, in one go, without any
        // tile popping in one after the other.
        // One whole row at once (the row is never left half drawn), then one row per frame.
        private static int PageFirstBatch { get { return HairColumns; } }
        private static int PageTilesPerTick { get { return HairColumns; } }

        // Pages whose thumbnails are ready. Small list: Contains is fine.
        private static readonly List<int> sWarmPages = new List<int>();

        private static void MarkWarm(int page)
        {
            if (!sWarmPages.Contains(page))
            {
                sWarmPages.Add(page);
            }
        }

        private static WindowBase sFillHost;
        private static ItemGrid sFillGrid;
        private static CASHair sFillController;
        private static ResourceKey sFillLayout;
        private static int sFillIndex;
        private static int sFillEnd;
        private static int sFillPage = -1;
        private static bool sFillVisible = true;

        private static void CancelPageFill()
        {
            if (sFillHost != null)
            {
                try
                {
                    sFillHost.Tick -= OnPageFillTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASHair.CancelPageFill", bcError);
                }
            }
            sFillHost = null;
            sFillGrid = null;
            sFillController = null;
        }

        // ---------------------------------------------------------------- tile reuse

        // Creating a tile (GenericCasItem layout) is what makes a page slow: about
        // 12 ms each, thumbnails ready or not. When the page on screen and the new page
        // only hold hairstyles, and the new page has at least as many, the tiles on
        // screen are kept: only their picture, content icon, wardrobe mark and item
        // change. The missing tiles of a longer page are then created as usual.
        // Anything else (store items, a temporary hat, a shorter page) rebuilds the page.
        private const uint TileContentIconID = 35U;
        private const uint TileWardrobeIconID = 41U;
        private static readonly PropertyInfo GridColumnsProperty = typeof(ItemGrid).GetProperty("EntriesCountI", InstanceFlags);
        private static ResourceKey sReuseLayout;

        // Returns the index of the first entry still to create (end when every tile was
        // reused), or -1 when the page must be rebuilt.
        private static int ReusePageTiles(ItemGrid grid, ResourceKey layoutKey, int start, int end)
        {
            try
            {
                if (grid == null || sEntries == null || grid.HasTempItem || grid.HorizontalScrolling
                    || GridColumnsProperty == null || NativeGridField == null || !layoutKey.Equals(sReuseLayout))
                {
                    return -1;
                }
                Grid nativeGrid = NativeGridField.GetValue(grid) as Grid;
                if (nativeGrid == null)
                {
                    return -1;
                }
                int columns = (int)GridColumnsProperty.GetValue(grid, null);
                List<ItemGridCellItem> tiles = grid.Items;
                int count = tiles.Count;
                if (columns <= 0 || count == 0 || count > end - start || count != grid.Count)
                {
                    return -1;
                }
                for (int k = 0; k < count; k++)
                {
                    // Hairstyle tiles only, each in the cell its index says.
                    if (!(tiles[k].mTag is CASPartPreset)
                        || nativeGrid.GetCellWindow(k % columns, k / columns) != tiles[k].mWin)
                    {
                        return -1;
                    }
                }
                for (int index = start; index < end; index++)
                {
                    HairCatalogEntry entry = sEntries[index];
                    if (entry == null || entry.Kind != EntryKind.Preset || entry.Preset == null)
                    {
                        return -1;
                    }
                }

                int selected = -1;
                for (int k = 0; k < count; k++)
                {
                    HairCatalogEntry entry = sEntries[start + k];
                    if (!RefreshPresetTile(tiles[k].mWin, entry.Preset, entry.IsWardrobePart))
                    {
                        return -1;
                    }
                    nativeGrid.CellTags[k % columns, k / columns] = entry.Preset;
                    if (start + k == sWornEntryIndex)
                    {
                        selected = k;
                    }
                }
                grid.SelectedItem = selected;   // tiles created next select themselves (AddPageEntry)
                return start + count;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.ReusePageTiles", bcError);
                return -1;
            }
        }

        // Shows another hairstyle in an existing tile: what EA's AddHairTypeGridItem
        // puts in a new one (the catalog list is already filtered).
        private static bool RefreshPresetTile(WindowBase tile, CASPartPreset preset, bool isWardrobePart)
        {
            if (tile == null || preset == null)
            {
                return false;
            }
            CustomContentIcon contentIcon = tile.GetChildByID(TileContentIconID, true) as CustomContentIcon;
            if (contentIcon != null)
            {
                contentIcon.ContentType = UIUtils.GetCustomContentType(preset.mPart.Key, preset.mPresetId);
            }
            Window thumbnail = tile.GetChildByID(TileThumbnailID, true) as Window;
            ImageDrawable drawable = thumbnail != null ? thumbnail.Drawable as ImageDrawable : null;
            if (drawable == null)
            {
                return false;
            }
            drawable.Image = UIManager.GetCASThumbnailImage(new ThumbnailKey(preset.mPart.Key,
                preset.mPresetId == uint.MaxValue ? -1 : (int)preset.mPresetId,
                (uint)preset.mPart.BodyType, (uint)preset.mPart.AgeGenderSpecies, (ThumbnailSize)2));
            thumbnail.Invalidate();
            SetVisible(tile.GetChildByID(TileWardrobeIconID, true), isWardrobePart);
            return true;
        }

        // A tile that cannot be made is left out and the rest of the page is still made.
        // Without this, one error stopped the page half-way, and in the first rows it also
        // left the grid hidden (RenderCurrentPage hides it while it fills it).
        private static void AddPageEntry(CASHair controller, ItemGrid grid, ResourceKey genericItemLayout, int index)
        {
            try
            {
                HairCatalogEntry entry = sEntries[index];
                if (entry == null)
                {
                    return;
                }
                switch (entry.Kind)
                {
                    case EntryKind.FeaturedStore:
                        AddFeaturedStoreGridItem(controller, grid, genericItemLayout, entry.FeaturedStoreItem);
                        break;
                    case EntryKind.Preset:
                        if (AddPresetGridItem(controller, grid, genericItemLayout, entry.Preset, entry.IsWardrobePart)
                            && index == sWornEntryIndex)
                        {
                            grid.SelectedItem = grid.Count - 1;
                        }
                        break;
                    case EntryKind.TempHat:
                        AddTemporaryHatItem(grid, genericItemLayout);
                        break;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.AddPageEntry", bcError);
            }
        }

        private static void RenderCurrentPage(CASHair controller, ResourceKey genericItemLayout)
        {
            if (controller == null || sBoundGrid == null)
            {
                return;
            }

            CancelPageFill();
            BetterCASTiming.Mark("  before the build");   // keeps "tiles built" to the build itself

            ItemGrid grid = sBoundGrid;
            bool wasVisible = grid.Visible;
            ClampCurrentPage();

            int start = 0;
            int end = 0;
            if (sTotalPages > 0 && sEntries != null)
            {
                start = sCurrentPage * ItemsPerPage;
                end = Math.Min(start + ItemsPerPage, sEntries.Count);
            }

            // The tiles on screen are reused when they can be (see ReusePageTiles);
            // otherwise the grid is emptied and the page created tile by tile.
            int next = end > start ? ReusePageTiles(grid, genericItemLayout, start, end) : -1;
            bool allReused = next >= 0 && next == end;
            if (!allReused)
            {
                // EA hides the grid while replacing its cells; otherwise the native
                // grid can keep painting the previous page.
                grid.Visible = false;
                if (next < 0)
                {
                    grid.Clear();
                    next = start;
                }
            }
            int reused = next - start;
            int firstEnd = next;
            sReuseLayout = genericItemLayout;

            if (end > start)
            {
                if (!allReused)
                {
                    bool warm = sWarmPages.Contains(sCurrentPage);
                    firstEnd = warm ? end : Math.Min(Math.Max(next, start + PageFirstBatch), end);
                    for (int index = next; index < firstEnd; index++)
                    {
                        AddPageEntry(controller, grid, genericItemLayout, index);
                    }
                    HideNativeScrolling(grid);
                }
                ShadeNewTilesIfFading(grid);
            }
            if (BetterCASTiming.Enabled)
            {
                BetterCASTiming.Mark("  tiles built (" + reused + " reused, " + (firstEnd - next) + " created"
                    + (firstEnd == end ? ", whole page" : ", first rows") + ")");
            }

            UpdatePagingPresentation();
            if (allReused)
            {
                // Same cells, same windows: each changed picture already redraws itself,
                // and the wheel is already attached to them.
                grid.Invalidate();
            }
            else
            {
                AttachWheelToTiles();
                BetterCASTiming.Mark("  wheel on new tiles");
                RefreshLiveGridVisuals(grid, wasVisible);
            }
            BetterCASTiming.Mark("  grid refresh");

            if (firstEnd < end)
            {
                // The rest of the page follows, a few tiles per frame.
                sFillHost = BetterCASFrame.Host(grid);
                sFillGrid = grid;
                sFillController = controller;
                sFillLayout = genericItemLayout;
                sFillIndex = firstEnd;
                sFillEnd = end;
                sFillPage = sCurrentPage;
                sFillVisible = wasVisible;
                sFillHost.Tick += OnPageFillTick;
            }
            else
            {
                SchedulePrefetch();
                OnPageBuilt();
            }
        }

        private static void OnPageFillTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                if (sFillGrid == null || sFillController == null || sFillPage != sCurrentPage
                    || !ReferenceEquals(sFillGrid, sBoundGrid) || sEntries == null)
                {
                    CancelPageFill();
                    return;
                }

                int stop = Math.Min(sFillIndex + PageTilesPerTick, sFillEnd);
                while (sFillIndex < stop)
                {
                    AddPageEntry(sFillController, sFillGrid, sFillLayout, sFillIndex);
                    sFillIndex++;
                }
                HideNativeScrolling(sFillGrid);
                ShadeNewTilesIfFading(sFillGrid);
                RefreshLiveGridVisuals(sFillGrid, sFillVisible);

                if (sFillIndex >= sFillEnd)
                {
                    HideNativeScrolling(sFillGrid);
                    AttachWheelToTiles();   // the tiles created row by row
                    BetterCASTiming.Mark("  page filled");
                    BetterCASTiming.Show(sLastPageButton, "Hair page");
                    CancelPageFill();
                    SchedulePrefetch();
                    OnPageBuilt();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.OnPageFillTick", bcError);
                // A bonus step: never break the CAS. The page keeps the tiles it has.
                CancelPageFill();
                OnPageBuilt();
            }
        }

        // ================================================================ neighbor page prefetch

        // What makes a page slow is the game drawing each thumbnail. Shortly after a
        // page is shown, the thumbnails of the next and previous pages are requested,
        // so they are already drawn when the player turns the page.
        private const int PrefetchDelayTicks = 3;
        private const int PrefetchKeepPages = 3;    // thumbnails kept around the current page

        private static readonly List<UIImage> sPrefetchImages = new List<UIImage>();
        private static WindowBase sPrefetchWindow;
        private static int sPrefetchTicks;
        private static int sPrefetchPage = -1;

        private static void SchedulePrefetch()
        {
            CancelPrefetch();
            if (sBoundGrid == null || sTotalPages <= 1)
            {
                return;
            }
            sPrefetchWindow = BetterCASFrame.Host(sBoundGrid);   // a window that really ticks
            sPrefetchTicks = 0;
            sPrefetchPage = sCurrentPage;
            // Keep the recent thumbnails (about 3 pages of the current size): turning
            // back stays cheap.
            int keepImages = PrefetchKeepPages * ItemsPerPage;
            if (sPrefetchImages.Count > keepImages)
            {
                sPrefetchImages.RemoveRange(0, sPrefetchImages.Count - keepImages);
            }
            for (int i = sWarmPages.Count - 1; i >= 0; i--)
            {
                if (Math.Abs(sWarmPages[i] - sCurrentPage) > PrefetchKeepPages - 1 && !sEdgePagesHeld.Contains(sWarmPages[i]))
                {
                    sWarmPages.RemoveAt(i);
                }
            }
            MarkWarm(sCurrentPage);    // its tiles hold their thumbnails

            // The way the player is turning the pages first: the next page that way,
            // the one after, then the page back.
            int way = sPageDirection;
            sPrefetchQueue.Clear();
            sPrefetchQueue.Add(sCurrentPage + way);
            sPrefetchQueue.Add(sCurrentPage + 2 * way);
            sPrefetchQueue.Add(sCurrentPage - way);
            // Then the first and last pages: "«" and "»" open a ready page.
            sPrefetchQueue.Add(0);
            sPrefetchQueue.Add(sTotalPages - 1);
            sPrefetchActivePage = -1;
            sPrefetchWindow.Tick += OnPrefetchTick;
        }

        // The first and last pages keep their thumbnails for the whole catalog
        // (sEdgeImages): they stay ready wherever the player is.
        private static readonly List<UIImage> sEdgeImages = new List<UIImage>();
        private static readonly List<int> sEdgePagesHeld = new List<int>();

        private static bool IsEdgePage(int page)
        {
            return page == 0 || page == sTotalPages - 1;
        }

        private static readonly List<int> sPrefetchQueue = new List<int>();

        // Create-a-Sim is closing (BetterCASMemory): the pictures asked for ahead of time
        // stop being asked for. Their ticks run on a window that outlives Create-a-Sim: left
        // running, they went on drawing far pages in live mode (found in an audit).
        internal static void BetterStopBackgroundWork()
        {
            try
            {
                CancelPrefetch();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.BetterStopBackgroundWork", bcError);
            }
            // The other frame-by-frame steps of this Hair screen stop with it too. The colour
            // tiles and the rest of a page are made on the scene window, which outlives
            // Create-a-Sim. The row and resize steps run on the Hair screen itself: one left
            // waiting there never ran again, and the next Hair screen waited for it.
            try
            {
                CancelColorBatch();
                CancelPageFill();
                CancelResize();
                StopHatRowTick();
                StopRowWatch();
                ForgetRowWindows();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.BetterStopBackgroundWork (steps)", bcError);
            }
            // The outfit chooser lets go of this Create-a-Sim's model.
            BetterCASOutfitCategory.ReleaseSession();

            // The catalog of this Create-a-Sim (every preset, with its design text) is let go:
            // back in the world it stayed in memory until the next Hair screen. The next one
            // builds its own (as the Clothing screen, BetterForgetSession).
            sEntries = new List<HairCatalogEntry>();
            sTotalPages = 0;
            sCurrentPage = 0;
            sWornEntryIndex = -1;
        }

        private static void CancelPrefetch()
        {
            if (sPrefetchWindow != null)
            {
                try
                {
                    sPrefetchWindow.Tick -= OnPrefetchTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASHair.CancelPrefetch", bcError);
                }
                sPrefetchWindow = null;
            }
            sPrefetchActivePage = -1;
        }

        private static void OnPrefetchTick(WindowBase sender, UIEventArgs args)
        {
            // Let the current page finish building first.
            if (++sPrefetchTicks < PrefetchDelayTicks)
            {
                return;
            }

            // The player already turned the page: the new page schedules its own.
            if (sPrefetchPage != sCurrentPage || sEntries == null
                || (sPrefetchQueue.Count == 0 && sPrefetchActivePage < 0))
            {
                CancelPrefetch();
                return;
            }
            try
            {
                // A few thumbnails per frame: one whole page in one frame froze the game
                // for about a quarter of a second.
                if (sPrefetchActivePage < 0)
                {
                    sPrefetchActivePage = sPrefetchQueue[0];
                    sPrefetchQueue.RemoveAt(0);
                    sPrefetchIndex = 0;
                    if (sEdgePagesHeld.Contains(sPrefetchActivePage))
                    {
                        sPrefetchActivePage = -1;   // already kept ready
                        return;
                    }
                }
                if (PrefetchChunk(sPrefetchActivePage))
                {
                    sPrefetchActivePage = -1;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.OnPrefetchTick", bcError);
                // Prefetch is a bonus: never break the CAS.
                sPrefetchActivePage = -1;
                CancelPrefetch();
            }
        }

        // Thumbnails requested per frame: 2 at 4 x 4, more for bigger pages (up to one
        // row, 4 at most), so the next page is ready about as soon as at 4 x 4.
        private static int PrefetchThumbsPerTick
        {
            get { return Math.Max(2, Math.Min(Math.Min(4, HairColumns), ItemsPerPage / 8)); }
        }
        // The way the player turns the pages (1 forward, -1 back): prefetch looks that way first.
        private static int sPageDirection = 1;

        private static int sPrefetchActivePage = -1;
        private static int sPrefetchIndex;

        // Requests up to PrefetchThumbsPerTick thumbnails of the page; true when the page is done.
        private static bool PrefetchChunk(int page)
        {
            if (page < 0 || page >= sTotalPages)
            {
                return true;
            }
            int end = Math.Min(page * ItemsPerPage + ItemsPerPage, sEntries.Count);
            int requested = 0;
            for (int index = page * ItemsPerPage + sPrefetchIndex; index < end; index++)
            {
                sPrefetchIndex = index - page * ItemsPerPage + 1;
                HairCatalogEntry entry = sEntries[index];
                if (entry == null || entry.Kind != EntryKind.Preset || entry.Preset == null)
                {
                    continue;
                }
                // Exactly the key EA's AddHairTypeGridItem asks for.
                CASPartPreset preset = entry.Preset;
                ThumbnailKey key = new ThumbnailKey(preset.mPart.Key,
                    preset.mPresetId == uint.MaxValue ? -1 : (int)preset.mPresetId,
                    (uint)preset.mPart.BodyType, (uint)preset.mPart.AgeGenderSpecies, (ThumbnailSize)2);
                UIImage image = UIManager.GetCASThumbnailImage(key);
                if (image != null)
                {
                    (IsEdgePage(page) ? sEdgeImages : sPrefetchImages).Add(image);
                }
                if (++requested >= PrefetchThumbsPerTick)
                {
                    break;
                }
            }
            if (page * ItemsPerPage + sPrefetchIndex >= end)
            {
                MarkWarm(page);
                if (IsEdgePage(page) && !sEdgePagesHeld.Contains(page))
                {
                    sEdgePagesHeld.Add(page);
                }
                return true;
            }
            return false;
        }

        // ItemGrid.Clear/AddItem only updates the managed list; Grid.Refresh()
        // repaints the native cells EA draws.
        private static void RefreshLiveGridVisuals(ItemGrid grid, bool restoreVisible)
        {
            if (grid == null)
            {
                return;
            }
            Grid nativeGrid = NativeGridField != null ? NativeGridField.GetValue(grid) as Grid : null;
            if (nativeGrid != null)
            {
                nativeGrid.Refresh();
            }
            grid.Visible = restoreVisible;
            grid.Invalidate();
        }

        private static bool AddPresetGridItem(CASHair controller, ItemGrid grid, ResourceKey layoutKey,
            CASPartPreset preset, bool isWardrobePart)
        {
            if (AddHairTypeGridItemMethod == null)
            {
                return false;
            }
            object result = BetterCASCall.Invoke(AddHairTypeGridItemMethod, controller,
                new object[] { grid, layoutKey, preset, isWardrobePart, false });
            return result is bool && (bool)result;
        }

        private static WindowBase LoadTile(ResourceKey layoutKey)
        {
            Layout layout = UIManager.LoadLayout(layoutKey);
            return layout != null ? layout.GetWindowByExportID(1) : null;
        }

        private static void AddTemporaryHatItem(ItemGrid grid, ResourceKey layoutKey)
        {
            WindowBase itemWindow = LoadTile(layoutKey);
            if (itemWindow == null)
            {
                return;
            }
            SetVisible(itemWindow.GetChildByID(32U, true), false);   // thumbnail
            SetVisible(itemWindow.GetChildByID(36U, true), true);    // "unknown" icon
            grid.AddTempItem(new ItemGridCellItem(itemWindow, null));
        }

        private static void AddFeaturedStoreGridItem(CASHair controller, ItemGrid grid, ResourceKey layoutKey,
            IFeaturedStoreItem featured)
        {
            if (controller == null || grid == null || featured == null)
            {
                return;
            }
            WindowBase itemWindow = LoadTile(layoutKey);
            if (itemWindow == null)
            {
                return;
            }
            itemWindow.Tag = featured;

            Window thumbnail = itemWindow.GetChildByID(32U, true) as Window;
            ImageDrawable drawable = thumbnail != null ? thumbnail.Drawable as ImageDrawable : null;
            if (drawable != null)
            {
                drawable.Image = UIUtils.GetUIImageFromThumbnailKey(featured.ThumbKey);
                thumbnail.Invalidate();
            }

            Window border = itemWindow.GetChildByID(768U, true) as Window;
            if (border != null)
            {
                border.Tag = featured;
                TryBindStoreTooltip(controller, border);
                border.Visible = true;
            }

            SetVisible(itemWindow.GetChildByID(771U, true), featured.IsSale);   // sale icon

            Button buyButton = itemWindow.GetChildByID(769U, true) as Button;
            if (buyButton != null)
            {
                buyButton.Caption = featured.PriceString;
                buyButton.Tag = itemWindow;
                buyButton.Click -= OnFeaturedBuyClick;
                buyButton.Click += OnFeaturedBuyClick;
                buyButton.FocusAcquired -= OnFeaturedBuyFocusAcquired;
                buyButton.FocusAcquired += OnFeaturedBuyFocusAcquired;
                buyButton.FocusLost -= OnFeaturedBuyFocusLost;
                buyButton.FocusLost += OnFeaturedBuyFocusLost;
            }

            grid.AddItem(new ItemGridCellItem(itemWindow, featured));
        }

        // The store tooltip is cosmetic: it must never break the catalog.
        private static void TryBindStoreTooltip(CASHair controller, Window border)
        {
            if (controller == null || border == null || StoreTooltipMethod == null)
            {
                return;
            }
            try
            {
                PropertyInfo property = border.GetType().GetProperty("CreateTooltipCallbackFunction", InstanceFlags);
                if (property == null || !property.CanWrite)
                {
                    return;
                }
                property.SetValue(border, Delegate.CreateDelegate(property.PropertyType, controller, StoreTooltipMethod), null);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.TryBindStoreTooltip", bcError);
            }
        }

        private static void OnFeaturedBuyClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            InvokeOriginal(OriginalBuyButtonClickMethod, sender, eventArgs);
        }

        private static void OnFeaturedBuyFocusAcquired(WindowBase sender, UIFocusChangeEventArgs eventArgs)
        {
            InvokeOriginal(OriginalBuyFocusAcquiredMethod, sender, eventArgs);
        }

        private static void OnFeaturedBuyFocusLost(WindowBase sender, UIFocusChangeEventArgs eventArgs)
        {
            InvokeOriginal(OriginalBuyFocusLostMethod, sender, eventArgs);
        }

        private static void InvokeOriginal(MethodInfo method, WindowBase sender, object eventArgs)
        {
            if (method == null || sBoundController == null)
            {
                return;
            }
            try
            {
                BetterCASCall.Invoke(method, sBoundController, new object[] { sender, eventArgs });
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.InvokeOriginal", bcError);
                // Store buttons are not essential to the catalog.
            }
        }

        // ================================================================ mode geometry (Hair / Hats)

        // EA uses two different layouts: Hair = Long panel, Hat = Short panel +
        // mHatsCustomWindow. BetterCAS gives Hats exactly the Hair heights.
        private static void ApplyModeGeometry(CASHair controller, bool hatMode, ItemGrid hairStylesGrid)
        {
            Window hairColorPanel = HairColorPanelField != null ? HairColorPanelField.GetValue(controller) as Window : null;
            bool colorPresetsNeedScrollbar = hairStylesGrid != null
                && hairStylesGrid.Count > hairStylesGrid.VisibleRows * hairStylesGrid.VisibleColumns;

            if (hairColorPanel != null)
            {
                hairColorPanel.Position = new Vector2(hairColorPanel.Position.x,
                    (hatMode ? HatColorPanelY : HairColorPanelY) + BCScale.S(BetterCASHairSize.ExtraHeightDesign));
                // Hats: EA's own 182 / 161 hair color heights. Hair: always the tall one, the
                // buttons over the swatches hang from the bottom of this panel (see
                // FinishHairColorStrip). It was set for Hats only: with a short color list,
                // Hats then Hair again left the short height, and the row 21 px too high,
                // half under the catalog and not clickable (players' reports, 2.2).
                Rect colorArea = hairColorPanel.Area;
                colorArea.Height = (colorPresetsNeedScrollbar || !hatMode) ? BCScale.S(182f) : BCScale.S(161f);
                hairColorPanel.Area = colorArea;
            }

            SetHairColorActionButtonsForMode(controller, hatMode);
            if (!hatMode)
            {
                CenterHairColorRow(controller);
            }

            if (hatMode)
            {
                Window hatsCustomWindow = HatsCustomWindowField != null ? HatsCustomWindowField.GetValue(controller) as Window : null;
                if (hatsCustomWindow != null)
                {
                    Rect hatsArea = hatsCustomWindow.Area;
                    hatsArea.Height = colorPresetsNeedScrollbar ? HatPanelHeightWithScrollbars : HatPanelHeightWithoutScrollbars;
                    hatsCustomWindow.Area = hatsArea;
                    SetNativeShortPanelHeight(hatsArea.Height);
                }
            }

            // Both modes show the same rear "Long" panel (real divider, rounded corners).
            UseLongPanel(hatMode);
        }

        // Hair: [Delete][Share][Color] centered above the swatches.
        // Hats: EA's bottom-anchored row below the swatches.
        private static void SetHairColorActionButtonsForMode(CASHair controller, bool hatMode)
        {
            SetControlArea(controller, ColorDeleteButtonControlID,
                hatMode ? BCScale.R(62f, -27f, 94f, 5f) : BCScale.R(209f, -232f, 241f, -200f));
            SetControlArea(controller, ColorShareButtonControlID,
                hatMode ? BCScale.R(96f, -27f, 128f, 5f) : BCScale.R(243f, -232f, 275f, -200f));
            SetControlArea(controller, ColorButtonControlID,
                hatMode ? BCScale.R(424f, -27f, 456f, 5f) : BCScale.R(277f, -232f, 309f, -200f));
        }

        /*
         * Hair: the [Delete][Share][Color] row centred over the swatches, placed in SCREEN
         * coordinates as the hats row is (MoveToScreen). Seen in game under a theme (2.2
         * tests 20 and 21, 4 and 7 columns): the row sat about 144 px left of the swatches
         * and the Color button could not be clicked (a button outside its panel takes no
         * click, see FinishHairColorStrip). The area given above stays the first step; this
         * puts the row where it was meant to be whatever moved it. Placed again on a few of
         * the next frames (PlaceHatRowAgainSoon), and checked every 4 frames while Hair is
         * on screen (WatchHairColorRow).
         */
        private const uint HairSwatchesGridId = 0x05DBCF22U;

        // The swatches' box and the three buttons, kept for the Hair screen they were found
        // on: the row is checked every 4 frames, and four searches through the whole panel
        // each time were most of that cost. Found again at each catalog build
        // (WatchHairColorRow). The buttons are looked for in the colour panel first, where
        // EA's layout has them. The Hair screen is compared with ==: the game can hand back
        // the same window as a new C# object.
        private static readonly uint[] RowButtonIds = new uint[]
        {
            ColorDeleteButtonControlID, ColorShareButtonControlID, ColorButtonControlID
        };
        private static readonly WindowBase[] sRowButtons = new WindowBase[3];
        private static CASHair sRowOwner;
        private static WindowBase sRowBox;
        private static WindowBase sRowPanel;

        private static void ForgetRowWindows()
        {
            sRowOwner = null;
            sRowBox = null;
            sRowPanel = null;
            for (int i = 0; i < sRowButtons.Length; i++)
            {
                sRowButtons[i] = null;
            }
        }

        private static WindowBase RowBoxOf(CASHair controller)
        {
            if (sRowOwner != null && sRowOwner == controller && sRowBox != null)
            {
                return sRowBox;
            }
            ForgetRowWindows();
            WindowBase grid = GetItemGrid(HairStylesGridField, controller);
            if (grid == null)
            {
                grid = controller.GetChildByID(HairSwatchesGridId, true);
            }
            WindowBase box = grid != null ? grid.Parent : null;
            if (box == null)
            {
                return null;
            }
            WindowBase colorPanel = HairColorPanelField != null ? HairColorPanelField.GetValue(controller) as WindowBase : null;
            for (int i = 0; i < RowButtonIds.Length; i++)
            {
                WindowBase button = colorPanel != null ? colorPanel.GetChildByID(RowButtonIds[i], true) : null;
                sRowButtons[i] = button != null ? button : controller.GetChildByID(RowButtonIds[i], true);
            }
            sRowBox = box;
            sRowPanel = colorPanel;
            sRowOwner = controller;
            return box;
        }

        internal static void CenterHairColorRow(CASHair controller)
        {
            try
            {
                if (controller == null || controller.Disposed)
                {
                    return;
                }
                if (HairTypeField != null && CurrentHairType(controller) == CASHair.HairType.Hat)
                {
                    return;   // the hats row is placed by LayoutHatActionRow
                }
                WindowBase box = RowBoxOf(controller);
                if (box == null || box.Area.Width <= 0f)
                {
                    return;
                }
                float center = box.WindowToScreen(new Vector2(box.Area.Width * 0.5f, 0f)).x;
                float x = (float)Math.Round(center - BCScale.S(50f));   // 3 buttons of 32, 34 apart
                sRowCalls++;
                string moved = string.Empty;
                // The panel the row hangs from keeps Hair's height, whatever gave it another
                // one (another mod's copy of EA's color list sets EA's short height).
                if (sRowPanel != null)
                {
                    Rect panelArea = sRowPanel.Area;
                    float tall = BCScale.S(182f);
                    if (Math.Abs(panelArea.Height - tall) > 0.5f)
                    {
                        moved += " color panel height " + (int)panelArea.Height + "->" + (int)tall;
                        panelArea.Height = tall;
                        sRowPanel.Area = panelArea;
                        sRowMoves++;
                    }
                }
                for (int i = 0; i < sRowButtons.Length; i++)
                {
                    WindowBase button = sRowButtons[i];
                    if (button != null)
                    {
                        Vector2 now = button.WindowToScreen(new Vector2(0f, 0f));
                        if (Math.Abs(now.x - x) > 0.5f)
                        {
                            MoveToScreen(button, x, now.y);
                            sRowMoves++;
                            moved += " " + RowButtonIds[i].ToString("X8") + " " + (int)now.x + "->"
                                + (int)button.WindowToScreen(new Vector2(0f, 0f)).x + " (wanted " + (int)x + ")";
                        }
                    }
                    x += BCScale.S(34f);
                }
                if (moved.Length > 0)
                {
                    sRowLast = "center " + (int)center + ", frame " + sRowWatchFrames + ":" + moved;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.CenterHairColorRow", bcError);
            }
        }

        // ---- the row watched while Hair is on screen: checked every 4 frames, and put back
        // over the swatches when something moved it (checks and moves counted for the report).
        private static int sRowCalls;
        private static int sRowMoves;
        private static string sRowLast = "never moved";
        private static WindowBase sRowWatchHost;
        private static int sRowWatchFrames;

        // Called at each catalog build.
        private static void WatchHairColorRow(CASHair controller)
        {
            try
            {
                ForgetRowWindows();   // looked for again once, by the next placing
                if (controller == null || ReferenceEquals(sRowWatchHost, controller))
                {
                    return;
                }
                StopRowWatch();
                sRowWatchHost = controller;
                controller.Tick += OnRowWatchTick;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.WatchHairColorRow", bcError);
            }
        }

        private static void OnRowWatchTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                CASHair controller = sBoundController;
                if (controller == null || controller.Disposed || !ReferenceEquals(controller, sRowWatchHost))
                {
                    StopRowWatch();
                    return;
                }
                if ((++sRowWatchFrames & 3) != 0 || !controller.Visible)
                {
                    return;
                }
                CenterHairColorRow(controller);   // nothing on the hats page (LayoutHatActionRow)
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.OnRowWatchTick", bcError);
                StopRowWatch();
            }
        }

        private static void StopRowWatch()
        {
            try
            {
                if (sRowWatchHost != null && !sRowWatchHost.Disposed)
                {
                    sRowWatchHost.Tick -= OnRowWatchTick;
                }
            }
            catch (Exception)
            {
            }
            sRowWatchHost = null;
        }

        // For the report (cheat console): where the Hair row is and what would stop a click.
        internal static string DescribeColorRow()
        {
            CASHair controller = sBoundController;
            if (controller == null || controller.Disposed || !controller.Visible)
            {
                return "Hair not on screen";
            }
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            try
            {
                CASPuck puck = CASPuck.Instance;
                text.Append("busy ").Append(puck != null ? puck.UiBusy.ToString() : "no puck");
                text.Append(", state ").Append(CASController.Singleton.CurrentState.mPhysicalState.ToString());
            }
            catch (Exception error)
            {
                text.Append("(state: ").Append(error.Message).Append(")");
            }
            WindowBase grid = controller.GetChildByID(HairSwatchesGridId, true);
            text.Append("; swatches ").Append(ScreenRect(grid != null ? grid.Parent : null));
            foreach (uint id in new uint[] { ColorDeleteButtonControlID, ColorShareButtonControlID, ColorButtonControlID })
            {
                WindowBase button = controller.GetChildByID(id, true);
                text.Append("; ").Append(id.ToString("X8")).Append(' ');
                if (button == null)
                {
                    text.Append("missing");
                    continue;
                }
                Rect local = button.Area;
                text.Append(ScreenRect(button)).Append(" area ").Append((int)local.TopLeft.x).Append(',').Append((int)local.TopLeft.y)
                    .Append(button.Visible ? " shown" : " hidden")
                    .Append(button.Enabled ? string.Empty : " disabled")
                    .Append(", icon drawn at ").Append(BetterCASGameIcons.DescribeCover(button));
                WindowBase parent = button.Parent;
                text.Append(", in ").Append(parent != null ? parent.ID.ToString("X8") + " " + ScreenRect(parent) : "nothing");
                try
                {
                    Vector2 middle = button.WindowToScreen(new Vector2(button.Area.Width * 0.5f, button.Area.Height * 0.5f));
                    WindowBase under = UIManager.GetWindowFromPoint(middle);
                    text.Append(", under its middle: ").Append(under == null ? "nothing"
                        : under.GetType().Name + " " + under.ID.ToString("X8") + (under == button ? " (itself)" : string.Empty));
                }
                catch (Exception error)
                {
                    text.Append(", under: ").Append(error.Message);
                }
            }
            text.Append("; placed ").Append(sRowCalls).Append(" times, moved ").Append(sRowMoves)
                .Append(", watch ").Append(sRowWatchHost != null ? "on" : "off").Append(", last move: ").Append(sRowLast);
            return text.ToString();
        }

        private static string ScreenRect(WindowBase window)
        {
            if (window == null)
            {
                return "none";
            }
            Vector2 a = window.WindowToScreen(new Vector2(0f, 0f));
            return "(" + (int)a.x + "," + (int)a.y + " " + (int)window.Area.Width + "x" + (int)window.Area.Height + ")";
        }

        // Hats: Delete / Share / Save are hidden while disabled instead of staying grey.
        // In Hair mode EA already hides them with mHatsCustomWindow.
        private static void SyncHatActionButtonsVisibility(CASHair controller, CASHair.HairType hairType)
        {
            if (controller == null || hairType != CASHair.HairType.Hat)
            {
                return;
            }
            foreach (Button button in new Button[]
            {
                GetButton(HatsDeleteButtonField, controller),
                GetButton(HatsShareButtonField, controller),
                GetButton(SaveButtonField, controller)
            })
            {
                if (button != null)
                {
                    button.Visible = button.Enabled;
                }
            }
            LayoutHatActionRow(controller);
        }

        // ---- the hat row, placed again on a few of the next frames (see RebuildHairCatalog)
        private static WindowBase sHatRowHost;
        private static int sHatRowFrames;
        private const int HatRowLastFrame = 20;

        private static void PlaceHatRowAgainSoon(CASHair controller)
        {
            try
            {
                sHatRowFrames = 0;
                if (controller == null)
                {
                    return;
                }
                if (sHatRowHost != null)
                {
                    if (sHatRowHost == controller)
                    {
                        return;   // already counting: it starts again from 0
                    }
                    // Counting on a Hair screen that closed before its last frame: its tick
                    // never came again and the row was never placed again after. Started
                    // again on this one.
                    StopHatRowTick();
                }
                sHatRowHost = controller;
                controller.Tick += OnHatRowTick;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.PlaceHatRowAgainSoon", bcError);
                sHatRowHost = null;
            }
        }

        private static void OnHatRowTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                sHatRowFrames++;
                CASHair controller = sBoundController;
                bool alive = controller != null && !controller.Disposed && HairTypeField != null;
                bool hats = alive && CurrentHairType(controller) == CASHair.HairType.Hat;
                if (alive && (sHatRowFrames == 2 || sHatRowFrames == 6 || sHatRowFrames == HatRowLastFrame))
                {
                    if (hats)
                    {
                        SyncHatActionButtonsVisibility(controller, CASHair.HairType.Hat);
                    }
                    else
                    {
                        CenterHairColorRow(controller);
                    }
                }
                if (!alive || sHatRowFrames >= HatRowLastFrame)
                {
                    StopHatRowTick();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.OnHatRowTick", bcError);
                StopHatRowTick();
            }
        }

        private static void StopHatRowTick()
        {
            try
            {
                if (sHatRowHost != null)
                {
                    sHatRowHost.Tick -= OnHatRowTick;
                }
            }
            catch (Exception)
            {
            }
            sHatRowHost = null;
        }

        /*
         * Hats: ONE action row, the "Create a style" row, centered under the pager:
         *   [hat delete][hat share][save] (only when usable), [color delete][color share],
         *   [color], then [Create a style].
         * Placed in SCREEN coordinates because the buttons have two different parents.
         */
        private static void LayoutHatActionRow(CASHair controller)
        {
            try
            {
                Button design = GetButton(DesignButtonField, controller);
                WindowBase firstPage = controller.GetChildByID(FirstPageButtonControlID, true);
                WindowBase lastPage = controller.GetChildByID(LastPageButtonControlID, true);
                if (design == null || !design.Visible || firstPage == null || lastPage == null)
                {
                    if (BetterCASTiming.Enabled)
                    {
                        BetterCASTiming.SetStickyLine("hat row", "NOT PLACED: design button "
                            + (design == null ? "missing" : (design.Visible ? "shown" : "hidden"))
                            + ", pager " + (firstPage == null || lastPage == null ? "missing" : "found"));
                    }
                    return;
                }

                float rowTop = design.WindowToScreen(new Vector2(0f, 0f)).y;
                float center = (firstPage.WindowToScreen(new Vector2(0f, 0f)).x
                    + lastPage.WindowToScreen(new Vector2(0f, 0f)).x + BCScale.S(28f)) * 0.5f;

                WindowBase[] packed = new WindowBase[]
                {
                    GetButton(HatsDeleteButtonField, controller),
                    GetButton(HatsShareButtonField, controller),
                    GetButton(SaveButtonField, controller),
                    controller.GetChildByID(ColorDeleteButtonControlID, true),
                    controller.GetChildByID(ColorShareButtonControlID, true)
                };
                WindowBase color = controller.GetChildByID(ColorButtonControlID, true);

                // 28 px visible icons, 34 px apart.
                int count = color != null ? 1 : 0;
                foreach (WindowBase w in packed)
                {
                    if (w != null && w.Visible)
                    {
                        count++;
                    }
                }
                float x = (float)Math.Round(center - BCScale.S(count * 34f + 28f) * 0.5f);

                foreach (WindowBase w in packed)
                {
                    if (w != null && w.Visible)
                    {
                        MoveToScreen(w, x, rowTop);
                        x += BCScale.S(34f);
                    }
                }
                if (color != null)
                {
                    MoveToScreen(color, x, rowTop);
                    x += BCScale.S(34f);
                }
                MoveToScreen(design, x, rowTop);

                if (BetterCASTiming.Enabled)
                {
                    // Developer timing only: where each button of the row ended up.
                    string[] names = new string[] { "hat delete", "hat share", "save", "color delete", "color share" };
                    string line = "center " + (int)center + ", top " + (int)rowTop;
                    for (int i = 0; i < packed.Length; i++)
                    {
                        line += "; " + names[i] + " " + DescribeRowButton(packed[i]);
                    }
                    line += "; color " + DescribeRowButton(color) + "; design " + DescribeRowButton(design);
                    BetterCASTiming.SetStickyLine("hat row", line);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.LayoutHatActionRow", bcError);
                // Layout only: never block the CAS.
            }
        }

        private static string DescribeRowButton(WindowBase window)
        {
            if (window == null)
            {
                return "none";
            }
            Vector2 at = window.WindowToScreen(new Vector2(0f, 0f));
            Button button = window as Button;
            return (window.Visible ? "shown" : "hidden") + (button != null && !button.Enabled ? " off" : string.Empty)
                + " at " + (int)at.x + "," + (int)at.y;
        }

        private static void MoveToScreen(WindowBase window, float screenX, float screenY)
        {
            Vector2 now = window.WindowToScreen(new Vector2(0f, 0f));
            Vector2 position = window.Position;
            window.Position = new Vector2(position.x + screenX - now.x, position.y + screenY - now.y);
        }

        private static void SetNativeShortPanelHeight(float height)
        {
            try
            {
                object physical = PhysicalSingletonField != null ? PhysicalSingletonField.GetValue(null) : null;
                if (physical != null && SetShortPanelHeightMethod != null)
                {
                    BetterCASCall.Invoke(SetShortPanelHeightMethod, physical, new object[] { height });
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.SetNativeShortPanelHeight", bcError);
            }
        }

        // Rear CASPhysical panel: the "Long" one, at Hair height, in both modes.
        private static void UseLongPanel(bool hatMode)
        {
            try
            {
                WindowBase physical = PhysicalSingletonField != null ? PhysicalSingletonField.GetValue(null) as WindowBase : null;
                if (physical == null)
                {
                    return;
                }
                WindowBase longPanel = physical.GetChildByID(PhysicalLongPanelControlID, true);
                WindowBase shortPanel = physical.GetChildByID(PhysicalShortPanelControlID, true);
                if (hatMode && (longPanel == null || shortPanel == null))
                {
                    return;
                }

                float height = HairPhysicalPanelHeight + BCScale.S(BetterCASHairSize.ExtraHeightDesign);
                SetWindowHeight(physical, height);
                SetWindowHeight(longPanel, height);
                BetterCASHairSize.WidenRearPanel(physical, longPanel, HairPhysicalPanelHeight);

                if (hatMode)
                {
                    longPanel.Visible = true;
                    shortPanel.Visible = false;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.UseLongPanel", bcError);
            }
        }

        // EA's HideUnusedIcons spacing, centered on the wider BetterCAS header.
        private static void CenterHairCategoryButtons(CASHair controller)
        {
            List<Button> buttons = new List<Button>();
            foreach (uint id in new uint[] { HairCategoryButtonControlID, HatCategoryButtonControlID })
            {
                Button button = controller.GetChildByID(id, true) as Button;
                if (button != null && button.Visible)
                {
                    buttons.Add(button);
                }
            }
            if (buttons.Count == 0)
            {
                return;
            }

            // EA's sum: 42 px buttons, 40 apart (2 px overlap), so the row is
            // count * 42 - (count - 1) * 2 wide. The overlap was added instead of taken
            // off: the two buttons sat 2 px left of the centre.
            float count = buttons.Count;
            float x = HairCategoryButtonsCenterX + BCScale.S(BetterCASHairSize.ExtraDesign * 0.5f)
                - BCScale.S(count * 0.5f * 42f + (count - 1f) * 0.5f * -2f);
            foreach (Button button in buttons)
            {
                button.Position = new Vector2(x, button.Position.y);
                x += BCScale.S(40f);
            }
        }

        private static void HideLegacyDividers(CASHair controller)
        {
            foreach (uint id in LegacyDividerIds)
            {
                SetVisible(controller.GetChildByID(id, true), false);
            }
        }

        // ================================================================ pager

        private static void BindPagingControls(CASHair controller)
        {
            // Mouse wheel on the catalog: previous / next page. The catalog panel holds the
            // grid, so its walk already reaches the grid and its tiles: a second walk of the
            // grid here was done for nothing (the new tiles get the wheel when the page is
            // made, AttachWheelToTiles). The grid stays the area the wheel pages over.
            BetterCASWheelPaging.Attach(controller.GetChildByID(CatalogPanelControlID, true), BetterWheelPageStep);
            BetterCASWheelPaging.SetCatalogArea(sBoundGrid, BetterWheelPageStep);

            BindPageButton(ref sFirstPageButton, controller.GetChildByID(FirstPageButtonControlID, true) as Button, OnFirstPageClick);
            BindPageButton(ref sPreviousPageButton, controller.GetChildByID(PreviousPageButtonControlID, true) as Button, OnPreviousPageClick);
            BindPageButton(ref sNextPageButton, controller.GetChildByID(NextPageButtonControlID, true) as Button, OnNextPageClick);
            BindPageButton(ref sLastPageButton, controller.GetChildByID(LastPageButtonControlID, true) as Button, OnLastPageClick);
            sPageText = controller.GetChildByID(PageTextControlID, true) as Text;

            UpdatePagingPresentation();
        }

        private static void BindPageButton(ref Button field, Button button, UIEventHandler<UIButtonClickEventArgs> handler)
        {
            if (field != null && !ReferenceEquals(field, button))
            {
                field.Click -= handler;
            }
            field = button;
            if (field != null)
            {
                field.Click -= handler;
                field.Click += handler;
                field.Visible = true;
                field.MoveToFront();
            }
        }

        private static void OnFirstPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            GoToPage(0);
        }

        private static void OnPreviousPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            GoToPage(sCurrentPage - 1);
        }

        private static void OnNextPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            GoToPage(sCurrentPage + 1);
        }

        private static void OnLastPageClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            GoToPage(sTotalPages - 1);
        }

        private static void BetterWheelPageStep(int step)
        {
            GoToPage(Math.Max(0, Math.Min(sTotalPages - 1, sCurrentPage + step)));
        }

        private static void GoToPage(int page)
        {
            if (page < 0 || page >= sTotalPages || page == sCurrentPage || sBoundController == null)
            {
                return;
            }
            BetterCASTiming.StartIfIdle(1000);
            sPageDirection = page > sCurrentPage ? 1 : -1;
            sCurrentPage = page;
            UpdatePagingPresentation();   // the page number follows every click at once
            RequestPageBuild();
        }

        // ================================================================ page fade-in

        // The old page stays as it is until the new one replaces it (no extra wait, no
        // white phase). The new hair pictures then appear a little transparent and fade
        // in quickly: the change is softer on the eyes and no slower. Only the pictures
        // fade: the tiles, their pack icons and the frame stay.
        // A single click builds the page on the next frame. Fast page changes (mouse
        // wheel, quick clicks) are not built one by one: while they keep coming, the old
        // page stays, and only the page the player stops on is built.
        // The fade is the opacity of each picture's ShadeColor, the tint EA itself puts
        // on grid pictures.
        private const uint TileThumbnailID = 32U;     // the picture of a GenericCasItem tile
        private const float FadeStartLevel = 0.4f;    // opacity of the new pictures when they appear
        private const int FadeInMs = 150;
        private const int MaxStepMs = 33;             // a frozen frame never skips the fade
        private const int TransitionTimeoutMs = 2000; // never leave the pictures faded
        private const int RapidRequestMs = 150;       // a request this soon after the last one (or a build) is "fast"
        private const int SettleMs = 120;             // fast page changes: build once they pause this long

        private const int TransitionIdle = 0;
        private const int TransitionPending = 1;      // build on the next frame
        private const int TransitionBuilding = 2;     // the page is filled a row per frame
        private const int TransitionFadingIn = 3;

        private static int sTransitionState = TransitionIdle;
        private static WindowBase sTransitionHost;
        private static int sTransitionLastRequest;
        private static int sTransitionReadyAt;
        private static int sLastBuildEnd;
        private static int sTransitionBuildPage = -1;
        private static float sShadeLevel = 1f;
        private static int sShadeLastTick;
        private static readonly List<WindowBase> sPageThumbnails = new List<WindowBase>();

        private static void RequestPageBuild()
        {
            int now = System.Environment.TickCount;
            // Measured from the end of the last build too: wheel steps that came during a
            // build's freeze all arrive right after it.
            bool rapid = unchecked(now - sTransitionLastRequest) < RapidRequestMs
                || unchecked(now - sLastBuildEnd) < RapidRequestMs;
            sTransitionLastRequest = now;
            if (sTransitionState == TransitionPending)
            {
                // Already planned: it builds the latest page, once the requests pause.
                if (rapid)
                {
                    sTransitionReadyAt = now + SettleMs;
                }
                return;
            }
            sTransitionReadyAt = rapid ? now + SettleMs : now;
            // A page being built is no longer wanted: the new one replaces it.
            CancelPageFill();
            if (sTransitionState == TransitionIdle)
            {
                CancelPrefetch();
            }
            sTransitionState = TransitionPending;
            if (sTransitionHost == null)
            {
                sTransitionHost = BetterCASFrame.Host(sBoundGrid);
                sTransitionHost.Tick += OnPageTransitionTick;
            }
        }

        private static void OnPageTransitionTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                int now = System.Environment.TickCount;
                if (sTransitionState == TransitionIdle || sBoundController == null || sBoundGrid == null
                    || unchecked(now - sTransitionLastRequest) > TransitionTimeoutMs)
                {
                    EndPageTransition();
                    return;
                }

                if (sTransitionState == TransitionPending)
                {
                    if (unchecked(now - sTransitionReadyAt) < 0)
                    {
                        return;   // page changes still coming: the old page stays
                    }
                    sTransitionState = TransitionBuilding;
                    sTransitionBuildPage = sCurrentPage;
                    sShadeLevel = FadeStartLevel;   // the new tiles take it as they are created
                    RenderCurrentPage(sBoundController, ResourceKey.CreateUILayoutKey("GenericCasItem", 0U));
                    sLastBuildEnd = System.Environment.TickCount;
                    BetterCASTiming.Mark("page");
                    BetterCASTiming.Show(sLastPageButton, "Hair page");
                    if (sFillHost == null)
                    {
                        OnPageBuilt();   // the whole page at once (or nothing to build)
                    }
                }
                else if (sTransitionState == TransitionFadingIn)
                {
                    AnimateShade(now);
                    if (sShadeLevel >= 1f)
                    {
                        EndPageTransition();
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.OnPageTransitionTick", bcError);
                EndPageTransition();
            }
        }

        // Raises the pictures' opacity. Each frame counts for MaxStepMs at most: the
        // frame of a page build (the game is frozen for a moment) does not make the
        // fade jump to the end.
        private static void AnimateShade(int now)
        {
            int step = unchecked(now - sShadeLastTick);
            sShadeLastTick = now;
            if (step <= 0)
            {
                return;
            }
            if (step > MaxStepMs)
            {
                step = MaxStepMs;
            }
            float level = Math.Min(1f, sShadeLevel + (1f - FadeStartLevel) * step / FadeInMs);
            if (level != sShadeLevel)
            {
                sShadeLevel = level;
                ApplyShade();
            }
        }

        // Called when every tile of the page on screen exists.
        private static void OnPageBuilt()
        {
            if (sTransitionState != TransitionBuilding)
            {
                return;
            }
            if (sTransitionBuildPage != sCurrentPage)
            {
                sTransitionState = TransitionPending;   // another page was asked for meanwhile
                return;
            }
            sTransitionState = TransitionFadingIn;
            sShadeLastTick = System.Environment.TickCount;
        }

        // New tiles start fully opaque: during a page change they take the current
        // opacity in the same frame, before the game draws them.
        private static void ShadeNewTilesIfFading(ItemGrid grid)
        {
            if (sTransitionState == TransitionIdle || grid == null)
            {
                return;
            }
            CollectPageThumbnails(grid);
            ApplyShade();
        }

        private static void CollectPageThumbnails(ItemGrid grid)
        {
            sPageThumbnails.Clear();
            if (grid == null)
            {
                return;
            }
            try
            {
                foreach (ItemGridCellItem item in grid.Items)
                {
                    if (item.mWin == null)   // ItemGridCellItem is a struct
                    {
                        continue;
                    }
                    WindowBase thumbnail = item.mWin.GetChildByID(TileThumbnailID, true);
                    if (thumbnail != null)
                    {
                        sPageThumbnails.Add(thumbnail);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.CollectPageThumbnails", bcError);
            }
        }

        private static void ApplyShade()
        {
            uint alpha = (uint)(sShadeLevel * 255f + 0.5f);
            if (alpha > 255U)
            {
                alpha = 255U;
            }
            Color shade = new Color((alpha << 24) | 0x00FFFFFFU);
            for (int i = 0; i < sPageThumbnails.Count; i++)
            {
                WindowBase thumbnail = sPageThumbnails[i];
                try
                {
                    if (thumbnail != null && !thumbnail.Disposed)
                    {
                        thumbnail.ShadeColor = shade;
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASHair.ApplyShade", bcError);
                }
            }
        }

        // Brings the pictures to full opacity at once and stops the page change.
        private static void EndPageTransition()
        {
            sTransitionState = TransitionIdle;
            sTransitionBuildPage = -1;
            if (sTransitionHost != null)
            {
                try
                {
                    sTransitionHost.Tick -= OnPageTransitionTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASHair.EndPageTransition", bcError);
                }
                sTransitionHost = null;
            }
            if (sShadeLevel < 1f)
            {
                sShadeLevel = 1f;
                ApplyShade();
            }
            sPageThumbnails.Clear();
        }

        private static void ClampCurrentPage()
        {
            if (sTotalPages <= 0 || sCurrentPage < 0)
            {
                sCurrentPage = 0;
            }
            else if (sCurrentPage >= sTotalPages)
            {
                sCurrentPage = sTotalPages - 1;
            }
        }

        // New tiles need the mouse wheel too. Not done on every page change: it walks
        // every window of every tile, and reused tiles already have it.
        private static void AttachWheelToTiles()
        {
            BetterCASWheelPaging.Attach(sBoundGrid, BetterWheelPageStep);
        }

        private static void UpdatePagingPresentation()
        {
            HideNativeScrolling(sBoundGrid);

            bool hasPrevious = sCurrentPage > 0;
            bool hasNext = sCurrentPage < sTotalPages - 1;
            UpdatePageButton(sFirstPageButton, hasPrevious, BetterCASText.FirstPage);
            UpdatePageButton(sPreviousPageButton, hasPrevious, BetterCASText.PreviousPage);
            UpdatePageButton(sNextPageButton, hasNext, BetterCASText.NextPage);
            UpdatePageButton(sLastPageButton, hasNext, BetterCASText.LastPage);

            if (sPageText != null)
            {
                sPageText.Caption = sTotalPages <= 0 ? "0/0" : (sCurrentPage + 1) + "/" + sTotalPages;
                sPageText.Visible = true;
                sPageText.MoveToFront();
            }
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

        // ================================================================ small helpers

        private static CASHair.HairType CurrentHairType(CASHair controller)
        {
            return (CASHair.HairType)HairTypeField.GetValue(controller);
        }

        // Not named GetWornPart: EA's CASHair has a method with that name.
        private static CASPart BetterGetWornPart(CASHair controller)
        {
            if (controller == null || GetWornPartMethod == null)
            {
                return default(CASPart);
            }
            object result = BetterCASCall.Invoke(GetWornPartMethod, controller, null);
            return result is CASPart ? (CASPart)result : default(CASPart);
        }

        private static void HideNativeScrolling(ItemGrid grid)
        {
            if (grid == null)
            {
                return;
            }
            if (grid.VScrollbar != null)
            {
                grid.VScrollbar.Visible = false;
            }
            if (grid.HScrollbar != null)
            {
                grid.HScrollbar.Visible = false;
            }
        }

        private static void SetControlArea(CASHair controller, uint controlId, Rect area)
        {
            WindowBase control = controller.GetChildByID(controlId, true);
            if (control != null)
            {
                control.Area = area;
            }
        }

        private static void SetWindowHeight(WindowBase window, float height)
        {
            if (window != null)
            {
                Rect area = window.Area;
                area.Height = height;
                window.Area = area;
            }
        }

        private static void SetVisible(WindowBase window, bool visible)
        {
            if (window != null)
            {
                window.Visible = visible;
            }
        }

        private static void SetEnabled(WindowBase window, bool enabled)
        {
            if (window != null)
            {
                window.Enabled = enabled;
            }
        }

        private static ItemGrid GetItemGrid(FieldInfo field, CASHair controller)
        {
            return field != null && controller != null ? field.GetValue(controller) as ItemGrid : null;
        }

        private static Button GetButton(FieldInfo field, CASHair controller)
        {
            return field != null && controller != null ? field.GetValue(controller) as Button : null;
        }
    }
    /*
     * Size of the Hair catalog: columns (to the right) and rows (down).
     * Not a patch class: no MonoPatcher rules apply here.
     *
     * Each column beyond 4 adds 96 layout pixels to the right, each row beyond 4 adds
     * 96 pixels down:
     *   - the catalog frame, its container and the grid grow;
     *   - the title, the Hair / Hat buttons, the pager, the hair color panel and the hat
     *     buttons move by half the extra width (they stay centered);
     *   - the filter, the compact-hats and columns buttons move by the whole extra
     *     width (they stay on the right edge);
     *   - the pager, the rows button, the hair color panel and the hat buttons move
     *     down by the extra height;
     *   - the white panel behind (EA's CASPhysical panel, shared with Beard, Eyebrows...)
     *     grows, and gets its size back as soon as the Hair screen is left.
     * The limits come from the screen, like the Clothing catalog: the panel and the
     * Outfit window stay in the left 52% of the screen, above CAS's bottom bar.
     */
    internal static class BetterCASHairSize
    {
        private const float PitchDesign = 96f;
        private const float PanelRightDesign = 487f;    // white panel, Hair window pixels, at 4 columns
        private const float PanelBottomDesign = 746f;   // white panel, Hair window pixels, at 4 rows
        private const float OutfitWindowDesign = 85f;   // gap + "Outfit" window, right of the panel
        private const float BottomBarDesign = 120f;     // CAS bottom bar + margin
        private const float LeftShareOfScreen = 0.52f;
        private const int MaxSizeEver = 8;

        internal static int MaxColumns = 4;
        internal static int MaxRows = 4;
        private const int ScreenFewestRows = 2;

        // Layout pixels added (0 at 4 x 4; less than 0 with fewer than 4 rows). Read by
        // the Outfit window and the copy button.
        internal static float ExtraDesign;
        internal static float ExtraHeightDesign;

        private const uint FrameId = 0x05DBCF23U;
        private const uint ColorPanelId = 0x05DBCF20U;
        private const uint ContentFilterHolderId = 0x05DBB910U;

        private const int MoveNone = 0;
        private const int MoveHalf = 1;
        private const int MoveFull = 2;

        private static readonly uint[] Ids = new uint[]
        {
            0x05DBCF01U,   // title
            0x05DBB90FU,   // filter
            0x0BCA2007U,   // compact hats
            0x0BCA2008U,   // columns
            0x05DBB910U,   // EA's content filter list position holder
            0x00010005U,   // lock category
            0x0BCA2002U, 0x0BCA2003U, 0x0BCA2004U, 0x0BCA2005U, 0x0BCA2006U,   // pager
            0x0BCA2009U,   // rows
            0x05DBCF30U    // hat buttons (Save, Design, Share, Delete)
        };
        private static readonly int[] MoveX = new int[]
        {
            MoveHalf, MoveFull, MoveFull, MoveFull, MoveFull, MoveFull,
            MoveHalf, MoveHalf, MoveHalf, MoveHalf, MoveHalf,
            MoveNone,
            MoveHalf
        };
        private static readonly bool[] MoveDown = new bool[]
        {
            false, false, false, false, false, false,
            true, true, true, true, true,
            true,
            true
        };

        // Windows are compared with ==: for a plain window the game returns a NEW C# object
        // each time it is asked for (frame.Parent...), == compares the real window behind.
        private static WindowBase sController;
        private static readonly Dictionary<uint, Vector2> sOriginalPositions = new Dictionary<uint, Vector2>();
        private static readonly List<WindowBase> sResized = new List<WindowBase>();
        private static readonly List<Vector2> sResizedOriginal = new List<Vector2>();

        // Called before the pages are built.
        internal static void UpdateLimits(WindowBase controller)
        {
            try
            {
                Bind(controller);
                MaxColumns = 4;
                MaxRows = 4;
                Window main = UIManager.GetMainWindow();
                if (controller == null || main == null || main.Area.Width <= 0f || main.Area.Height <= 0f)
                {
                    return;
                }
                float right = controller.WindowToScreen(new Vector2(BCScale.S(PanelRightDesign), 0f)).x;
                float bottom = controller.WindowToScreen(new Vector2(0f, BCScale.S(PanelBottomDesign))).y;
                float pitch = BCScale.S(PitchDesign);
                float roomRight = main.Area.Width * LeftShareOfScreen - right - BCScale.S(OutfitWindowDesign);
                float roomDown = main.Area.Height - BCScale.S(BottomBarDesign) - bottom;
                MaxColumns = Math.Min(MaxSizeEver, 4 + Math.Max(0, (int)Math.Floor(roomRight / pitch)));
                // Fewer than 4 rows when the screen is too short for 4 (small resolutions,
                // windowed game), never fewer than ScreenFewestRows.
                MaxRows = Math.Min(MaxSizeEver, Math.Max(ScreenFewestRows, 4 + (int)Math.Floor(roomDown / pitch)));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.UpdateLimits", bcError);
                MaxColumns = 4;
                MaxRows = 4;
            }
        }

        internal static void SetSize(int columns, int rows)
        {
            ExtraDesign = PitchDesign * (columns - 4);
            ExtraHeightDesign = PitchDesign * (rows - 4);
        }

        internal static void Apply(WindowBase controller, ItemGrid grid)
        {
            try
            {
                if (controller == null)
                {
                    return;
                }
                Bind(controller);
                float extra = BCScale.S(ExtraDesign);
                float half = (float)Math.Floor(extra / 2f);
                float down = BCScale.S(ExtraHeightDesign);

                for (int i = 0; i < Ids.Length; i++)
                {
                    float dx = MoveX[i] == MoveFull ? extra : (MoveX[i] == MoveHalf ? half : 0f);
                    Shift(controller, Ids[i], dx, MoveDown[i] ? down : 0f, true);
                }
                // One hair colour per outfit: left of the padlock, which just moved.
                CASHairPatch_Pagination.PlaceHairColorButton(controller);
                // The color panel's height is placed by the Hair code each time: x only.
                Shift(controller, ColorPanelId, half, 0f, false);
                // EA's filter list follows its moved position holder.
                BetterCASClothingSize.PlaceContentFilter(controller.GetChildByID(ContentFilterHolderId, true));

                WindowBase frame = controller.GetChildByID(FrameId, true);
                Resize(frame, extra, down);
                if (frame != null)
                {
                    Resize(frame.Parent, extra, down);
                }
                Resize(grid, extra, down);
                PlaceAroundDoneButton(controller, extra);
                // The Delete / Share / Color row over the swatches, once everything above moved:
                // the color panel moves by half the extra width, the row did not follow (seen in
                // game with 7 tiles per row: the row left of the swatches, Color not clickable).
                CASHairPatch_Pagination.CenterHairColorRow(controller as CASHair);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.Apply", bcError);
            }
        }

        // ---------------------------------------------------------------- EA's X (Done)

        // EA's X sits in the notch of the Physical panel, with the columns arrow: the X
        // follows the panel's right edge, the arrow goes just left of it, above the tools
        // row (BetterCASCloseButton).
        private const uint ColumnsButtonId = 0x0BCA2008U;
        private const uint LockButtonId = 0x00010005U;
        private const uint FilterButtonId = 0x05DBB90FU;

        private static void PlaceAroundDoneButton(WindowBase controller, float extra)
        {
            WindowBase physical = sRearPhysical;
            if (physical == null || physical.Disposed || controller == null)
            {
                return;
            }
            WindowBase toolsRow = controller.GetChildByID(LockButtonId, true);
            if (toolsRow == null)
            {
                toolsRow = controller.GetChildByID(FilterButtonId, true);
            }
            BetterCASCloseButton.Place(physical, Original(physical).x, extra,
                controller.GetChildByID(ColumnsButtonId, true), toolsRow, controller.GetChildByID(FilterButtonId, true));
            if (extra > 0.5f)
            {
                EnsureRearWatch(physical);   // the X moved: it must come back when Hair goes
            }
        }

        // New Hair window (new CAS session): forget the old positions.
        private static void Bind(WindowBase controller)
        {
            if (controller == sController)
            {
                return;
            }
            sController = controller;
            sOriginalPositions.Clear();
            for (int i = sResized.Count - 1; i >= 0; i--)
            {
                bool gone = true;
                try
                {
                    gone = sResized[i] == null || sResized[i].Disposed;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("CASHair.Bind", bcError);
                }
                if (gone)
                {
                    sResized.RemoveAt(i);
                    sResizedOriginal.RemoveAt(i);
                }
            }
        }

        private static void Shift(WindowBase root, uint id, float dx, float dy, bool setY)
        {
            try
            {
                WindowBase window = root.GetChildByID(id, true);
                if (window == null)
                {
                    return;
                }
                Vector2 position = window.Position;
                Vector2 original;
                if (!sOriginalPositions.TryGetValue(id, out original))
                {
                    original = position;
                    sOriginalPositions[id] = original;
                }
                Vector2 wanted = new Vector2(original.x + dx, setY ? original.y + dy : position.y);
                if (Math.Abs(position.x - wanted.x) > 0.5f || Math.Abs(position.y - wanted.y) > 0.5f)
                {
                    window.Position = wanted;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.Shift", bcError);
            }
        }

        private static int IndexOf(WindowBase window)
        {
            for (int i = 0; i < sResized.Count; i++)
            {
                if (sResized[i] == window)
                {
                    return i;
                }
            }
            return -1;
        }

        // Original size of a window, recorded the first time it is seen.
        private static Vector2 Original(WindowBase window)
        {
            int index = IndexOf(window);
            if (index >= 0)
            {
                return sResizedOriginal[index];
            }
            Vector2 original = new Vector2(window.Area.Width, window.Area.Height);
            sResized.Add(window);
            sResizedOriginal.Add(original);
            return original;
        }

        private static void Resize(WindowBase window, float extraWidth, float extraHeight)
        {
            try
            {
                if (window == null)
                {
                    return;
                }
                Vector2 original = Original(window);
                SetSizeOf(window, original.x + extraWidth, original.y + extraHeight);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.Resize", bcError);
            }
        }

        private static void SetSizeOf(WindowBase window, float width, float height)
        {
            Rect area = window.Area;
            if (Math.Abs(area.Width - width) > 0.5f || Math.Abs(area.Height - height) > 0.5f)
            {
                window.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.TopLeft.x + width, area.TopLeft.y + height);
            }
        }

        // ---------------------------------------------------------------- white panel (shared)

        private static WindowBase sRearPhysical;
        private static WindowBase sRearLong;
        private static float sRearBaseHeight;
        private static float sRearSetHeight;
        private static float sRearSetExtra;
        private static int sRearWatchFrames;
        private static bool sRearWatching;
        private static WindowBase sRearWatchHost;
        // Frames left on which the watch looks at every frame (a button of the Physical
        // panel was just clicked: Hair may be leaving).
        private const int FastWatchFrames = 20;
        private static int sRearWatchFast;
        // A button that leaves Hair was clicked: the panel is no longer kept at Hair's
        // size (the next screen may already be giving it its own).
        private static bool sRearLeaving;
        // Hair has been seen on screen since the panel was last sized, and when that was.
        private static bool sRearSeenShown;
        private static int sRearSizedTick;
        private const int AppearMs = 3000;

        // Called by the Hair code after it set the panel heights (base height + extra rows).
        internal static void WidenRearPanel(WindowBase physical, WindowBase longPanel, float baseHeight)
        {
            try
            {
                float extra = BCScale.S(ExtraDesign);
                WidenOne(physical, extra);
                WidenOne(longPanel, extra);
                sRearPhysical = physical;
                sRearLong = longPanel;
                sRearBaseHeight = baseHeight;
                sRearSetHeight = baseHeight + BCScale.S(ExtraHeightDesign);
                sRearSetExtra = extra;
                sRearLeaving = false;
                if (!HairShown())
                {
                    // Sized before it is shown: the watch waits for it (see GiveRearBack).
                    sRearSeenShown = false;
                    sRearSizedTick = System.Environment.TickCount;
                }
                // The first frames after Hair opened are looked at one by one (see KeepRear).
                sRearWatchFast = FastWatchFrames;
                if (physical != null)
                {
                    // Also at the usual size: the watch is what keeps the panel right.
                    EnsureRearWatch(physical);
                    // Eyebrows, Beard or Body hair pressed: the panel goes back at once.
                    BetterCASTabLeave.WatchPhysical(physical);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.WidenRearPanel", bcError);
            }
        }

        // A button of the Physical panel was clicked, and EA has handled it
        // (BetterCASTabLeave). When that click left Hair, the panel and the X go back
        // now; when Hair is still there (its own button, or EA leaves it a little later),
        // the watch looks at each of the next frames instead of every 15.
        internal static void TabClicked()
        {
            if (!sRearWatching)
            {
                return;   // the panel has its usual size: nothing to give back
            }
            sRearWatchFast = FastWatchFrames;
            sRearLeaving = true;
            GiveRearBack(sRearWatchHost);
        }

        // Starts (or restarts) the watch that gives the shared panel and the X their
        // usual place back once the Hair screen is gone. It runs on a window that always
        // ticks (the scene), not on the panel: a panel of a CAS that was closed never
        // ticks again, and the watch would stay "on" for ever without doing its job
        // (the X then stayed out in the open on Eyebrows after Hair had been widened).
        private static void EnsureRearWatch(WindowBase physical)
        {
            WindowBase host = BetterCASFrame.Host(physical);
            if (sRearWatching && (sRearWatchHost == null || sRearWatchHost.Disposed || !(sRearWatchHost == host)))
            {
                StopRearWatch(sRearWatchHost);
            }
            if (!sRearWatching && host != null)
            {
                sRearWatching = true;
                sRearWatchFrames = 0;
                sRearWatchHost = host;
                host.Tick += OnRearWatchTick;
            }
        }

        private static void WidenOne(WindowBase window, float extra)
        {
            if (window == null)
            {
                return;
            }
            Vector2 original = Original(window);
            SetSizeOf(window, original.x + extra, window.Area.Height);
        }

        // Once the Hair screen is gone (Beard, Eyebrows, another tab...), the shared panel
        // gets its size back, unless another screen already gave it its own size.
        private static void OnRearWatchTick(WindowBase sender, UIEventArgs args)
        {
            if (sRearWatchFast > 0)
            {
                sRearWatchFast--;   // a button of the panel was just clicked: every frame
            }
            else if (++sRearWatchFrames < 15)
            {
                return;
            }
            sRearWatchFrames = 0;
            GiveRearBack(sRearWatchHost != null ? sRearWatchHost : sender);
        }

        // Hair is gone: the shared panel and the X get their usual place back and the
        // watch stops. Nothing is done while Hair is on screen.
        private static void GiveRearBack(WindowBase watchHost)
        {
            try
            {
                if (HairShown())
                {
                    sRearSeenShown = true;
                    if (!sRearLeaving)
                    {
                        KeepRear(sRearPhysical);
                        KeepRear(sRearLong);
                    }
                    return;
                }
                // Hair has just been sized but is not on screen YET: the game fills the
                // catalog first and shows the Hair window a moment later. Taking that for
                // "Hair is gone" gave the panel its usual size back right before Hair
                // appeared, and stopped the watch: the catalog then hung out of a panel one
                // row too short (seen in game, when entering Hair). The panel is kept, and
                // the watch goes on, until Hair shows up - or for AppearMs at most, in case
                // it never does.
                if (!sRearSeenShown && !sRearLeaving
                    && unchecked(System.Environment.TickCount - sRearSizedTick) < AppearMs)
                {
                    sRearWatchFast = Math.Max(sRearWatchFast, 2);   // look again on the next frames
                    KeepRear(sRearPhysical);
                    KeepRear(sRearLong);
                    return;
                }
                // Another category was pressed: the panel fades out with Hair, at the size
                // Hair gave it. The watch looks again until it is gone.
                if (BetterCASTabLeave.Physical.FadingOut(sRearPhysical))
                {
                    return;
                }
                if (!BetterCASTabLeave.Physical.Gone(sRearPhysical))
                {
                    RestoreRear(sRearPhysical);
                    RestoreRear(sRearLong);
                    BetterCASCloseButton.Restore(sRearPhysical);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.GiveRearBack", bcError);
            }
            sRearWatchFast = 0;
            StopRearWatch(watchHost);
        }

        // While Hair is on screen, the shared panel keeps the size Hair gave it. The first
        // time Hair opens in a Create-a-Sim, the game sets the panel back to its own size
        // right after Hair has sized it (seen in game: the catalog then hung out of a
        // small panel until Hair was closed and opened again). Nothing is written when
        // the size is right.
        private static void KeepRear(WindowBase window)
        {
            if (window == null || window.Disposed)
            {
                return;
            }
            int index = IndexOf(window);
            if (index < 0)
            {
                return;
            }
            SetSizeOf(window, sResizedOriginal[index].x + sRearSetExtra, sRearSetHeight);
        }

        private static bool HairShown()
        {
            WindowBase hair = sController;
            return hair != null && !hair.Disposed && hair.Visible;
        }

        private static void RestoreRear(WindowBase window)
        {
            if (window == null || window.Disposed)
            {
                return;
            }
            int index = IndexOf(window);
            Rect area = window.Area;
            float width = area.Width;
            float height = area.Height;
            if (index >= 0 && Math.Abs(width - (sResizedOriginal[index].x + sRearSetExtra)) <= 0.5f)
            {
                width = sResizedOriginal[index].x;
            }
            if (Math.Abs(height - sRearSetHeight) <= 0.5f)
            {
                height = sRearBaseHeight;
            }
            SetSizeOf(window, width, height);
        }

        private static void StopRearWatch(WindowBase host)
        {
            sRearWatching = false;
            sRearWatchHost = null;
            try
            {
                if (host != null && !host.Disposed)
                {
                    host.Tick -= OnRearWatchTick;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASHair.StopRearWatch", bcError);
            }
        }
    }
}
