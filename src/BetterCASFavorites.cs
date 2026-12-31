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
     * Favorites: the player marks catalog items (clothes, accessories, hair, hats, makeup)
     * with a heart, sorts them into folders, and can make the catalogs show the favorites
     * only.
     *
     * THE WINDOW ("Favorites" row of the BetterCAS menu) is in BetterCASFavoritesWindow.cs:
     * the folders, a search by name, the pictures of the favorites and what can be done
     * with them. The folder shown there is the OPEN folder: its favorites are the ones
     * with a full heart, the ones the options below are about, and a new favorite goes
     * into it. Three options: hearts on the pictures, favorites first in the catalogs,
     * catalogs show the favorites only.
     *
     * THE HEARTS. A small heart button in the corner of each catalog picture (layout
     * "BetterCASHeart" of the package). Empty: not a favorite of the open folder. Full: a
     * favorite. A click fills it (the item goes into the open folder; an item has one
     * folder) or empties it (the item is no longer a favorite).
     * Only the tiles on screen get a heart: the catalogs keep their tiles and change what
     * they show, so each tile gets its heart once and the heart is only told which item
     * it stands for. A watch looks at the tiles of the catalogs a few times per second
     * (Sync); it writes to a heart only when its item or its state changed. With the
     * hearts switched off no heart is made, and the ones already made are hidden.
     *
     * THE CATALOGS ask FilteredOut(key) next to the hide list's own question. An empty
     * open folder filters nothing: the whole catalog is needed to fill it.
     *
     * SAVED with the game ([PersistableStatic], like the hide list): the favorites, their
     * folder and name, the folders and their order, the open folder and the three options.
     *
     * Not covered yet: tattoos, beards, eyebrows and the face presets (no heart there,
     * and they are never filtered).
     */
    internal static class BetterCASFavorites
    {
        private const string Prefix = "BetterCAS/Favorites:";

        // ================================================================ saved data

        // The favorites, and for each one its folder (0 = no folder). Same length.
        [PersistableStatic]
        private static List<ResourceKey> sKeys = new List<ResourceKey>();
        [PersistableStatic]
        private static List<int> sKeyFolders = new List<int>();
        // The name the player gave each favorite (empty: the game's own name). Same length.
        [PersistableStatic]
        private static List<string> sKeyNames = new List<string>();

        // The folders, in the player's order. Same length.
        [PersistableStatic]
        private static List<int> sFolderIds = new List<int>();
        [PersistableStatic]
        private static List<string> sFolderNames = new List<string>();
        [PersistableStatic]
        private static int sNextFolderId = 1;

        [PersistableStatic]
        private static bool sHearts;
        [PersistableStatic]
        private static bool sOnlyFavorites;
        // The open folder: 0 = "All favorites".
        [PersistableStatic]
        private static int sOpenFolder;
        // "Favorites first": the favorites of the open folder lead each catalog.
        [PersistableStatic]
        private static bool sFirst;

        // A save made before a list existed gives it back as null.
        private static void EnsureLists()
        {
            if (sKeys == null)
            {
                sKeys = new List<ResourceKey>();
            }
            if (sKeyFolders == null)
            {
                sKeyFolders = new List<int>();
            }
            if (sFolderIds == null)
            {
                sFolderIds = new List<int>();
            }
            if (sFolderNames == null)
            {
                sFolderNames = new List<string>();
            }
            if (sKeyNames == null)
            {
                sKeyNames = new List<string>();
            }
            while (sKeyNames.Count < sKeys.Count)
            {
                sKeyNames.Add(string.Empty);
            }
            if (sKeyNames.Count > sKeys.Count)
            {
                sKeyNames.RemoveRange(sKeys.Count, sKeyNames.Count - sKeys.Count);
            }
            // Never trust two lists to have the same length after a load.
            while (sKeyFolders.Count < sKeys.Count)
            {
                sKeyFolders.Add(0);
            }
            if (sKeyFolders.Count > sKeys.Count)
            {
                sKeyFolders.RemoveRange(sKeys.Count, sKeyFolders.Count - sKeys.Count);
            }
            while (sFolderNames.Count < sFolderIds.Count)
            {
                sFolderNames.Add(string.Empty);
            }
            if (sFolderNames.Count > sFolderIds.Count)
            {
                sFolderNames.RemoveRange(sFolderIds.Count, sFolderNames.Count - sFolderIds.Count);
            }
            if (sNextFolderId < 1)
            {
                sNextFolderId = 1;
            }
            if (sOpenFolder != 0 && sFolderIds.IndexOf(sOpenFolder) < 0)
            {
                sOpenFolder = 0;
            }
        }

        // ================================================================ lookup

        // Place of each favorite in sKeys, and how many favorites each folder holds. Made
        // again when the lists changed (or were replaced by a loaded save).
        private static readonly Dictionary<ResourceKey, int> sPlace = new Dictionary<ResourceKey, int>();
        private static readonly Dictionary<int, int> sFolderCount = new Dictionary<int, int>();
        private static List<ResourceKey> sPlaceSource;
        private static int sPlaceCount = -1;
        private static bool sPlaceDirty = true;

        // Changes with every change of the favorites or of the window's choices: the
        // catalogs put it in what they compare to know whether their list is still good.
        private static int sStamp;

        internal static int Stamp
        {
            get { return sStamp; }
        }

        internal static bool HeartsShown
        {
            get { return sHearts; }
        }

        private static void Changed()
        {
            sPlaceDirty = true;
            sStamp++;
        }

        private static void EnsurePlaces()
        {
            if (!sPlaceDirty && ReferenceEquals(sPlaceSource, sKeys) && sKeys != null && sPlaceCount == sKeys.Count)
            {
                return;
            }
            EnsureLists();
            sPlace.Clear();
            sFolderCount.Clear();
            for (int i = 0; i < sKeys.Count; i++)
            {
                sPlace[sKeys[i]] = i;
                int folder = sKeyFolders[i];
                int count;
                sFolderCount.TryGetValue(folder, out count);
                sFolderCount[folder] = count + 1;
            }
            sPlaceSource = sKeys;
            sPlaceCount = sKeys.Count;
            sPlaceDirty = false;
        }

        // How many favorites the folder holds (0 = all the favorites).
        private static int CountOf(int folder)
        {
            EnsurePlaces();
            if (folder == 0)
            {
                return sKeys.Count;
            }
            int count;
            return sFolderCount.TryGetValue(folder, out count) ? count : 0;
        }

        // A favorite of the open folder: the items with a full heart.
        internal static bool IsShownFavorite(ResourceKey key)
        {
            EnsurePlaces();
            if (sKeys.Count == 0)
            {
                return false;
            }
            int place;
            if (!sPlace.TryGetValue(key, out place))
            {
                return false;
            }
            return sOpenFolder == 0 || sKeyFolders[place] == sOpenFolder;
        }

        // Whether a catalog with these items is to show the favorites only: the option is
        // on and at least one of its items is a favorite of the open folder. A catalog with
        // none (bottoms when only tops were marked, Makeup...) shows everything, as without
        // the option: an empty catalog looked broken (found in an audit). 'items' holds
        // CASParts (other entries, such as the store's, are skipped).
        internal static bool OnlyFavoritesIn(System.Collections.IEnumerable items)
        {
            if (!sOnlyFavorites || items == null)
            {
                return false;
            }
            try
            {
                if (CountOf(sOpenFolder) == 0)
                {
                    return false;
                }
                foreach (object item in items)
                {
                    if (item is CASPart && IsShownFavorite(((CASPart)item).Key))
                    {
                        return true;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavorites.OnlyFavoritesIn", bcError);
            }
            return false;
        }

        // What the catalogs ask for each item: true = leave it out. Only while "the
        // catalogs show the favorites only" is on, and never for an empty open folder.
        // A catalog asks it only when OnlyFavoritesIn said yes for its items.
        internal static bool FilteredOut(ResourceKey key)
        {
            if (!sOnlyFavorites)
            {
                return false;
            }
            try
            {
                if (key == ResourceKey.kInvalidResourceKey || CountOf(sOpenFolder) == 0)
                {
                    return false;
                }
                return !IsShownFavorite(key);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavorites.FilteredOut", bcError);
                return false;   // never empty a catalog because of an error
            }
        }

        // A click on a heart: full -> no longer a favorite; empty -> a favorite of the open
        // folder (an item that was in another folder moves to the open one).
        private static void Toggle(ResourceKey key)
        {
            EnsurePlaces();
            int place;
            bool known = sPlace.TryGetValue(key, out place);
            if (known && (sOpenFolder == 0 || sKeyFolders[place] == sOpenFolder))
            {
                RemoveAt(place);
                return;
            }
            else if (known)
            {
                sKeyFolders[place] = sOpenFolder;
            }
            else
            {
                EnsureLists();
                sKeys.Add(key);
                sKeyFolders.Add(sOpenFolder);
                sKeyNames.Add(string.Empty);
            }
            Changed();
        }

        // ================================================================ folders

        private static string FolderName(int folder)
        {
            if (folder == 0)
            {
                return BetterCASText.Get(Prefix + "All", "All favorites");
            }
            EnsureLists();
            int index = sFolderIds.IndexOf(folder);
            if (index < 0)
            {
                return string.Empty;
            }
            string name = sFolderNames[index];
            return string.IsNullOrEmpty(name) ? "?" : name;
        }

        private static string CleanName(string typed)
        {
            if (typed == null)
            {
                return null;
            }
            string name = typed.Trim();
            if (name.Length == 0)
            {
                return null;
            }
            return name.Length > 40 ? name.Substring(0, 40) : name;
        }

        // ================================================================ names, search, pictures

        // The name the player gave an item, or the game's own name for it.
        private static string OwnName(ResourceKey key)
        {
            try
            {
                string name = CASUtils.PartDataGetName(key);
                return name != null ? name : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string GivenName(ResourceKey key)
        {
            EnsurePlaces();
            int place;
            if (!sPlace.TryGetValue(key, out place) || place >= sKeyNames.Count)
            {
                return string.Empty;
            }
            string name = sKeyNames[place];
            return name != null ? name : string.Empty;
        }

        // True when a name of the favorite (the player's, or the game's own) holds "search".
        private static bool MatchesSearch(ResourceKey key, string search)
        {
            if (string.IsNullOrEmpty(search))
            {
                return true;
            }
            return GivenName(key).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                || OwnName(key).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // The game's record of each favorite (needed for its picture): kept when a catalog
        // shows the item, read from the game otherwise. Only the favorites are kept: the
        // watch sees every tile of every catalog, and keeping them all held thousands of
        // records with a large custom content library (found in an audit). An item made a
        // favorite is kept at the next look of the watch.
        private static readonly Dictionary<ResourceKey, CASPart> sParts = new Dictionary<ResourceKey, CASPart>();

        private static void Remember(CASPart part)
        {
            if (part.Key != ResourceKey.kInvalidResourceKey && !sParts.ContainsKey(part.Key) && IsFavorite(part.Key))
            {
                sParts[part.Key] = part;
            }
        }

        // A favorite of any folder.
        private static bool IsFavorite(ResourceKey key)
        {
            EnsurePlaces();
            return sPlace.ContainsKey(key);
        }

        private static bool TryGetPart(ResourceKey key, out CASPart part)
        {
            if (sParts.TryGetValue(key, out part))
            {
                return true;
            }
            try
            {
                part = new CASPart(key);
                if (part.Key == key)
                {
                    sParts[key] = part;
                    return true;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavorites.TryGetPart", bcError);
            }
            part = new CASPart();
            return false;
        }

        // ================================================================ opening the window

        private static bool sQueued;
        private static bool sOpen;

        private static string Title
        {
            get { return BetterCASText.Get("BetterCAS/Menu:Favorites", "Favorites"); }
        }

        // Called by the BetterCAS menu. The window is modal: never open it inside the click.
        internal static void RequestOpen()
        {
            if (sQueued || sOpen)
            {
                return;
            }
            sQueued = true;
            try
            {
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    sQueued = false;
                    ShowWindow();
                }));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavorites.RequestOpen", bcError);
                sQueued = false;
            }
        }

        // The Favorites window (BetterCASFavoritesWindow.cs), then what follows from the
        // changes made in it.
        private static void ShowWindow()
        {
            if (sOpen)
            {
                return;
            }
            sOpen = true;
            int stampAtStart = sStamp;
            try
            {
                if (!BetterCASFavoritesDialog.Run())
                {
                    // The window could not be made: a package older than this script.
                    SimpleMessageDialog.Show(Title, BetterCASText.Get(Prefix + "CannotOpen",
                        "The Favorites window could not open: the BetterCAS package is older than its script. "
                        + "Install the package that came with this version."));
                    return;
                }
                if (sStamp != stampAtStart)
                {
                    Watch();   // the hearts on screen follow the open folder
                    if (sOnlyFavorites || sFirst)
                    {
                        // A CAS category is never reset during a modal window (it freezes):
                        // the player is told how to see the new list.
                        SimpleMessageDialog.Show(Title, BetterCASText.Get(Prefix + "Done",
                            "Favorites updated.\nChange CAS category if the lists do not refresh right away."));
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavorites.ShowWindow", bcError);
            }
            finally
            {
                sOpen = false;
            }
        }

        private static void MoveTo(List<ResourceKey> keys, int folder)
        {
            EnsurePlaces();
            foreach (ResourceKey key in keys)
            {
                int place;
                if (sPlace.TryGetValue(key, out place))
                {
                    sKeyFolders[place] = folder;
                }
            }
            Changed();
        }

        private static void RemoveAt(int place)
        {
            sKeys.RemoveAt(place);
            sKeyFolders.RemoveAt(place);
            if (place < sKeyNames.Count)
            {
                sKeyNames.RemoveAt(place);
            }
            Changed();
        }

        // ================================================================ for the Favorites window

        // What BetterCASFavoritesWindow.cs reads and changes. Every change goes through
        // here, so the lists stay in step and the catalogs know something changed.

        internal static List<int> Folders()
        {
            EnsureLists();
            return new List<int>(sFolderIds);
        }

        internal static string FolderLabel(int folder)
        {
            return FolderName(folder);
        }

        internal static int CountIn(int folder)
        {
            return CountOf(folder);
        }

        internal static int OpenFolder
        {
            get
            {
                EnsureLists();
                return sOpenFolder;
            }
        }

        internal static void Open(int folder)
        {
            EnsureLists();
            if (folder != 0 && sFolderIds.IndexOf(folder) < 0)
            {
                folder = 0;
            }
            if (sOpenFolder != folder)
            {
                sOpenFolder = folder;
                Changed();
            }
        }

        // The favorites of a folder (0: all of them) whose name holds "search".
        internal static List<ResourceKey> KeysIn(int folder, string search)
        {
            EnsureLists();
            List<ResourceKey> keys = new List<ResourceKey>();
            for (int i = 0; i < sKeys.Count; i++)
            {
                if ((folder == 0 || sKeyFolders[i] == folder) && MatchesSearch(sKeys[i], search))
                {
                    keys.Add(sKeys[i]);
                }
            }
            return keys;
        }

        internal static string GivenNameOf(ResourceKey key)
        {
            return GivenName(key);
        }

        internal static bool PartOf(ResourceKey key, out CASPart part)
        {
            return TryGetPart(key, out part);
        }

        internal static void SetGivenName(ResourceKey key, string name)
        {
            EnsurePlaces();
            int place;
            if (name == null || !sPlace.TryGetValue(key, out place))
            {
                return;
            }
            name = name.Trim();
            sKeyNames[place] = name.Length > 60 ? name.Substring(0, 60) : name;
            Changed();
        }

        // 0 when the name is empty.
        internal static int AddFolder(string typed)
        {
            string name = CleanName(typed);
            if (name == null)
            {
                return 0;
            }
            EnsureLists();
            int id = sNextFolderId++;
            sFolderIds.Add(id);
            sFolderNames.Add(name);
            Changed();
            return id;
        }

        internal static void RenameFolder(int folder, string typed)
        {
            string name = CleanName(typed);
            EnsureLists();
            int index = sFolderIds.IndexOf(folder);
            if (name == null || index < 0)
            {
                return;
            }
            sFolderNames[index] = name;
            Changed();
        }

        internal static void RaiseFolder(int folder)
        {
            EnsureLists();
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
            Changed();
        }

        // The folder goes; its favorites stay favorites, without a folder.
        internal static void RemoveFolder(int folder)
        {
            EnsureLists();
            int index = sFolderIds.IndexOf(folder);
            if (index < 0)
            {
                return;
            }
            for (int i = 0; i < sKeyFolders.Count; i++)
            {
                if (sKeyFolders[i] == folder)
                {
                    sKeyFolders[i] = 0;
                }
            }
            sFolderIds.RemoveAt(index);
            sFolderNames.RemoveAt(index);
            if (sOpenFolder == folder)
            {
                sOpenFolder = 0;
            }
            Changed();
        }

        internal static void Put(List<ResourceKey> keys, int folder)
        {
            MoveTo(keys, folder);
        }

        // The favorites go, all in one pass: one at a time made the lookup again after each
        // one (slow with thousands selected). Each key leaves from the place the lookup
        // gives (its last place), as before.
        internal static void Drop(List<ResourceKey> keys)
        {
            EnsureLists();   // the three lists have the same length
            EnsurePlaces();
            Dictionary<ResourceKey, bool> left = new Dictionary<ResourceKey, bool>();
            foreach (ResourceKey key in keys)
            {
                if (sPlace.ContainsKey(key))
                {
                    left[key] = true;
                }
            }
            if (left.Count == 0)
            {
                return;
            }
            bool[] drop = new bool[sKeys.Count];
            for (int i = sKeys.Count - 1; i >= 0 && left.Count > 0; i--)
            {
                if (left.Remove(sKeys[i]))
                {
                    drop[i] = true;
                }
            }
            int write = 0;
            for (int read = 0; read < sKeys.Count; read++)
            {
                if (drop[read])
                {
                    continue;
                }
                if (write != read)
                {
                    sKeys[write] = sKeys[read];
                    sKeyFolders[write] = sKeyFolders[read];
                    sKeyNames[write] = sKeyNames[read];
                }
                write++;
            }
            int gone = sKeys.Count - write;
            sKeys.RemoveRange(write, gone);
            sKeyFolders.RemoveRange(write, gone);
            sKeyNames.RemoveRange(write, gone);
            Changed();
        }

        internal static bool OnlyFavorites
        {
            get { return sOnlyFavorites; }
        }

        internal static void ToggleOnlyFavorites()
        {
            sOnlyFavorites = !sOnlyFavorites;
            Changed();
        }

        internal static bool FavoritesFirst
        {
            get { return sFirst; }
        }

        internal static void ToggleFavoritesFirst()
        {
            sFirst = !sFirst;
            Changed();
        }

        // ---------------------------------------------------------------- favorites first

        // True for an item that leads its catalog: "Favorites first" is on and the item is
        // a favorite of the open folder.
        internal static bool LeadsCatalog(ResourceKey key)
        {
            return sFirst && key != ResourceKey.kInvalidResourceKey && IsShownFavorite(key);
        }

        // A new list: the favorites, then everything else, each group in its own order.
        // The given list is never changed (it can belong to the game). The same list is
        // given back when the option is off or when nothing would move.
        internal static System.Collections.ArrayList MoveFirst(System.Collections.ArrayList list)
        {
            if (!sFirst || list == null || list.Count < 2)
            {
                return list;
            }
            try
            {
                System.Collections.ArrayList first = new System.Collections.ArrayList();
                System.Collections.ArrayList rest = new System.Collections.ArrayList();
                foreach (object item in list)
                {
                    if (item is CASPart && LeadsCatalog(((CASPart)item).Key))
                    {
                        first.Add(item);
                    }
                    else
                    {
                        rest.Add(item);
                    }
                }
                if (first.Count == 0 || rest.Count == 0)
                {
                    return list;
                }
                first.AddRange(rest);
                return first;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavorites.MoveFirst", bcError);
                return list;
            }
        }

        // In place; the first "start" items (EA's "None" tile) stay where they are.
        internal static void MoveFirst(List<CASPart> list, int start)
        {
            if (!sFirst || list == null || list.Count - start < 2)
            {
                return;
            }
            try
            {
                List<CASPart> first = new List<CASPart>();
                List<CASPart> rest = new List<CASPart>();
                for (int i = start; i < list.Count; i++)
                {
                    if (LeadsCatalog(list[i].Key))
                    {
                        first.Add(list[i]);
                    }
                    else
                    {
                        rest.Add(list[i]);
                    }
                }
                if (first.Count == 0 || rest.Count == 0)
                {
                    return;
                }
                list.RemoveRange(start, list.Count - start);
                list.AddRange(first);
                list.AddRange(rest);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavorites.MoveFirst", bcError);
            }
        }

        internal static void ToggleHearts()
        {
            sHearts = !sHearts;
            Changed();
        }

        // ================================================================ the hearts

        private const string HeartLayoutName = "BetterCASHeart";
        private const uint HeartId = 0x0BCA2700U;        // the button
        private const uint HeartEmptyId = 0x0BCA2701U;   // its two pictures
        private const uint HeartFullId = 0x0BCA2702U;

        // The watch looks at the tiles once every this many frames. With the hearts off it
        // only has hearts made earlier to hide (a catalog that was not on screen when they
        // were switched off): a look twice a second is enough.
        private const int FramesPerSync = 4;
        private const int FramesPerSyncOff = 30;
        // After an error the watch rests this long, then tries again.
        private const int RestAfterErrorMs = 5000;

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo RowGridWindowsField = typeof(CASClothingRow).GetField("mGridWindows", InstanceFlags);

        // What a heart knows: its item, the look it has now, and the state of the
        // favorites (Stamp) its tooltip was written for.
        private sealed class HeartTag
        {
            public ResourceKey Key;
            public bool Full;
            public bool Set;
            public int Stamp;
        }

        private static WindowBase sWatchHost;
        private static int sFrame;
        private static int sThemeFrame;
        private static bool sLayoutFailed;
        private static int sMakeFailures;
        private const int MostMakeFailures = 3;
        private static bool sResting;
        private static int sRestUntil;

        // Starts the watch: called when the BetterCAS menu button is made (each
        // Create-a-Sim) and after the Favorites window closed. It runs on the scene
        // window, which always ticks, and stops by itself when Create-a-Sim is gone.
        internal static void Watch()
        {
            try
            {
                WindowBase host = BetterCASFrame.Host(null);
                if (host == null)
                {
                    return;
                }
                // A new start each time: what failed before (a package without the heart
                // layout, an error) is tried again.
                sLayoutFailed = false;
                sMakeFailures = 0;
                sResting = false;
                if (sWatchHost != null && !sWatchHost.Disposed && sWatchHost == host)
                {
                    return;
                }
                StopWatch();
                sWatchHost = host;
                sFrame = 0;
                host.Tick += OnWatchTick;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavorites.Watch", bcError);
            }
        }

        // Stops the watch: called when Create-a-Sim closes (BetterCASHideListCornerButton).
        // The watch runs on the scene window, which outlives Create-a-Sim, and the game
        // never clears CASController.Singleton (an audit found it set once, for good): the
        // watch cannot tell by itself that Create-a-Sim is gone.
        internal static void StopWatch()
        {
            WindowBase host = sWatchHost;
            sWatchHost = null;
            try
            {
                if (host != null && !host.Disposed)
                {
                    host.Tick -= OnWatchTick;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavorites.StopWatch", bcError);
            }
        }

        private static void OnWatchTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                BetterCASGameIcons.Frame();   // the game's icons follow the mouse and the selection at once
                BetterCASUiProbe.Frame();     // UI compatibility probes (DEV builds), once per Create-a-Sim
                if (++sThemeFrame >= FramesPerSync)
                {
                    // The theme's colours on their own beat, whatever the hearts' setting.
                    sThemeFrame = 0;
                    BetterCASThemeText.LatePass();   // the texts of a screen loaded after the entry
                    BetterCASOwnIcons.Sync();
                    BetterCASThemeText.Periodic();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavorites.OnWatchTick (theme)", bcError);
            }
            if (++sFrame < (sHearts ? FramesPerSync : FramesPerSyncOff))
            {
                return;
            }
            sFrame = 0;
            try
            {
                if (CASController.Singleton == null)
                {
                    StopWatch();   // never seen (the game keeps it); the exit of Create-a-Sim stops the watch
                    return;
                }
                if (sResting)
                {
                    if (unchecked(System.Environment.TickCount - sRestUntil) < 0)
                    {
                        return;
                    }
                    sResting = false;
                }
                Sync(CASClothingCategoryPatch.FavoritesGrid);
                Sync(CASHairPatch_Pagination.FavoritesGrid);
                Sync(CASMakeupPatch_Pagination_RemoveAll.FavoritesGrid);
            }
            catch (Exception bcError)
            {
                // A bonus: after an error the hearts rest a moment instead of failing
                // again on every look (the error log keeps one line per place anyway).
                sResting = true;
                sRestUntil = System.Environment.TickCount + RestAfterErrorMs;
                BetterCASLog.Error("BetterCASFavorites.OnWatchTick", bcError);
            }
        }

        // Gives each tile of a catalog on screen its heart, for the item it shows now.
        private static void Sync(ItemGrid grid)
        {
            if (grid == null || grid.Disposed || !grid.Visible)
            {
                return;
            }
            List<ItemGridCellItem> items = grid.Items;
            if (items == null)
            {
                return;
            }
            for (int i = 0; i < items.Count; i++)
            {
                ItemGridCellItem item = items[i];
                if (item.mWin == null)
                {
                    continue;
                }
                CASClothingRow row = item.mWin as CASClothingRow;
                if (row != null)
                {
                    SyncRow(row);
                    continue;
                }
                // Hair and hats carry a preset, makeup carries a part.
                ResourceKey key = ResourceKey.kInvalidResourceKey;
                CASPartPreset preset = item.mTag as CASPartPreset;
                if (preset != null)
                {
                    key = preset.mPart.Key;
                    Remember(preset.mPart);
                }
                else if (item.mTag is CASPart)
                {
                    key = ((CASPart)item.mTag).Key;
                    Remember((CASPart)item.mTag);
                }
                Mark(item.mWin, key);
            }
        }

        // A row of the Clothing catalog (also costume makeup): one heart per cell.
        private static void SyncRow(CASClothingRow row)
        {
            WindowBase[] cells = RowGridWindowsField != null ? RowGridWindowsField.GetValue(row) as WindowBase[] : null;
            if (cells == null)
            {
                return;
            }
            for (int i = 0; i < cells.Length; i++)
            {
                WindowBase cell = cells[i];
                if (cell == null)
                {
                    continue;
                }
                ResourceKey key = ResourceKey.kInvalidResourceKey;
                object thumb = cell.Tag;
                if (thumb != null)
                {
                    object data = DataOf(thumb);
                    CASPartPreset preset = data as CASPartPreset;
                    if (preset != null)
                    {
                        key = preset.mPart.Key;
                        Remember(preset.mPart);
                    }
                    else if (data is CASPart)
                    {
                        key = ((CASPart)data).Key;
                        Remember((CASPart)data);
                    }
                }
                Mark(cell, key);
            }
        }

        // EA's cell record keeps its item in "mData".
        private static Type sThumbType;
        private static FieldInfo sThumbData;

        private static object DataOf(object thumb)
        {
            Type type = thumb.GetType();
            if (!ReferenceEquals(type, sThumbType))
            {
                sThumbType = type;
                sThumbData = type.GetField("mData", InstanceFlags);
            }
            return sThumbData != null ? sThumbData.GetValue(thumb) : null;
        }

        // The heart of one tile: made at the first need, hidden for a tile that shows no
        // item (and for every tile while the hearts are off), written to only on a change.
        private static void Mark(WindowBase tile, ResourceKey key)
        {
            BetterCASOwnBadge.Mark(tile, key);   // BetterCAS items: BetterCAS badge, whatever the hearts setting
            WindowBase heart = tile.GetChildByID(HeartId, false);
            bool wanted = sHearts && key != ResourceKey.kInvalidResourceKey;
            if (!wanted)
            {
                if (heart != null && heart.Visible)
                {
                    heart.Visible = false;
                }
                return;
            }
            if (heart == null)
            {
                heart = MakeHeart(tile);
                if (heart == null)
                {
                    return;
                }
            }

            HeartTag tag = heart.Tag as HeartTag;
            if (tag == null)
            {
                tag = new HeartTag();
                heart.Tag = tag;
            }
            bool full = IsShownFavorite(key);
            if (!tag.Set || tag.Full != full || tag.Stamp != sStamp || !(tag.Key == key))
            {
                tag.Key = key;
                Show(heart, tag, full);
            }
            if (!heart.Visible)
            {
                heart.Visible = true;
            }
        }

        private static WindowBase MakeHeart(WindowBase tile)
        {
            if (sLayoutFailed)
            {
                return null;
            }
            try
            {
                Layout layout = UIManager.LoadLayoutAndAddToWindow(ResourceKey.CreateUILayoutKey(HeartLayoutName, 0U), tile);
                Button heart = tile.GetChildByID(HeartId, false) as Button;
                if (heart == null)
                {
                    // No heart came out of the layout: what was loaded is taken off the
                    // tile again. A few times in a row is a package without the heart
                    // layout (an older package): then no hearts, and nothing else changes.
                    if (layout != null)
                    {
                        layout.Shutdown();
                    }
                    if (++sMakeFailures >= MostMakeFailures)
                    {
                        sLayoutFailed = true;
                        BetterCASLog.Note("BetterCASFavorites.MakeHeart",
                            "The package has no BetterCASHeart layout: the hearts are not shown.");
                    }
                    return null;
                }
                sMakeFailures = 0;
                heart.Click -= OnHeartClick;
                heart.Click += OnHeartClick;
                heart.MoveToFront();   // above the picture of the tile
                return heart;
            }
            catch (Exception bcError)
            {
                sLayoutFailed = true;
                BetterCASLog.Error("BetterCASFavorites.MakeHeart", bcError);
                return null;
            }
        }

        private static void Show(WindowBase heart, HeartTag tag, bool full)
        {
            tag.Full = full;
            tag.Set = true;
            tag.Stamp = sStamp;
            WindowBase emptyPicture = heart.GetChildByID(HeartEmptyId, false);
            WindowBase fullPicture = heart.GetChildByID(HeartFullId, false);
            if (emptyPicture != null)
            {
                emptyPicture.Visible = !full;
            }
            if (fullPicture != null)
            {
                fullPicture.Visible = full;
            }
            heart.TooltipText = full
                ? BetterCASText.Get(Prefix + "HeartRemove", "Remove from the favorites")
                : (sOpenFolder == 0
                    ? BetterCASText.Get(Prefix + "HeartAdd", "Add to the favorites")
                    : BetterCASText.Format(Prefix + "HeartAddFolder", "Add to the favorites: [0]", FolderName(sOpenFolder)));
        }

        private static void OnHeartClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                if (args != null)
                {
                    args.Handled = true;   // the click is not a click on the item under the heart
                }
                if (!sHearts)
                {
                    return;   // a heart not hidden yet after the hearts were switched off
                }
                HeartTag tag = sender != null ? sender.Tag as HeartTag : null;
                if (tag == null || !tag.Set || tag.Key == ResourceKey.kInvalidResourceKey)
                {
                    return;
                }
                Toggle(tag.Key);
                Show(sender, tag, IsShownFavorite(tag.Key));
                Audio.StartSound("ui_tertiary_button");
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFavorites.OnHeartClick", bcError);
            }
        }
    }
}
