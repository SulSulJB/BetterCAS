// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * UI scale hook for players who use an interface-scaling mod.
     *
     * Scaling mods resize our layouts, but they cannot see pixel values written
     * in our C#. Such a mod looks for a class with exactly this name and a
     * static "getUIScale" field, and plugs in its own scale. Without it, the
     * scale stays 1 and nothing changes. Do not rename this class or field.
     */
    public static class TinyUIFixForTS3Integration
    {
        public delegate float FloatGetter();

        public static FloatGetter getUIScale = delegate { return 1f; };
    }

    // Every pixel value written in BetterCAS code goes through here.
    public static class BCScale
    {
        public static float Factor
        {
            get
            {
                try
                {
                    float s = TinyUIFixForTS3Integration.getUIScale();
                    return (s > 0f && s < 100f) ? s : 1f;
                }
                catch (Exception)
                {
                    return 1f;
                }
            }
        }

        public static float S(float pixels)
        {
            return pixels * Factor;
        }

        public static Rect R(float left, float top, float right, float bottom)
        {
            float s = Factor;
            return new Rect(left * s, top * s, right * s, bottom * s);
        }

        public static Vector2 V(float x, float y)
        {
            float s = Factor;
            return new Vector2(x * s, y * s);
        }
    }

    /*
     * Every string a player can see comes from the BetterCAS STBL in the
     * package. If a key is missing (older package, missing language), the
     * English fallback is shown instead.
     */
    public static class BetterCASText
    {
        public const string FirstPageKey = "BetterCAS/Tooltip/Paging:FirstPage";
        public const string PreviousPageKey = "BetterCAS/Tooltip/Paging:PreviousPage";
        public const string NextPageKey = "BetterCAS/Tooltip/Paging:NextPage";
        public const string LastPageKey = "BetterCAS/Tooltip/Paging:LastPage";

        public static string Get(string key, string fallback)
        {
            try
            {
                string text = Responder.Instance.LocalizationModel.LocalizeString(key);
                if (!string.IsNullOrEmpty(text) && text != key)
                {
                    return text;
                }
            }
            catch (Exception)
            {
            }
            return fallback;
        }

        // Same as Get, then replaces [0], [1]... with the given values.
        // (Square brackets on purpose: the game itself reads {0} tokens.)
        public static string Format(string key, string fallback, params object[] values)
        {
            string text = Get(key, fallback);
            if (values != null)
            {
                for (int i = 0; i < values.Length; i++)
                {
                    text = text.Replace("[" + i + "]", values[i] != null ? values[i].ToString() : string.Empty);
                }
            }
            return text;
        }

        public static string FirstPage { get { return Get(FirstPageKey, "First page"); } }
        public static string PreviousPage { get { return Get(PreviousPageKey, "Previous page"); } }
        public static string NextPage { get { return Get(NextPageKey, "Next page"); } }
        public static string LastPage { get { return Get(LastPageKey, "Last page"); } }
    }

    /*
     * Developer timing: set Enabled to true in a developer build to see how long
     * each step of opening a catalog / changing a page takes. The result is written
     * in the tooltip of the "last page" button (»). Keep it false for players.
     */
    public static class BetterCASTiming
    {
        // Developer timing report (tooltips with measures). Off: not needed for the release.
        public static bool Enabled = false;

        private static int sStart;
        private static int sLast;
        private static string sLog = string.Empty;

        public static void Start()
        {
            if (Enabled)
            {
                WatchFrames();
                sStart = System.Environment.TickCount;
                sLast = sStart;
                sLog = string.Empty;
                sLines.Clear();
            }
        }

        // Starts a new measure only if nothing was measured for idleMs:
        // several steps of one opening end up in the same report.
        public static void StartIfIdle(int idleMs)
        {
            if (Enabled && (sLog.Length == 0 || unchecked(System.Environment.TickCount - sLast) > idleMs))
            {
                Start();
            }
        }

        public static void Mark(string step)
        {
            if (Enabled)
            {
                int now = System.Environment.TickCount;
                sLog += step + ": " + unchecked(now - sLast) + " ms\n";
                sLast = now;
            }
        }

        // A line that is replaced (not added) each time it is set.
        private static readonly Dictionary<string, string> sLines = new Dictionary<string, string>();

        public static void SetLine(string name, string text)
        {
            if (Enabled)
            {
                sLines[name] = text;
            }
        }

        public static void Note(string text)
        {
            if (Enabled)
            {
                sLog += text + "\n";
            }
        }

        // A line that stays in every report (a step done BEFORE the measure starts,
        // like the first creation of a panel).
        private static readonly Dictionary<string, string> sStickyLines = new Dictionary<string, string>();

        public static void SetStickyLine(string name, string text)
        {
            if (Enabled)
            {
                sStickyLines[name] = text;
            }
        }

        // ---- frame stalls: every moment the game stopped drawing for > 100 ms,
        // with when it began relative to the start of the last measure. A stall
        // that began BEFORE the measure started is time spent in EA's own code
        // (before BetterCAS runs), which the steps above cannot see.
        private const int StallMinMs = 100;
        private const int StallKeep = 16;
        private static WindowBase sStallHost;
        private static int sStallLastTick;
        private static readonly List<int[]> sStalls = new List<int[]>();   // { began (TickCount), lasted, pictures waiting }
        private static readonly List<string> sStallWork = new List<string>();   // what BetterCAS did in that frame

        // What BetterCAS did since the last frame (rows built, rows refilled, pictures
        // asked for...). A stall is reported with the work of its own frame: a stall with
        // no work and no picture waiting is the game's own.
        private static string sFrameWork = string.Empty;

        public static void Work(string what)
        {
            if (Enabled)
            {
                sFrameWork += (sFrameWork.Length > 0 ? ", " : string.Empty) + what;
            }
        }

        public static void WatchFrames()
        {
            if (!Enabled)
            {
                return;
            }
            try
            {
                WindowBase host = BetterCASFrame.Host(null);
                if (host == null || ReferenceEquals(host, sStallHost))
                {
                    return;
                }
                if (sStallHost != null)
                {
                    sStallHost.Tick -= OnStallTick;
                }
                sStallHost = host;
                sStallLastTick = System.Environment.TickCount;
                host.Tick += OnStallTick;
            }
            catch (Exception)
            {
            }
        }

        private static void OnStallTick(WindowBase sender, UIEventArgs args)
        {
            int now = System.Environment.TickCount;
            int gap = unchecked(now - sStallLastTick);
            if (gap > StallMinMs)
            {
                int waiting = 0;
                try
                {
                    waiting = BetterCASThumbQueue.Waiting;
                }
                catch (Exception)
                {
                }
                sStalls.Add(new int[] { sStallLastTick, gap, waiting });
                sStallWork.Add(sFrameWork);
                if (sStalls.Count > StallKeep)
                {
                    sStalls.RemoveAt(0);
                    sStallWork.RemoveAt(0);
                }
                // The stall ends AFTER the report was written: refresh the tooltip.
                if (sShowTarget != null)
                {
                    Show(sShowTarget, sShowTitle);
                }
            }
            sFrameWork = string.Empty;
            sStallLastTick = now;
        }

        private static WindowBase sShowTarget;
        private static string sShowTitle;


        public static void Show(WindowBase target, string title)
        {
            if (!Enabled || target == null)
            {
                return;
            }
            try
            {
                WatchFrames();
                sShowTarget = target;
                sShowTitle = title;
                string text = "BetterCAS timing - " + title + ": "
                    + unchecked(System.Environment.TickCount - sStart) + " ms\n" + sLog;
                foreach (KeyValuePair<string, string> line in sLines)
                {
                    text += line.Key + ": " + line.Value + "\n";
                }
                foreach (KeyValuePair<string, string> line in sStickyLines)
                {
                    text += line.Key + ": " + line.Value + "\n";
                }
                for (int i = 0; i < sStalls.Count; i++)
                {
                    int[] stall = sStalls[i];
                    string work = i < sStallWork.Count ? sStallWork[i] : string.Empty;
                    text += "stall " + stall[1] + " ms, began " + unchecked(stall[0] - sStart) + " ms from start"
                        + ", pictures waiting " + stall[2]
                        + (work.Length > 0 ? ", work: " + work : ", no BetterCAS work") + "\n";
                }
                target.TooltipText = text;
                Keep(text);
            }
            catch (Exception)
            {
            }
        }

        // ---- the last reports, for the report file ("bettercas_report" in the cheat
        // console): the measures can then be sent as text instead of read in a tooltip.
        private const int HistoryKeep = 60;
        private static readonly List<string> sHistory = new List<string>();
        private static int sHistoryStart;
        private static int sHistoryCount;

        // One entry per measure: a measure shown again (more steps, a stall that ended
        // later) replaces its own entry.
        private static void Keep(string text)
        {
            if (sHistory.Count > 0 && sHistoryStart == sStart)
            {
                sHistory[sHistory.Count - 1] = "#" + sHistoryCount + " " + text;
                return;
            }
            sHistoryCount++;
            sHistoryStart = sStart;
            sHistory.Add("#" + sHistoryCount + " " + text);
            if (sHistory.Count > HistoryKeep)
            {
                sHistory.RemoveAt(0);
            }
        }

        public static string History
        {
            get
            {
                if (sHistory.Count == 0)
                {
                    return Enabled ? "(nothing measured yet)" : "(off: type bettercas_timing in the cheat console, then open the catalogs)";
                }
                string all = string.Empty;
                foreach (string entry in sHistory)
                {
                    all += entry + "\n";
                }
                return all;
            }
        }
    }

    /*
     * Background work "a little per frame" needs a window whose Tick event
     * really fires. Panels and grids of the CAS do not always get one; the
     * scene window does (the CAS hover preview runs on it). Falls back to the
     * given window if there is no scene window.
     */
    public static class BetterCASFrame
    {
        public static WindowBase Host(WindowBase fallback)
        {
            try
            {
                WindowBase scene = UIManager.GetSceneWindow();
                if (scene != null && !scene.Disposed)
                {
                    return scene;
                }
            }
            catch (Exception)
            {
            }
            return fallback;
        }
    }

    /*
     * Error log. BetterCAS never lets one of its own errors break the CAS: every error
     * is caught where it happens. Each one is also written here, in a text file the
     * player can send with a bug report: "BetterCAS_Errors..." in the game's user
     * folder (Documents\Electronic Arts\The Sims 3), made by the game's own export
     * call (a script cannot open files itself). The file is only created at the first
     * error. Each place is written once per game session, 60 lines at most: the log
     * can never slow the game down or fill the disk.
     *
     * The file stays open for the whole game, unlike the report files, which are closed
     * once written: the game's export call always makes a new file and no call opens an
     * existing one again, so a log closed after each error would be one file per error.
     */
    public static class BetterCASLog
    {
        private const string FilePrefix = "BetterCAS_Errors";
        private const int MaxLines = 60;
        private const int MaxStackLength = 700;

        private static readonly Dictionary<string, bool> sSeen = new Dictionary<string, bool>();
        private static uint sHandle;
        private static bool sFileFailed;
        private static int sLines;
        private static bool sWriting;

        private static string Cut(string stack)
        {
            if (stack == null)
            {
                return string.Empty;
            }
            return stack.Length > MaxStackLength ? stack.Substring(0, MaxStackLength) + "..." : stack;
        }

        public static void Error(string where, Exception error)
        {
            if (sWriting || sFileFailed || sLines >= MaxLines || error == null)
            {
                return;
            }
            sWriting = true;
            try
            {
                // An error inside a method called by reflection comes wrapped: the one that
                // tells something is inside.
                Exception inner = error;
                while (inner.InnerException != null)
                {
                    inner = inner.InnerException;
                }
                string id = where + "|" + inner.GetType().Name;
                if (sSeen.ContainsKey(id))
                {
                    return;
                }
                sSeen[id] = true;
                sLines++;

                string stack = Cut(error.StackTrace);
                if (!ReferenceEquals(inner, error))
                {
                    stack = "    caused by " + inner.GetType().FullName + ": " + inner.Message + "\r\n"
                        + Cut(inner.StackTrace) + "\r\n    called from\r\n" + stack;
                }
                string text = string.Empty;
                if (sHandle == 0)
                {
                    Simulator.CreateExportFile(ref sHandle, FilePrefix);
                    if (sHandle == 0)
                    {
                        sFileFailed = true;
                        return;
                    }
                    text = "BetterCAS error log. Send this file with your bug report.\r\n"
                        + "Each place is listed once per game session.\r\n"
                        + "Build: " + BetterCASReport.BuildStamp + "\r\n\r\n";
                }
                text += "[" + sLines + "] " + where + "\r\n    " + error.GetType().FullName + ": " + error.Message
                    + "\r\n" + stack + "\r\n\r\n";
                Append(text);
            }
            catch (Exception)
            {
                sFileFailed = true;   // never let the log itself cause trouble
            }
            finally
            {
                sWriting = false;
            }
        }

        // A one-time note in the same file (a state worth knowing for a bug report).
        public static void Note(string where, string text)
        {
            Error(where, new Exception(text));
        }

        // Information for a bug report, not an error (a step that went as it should):
        // written only while the developer measures are on ("bettercas_timing"), as the
        // other developer notes. In a normal game the error log holds errors and nothing
        // else, and is not made at all when nothing went wrong.
        public static void Info(string where, string text)
        {
            if (BetterCASTiming.Enabled)
            {
                Note(where, "Information, not an error. " + text);
            }
        }

        // The game reads a zero-ended character array: the text goes in pieces.
        private static void Append(string text)
        {
            const int chunkSize = 400;
            char[] chunk = new char[chunkSize + 1];
            int position = 0;
            while (position < text.Length)
            {
                int count = Math.Min(chunkSize, text.Length - position);
                text.CopyTo(position, chunk, 0, count);
                chunk[count] = (char)0;
                if (!Simulator.AppendToScriptErrorFile(sHandle, chunk))
                {
                    sFileFailed = true;
                    return;
                }
                position += count;
            }
        }
    }

    /*
     * Catalog pictures being drawn. The game draws a catalog picture some time after
     * it is asked for, then keeps it in its thumbnail database:
     * ThumbnailManager.KeyExistsInDB tells whether a picture is drawn (EA's Load Sim
     * panel asks the same before showing a Sim's picture). The prefetches use this to
     * keep only a few pictures waiting at a time, the next page first, instead of
     * putting several pages in the game's queue at once: the page the player turns to
     * is then drawn first, whatever order the game draws its queue in.
     * When the check never sees a picture being drawn (or fails), it switches itself
     * off and the prefetches work as before, without it.
     */
    internal static class BetterCASThumbQueue
    {
        private const int StateUnknown = 0;
        private const int StateTrusted = 1;
        private const int StateOff = -1;
        private static int sState = StateUnknown;
        private static int sGaveUp;

        private const int TimeoutMs = 2500;          // a picture not drawn by then is let go
        private const int WatchedTimeoutMs = 20000;  // the same, for a picture of the page on screen
        private const int UnknownTimeoutMs = 1200;   // the same, while the check is not proven
        private const int GiveUpCount = 12;          // that many let go, none seen drawn: off

        private struct Pending
        {
            public ThumbnailKey Key;
            public UIImage Image;            // the request, kept until the picture is drawn
            public List<UIImage> KeepIn;     // where the picture stays loaded afterwards (or null)
            public int Since;
            public bool Watched;             // a picture of the page on screen, asked for by its own tile
        }

        private static readonly List<Pending> sPending = new List<Pending>();

        // The check is in use (proven, or still being proven).
        public static bool On
        {
            get { return sState != StateOff; }
        }

        // The check was seen working: a picture went from "not drawn" to "drawn".
        public static bool Proven
        {
            get { return sState == StateTrusted; }
        }

        // Pictures asked for and not drawn yet.
        public static int Waiting
        {
            get { return sPending.Count; }
        }

        // Pictures of the page on screen that the game has not drawn yet (see Watch). While
        // there are some, nothing else should be asked of the game: the page the player
        // is looking at comes first.
        public static int WatchedWaiting
        {
            get
            {
                int count = 0;
                for (int i = 0; i < sPending.Count; i++)
                {
                    if (sPending[i].Watched)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        // True when the game has drawn this picture (always true when the check is off).
        public static bool IsDrawn(ThumbnailKey key)
        {
            if (sState == StateOff)
            {
                return true;
            }
            try
            {
                return KeyExists(key);
            }
            catch (Exception)
            {
                sState = StateOff;
                return true;
            }
        }

        // Separate method: a game without this call fails here, inside IsDrawn's try.
        private static bool KeyExists(ThumbnailKey key)
        {
            return ThumbnailManager.KeyExistsInDB(key);
        }

        // Asks the game for a picture. A drawn picture is only loaded (into keepIn, if
        // given); one not drawn yet is followed until it is. False when nothing was
        // asked (drawn already and nowhere to keep it).
        public static bool Request(ThumbnailKey key, List<UIImage> keepIn)
        {
            bool drawn = IsDrawn(key);
            if (drawn && keepIn == null)
            {
                return false;
            }
            UIImage image = UIManager.GetCASThumbnailImage(key);
            if (drawn || IsWaiting(key))
            {
                if (image != null && keepIn != null)
                {
                    keepIn.Add(image);
                }
                return true;
            }
            Pending pending;
            pending.Key = key;
            pending.Image = image;
            pending.KeepIn = keepIn;
            pending.Since = System.Environment.TickCount;
            pending.Watched = false;
            sPending.Add(pending);
            return true;
        }

        // A picture something else asked for (a row on screen): followed too, so the
        // prefetch waits for the page on screen before asking for more.
        public static void Watch(ThumbnailKey key)
        {
            if (sState == StateOff || IsDrawn(key) || IsWaiting(key))
            {
                return;
            }
            Pending pending;
            pending.Key = key;
            pending.Image = null;
            pending.KeepIn = null;
            pending.Since = System.Environment.TickCount;
            pending.Watched = true;
            sPending.Add(pending);
        }

        private static bool IsWaiting(ThumbnailKey key)
        {
            for (int i = 0; i < sPending.Count; i++)
            {
                if (sPending[i].Key == key)
                {
                    return true;
                }
            }
            return false;
        }

        // Lets go of the pictures now drawn (or waited for too long).
        public static void Update()
        {
            int now = System.Environment.TickCount;
            for (int i = sPending.Count - 1; i >= 0; i--)
            {
                Pending pending = sPending[i];
                if (IsDrawn(pending.Key))
                {
                    if (sState == StateUnknown)
                    {
                        sState = StateTrusted;
                    }
                }
                else
                {
                    int timeout = sState == StateTrusted ? (pending.Watched ? WatchedTimeoutMs : TimeoutMs) : UnknownTimeoutMs;
                    if (unchecked(now - pending.Since) < timeout)
                    {
                        continue;
                    }
                    if (sState == StateUnknown && ++sGaveUp >= GiveUpCount)
                    {
                        sState = StateOff;
                    }
                }
                if (pending.Image != null && pending.KeepIn != null)
                {
                    pending.KeepIn.Add(pending.Image);
                }
                sPending.RemoveAt(i);
            }
        }

        // Pictures of a list not drawn yet (counting stops at max).
        public static int CountNotDrawn(List<ThumbnailKey> keys, int max)
        {
            int count = 0;
            if (keys == null || sState == StateOff)
            {
                return 0;
            }
            for (int i = 0; i < keys.Count && count < max; i++)
            {
                if (!IsDrawn(keys[i]))
                {
                    count++;
                }
            }
            return count;
        }

        // Another page is on screen: the pictures of the page before are not waited for
        // any more (the game may never draw them now).
        public static void ForgetWatched()
        {
            for (int i = sPending.Count - 1; i >= 0; i--)
            {
                if (sPending[i].Watched)
                {
                    sPending.RemoveAt(i);
                }
            }
        }

        // Leaving the catalog: nothing more to follow.
        public static void Clear()
        {
            sPending.Clear();
        }
    }

    /*
     * EA's Done button: the X in the top-right notch of the CAS panels (Physical for
     * Hair, Clothing, Facial details for Makeup). BetterCAS widens those panels and its
     * "items per row" arrow sits in that same notch. The X follows the panel's right
     * edge, and the arrow goes just left of it, above the tools row (lock, filter...):
     * the free band under the panel's top edge, on every screen and at every size.
     * The X lives in a small holder window (EA's "Close button" window): the holder is
     * what moves, so the X stays inside it and keeps receiving clicks.
     */
    internal static class BetterCASCloseButton
    {
        private const uint DoneButtonId = 0x05DB9C00U;
        private const float HolderMaxDesign = 80f;   // wider than this: not a holder, move the X itself
        private const float SideGapDesign = 4f;      // between the arrow and the X
        // Between the arrow and the tools row under it, at the most: -1 still leaves about
        // 3 px between the two round buttons (their art has transparent edges).
        private const float RowGapDesign = -1f;

        // Windows moved, their position before BetterCAS, and the shift applied.
        private static readonly List<WindowBase> sMoved = new List<WindowBase>();
        private static readonly List<Vector2> sOriginal = new List<Vector2>();
        private static readonly List<float> sShift = new List<float>();

        // panel: the EA panel that holds the X; baseWidth: its width before BetterCAS
        // widened it; extra: how much wider it is now. toolsRow: a button of the tools
        // row under the notch (the arrow stays above it).
        internal static void Place(WindowBase panel, float baseWidth, float extra, WindowBase arrow, WindowBase toolsRow)
        {
            Place(panel, baseWidth, extra, arrow, toolsRow, null);
        }

        // alignWith: the tools-row button right under the arrow (or null). The arrow is
        // then centered above it, so the two buttons make one clean column.
        internal static void Place(WindowBase panel, float baseWidth, float extra, WindowBase arrow, WindowBase toolsRow,
            WindowBase alignWith)
        {
            try
            {
                if (panel == null || panel.Disposed)
                {
                    return;
                }
                WindowBase done = panel.GetChildByID(DoneButtonId, true);
                if (done == null)
                {
                    return;
                }
                WindowBase mover = MoverOf(panel, done);
                int index = IndexOf(mover);
                if (index < 0)
                {
                    Prune();
                    sMoved.Add(mover);
                    sOriginal.Add(mover.Position);
                    sShift.Add(0f);
                    index = sMoved.Count - 1;
                }
                Vector2 original = sOriginal[index];

                // Right-hand X? Compared on screen, where it was before BetterCAS moved it:
                // the holder's own coordinates say nothing about where the X is in the panel.
                float doneCenter = done.WindowToScreen(new Vector2(0f, 0f)).x + done.Area.Width * 0.5f
                    - (mover.Position.x - original.x);
                float panelCenter = panel.WindowToScreen(new Vector2(0f, 0f)).x + baseWidth * 0.5f;
                if (doneCenter <= panelCenter)
                {
                    return;
                }
                Vector2 wanted = new Vector2(original.x + extra, original.y);
                if (Math.Abs(mover.Position.x - wanted.x) > 0.5f || Math.Abs(mover.Position.y - wanted.y) > 0.5f)
                {
                    mover.Position = wanted;
                }
                sShift[index] = extra;

                if (!done.Visible || arrow == null || arrow.Parent == null || toolsRow == null)
                {
                    return;
                }
                // The arrow is centered on the X's height, as long as it stays above the
                // tools row (the X is bigger and sits lower in EA's notch).
                Vector2 doneTopLeft = done.WindowToScreen(new Vector2(0f, 0f));
                float rowTop = toolsRow.WindowToScreen(new Vector2(0f, 0f)).y;
                float centeredTop = doneTopLeft.y + (done.Area.Height - arrow.Area.Height) * 0.5f;
                float lowestTop = rowTop - arrow.Area.Height - BCScale.S(RowGapDesign);
                float left = doneTopLeft.x - arrow.Area.Width - BCScale.S(SideGapDesign);
                if (alignWith != null && !alignWith.Disposed && alignWith.Visible)
                {
                    float aligned = alignWith.WindowToScreen(new Vector2(0f, 0f)).x
                        + (alignWith.Area.Width - arrow.Area.Width) * 0.5f;
                    left = Math.Min(left, aligned);   // never under the X
                }
                Vector2 target = new Vector2(
                    (float)Math.Round(left),
                    (float)Math.Round(Math.Min(centeredTop, lowestTop)));
                arrow.Position = arrow.Parent.ScreenToWindow(target);
            }
            catch (Exception)
            {
            }
        }

        // The panel got its usual size back (another screen uses it): so does the X.
        internal static void Restore(WindowBase panel)
        {
            try
            {
                if (panel == null || panel.Disposed)
                {
                    return;
                }
                WindowBase done = panel.GetChildByID(DoneButtonId, true);
                if (done == null)
                {
                    return;
                }
                WindowBase mover = MoverOf(panel, done);
                int index = IndexOf(mover);
                if (index < 0 || sShift[index] == 0f)
                {
                    return;
                }
                if (Math.Abs(mover.Position.x - (sOriginal[index].x + sShift[index])) <= 0.5f)
                {
                    mover.Position = sOriginal[index];
                }
                sShift[index] = 0f;
            }
            catch (Exception)
            {
            }
        }

        private static WindowBase MoverOf(WindowBase panel, WindowBase done)
        {
            WindowBase holder = done.Parent;
            if (holder != null && !(holder == panel) && holder.Area.Width <= BCScale.S(HolderMaxDesign))
            {
                return holder;
            }
            return done;
        }

        // Windows are compared with ==: a plain window comes back as a NEW C# object each
        // time it is asked for, == compares the real window behind.
        private static int IndexOf(WindowBase window)
        {
            for (int i = 0; i < sMoved.Count; i++)
            {
                if (sMoved[i] == window)
                {
                    return i;
                }
            }
            return -1;
        }

        private static void Prune()
        {
            for (int i = sMoved.Count - 1; i >= 0; i--)
            {
                bool gone = true;
                try
                {
                    gone = sMoved[i] == null || sMoved[i].Disposed;
                }
                catch (Exception)
                {
                }
                if (gone)
                {
                    sMoved.RemoveAt(i);
                    sOriginal.RemoveAt(i);
                    sShift.RemoveAt(i);
                }
            }
        }

        // Create-a-Sim has closed (BetterCASMemory.Release): the panels of its screens are
        // gone with their X. Those windows are not marked as disposed (Prune never let them
        // go): the lists are emptied, the next Create-a-Sim starts from its own windows.
        internal static void Forget()
        {
            sMoved.Clear();
            sOriginal.Clear();
            sShift.Clear();
        }
    }

    // The title of a Create-a-Sim panel (it stays centered when the panel gets wider).
    internal static class BetterCASPanelTitle
    {
        // The highest text placed in the panel itself. Found by its place on screen, not by
        // its rank among the panel's windows: the windows BetterCAS adds to the game's
        // layout change the ranks, and the title of a wide Eyebrows panel stayed behind
        // (seen in game). The titles have no ID of their own in the game's layouts.
        internal static Text Find(WindowBase panel)
        {
            Text title = null;
            float titleTop = 0f;
            for (uint i = 0U; panel != null && i < 64U; i++)
            {
                WindowBase child = panel.GetChildByIndex(i);
                if (child == null)
                {
                    break;
                }
                Text text = child as Text;
                if (text == null || text.ID == BetterCASOwnIcons.LabelTextId)   // the caption of a button of ours
                {
                    continue;
                }
                float top = text.WindowToScreen(new Vector2(0f, 0f)).y;
                if (title == null || top < titleTop)
                {
                    title = text;
                    titleTop = top;
                }
            }
            return title;
        }
    }
}
