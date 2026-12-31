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

namespace BetterCAS
{
    /*
     * Premade Sims screen (CASLoadSim): pagination "< 1/9 >" + mouse wheel.
     *
     * EA reads the FULL description of every Sim in the bin on each opening and
     * each filter change, just to know its age and gender, then creates a tile
     * for each one. With many Sims the screen takes a long time to appear.
     *
     * Here:
     *   - only one page of 9 Sims (3 x 3, the grid size) is created at a time;
     *   - the page shows as soon as its 9 Sims are found; the rest of the bin
     *     is read in the background, one Sim per frame, to count the pages;
     *   - each Sim's age / gender / species / body shape is kept in memory:
     *     changing a filter or reopening the screen reads nothing again;
     *   - the filters follow EA's exact logic (IsFilterSatisfied).
     *
     * The LAYO adds the 5 pager controls 0x0BCA8002..8006 to CASLoadSim.
     */
    [TypePatch(typeof(CASLoadSim))]
    public class BetterCASLoadSimPatch
    {
        private const uint FirstPageButtonID = 0x0BCA8002U;
        private const uint PreviousPageButtonID = 0x0BCA8003U;
        private const uint NextPageButtonID = 0x0BCA8004U;
        private const uint LastPageButtonID = 0x0BCA8005U;
        private const uint PageTextID = 0x0BCA8006U;

        private const uint LoadingIndicatorID = 0x05DA9807U;   // EA's "loading" indicator
        private const uint SimSpeciesTabID = 0x0C08B9E1U;      // EA ControlIDs.SimSort
        private const uint ToddlerTabID = 0x05DA9817U;         // EA ControlIDs.ToddlerTab

        private const int PageSize = 9;                        // EA grid: 3 x 3
        private const int MaxRecentDescriptions = 45;          // about 5 pages of descriptions kept

        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Type LoadSimType = typeof(CASLoadSim);

        // A choice of the screen read through EA's own method (None when the call was refused).
        private static CASAgeGenderFlags AgeGenderOf(object value)
        {
            return value is CASAgeGenderFlags ? (CASAgeGenderFlags)value : CASAgeGenderFlags.None;
        }
        private static readonly FieldInfo SimGridField = LoadSimType.GetField("mSimGrid", Flags);
        private static readonly FieldInfo NoCustomTextField = LoadSimType.GetField("mNoCustomText", Flags);
        private static readonly FieldInfo CurrSpeciesField = LoadSimType.GetField("mCurrSpeciesID", Flags);
        private static readonly FieldInfo CurrAgeField = LoadSimType.GetField("mCurrAge", Flags);
        private static readonly FieldInfo CurrPairField = LoadSimType.GetField("mCurrSimDescKeyPair", Flags);
        private static readonly FieldInfo PreviousSelectionField = LoadSimType.GetField("mPreviousSelection", Flags);
        private static readonly FieldInfo CustomOnlyField = LoadSimType.GetField("mFilter", Flags);   // "custom content" button
        private static readonly MethodInfo ClearThumbnailItemsMethod = LoadSimType.GetMethod("ClearThumbnailItems", Flags);
        private static readonly MethodInfo SetBodyShapeBlockVisibleMethod = LoadSimType.GetMethod("SetBodyShapeBlockVisible", Flags);
        private static readonly MethodInfo GetCurrentSpeciesMethod = LoadSimType.GetMethod("GetCurrentSpecies", Flags);
        private static readonly MethodInfo GetCurrentAgeMethod = LoadSimType.GetMethod("GetCurrentAge", Flags);
        private static readonly MethodInfo GetCurrentGenderMethod = LoadSimType.GetMethod("GetCurrentGender", Flags);
        private static readonly MethodInfo GetCurrentBodyshapeMethod = LoadSimType.GetMethod("GetCurrentBodyshape", Flags);
        private static readonly MethodInfo AddSimGridItemMethod = LoadSimType.GetMethod("AddSimGridItem", Flags);
        private static readonly MethodInfo SetCustomButtonStatesMethod = LoadSimType.GetMethod("SetCustomButtonStates", Flags);

        // ---------------------------------------------------------------- Sim data kept for the whole game

        private sealed class SimMeta
        {
            public bool Valid;
            public bool Excluded;                     // occult type 4096: EA never shows it
            public ResourceKeyContentCategory Category;
            public CASAgeGenderFlags Age;
            public CASAgeGenderFlags Gender;
            public CASAgeGenderFlags Species;
            public uint Bodyshape;
            public bool IsHuman;
            public bool IsDog;
            public bool IsLittleDog;
            public bool IsFullSizeDog;
        }

        private static readonly Dictionary<ResourceKey, SimMeta> sMeta = new Dictionary<ResourceKey, SimMeta>();
        private static readonly Dictionary<ResourceKey, ISimDescription> sRecent = new Dictionary<ResourceKey, ISimDescription>();
        private static readonly Queue<ResourceKey> sRecentOrder = new Queue<ResourceKey>();

        // ---------------------------------------------------------------- open screen state

        private static CASLoadSim sScreen;
        private static readonly List<ResourceKey> sKeys = new List<ResourceKey>();
        private static int sScanIndex;                          // keys already checked (in EA order)
        private static readonly List<ResourceKey> sMatches = new List<ResourceKey>();
        private static string sFilterSignature;
        private static int sPage;
        private static bool sTicking;
        private static int sSelectedOnPage = -1;

        private static CASAgeGenderFlags sSpecies;
        private static CASAgeGenderFlags sAge;
        private static CASAgeGenderFlags sGender;
        private static uint sBodyshape;
        private static bool sCustomOnly;

        // ================================================================ EA replacement

        // Replaces EA CASLoadSim.PopulateSimGrid: same setup, but one page of Sims.
        private void PopulateSimGrid()
        {
            CASLoadSim self = (CASLoadSim)(object)this;
            try
            {
                Prepare(self);
                ShowPage(self, sPage);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASLoadSimPaging.PopulateSimGrid", bcError);
                // Never leave the screen empty: fall back to EA's loading.
                EaFallbackPopulate(self);
            }
        }

        private static void Prepare(CASLoadSim self)
        {
            ICASModel model = Responder.Instance.CASModel;

            bool newScreen = !ReferenceEquals(sScreen, self);
            sScreen = self;
            if (newScreen)
            {
                // A screen closed while its bin was read in the background never ticked
                // again to say so: the new screen reads it (never "already reading").
                sTicking = false;
            }

            if (Convert.ToUInt32(CurrSpeciesField.GetValue(self)) == SimSpeciesTabID)
            {
                bool notToddler = Convert.ToUInt32(CurrAgeField.GetValue(self)) != ToddlerTabID;
                BetterCASCall.Invoke(SetBodyShapeBlockVisibleMethod, self, new object[] { notToddler });
            }

            sSpecies = AgeGenderOf(BetterCASCall.Invoke(GetCurrentSpeciesMethod, self, null));
            sAge = AgeGenderOf(BetterCASCall.Invoke(GetCurrentAgeMethod, self, null));
            sGender = AgeGenderOf(BetterCASCall.Invoke(GetCurrentGenderMethod, self, null));
            sBodyshape = Convert.ToUInt32(BetterCASCall.Invoke(GetCurrentBodyshapeMethod, self, null));
            sCustomOnly = CustomOnlyField != null && (bool)CustomOnlyField.GetValue(self);

            // The bin's Sims in EA order (read every time: save / delete can change it).
            List<ResourceKey> keys = new List<ResourceKey>();
            IEnumerable table = model.SimDescriptions as IEnumerable;
            if (table != null)
            {
                foreach (object o in table)
                {
                    if (o is ResourceKey)
                    {
                        keys.Add((ResourceKey)o);
                    }
                }
            }
            if (!SameKeys(keys))
            {
                sKeys.Clear();
                sKeys.AddRange(keys);
            }

            string signature = (uint)sSpecies + "|" + (uint)sAge + "|" + (uint)sGender + "|" + sBodyshape + "|" + sCustomOnly;
            bool filterChanged = signature != sFilterSignature;
            sFilterSignature = signature;

            // Matches from the data already in memory (instant).
            sScanIndex = 0;
            sMatches.Clear();
            ScanCached();

            // New screen or new filter: page 1. Save / delete: stay on the page.
            if (newScreen || filterChanged)
            {
                sPage = 0;
            }
        }

        private static bool SameKeys(List<ResourceKey> keys)
        {
            if (keys.Count != sKeys.Count)
            {
                return false;
            }
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i] != sKeys[i])
                {
                    return false;
                }
            }
            return true;
        }

        // ================================================================ reading Sim data

        // 'keep': the full description is kept for the tiles (a Sim read to fill the page on
        // screen). The background reading keeps none: it read the whole bin, one Sim per
        // frame, and pushed the descriptions of the pages around the one shown out of the
        // few kept.
        private static SimMeta ReadMeta(ResourceKey key, bool keep)
        {
            SimMeta meta;
            if (sMeta.TryGetValue(key, out meta))
            {
                return meta;
            }
            meta = new SimMeta();
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                ResourceKeyContentCategory category = (ResourceKeyContentCategory)0;
                ISimDescription desc = model.GetSimDescription(key, ref category);
                meta.Category = category;
                if (desc != null)
                {
                    meta.Valid = true;
                    meta.Excluded = (uint)model.GetOccultTypeFromKey(key) == 4096U;
                    meta.Age = desc.Age;
                    meta.Gender = desc.Gender;
                    meta.Species = desc.Species;
                    meta.IsHuman = desc.IsHuman;
                    meta.IsDog = desc.IsADogSpecies;
                    meta.IsLittleDog = desc.IsLittleDog;
                    meta.IsFullSizeDog = desc.IsFullSizeDog;
                    meta.Bodyshape = Convert.ToUInt32(desc.Bodyshape);
                    if (keep)
                    {
                        Remember(key, desc);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASLoadSimPaging.ReadMeta", bcError);
                meta.Valid = false;
            }
            sMeta[key] = meta;
            return meta;
        }

        // Create-a-Sim is closing (BetterCASMemory.Release): the full descriptions kept for
        // the tiles are let go (the small data of each Sim stays, as before). The screen
        // and its background reading are forgotten with them. (Not a name of CASLoadSim's:
        // MonoPatcher would take it for one of EA's methods.)
        internal static void BetterForgetDescriptions()
        {
            sRecent.Clear();
            sRecentOrder.Clear();
            sScreen = null;
            sTicking = false;
        }

        // Keeps the last full descriptions, so tiles of nearby pages do not read them again.
        private static void Remember(ResourceKey key, ISimDescription desc)
        {
            bool known = sRecent.ContainsKey(key);
            sRecent[key] = desc;
            if (known)
            {
                return;
            }
            sRecentOrder.Enqueue(key);
            while (sRecentOrder.Count > MaxRecentDescriptions)
            {
                sRecent.Remove(sRecentOrder.Dequeue());
            }
        }

        // Moves forward while the data is already in memory (no disk read).
        private static void ScanCached()
        {
            while (sScanIndex < sKeys.Count && sMeta.ContainsKey(sKeys[sScanIndex]))
            {
                ScanOne(false);
            }
        }

        private static void ScanOne(bool keep)
        {
            ResourceKey key = sKeys[sScanIndex];
            sScanIndex++;
            if (Passes(ReadMeta(key, keep)))
            {
                sMatches.Add(key);
            }
        }

        private static bool ScanComplete
        {
            get { return sScanIndex >= sKeys.Count; }
        }

        // Exact copy of EA's CASLoadSim.IsFilterSatisfied + the exclusions of AddGridItem / AddSimGridItem.
        private static bool Passes(SimMeta m)
        {
            if (m == null || !m.Valid || m.Excluded)
            {
                return false;
            }
            if (!DownloadContent.IsCustomContentEnabled() && DownloadContent.IsDownloadContentCategory(m.Category))
            {
                return false;
            }
            // "Custom content": EA keeps only CC Sims (AddSimGridItem). Filtered before
            // pagination, otherwise a page of 9 would only show 2 or 3.
            if (sCustomOnly && !UIUtils.IsCustomFiltered(m.Category))
            {
                return false;
            }

            uint species = (uint)sSpecies;
            if (species == 52992U)
            {
                return (m.Gender & sGender) != 0;
            }
            if (species == 256U && m.IsHuman)
            {
                return (m.Age & sAge) != 0 && (m.Gender & sGender) != 0 && (m.Bodyshape & sBodyshape) != 0;
            }
            if (species == 1024U && m.IsDog)
            {
                bool size = sBodyshape == 7U
                    || (sBodyshape == 1U && m.IsLittleDog)
                    || (sBodyshape == 4U && m.IsFullSizeDog);
                return size && (m.Age & sAge) != 0 && (m.Gender & sGender) != 0;
            }
            if (m.Species == sSpecies)
            {
                return (m.Age & sAge) != 0 && (m.Gender & sGender) != 0;
            }
            return false;
        }

        // ================================================================ showing a page

        private static int KnownPages
        {
            get { return (sMatches.Count + PageSize - 1) / PageSize; }
        }

        private static void ShowPage(CASLoadSim self, int page)
        {
            if (page < 0)
            {
                page = 0;
            }

            // Read just enough Sims to fill this page (the rest is read in the background).
            while (sMatches.Count < (page + 1) * PageSize && !ScanComplete)
            {
                ScanOne(true);
            }
            if (ScanComplete && page > 0 && page >= KnownPages)
            {
                page = KnownPages > 0 ? KnownPages - 1 : 0;
            }
            sPage = page;

            ItemGrid grid = SimGridField.GetValue(self) as ItemGrid;
            if (grid == null)
            {
                return;
            }

            BetterCASCall.Invoke(ClearThumbnailItemsMethod, self, null);
            grid.Clear();
            SetVisible(NoCustomTextField.GetValue(self) as Text, false);
            SetVisible(self.GetChildByID(LoadingIndicatorID, true), true);

            ArrayList pageKeys = new ArrayList();
            int end = Math.Min(page * PageSize + PageSize, sMatches.Count);
            for (int i = page * PageSize; i < end; i++)
            {
                pageKeys.Add(sMatches[i]);
            }

            sSelectedOnPage = -1;
            BindPager(self);
            UpdatePager(self);

            grid.BeginPopulating(new ItemGridPopulateCallback(AddPageItem), pageKeys, 4,
                ResourceKey.CreateUILayoutKey("CASLoadSimGridItem", 0U), self);

            BetterCASCall.Invoke(SetCustomButtonStatesMethod, self, null);
            StartBackgroundScan(self);
        }

        // One Sim of the page (like EA's AddGridItem, without reading the data again).
        private static bool AddPageItem(ItemGrid grid, object current, ResourceKey layoutKey, object context)
        {
            CASLoadSim self = context as CASLoadSim;
            if (self == null)
            {
                return false;
            }
            try
            {
                if (current == null)
                {
                    FinishPage(self, grid);
                    return false;
                }

                ResourceKey key = (ResourceKey)current;
                SimMeta meta = ReadMeta(key, true);
                ISimDescription desc;
                if (!sRecent.TryGetValue(key, out desc) || desc == null)
                {
                    ResourceKeyContentCategory category = meta.Category;
                    desc = Responder.Instance.CASModel.GetSimDescription(key, ref category);
                    if (desc == null)
                    {
                        return false;
                    }
                    Remember(key, desc);
                }

                BetterCASCall.Invoke(AddSimGridItemMethod, self, new object[] { desc, key, layoutKey, meta.Category });

                ResourceKey selectedKey;
                if (TryGetCurrentKey(self, out selectedKey) && selectedKey == key)
                {
                    sSelectedOnPage = grid.Count - 1;
                }
                return true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASLoadSimPaging.AddPageItem", bcError);
                return false;
            }
        }

        private static void FinishPage(CASLoadSim self, ItemGrid grid)
        {
            if (sSelectedOnPage >= 0)
            {
                grid.SelectedItem = sSelectedOnPage;
            }
            PreviousSelectionField.SetValue(self, grid.SelectedItem);

            SetVisible(self.GetChildByID(LoadingIndicatorID, true), false);
            if (grid.Count == 0 && ScanComplete)
            {
                SetVisible(NoCustomTextField.GetValue(self) as Text, true);
            }

            // 9 Sims fit in the grid: EA's scrollbar is not needed.
            SetVisible(grid.VScrollbar, false);

            BetterCASWheelPaging.Attach(grid.Parent, WheelStep);
            BetterCASWheelPaging.Attach(grid, WheelStep);
            UpdatePager(self);
        }

        private static bool TryGetCurrentKey(CASLoadSim self, out ResourceKey key)
        {
            key = ResourceKey.kInvalidResourceKey;
            object pair = CurrPairField.GetValue(self);   // boxed Nullable<SimDescriptionKeyPair>
            FieldInfo keyField = pair != null ? pair.GetType().GetField("mSimDescKey", Flags) : null;
            if (keyField == null)
            {
                return false;
            }
            key = (ResourceKey)keyField.GetValue(pair);
            return true;
        }

        // ================================================================ background reading

        private static void StartBackgroundScan(CASLoadSim self)
        {
            if (ScanComplete || sTicking)
            {
                return;
            }
            sTicking = true;
            self.Tick -= OnScanTick;
            self.Tick += OnScanTick;
        }

        private static void OnScanTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                if (!ReferenceEquals(sender, sScreen) || ScanComplete)
                {
                    StopTick(sender);
                    if (ScanComplete && sScreen != null)
                    {
                        UpdatePager(sScreen);
                    }
                    return;
                }

                // One Sim per frame: never a freeze.
                ScanOne(false);
                ScanCached();
                if (ScanComplete)
                {
                    StopTick(sender);
                    UpdatePager(sScreen);
                }
                else if ((sScanIndex & 7) == 0)
                {
                    UpdatePager(sScreen);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASLoadSimPaging.OnScanTick", bcError);
                StopTick(sender);
            }
        }

        private static void StopTick(WindowBase sender)
        {
            sTicking = false;
            try
            {
                sender.Tick -= OnScanTick;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASLoadSimPaging.StopTick", bcError);
            }
        }

        // ================================================================ pager

        private static void BindPager(CASLoadSim self)
        {
            BindButton(self, FirstPageButtonID, OnFirstPage);
            BindButton(self, PreviousPageButtonID, OnPreviousPage);
            BindButton(self, NextPageButtonID, OnNextPage);
            BindButton(self, LastPageButtonID, OnLastPage);
        }

        private static void BindButton(CASLoadSim self, uint id, UIEventHandler<UIButtonClickEventArgs> handler)
        {
            Button button = self.GetChildByID(id, true) as Button;
            if (button != null)
            {
                button.Click -= handler;
                button.Click += handler;
            }
        }

        private static void UpdatePager(CASLoadSim self)
        {
            if (self == null)
            {
                return;
            }
            bool moreAfter = (sPage + 1) * PageSize < sMatches.Count || !ScanComplete;
            bool canBack = sPage > 0;

            UpdatePageButton(self, FirstPageButtonID, canBack, BetterCASText.FirstPage);
            UpdatePageButton(self, PreviousPageButtonID, canBack, BetterCASText.PreviousPage);
            UpdatePageButton(self, NextPageButtonID, moreAfter, BetterCASText.NextPage);
            // The last page is only known once the whole bin has been read.
            UpdatePageButton(self, LastPageButtonID, moreAfter && ScanComplete, BetterCASText.LastPage);

            Text text = self.GetChildByID(PageTextID, true) as Text;
            if (text != null)
            {
                text.Caption = ScanComplete
                    ? (sPage + 1) + "/" + Math.Max(KnownPages, 1)
                    : (sPage + 1) + "/..";
            }
        }

        private static void UpdatePageButton(CASLoadSim self, uint id, bool enabled, string tooltip)
        {
            WindowBase button = self.GetChildByID(id, true);
            if (button != null)
            {
                button.Visible = true;
                button.Enabled = enabled;
                button.TooltipText = tooltip;
            }
        }

        private static void GoTo(int page)
        {
            if (sScreen == null || page == sPage || page < 0)
            {
                return;
            }
            if (page > sPage && page * PageSize >= sMatches.Count && ScanComplete)
            {
                return;
            }
            try
            {
                ShowPage(sScreen, page);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASLoadSimPaging.GoTo", bcError);
            }
        }

        private static void OnFirstPage(WindowBase sender, UIButtonClickEventArgs args)
        {
            GoTo(0);
        }

        private static void OnPreviousPage(WindowBase sender, UIButtonClickEventArgs args)
        {
            GoTo(sPage - 1);
        }

        private static void OnNextPage(WindowBase sender, UIButtonClickEventArgs args)
        {
            GoTo(sPage + 1);
        }

        private static void OnLastPage(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (ScanComplete)
            {
                GoTo(Math.Max(KnownPages - 1, 0));
            }
        }

        private static void WheelStep(int step)
        {
            int target = Math.Max(0, sPage + step);
            if (ScanComplete)
            {
                target = Math.Min(target, Math.Max(KnownPages - 1, 0));
            }
            GoTo(target);
        }

        private static void SetVisible(WindowBase window, bool visible)
        {
            if (window != null)
            {
                window.Visible = visible;
            }
        }

        // ================================================================ fallback: EA's loading

        private static void EaFallbackPopulate(CASLoadSim self)
        {
            try
            {
                ItemGrid grid = SimGridField.GetValue(self) as ItemGrid;
                MethodInfo addGridItem = LoadSimType.GetMethod("AddGridItem", Flags);
                Type contextType = LoadSimType.GetNestedType("SimGridContext", Flags);
                if (grid == null || addGridItem == null || contextType == null)
                {
                    return;
                }

                BetterCASCall.Invoke(ClearThumbnailItemsMethod, self, null);
                grid.Clear();
                ICASModel model = Responder.Instance.CASModel;
                object context = Activator.CreateInstance(contextType, Flags, null, new object[]
                {
                    model,
                    BetterCASCall.Invoke(GetCurrentSpeciesMethod, self, null),
                    BetterCASCall.Invoke(GetCurrentAgeMethod, self, null),
                    BetterCASCall.Invoke(GetCurrentGenderMethod, self, null),
                    BetterCASCall.Invoke(GetCurrentBodyshapeMethod, self, null)
                }, null);
                ItemGridPopulateCallback callback = (ItemGridPopulateCallback)Delegate.CreateDelegate(
                    typeof(ItemGridPopulateCallback), self, addGridItem);
                IEnumerable table = model.SimDescriptions as IEnumerable;
                if (table != null)
                {
                    grid.BeginPopulating(callback, table, 4, ResourceKey.CreateUILayoutKey("CASLoadSimGridItem", 0U), context);
                }
                BetterCASCall.Invoke(SetCustomButtonStatesMethod, self, null);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASLoadSimPaging.EaFallbackPopulate", bcError);
            }
        }
    }
}
