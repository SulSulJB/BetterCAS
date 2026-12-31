// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.SimIFace.CustomContent;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * HideList data: the items the player hid with a right-click.
     *
     * Only the item keys are saved with the game ([PersistableStatic]; the
     * assembly also needs [assembly: PersistableStatic] in AssemblyInfo.cs).
     * The CASPart of each hidden item (needed for its thumbnail in the HideList
     * gallery) is NOT saved: it is recovered while the CAS catalogs list their
     * items after loading the save.
     */
    internal static class BetterCASHideListData
    {
        [PersistableStatic]
        private static List<ResourceKey> sSavedHiddenKeys = new List<ResourceKey>();

        // Packs hidden as a whole (see "Hide by pack"). Saved with the game like the keys.
        // A pack is a ProductVersion number (base game, expansions, stuff packs) or one of
        // the two special numbers below.
        [PersistableStatic]
        private static List<int> sSavedHiddenPacks = new List<int>();

        internal const int PackStore = 1000;    // content downloaded from the Store
        internal const int PackCustom = 1001;   // custom content (user created)

        // Not saved: rebuilt as the catalogs list their items.
        private static readonly List<CASPart> sParts = new List<CASPart>();
        // The place of each part in sParts. The catalogs ask "is it known?" for every hidden
        // item they list: looked up here, not by going through the whole list each time
        // (with many hidden items that walk was done thousands of times per catalog).
        private static readonly Dictionary<ResourceKey, int> sPartPlace = new Dictionary<ResourceKey, int>();

        // Gallery tabs.
        internal const int TabAll = 0;
        internal const int TabHair = 1;
        internal const int TabClothing = 2;
        internal const int TabMakeup = 3;
        internal const int TabTattoo = 4;

        internal static List<ResourceKey> HiddenKeys
        {
            get
            {
                if (sSavedHiddenKeys == null)
                {
                    sSavedHiddenKeys = new List<ResourceKey>();
                }
                return sSavedHiddenKeys;
            }
        }

        internal static List<int> HiddenPacks
        {
            get
            {
                if (sSavedHiddenPacks == null)
                {
                    sSavedHiddenPacks = new List<int>();
                }
                return sSavedHiddenPacks;
            }
        }

        // Fast lookup for the catalogs (called for every item of every catalog).
        private static Dictionary<ResourceKey, bool> sHiddenSet = new Dictionary<ResourceKey, bool>();
        private static List<ResourceKey> sHiddenSetSource;
        private static int sHiddenSetCount = -1;

        internal static bool IsHidden(ResourceKey key)
        {
            List<ResourceKey> keys = HiddenKeys;
            if (keys.Count == 0)
            {
                return false;
            }
            if (!ReferenceEquals(sHiddenSetSource, keys) || sHiddenSetCount != keys.Count)
            {
                sHiddenSet.Clear();
                foreach (ResourceKey hidden in keys)
                {
                    sHiddenSet[hidden] = true;
                }
                sHiddenSetSource = keys;
                sHiddenSetCount = keys.Count;
            }
            return sHiddenSet.ContainsKey(key);
        }

        // What the catalogs ask: hidden one by one OR belonging to a hidden pack.
        // (IsHidden alone is the single-item list: it feeds the HideList gallery.)
        internal static bool IsHiddenInCatalog(ResourceKey key)
        {
            return IsHidden(key) || IsPackHidden(key);
        }

        // ---------------------------------------------------------------- hide by pack

        // Which pack an item comes from: the same rule EA's own content filter uses.
        private static readonly Dictionary<ResourceKey, int> sPackOfKey = new Dictionary<ResourceKey, int>();

        internal static int PackOf(ResourceKey key)
        {
            int pack;
            if (sPackOfKey.TryGetValue(key, out pack))
            {
                return pack;
            }
            pack = PackCustom;
            try
            {
                ResourceKeyContentCategory category = UIUtils.GetCustomContentType(key);
                switch (UIUtils.ExtractCustomContentType(category))
                {
                    case ResourceKeyContentCategory.kInstalled:
                        ProductVersion version = UIUtils.ExtractProductVersion(category);
                        pack = version == ProductVersion.Store ? PackStore : (int)version;
                        break;
                    case ResourceKeyContentCategory.kFreeDownloadedEA:
                    case ResourceKeyContentCategory.kPaidDownloadedEA:
                    case ResourceKeyContentCategory.kFeaturedStoreItem:
                        pack = PackStore;
                        break;
                    default:
                        pack = PackCustom;
                        break;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListData.PackOf", bcError);
                pack = -1;   // unknown: never hidden
            }
            if (sPackOfKey.Count > 60000)
            {
                sPackOfKey.Clear();
            }
            sPackOfKey[key] = pack;
            return pack;
        }

        internal static bool IsPackHidden(ResourceKey key)
        {
            List<int> packs = HiddenPacks;
            if (packs.Count == 0 || key == ResourceKey.kInvalidResourceKey)
            {
                return false;
            }
            return packs.Contains(PackOf(key));
        }

        internal static bool IsPackIdHidden(int pack)
        {
            return HiddenPacks.Contains(pack);
        }

        internal static void SetPackHidden(int pack, bool hidden)
        {
            List<int> packs = HiddenPacks;
            if (hidden)
            {
                if (!packs.Contains(pack))
                {
                    packs.Add(pack);
                }
            }
            else
            {
                packs.Remove(pack);
            }
        }

        // Hides an item.
        internal static void Register(CASPart part)
        {
            if (part.Key == ResourceKey.kInvalidResourceKey)
            {
                return;
            }
            if (!HiddenKeys.Contains(part.Key))
            {
                HiddenKeys.Add(part.Key);
            }
            CachePart(part);
        }

        // Called by the catalogs for every item, BEFORE they skip the hidden ones.
        // It never hides anything: it only recovers the thumbnail data of an item
        // that was hidden in an earlier session.
        internal static void ObserveCatalogPart(CASPart part)
        {
            if (part.Key != ResourceKey.kInvalidResourceKey && IsHidden(part.Key))
            {
                CachePart(part);
            }
        }

        // True if the item was not known yet.
        private static bool CachePart(CASPart part)
        {
            if (sPartPlace.ContainsKey(part.Key))
            {
                return false;
            }
            sPartPlace[part.Key] = sParts.Count;
            sParts.Add(part);
            return true;
        }

        // The CASPart of a hidden item, if a catalog has listed it since the game started.
        internal static bool TryGetCachedPart(ResourceKey key, out CASPart part)
        {
            int place;
            if (sPartPlace.TryGetValue(key, out place) && place >= 0 && place < sParts.Count)
            {
                part = sParts[place];
                return true;
            }
            part = default(CASPart);
            return false;
        }

        // Hidden items of one gallery tab (TabAll, TabHair, ...).
        internal static List<CASPart> GetPartsForTab(int tab)
        {
            List<CASPart> result = new List<CASPart>();
            foreach (CASPart part in sParts)
            {
                if (IsHidden(part.Key) && (tab == TabAll || TabOf(part.BodyType) == tab))
                {
                    result.Add(part);
                }
            }
            return result;
        }

        internal static int TabOf(BodyTypes type)
        {
            switch (type)
            {
                case BodyTypes.Hair:
                    return TabHair;
                case BodyTypes.TattooTemplate:
                    return TabTattoo;
                case BodyTypes.EyeShadow:
                case BodyTypes.EyeLiner:
                case BodyTypes.Blush:
                case BodyTypes.Lipstick:       // same value as BodyTypes.FirstFace
                case BodyTypes.CostumeMakeup:
                    return TabMakeup;
                default:
                    return TabClothing;
            }
        }

        // ---------------------------------------------------------------- folders of hidden items

        // The player can sort the hidden items into folders (Hidden items window). Saved
        // with the game: the folders in the player's order, and for each sorted item its
        // folder. An item has one folder at most; an item given back loses it.
        [PersistableStatic]
        private static List<int> sFolderIds = new List<int>();
        [PersistableStatic]
        private static List<string> sFolderNames = new List<string>();
        [PersistableStatic]
        private static int sNextFolderId = 1;
        [PersistableStatic]
        private static List<ResourceKey> sSortedKeys = new List<ResourceKey>();
        [PersistableStatic]
        private static List<int> sSortedFolders = new List<int>();

        private static readonly Dictionary<ResourceKey, int> sFolderOf = new Dictionary<ResourceKey, int>();
        private static List<ResourceKey> sFolderOfSource;
        private static bool sFolderOfDirty = true;

        // A save made before the folders existed gives the lists back as null; two lists
        // are never trusted to have the same length after a load.
        private static void EnsureFolders()
        {
            if (sFolderIds == null)
            {
                sFolderIds = new List<int>();
            }
            if (sFolderNames == null)
            {
                sFolderNames = new List<string>();
            }
            if (sSortedKeys == null)
            {
                sSortedKeys = new List<ResourceKey>();
            }
            if (sSortedFolders == null)
            {
                sSortedFolders = new List<int>();
            }
            while (sFolderNames.Count < sFolderIds.Count)
            {
                sFolderNames.Add(string.Empty);
            }
            if (sFolderNames.Count > sFolderIds.Count)
            {
                sFolderNames.RemoveRange(sFolderIds.Count, sFolderNames.Count - sFolderIds.Count);
            }
            while (sSortedFolders.Count < sSortedKeys.Count)
            {
                sSortedFolders.Add(0);
            }
            if (sSortedFolders.Count > sSortedKeys.Count)
            {
                sSortedFolders.RemoveRange(sSortedKeys.Count, sSortedFolders.Count - sSortedKeys.Count);
            }
            if (sNextFolderId < 1)
            {
                sNextFolderId = 1;
            }
            if (sFolderOfDirty || !ReferenceEquals(sFolderOfSource, sSortedKeys) || sFolderOf.Count != sSortedKeys.Count)
            {
                sFolderOf.Clear();
                for (int i = sSortedKeys.Count - 1; i >= 0; i--)
                {
                    // A folder that no longer exists, or a key listed twice: dropped.
                    if (sFolderIds.IndexOf(sSortedFolders[i]) < 0 || sFolderOf.ContainsKey(sSortedKeys[i]))
                    {
                        sSortedKeys.RemoveAt(i);
                        sSortedFolders.RemoveAt(i);
                        continue;
                    }
                    sFolderOf[sSortedKeys[i]] = sSortedFolders[i];
                }
                sFolderOfSource = sSortedKeys;
                sFolderOfDirty = false;
            }
        }

        internal static List<int> Folders()
        {
            EnsureFolders();
            return new List<int>(sFolderIds);
        }

        internal static string FolderName(int folder)
        {
            EnsureFolders();
            int index = sFolderIds.IndexOf(folder);
            if (index < 0)
            {
                return string.Empty;
            }
            return string.IsNullOrEmpty(sFolderNames[index]) ? "?" : sFolderNames[index];
        }

        // 0 when the name is empty.
        internal static int AddFolder(string typed)
        {
            string name = typed != null ? typed.Trim() : string.Empty;
            if (name.Length == 0)
            {
                return 0;
            }
            EnsureFolders();
            int id = sNextFolderId++;
            sFolderIds.Add(id);
            sFolderNames.Add(name.Length > 40 ? name.Substring(0, 40) : name);
            return id;
        }

        internal static void RenameFolder(int folder, string typed)
        {
            string name = typed != null ? typed.Trim() : string.Empty;
            EnsureFolders();
            int index = sFolderIds.IndexOf(folder);
            if (name.Length == 0 || index < 0)
            {
                return;
            }
            sFolderNames[index] = name.Length > 40 ? name.Substring(0, 40) : name;
        }

        internal static void RaiseFolder(int folder)
        {
            EnsureFolders();
            int index = sFolderIds.IndexOf(folder);
            if (index <= 0)
            {
                return;
            }
            string name = sFolderNames[index];
            sFolderIds[index] = sFolderIds[index - 1];
            sFolderNames[index] = sFolderNames[index - 1];
            sFolderIds[index - 1] = folder;
            sFolderNames[index - 1] = name;
        }

        // The folder goes; its items stay hidden, without a folder.
        internal static void RemoveFolder(int folder)
        {
            EnsureFolders();
            int index = sFolderIds.IndexOf(folder);
            if (index < 0)
            {
                return;
            }
            sFolderIds.RemoveAt(index);
            sFolderNames.RemoveAt(index);
            sFolderOfDirty = true;   // its items are dropped from the sorted list at the next look
        }

        // Puts hidden items in a folder (0: in no folder).
        // The sorted items are looked up once for the whole selection: an IndexOf for each
        // selected item walked the whole list again for each one ("Select all" on thousands
        // of hidden items). After EnsureFolders no key is listed twice, so this does what
        // the walk did.
        internal static void PutInFolder(List<ResourceKey> keys, int folder)
        {
            EnsureFolders();
            if (folder != 0 && sFolderIds.IndexOf(folder) < 0)
            {
                return;
            }
            if (folder == 0)
            {
                RemoveFirstPlaces(sSortedKeys, sSortedFolders, SetOf(keys));
                sFolderOfDirty = true;
                return;
            }
            Dictionary<ResourceKey, int> places = new Dictionary<ResourceKey, int>();
            for (int i = 0; i < sSortedKeys.Count; i++)
            {
                if (!places.ContainsKey(sSortedKeys[i]))
                {
                    places[sSortedKeys[i]] = i;   // the first place, as IndexOf gives
                }
            }
            foreach (ResourceKey key in keys)
            {
                int place;
                if (places.TryGetValue(key, out place))
                {
                    sSortedFolders[place] = folder;
                }
                else
                {
                    places[key] = sSortedKeys.Count;
                    sSortedKeys.Add(key);
                    sSortedFolders.Add(folder);
                }
            }
            sFolderOfDirty = true;
        }

        private static Dictionary<ResourceKey, bool> SetOf(List<ResourceKey> keys)
        {
            Dictionary<ResourceKey, bool> set = new Dictionary<ResourceKey, bool>();
            foreach (ResourceKey key in keys)
            {
                set[key] = true;
            }
            return set;
        }

        // Takes out of 'keys' the first place of each key of 'wanted', as List.Remove does
        // for one key, and the same places out of 'parallel' (the list that goes with it, or
        // null). A key whose place is beyond the end of 'parallel' stays, as it did with one
        // Remove at a time. One pass, whatever the number of keys. True if anything went.
        private static bool RemoveFirstPlaces(List<ResourceKey> keys, List<int> parallel, Dictionary<ResourceKey, bool> wanted)
        {
            if (keys == null || wanted.Count == 0)
            {
                return false;
            }
            Dictionary<ResourceKey, bool> left = new Dictionary<ResourceKey, bool>(wanted);
            bool[] drop = new bool[keys.Count];
            bool any = false;
            for (int i = 0; i < keys.Count && left.Count > 0; i++)
            {
                if (left.Remove(keys[i]) && (parallel == null || i < parallel.Count))
                {
                    drop[i] = true;
                    any = true;
                }
            }
            if (!any)
            {
                return false;
            }
            Compact(keys, drop);
            if (parallel != null)
            {
                Compact(parallel, drop);
            }
            return true;
        }

        // Keeps the entries not marked in 'drop', in their order (entries past the end of
        // 'drop' are kept).
        private static void Compact<T>(List<T> list, bool[] drop)
        {
            int write = 0;
            for (int read = 0; read < list.Count; read++)
            {
                if (read < drop.Length && drop[read])
                {
                    continue;
                }
                if (write != read)
                {
                    list[write] = list[read];
                }
                write++;
            }
            if (write < list.Count)
            {
                list.RemoveRange(write, list.Count - write);
            }
        }

        // The hidden items of a folder whose picture is known.
        internal static List<CASPart> GetPartsForFolder(int folder)
        {
            EnsureFolders();
            List<CASPart> result = new List<CASPart>();
            foreach (CASPart part in sParts)
            {
                int own;
                if (IsHidden(part.Key) && sFolderOf.TryGetValue(part.Key, out own) && own == folder)
                {
                    result.Add(part);
                }
            }
            return result;
        }

        // Shows items again: each one leaves the hidden list (its first place, as
        // List.Remove), its folder and the known pictures. All of them in one pass over
        // each list: one item at a time walked every list again for each item, and made
        // the catalogs' lookup again each time (slow with thousands selected).
        internal static void Restore(List<ResourceKey> keys)
        {
            if (keys == null || keys.Count == 0)
            {
                return;
            }
            Dictionary<ResourceKey, bool> wanted = SetOf(keys);
            RemoveFirstPlaces(HiddenKeys, null, wanted);
            if (sSortedKeys != null && sSortedFolders != null
                && RemoveFirstPlaces(sSortedKeys, sSortedFolders, wanted))
            {
                sFolderOfDirty = true;
            }
            sHiddenSetCount = -1;
            sParts.RemoveAll(delegate(CASPart part) { return wanted.ContainsKey(part.Key); });
            // The places after the removed parts moved: listed again.
            sPartPlace.Clear();
            for (int i = 0; i < sParts.Count; i++)
            {
                sPartPlace[sParts[i].Key] = i;
            }
        }
    }
}
