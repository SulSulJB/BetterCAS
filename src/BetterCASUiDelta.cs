// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Compatibility with interface themes: BetterCAS's changes to the game's screens.
     *
     * BetterCAS no longer ships copies of EA's Create-a-Sim screens: the game loads its own
     * layout, or the installed UI theme's, with all its colours. What BetterCAS's copies
     * changed is applied here instead, to the windows the game made, before the screen's
     * own code runs: the operations of BetterCASUiDeltaData.
     *
     * When: as soon as the screen's window and all its windows are made, before its PreInit
     * and Init. The hook is UIManager.IsCustomControl, which the game calls on a window
     * when it is about to be made (no windows inside yet: nothing done), then when it is
     * loaded (UIManager.OnCustomControlLoad, just before PreInit) and before Init
     * (OnCustomAttach): UI.dll 1.67. It answers exactly what EA's does.
     * (Test 2, first build: replacing WindowBase.PreInit instead broke the windows of the
     * game that have their own PreInit, the main menu's lists among them.)
     * Only the screens of BetterCASUiDeltaData are touched, once per window.
     *
     * A window the installed layout does not have (a theme that changed the screen): that
     * operation is skipped and written in the probe file; nothing else stops.
     * Applying twice changes nothing (sizes and properties are set, not added; a window
     * BetterCAS adds is not added again when its ID is already there).
     */
    [TypePatch(typeof(UIManager))]
    public class UIManagerPatch_UiDelta
    {
        private delegate uint ControlIdOf(WindowBase window);

        private static ControlIdOf sControlId;

        // Replaces UIManager.IsCustomControl (public static): EA's answer, then BetterCAS.
        public static bool IsCustomControl(WindowBase win)
        {
            if (win == null)
            {
                return false;
            }
            if (sControlId == null)
            {
                MethodInfo method = typeof(UIManager).GetMethod("GetCustomControlID",
                    BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null, new Type[] { typeof(WindowBase) }, null);
                sControlId = (ControlIdOf)Delegate.CreateDelegate(typeof(ControlIdOf), method);
            }
            bool custom = sControlId(win) != 0U;
            if (custom)
            {
                BetterCASUiDelta.Seen(win);
            }
            return custom;
        }
    }

    internal static class BetterCASUiDelta
    {
        // While BetterCAS loads a layout itself (a copy to take native windows from, or a
        // window of its own): its screens are not changed.
        private static int sBusy;

        private static readonly FieldInfo WinHandleField =
            typeof(WindowBase).GetField("mWinHandle", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly List<string> sReported = new List<string>();

        // The windows already done (by handle; a handle the game gives again to a new
        // window is a new object, done again).
        private static readonly Dictionary<uint, WindowBase> sDone = new Dictionary<uint, WindowBase>();

        internal static void Seen(WindowBase window)
        {
            if (sBusy > 0)
            {
                return;
            }
            string[] ops;
            string screen = window.GetType().Name;
            if (!BetterCASUiDeltaData.Screens.TryGetValue(screen, out ops))
            {
                if (screen != DresserScreen || (object)NakedButtonField == null)
                {
                    return;
                }
                ops = new string[0];   // the dresser's column, only looked at with XCAS
            }
            try
            {
                if (window.InitCalled || window.GetChildByIndex(0U) == null)
                {
                    return;   // too late (never seen), or too early: its windows are not made yet
                }
                uint handle = Handle(window);
                WindowBase done;
                if (sDone.TryGetValue(handle, out done) && ReferenceEquals(done, window))
                {
                    return;
                }
                sDone[handle] = window;
                ops = ForLayout(screen, window, ops);
                if (ops.Length == 0)
                {
                    return;
                }
                Enter();   // nothing of ours calls back in here while the screen is changed
                try
                {
                    new Run(screen, window, ops).Apply();
                }
                finally
                {
                    Leave();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASUiDelta " + screen, bcError);
            }
        }

        // A mod that adds buttons to a screen moves the game's own windows to make room, and
        // the places written in BetterCASUiDeltaData are those of the game's own layout.
        // Known case: the tattoo panel with more places to tattoo (NRaas MasterController
        // Expanded Tattoo and CmarNYC's XCAS: face, body, legs, hands... read in their
        // CASTattoo layouts, which have the same windows). Its rows
        // of buttons are longer and its content filter is higher; put at BetterCAS's places,
        // the filter covered one button of each long row. With such a layout, the windows it
        // moved keep the places it gave them, only shifted as BetterCAS shifts the game's own
        // (the panel is wider), and its rows of buttons are left alone.
        // Told by a window the game's own layout does not have: without it, nothing changes.
        private const uint MoreTattoosWindow = 0x092FA063U;   // its row of leg buttons

        // path in BetterCASUiDeltaData -> shift, or "" (left where the installed layout has it)
        private static readonly string[][] MoreTattoosPlaces = new string[][]
        {
            new string[] { "92fa020#0", "126,0" },        // layers, scale and opacity
            new string[] { "0#1", "48,0" },               // the buttons of the places
            new string[] { "0#1/92fa062#0", "" },         // back
            new string[] { "0#1/92fa060#0", "" },         // arm
            new string[] { "0#1/92fa061#0", "" },         // chest
            new string[] { "1000#0/92fa070#0", "48,0" },  // content filter
        };

        // CmarNYC's XCAS replaces the game's UI.dll and adds a Naked button under the outfit
        // buttons of Clothing. Its CASClothing.Init uses that button without asking whether
        // the layout has it: when another package replaces the CASClothing layout (Better CAS
        // up to 2.1, a UI theme), the game stops there and Clothing never opens. The button is
        // then added before Init: a copy of the layout's own Swimwear button (so the theme's),
        // one step under Career, with XCAS's own picture and name.
        // Only with XCAS: the game's own CASClothing has no field of that name.
        private const uint CareerButton = 0x05DBC509U;
        private const uint OuterwearButton = 0x05DBC507U;
        private const uint NakedButton = 0x05DBC50AU;

        private static readonly FieldInfo NakedButtonField =
            typeof(CASClothing).GetField("mNakedButton", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static string[] WithNakedButton(WindowBase window, string[] ops)
        {
            if ((object)NakedButtonField == null || window.GetChildByID(NakedButton, true) != null)
            {
                return ops;   // no XCAS, or its own layout is the one on screen
            }
            float top = 359f;   // the game's own column: 47 under Career
            float left = 8f;
            float side = 50f;
            WindowBase career = window.GetChildByID(CareerButton, false);
            WindowBase outerwear = window.GetChildByID(OuterwearButton, false);
            if (career != null && outerwear != null && career.Area.TopLeft.y > outerwear.Area.TopLeft.y)
            {
                float scale = BCScale.Factor;
                Rect place = career.Area;
                left = place.TopLeft.x / scale;
                side = place.Width / scale;
                top = (2f * place.TopLeft.y - outerwear.Area.TopLeft.y) / scale;
            }
            List<string> more = new List<string>(ops);
            more.Add("C||5dbc505#0|0x5dbc50a|");
            more.Add(string.Format(CultureInfo.InvariantCulture, "A|@5dbc50a|{0},{1},{2},{3}", left, top, left + side, top + side));
            more.Add("I|@5dbc50a|1|-1|2f7d0004:00000000:24eabe43b038387f");
            more.Add("P|@5dbc50a|0xeec1b00f|t|Ui/Tooltip/CAS/Clothing:Naked");
            return more.ToArray();
        }

        // The dresser's column of outfits (CASDresserSheet), with XCAS only. Two cases:
        //  - the layout on screen has no Naked button (a UI theme's): XCAS's Init uses it
        //    without asking, as in Clothing. The button and its text are added under
        //    Outerwear, copies of Outerwear's, with XCAS's own pictures and name;
        //  - XCAS's own layout with NRaas MasterController: XCAS puts its eight buttons closer
        //    together, and MasterController (CASBase.OnShowUI, read in its dll) always puts
        //    Outerwear back at the place of the game's layout: on top of Naked. The column
        //    then gets the game's own places, with Naked one step under Outerwear.
        // XCAS's own layout without MasterController is left as it is.
        private const string DresserScreen = "CASDresserSheet";
        private const uint DresserCareer = 0x777005U;
        private const uint DresserOuterwear = 0x777006U;
        private const uint DresserNaked = 0x777007U;
        private const uint DresserTexts = 0x777020U;     // the window of the names
        private const uint DresserTextOffset = 0x10U;    // a button's name: its ID + this

        // The places of the game's own layout, Naked added (the names are inside DresserTexts).
        private static readonly string[] DresserPlaces = new string[]
        {
            "A|777020#0|68,0,196,455",
            "A|777000#0|2,23,58,79", "A|777020#0/777010#0|-1,19,105,83",
            "A|777001#0|2,76,58,132", "A|777020#0/777011#0|-1,72,107,136",
            "A|777002#0|2,129,58,185", "A|777020#0/777012#0|-1,125,110,189",
            "A|777003#0|2,182,58,238", "A|777020#0/777013#0|-1,178,108,242",
            "A|777004#0|2,235,58,291", "A|777020#0/777014#0|-1,234,103,292",
            "A|777005#0|2,288,56,342", "A|777020#0/777015#0|0,298,109,333",
            "A|777006#0|2,341,58,397", "A|777020#0/777016#0|0,352,109,387",
            "A|777007#0|2,394,58,450", "A|777020#0/777017#0|0,405,109,440",
        };

        private static string[] ForDresser(WindowBase window, string[] ops)
        {
            bool button = window.GetChildByID(DresserNaked, true) != null;
            bool name = window.GetChildByID(DresserNaked + DresserTextOffset, true) != null;
            if (button && name)
            {
                return BetterCASMasterController.Present ? DresserPlaces : ops;
            }
            WindowBase texts = window.GetChildByID(DresserTexts, false);
            List<string> more = new List<string>(ops);
            if (!button)
            {
                more.Add("C||777006#0|0x777007|");
                more.Add(OneStepUnder(window, DresserCareer, DresserOuterwear, "@777007", 53f));
                for (int state = 0; state < 8; state++)
                {
                    more.Add("I|@777007|0|" + state + "|2f7d0004:00000000:" + (state < 3 ? "17878f9aa68a9dc8" : "78be16bd039b990d"));
                }
                more.Add("P|@777007|0xeec1b00f|t|Ui/Tooltip/CAS/Clothing:Naked");
            }
            if (!name && texts != null)
            {
                float scale = BCScale.Factor;
                Rect area = texts.Area;
                more.Add(string.Format(CultureInfo.InvariantCulture, "A|777020#0|{0},{1},{2},{3}", area.TopLeft.x / scale,
                    area.TopLeft.y / scale, area.BottomRight.x / scale, area.BottomRight.y / scale + 54f));
                more.Add("C|777020#0|777020#0/777016#0|0x777017|");
                more.Add(OneStepUnder(texts, DresserCareer + DresserTextOffset, DresserOuterwear + DresserTextOffset, "@777017", 54f));
                more.Add("P|@777017|0xeec1b00a|t|Ui/Tooltip/CAS/Clothing:Naked");
            }
            return more.ToArray();
        }

        // The place under 'last', as far from it as it is from 'before' ('step' when the
        // layout does not have them one above the other).
        private static string OneStepUnder(WindowBase parent, uint before, uint last, string path, float step)
        {
            float scale = BCScale.Factor;
            WindowBase above = parent.GetChildByID(before, false);
            WindowBase model = parent.GetChildByID(last, false);
            if (model == null)
            {
                return "A|" + path + "|2,394,58,450";
            }
            Rect area = model.Area;
            if (above != null && area.TopLeft.y > above.Area.TopLeft.y)
            {
                step = (area.TopLeft.y - above.Area.TopLeft.y) / scale;
            }
            return string.Format(CultureInfo.InvariantCulture, "A|{0}|{1},{2},{3},{4}", path, area.TopLeft.x / scale,
                area.TopLeft.y / scale + step, area.BottomRight.x / scale, area.BottomRight.y / scale + step);
        }

        // The operations for the layout on screen. Whatever goes wrong here, the usual ones.
        private static string[] ForLayout(string screen, WindowBase window, string[] ops)
        {
            try
            {
                switch (screen)
                {
                    case "CASClothing": return WithNakedButton(window, ops);
                    case DresserScreen: return ForDresser(window, ops);
                    default: return ForTattoos(screen, window, ops);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASUiDelta.ForLayout " + screen, bcError);
                return ops;
            }
        }

        private static string[] ForTattoos(string screen, WindowBase window, string[] ops)
        {
            if (screen != "CASTattoo" || window.GetChildByID(MoreTattoosWindow, true) == null)
            {
                return ops;
            }
            List<string> kept = new List<string>();
            foreach (string op in ops)
            {
                string line = op;
                foreach (string[] place in MoreTattoosPlaces)
                {
                    if (op.StartsWith("A|" + place[0] + "|"))
                    {
                        line = place[1].Length > 0 ? "M|" + place[0] + "|" + place[1] : null;
                    }
                }
                if (line != null)
                {
                    kept.Add(line);
                }
            }
            return kept.ToArray();
        }

        // Create-a-Sim closed: the next one reports again.
        internal static void EndSession()
        {
            sReported.Clear();
            sDone.Clear();
        }

        // A button of a screen BetterCAS no longer replaces, drawn by the game with the
        // installed interface's colours: the game's own (not a BetterCAS ID), or a copy of a
        // native one. Only BetterCAS's own windows (BetterCAS_UiAdd layouts) keep the old
        // colour covers (BetterCASGameIcons).
        internal static bool DrawnByTheGame(uint id, string screen)
        {
            if (screen == null || !(screen == "CASPhysical" || BetterCASUiDeltaData.Screens.ContainsKey(screen)))
            {
                return false;
            }
            if ((id >> 16) != 0x0BCAU)
            {
                return !BetterCASTwinStyle.IsFrozenCopy(id, screen);
            }
            if (sCopyIds == null)
            {
                sCopyIds = new List<uint>();
                foreach (string[] ops in BetterCASUiDeltaData.Screens.Values)
                {
                    foreach (string op in ops)
                    {
                        if (op.StartsWith("C|"))
                        {
                            sCopyIds.Add(Run.Hex(op.Split('|')[3]));
                        }
                    }
                }
            }
            return sCopyIds.Contains(id);
        }

        private static List<uint> sCopyIds;

        internal static void Enter()
        {
            sBusy++;
        }

        internal static void Leave()
        {
            if (sBusy > 0)
            {
                sBusy--;
            }
        }

        internal static uint Handle(WindowBase window)
        {
            object value = window != null && WinHandleField != null ? WinHandleField.GetValue(window) : null;
            return value is uint ? (uint)value : 0U;
        }

        // ---------------------------------------------------------------- one screen

        private sealed class Run
        {
            private readonly string mScreen;
            private readonly WindowBase mRoot;
            private readonly string[] mOps;
            private readonly Dictionary<string, WindowBase> mFound = new Dictionary<string, WindowBase>();
            private readonly Dictionary<string, Rect> mPlaces = new Dictionary<string, Rect>();
            private readonly Dictionary<uint, WindowBase> mCopies = new Dictionary<uint, WindowBase>();
            private readonly IUIManager mManager = BetterCASStyle.Manager;
            private readonly List<Donor> mDonors = new List<Donor>();
            private int mDone, mMissing, mFailed;
            private readonly List<string> mNotes = new List<string>();

            internal Run(string screen, WindowBase root, string[] ops)
            {
                mScreen = screen;
                mRoot = root;
                mOps = ops;
            }

            internal void Apply()
            {
                // Every EA window is found before anything changes (IDs change, windows go).
                foreach (string op in mOps)
                {
                    string[] f = op.Split('|');
                    if (f[0] == "+" || f[0] == "C")
                    {
                        Find(f[1]);
                        if (f.Length > 4 && f[4].Length > 0)
                        {
                            foreach (string token in f[4].Split(';'))
                            {
                                if (!token.StartsWith("+"))
                                {
                                    Find(Join(f[1], token));
                                }
                            }
                        }
                    }
                    else if (!f[1].StartsWith("@"))
                    {
                        Find(f[1]);
                        WindowBase moved = f[0] == "M" ? mFound[f[1]] : null;
                        if (moved != null)
                        {
                            mPlaces[f[1]] = moved.Area;   // before its panel changes size
                        }
                    }
                }
                try
                {
                    foreach (string op in mOps)
                    {
                        try
                        {
                            One(op.Split('|'));
                        }
                        catch (Exception error)
                        {
                            mFailed++;
                            Note(op + ": " + error.GetType().Name + " " + error.Message);
                        }
                    }
                }
                finally
                {
                    foreach (Donor donor in mDonors)
                    {
                        Enter();
                        try
                        {
                            donor.Layout.Shutdown();
                        }
                        catch (Exception)
                        {
                        }
                        finally
                        {
                            Leave();
                        }
                    }
                }
                Report();
            }

            private void One(string[] f)
            {
                switch (f[0])
                {
                    case "A":
                        {
                            WindowBase window = Target(f[1]);
                            if (window == null) return;
                            float[] v = Floats(f[2]);
                            // An ordinary place for a window hung from the bottom of its panel:
                            // given from that bottom (its anchor cannot be taken away).
                            BetterCASBorrow.PutNative(window, BCScale.R(v[0], v[1], v[2], v[3]));
                            mDone++;
                            return;
                        }
                    case "M":
                        {
                            // Shifted from the place the installed layout gives it.
                            WindowBase window = Target(f[1]);
                            if (window == null) return;
                            float[] v = Floats(f[2]);
                            Vector2 by = BCScale.V(v[0], v[1]);
                            Rect place = mPlaces[f[1]];
                            window.Area = new Rect(place.TopLeft.x + by.x, place.TopLeft.y + by.y,
                                place.BottomRight.x + by.x, place.BottomRight.y + by.y);
                            mDone++;
                            return;
                        }
                    case "P":
                        {
                            WindowBase window = Target(f[1]);
                            if (window == null) return;
                            Set(Handle(window), Hex(f[2]), f[3], f[4], true);
                            mDone++;
                            return;
                        }
                    case "Q":
                        {
                            WindowBase window = Target(f[1]);
                            if (window == null) return;
                            uint handle = Handle(window);
                            uint propId = Hex(f[2]);
                            uint now = mManager.GetUInt32Property(handle, propId);
                            if (f[3].Length > 0 && now != Value(f[3]))
                            {
                                return;   // the theme's own colour stays
                            }
                            mManager.SetUInt32Property(handle, propId, Value(f[4]));
                            mDone++;
                            return;
                        }
                    case "D":
                        {
                            WindowBase window = Target(f[1]);
                            DrawableBase drawing = window != null ? Drawing(window, int.Parse(f[2], CultureInfo.InvariantCulture)) : null;
                            if (drawing == null)
                            {
                                Missing(f[1] + " (drawing " + f[2] + ")");
                                return;
                            }
                            Set(BetterCASStyle.HandleOf(drawing), Hex(f[3]), f[4], f[5], false);
                            window.Invalidate();
                            mDone++;
                            return;
                        }
                    case "I":
                        {
                            WindowBase window = Target(f[1]);
                            DrawableBase drawing = window != null ? Drawing(window, int.Parse(f[2], CultureInfo.InvariantCulture)) : null;
                            int state = int.Parse(f[3], CultureInfo.InvariantCulture);
                            UIImage image = f[4].Length > 0 ? UIManager.LoadUIImage(Key(f[4])) : null;
                            IconDrawable icon = drawing as IconDrawable;
                            StdDrawable picture = drawing as StdDrawable;
                            if (state < 0 && icon != null)
                            {
                                icon.Image = image;
                            }
                            else if (state >= 0 && picture != null)
                            {
                                picture[(DrawableBase.ControlStates)state] = image;
                            }
                            else
                            {
                                Missing(f[1] + " (picture " + f[2] + "/" + f[3] + ")");
                                return;
                            }
                            window.Invalidate();
                            mDone++;
                            return;
                        }
                    case "N":
                        {
                            WindowBase window = Target(f[1]);
                            if (window == null) return;
                            window.ID = Hex(f[2]);
                            mDone++;
                            return;
                        }
                    case "R":
                        {
                            WindowBase window = Target(f[1]);
                            if (window == null) return;
                            WindowBase parent = window.Parent;
                            if (parent != null)
                            {
                                parent.DestroyChild(window);
                            }
                            mDone++;
                            return;
                        }
                    case "+":
                        {
                            WindowBase parent = Target(f[1]);
                            if (parent == null) return;
                            uint id = Hex(f[3]);
                            if (parent.GetChildByID(id, false) != null)
                            {
                                return;   // already there (BetterCAS's copy of the layout)
                            }
                            Enter();
                            try
                            {
                                UIManager.LoadLayoutAndAddToWindow(ResourceKey.CreateUILayoutKey(f[2], 0U), parent);
                            }
                            finally
                            {
                                Leave();
                            }
                            WindowBase added = parent.GetChildByID(id, false);
                            if (added == null)
                            {
                                Missing("layout " + f[2]);
                                return;
                            }
                            Order(added, parent, f[1], f[4]);
                            mDone++;
                            return;
                        }
                    case "C":
                        {
                            WindowBase parent = Target(f[1]);
                            if (parent == null) return;
                            uint id = Hex(f[3]);
                            WindowBase existing = parent.GetChildByID(id, false);
                            if (existing != null)
                            {
                                mCopies[id] = existing;
                                return;
                            }
                            WindowBase copy = Copy(f[2]);
                            if (copy == null)
                            {
                                Missing("native model " + f[2]);
                                return;
                            }
                            parent.AddChild(copy);
                            copy.ID = id;
                            mCopies[id] = copy;
                            Order(copy, parent, f[1], f[4]);
                            mDone++;
                            return;
                        }
                }
            }

            // ------------------------------------------------------------ windows

            private WindowBase Target(string path)
            {
                WindowBase window;
                if (path.StartsWith("@"))
                {
                    int slash = path.IndexOf('/');
                    uint id = Hex(slash < 0 ? path.Substring(1) : path.Substring(1, slash - 1));
                    mCopies.TryGetValue(id, out window);
                    if (window != null && slash >= 0)
                    {
                        window = Walk(window, path.Substring(slash + 1));
                    }
                }
                else
                {
                    mFound.TryGetValue(path, out window);
                }
                if (window == null)
                {
                    Missing(path);
                }
                return window;
            }

            private void Find(string path)
            {
                if (!mFound.ContainsKey(path))
                {
                    mFound[path] = path.Length == 0 ? mRoot : Walk(mRoot, path);
                }
            }

            private static string Join(string parent, string token)
            {
                return parent.Length == 0 ? token : parent + "/" + token;
            }

            // "id#n/id#n": the n-th child with that ControlID, step by step.
            internal static WindowBase Walk(WindowBase from, string path)
            {
                WindowBase window = from;
                foreach (string token in path.Split('/'))
                {
                    if (window == null || token.Length == 0)
                    {
                        continue;
                    }
                    int hash = token.IndexOf('#');
                    uint id = Hex(token.Substring(0, hash));
                    int nth = int.Parse(token.Substring(hash + 1), CultureInfo.InvariantCulture);
                    WindowBase found = null;
                    for (uint i = 0; i < 1024U; i++)
                    {
                        WindowBase child = window.GetChildByIndex(i);
                        if (child == null)
                        {
                            break;
                        }
                        if (child.ID == id && nth-- == 0)
                        {
                            found = child;
                            break;
                        }
                    }
                    window = found;
                }
                return window;
            }

            private static DrawableBase Drawing(WindowBase window, int index)
            {
                DrawableBase drawing = null;
                Button button = window as Button;
                if (button != null)
                {
                    drawing = button.Drawable;
                }
                else
                {
                    Window plain = window as Window;
                    if (plain != null)
                    {
                        drawing = plain.Drawable;
                    }
                }
                if (index < 0 || drawing == null)
                {
                    return drawing;
                }
                MultiDrawable parts = drawing as MultiDrawable;
                return parts != null ? parts[(uint)index] : null;
            }

            // The model window, taken out of a fresh copy of the screen's layout (the one the
            // game resolves: the theme's when a UI mod replaces it). The copies are shut at
            // the end (the windows taken out live on: phase 2, P2).
            // Every model of the screen is found in a copy before any is taken out: a path
            // like 0#0 (the first window without an ID) would else name its brother once the
            // first one is gone (test 2b: the Gender divider became the First name field).
            // A model used twice comes from a second copy, and so on.
            private WindowBase Copy(string modelPath)
            {
                foreach (Donor donor in mDonors)
                {
                    WindowBase found = donor.Take(modelPath);
                    if (found != null)
                    {
                        return found;
                    }
                }
                if (mDonors.Count >= MaxDonors)
                {
                    return null;
                }
                Layout layout;
                Enter();
                try
                {
                    layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(mScreen, 0U));
                }
                finally
                {
                    Leave();
                }
                if (layout == null)
                {
                    return null;
                }
                Donor fresh = new Donor(layout, mOps);
                mDonors.Add(fresh);
                return fresh.Take(modelPath);
            }

            private const int MaxDonors = 4;

            private sealed class Donor
            {
                internal readonly Layout Layout;
                private readonly WindowBase mRoot;
                private readonly Dictionary<string, WindowBase> mModels = new Dictionary<string, WindowBase>();

                internal Donor(Layout layout, string[] ops)
                {
                    Layout = layout;
                    mRoot = layout.GetWindowByExportID(1);
                    if (mRoot == null)
                    {
                        return;
                    }
                    foreach (string op in ops)
                    {
                        if (op.StartsWith("C|"))
                        {
                            string path = op.Split('|')[2];
                            if (!mModels.ContainsKey(path))
                            {
                                mModels[path] = Walk(mRoot, path);
                            }
                        }
                    }
                }

                // The model, once: null when this copy has none left (taken already, or
                // taken out with a window around it).
                internal WindowBase Take(string path)
                {
                    WindowBase model;
                    if (!mModels.TryGetValue(path, out model) || model == null)
                    {
                        return null;
                    }
                    mModels[path] = null;
                    if (!Inside(model))
                    {
                        return null;
                    }
                    WindowBase parent = model.Parent;
                    if (parent != null)
                    {
                        parent.RemoveChild(model);
                    }
                    return model;
                }

                private bool Inside(WindowBase window)
                {
                    for (WindowBase step = window; step != null; step = step.Parent)
                    {
                        if (step == mRoot)
                        {
                            return true;
                        }
                    }
                    return false;
                }
            }

            // Its place among its brothers: after the ones BetterCAS's layout puts before it.
            private void Order(WindowBase window, WindowBase parent, string parentPath, string before)
            {
                if (string.IsNullOrEmpty(before))
                {
                    return;   // last: where AddChild put it
                }
                window.MoveToBack();
                string[] tokens = before.Split(';');
                for (int i = tokens.Length - 1; i >= 0; i--)
                {
                    WindowBase brother;
                    if (tokens[i].StartsWith("+"))
                    {
                        string token = tokens[i].Substring(1);
                        brother = parent.GetChildByID(Hex(token.Substring(0, token.IndexOf('#'))), false);
                    }
                    else
                    {
                        mFound.TryGetValue(Join(parentPath, tokens[i]), out brother);
                    }
                    if (brother != null && brother.Parent == parent)
                    {
                        brother.MoveToBack();
                    }
                }
            }

            // ------------------------------------------------------------ values

            private void Set(uint handle, uint propId, string type, string value, bool pixels)
            {
                switch (type)
                {
                    case "u":
                        mManager.SetUInt32Property(handle, propId, Value(value));
                        break;
                    case "f":
                        mManager.SetFloatProperty(handle, propId, float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture));
                        break;
                    case "r":
                        {
                            float[] v = Floats(value);
                            mManager.SetRectFloatProperty(handle, propId, pixels ? BCScale.R(v[0], v[1], v[2], v[3]) : new Rect(v[0], v[1], v[2], v[3]));
                            break;
                        }
                    case "v":
                        {
                            float[] v = Floats(value);
                            mManager.SetVector2FloatProperty(handle, propId, pixels ? BCScale.V(v[0], v[1]) : new Vector2(v[0], v[1]));
                            break;
                        }
                    case "t":
                        mManager.SetStringProperty(handle, propId, Responder.Instance.LocalizationModel.LocalizeString(value));
                        break;
                    case "s":
                        mManager.SetStringProperty(handle, propId, value);
                        break;
                }
            }

            private static float[] Floats(string text)
            {
                string[] parts = text.Split(',');
                float[] values = new float[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                {
                    values[i] = float.Parse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
                }
                return values;
            }

            internal static uint Hex(string text)
            {
                text = text.Trim();
                if (text.StartsWith("0x") || text.StartsWith("0X"))
                {
                    return Convert.ToUInt32(text.Substring(2), 16);
                }
                // ControlIDs in paths are hex without 0x; plain property values are decimal.
                return text.Length > 0 ? Convert.ToUInt32(text, 16) : 0U;
            }

            // A property value: 0x... hex, otherwise decimal.
            private static uint Value(string text)
            {
                text = text.Trim();
                if (text.StartsWith("0x") || text.StartsWith("0X"))
                {
                    return Convert.ToUInt32(text.Substring(2), 16);
                }
                return text.StartsWith("-") ? unchecked((uint)int.Parse(text, CultureInfo.InvariantCulture)) : Convert.ToUInt32(text, CultureInfo.InvariantCulture);
            }

            // "2f7d0004:00000000:d02e5ff47c512f4e" (type:group:instance)
            private static ResourceKey Key(string text)
            {
                string[] parts = text.Split(':');
                return new ResourceKey(Convert.ToUInt64(parts[2], 16), Convert.ToUInt32(parts[0], 16), Convert.ToUInt32(parts[1], 16));
            }

            // ------------------------------------------------------------ report

            private void Missing(string what)
            {
                mMissing++;
                Note("not found: " + what);
            }

            private void Note(string text)
            {
                if (mNotes.Count < 12)
                {
                    mNotes.Add(text);
                }
            }

            private void Report()
            {
                if (sReported.Contains(mScreen))
                {
                    return;
                }
                sReported.Add(mScreen);
                string text = "UI delta " + mScreen + ": " + mDone + " done, " + mMissing + " not found, " + mFailed + " failed";
                foreach (string note in mNotes)
                {
                    text += "\r\n  " + note;
                }
                BetterCASUiProbe.Line(text);
                if (mFailed > 0)
                {
                    BetterCASLog.Note("BetterCASUiDelta", text);
                }
            }
        }
    }
}
