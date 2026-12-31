// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Which Sim do the Pronouns, Attraction and Pregnancy choices of "Name, age and gender"
     * belong to?
     *
     * A Sim being made is itself: Create-a-Sim works on its own SimDescription, which has
     * an id and goes into the world.
     *
     * A Sim that already lives in the world ("BetterCAS > Edit Sim", EA's "Edit in
     * Create-a-Sim") is different: Create-a-Sim works on a COPY (CASLogic.SetSimDescription,
     * read in the game's 1.67 code). The copy has an id of its own, a new one: it is made by
     * SimDescription(SimDescriptionCore), which calls Init, which calls MakeUniqueId (the id
     * of the Sim of the world is taken, so a new one is drawn). When Create-a-Sim is
     * accepted the game copies the looks, the name, the traits... back to the Sim of the
     * world, but not EA's two attraction counters. The choices were stored under the
     * copy's id and the counters were set on the copy only: nothing reached the Sim in
     * game, and the next Create-a-Sim showed the defaults again.
     *
     * With this file the choices of such a Sim are read from, and written to, the Sim of
     * the world (CASLogic.mSimDescEditExisting). A choice is applied at the click (the
     * panel shows it, the Sim of the world has it); leaving Create-a-Sim with the X and
     * "discard" gives every Sim of that Create-a-Sim its choices from before
     * (BetterCASIdentityUndo below).
     */
    internal static class BetterCASIdentitySession
    {
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // EA: the Sim of the world that Create-a-Sim was opened on (null for a Sim being made).
        private static readonly FieldInfo ExistingSimField = typeof(CASLogic).GetField("mSimDescEditExisting", AnyInstance);

        // The Sim the choices belong to: the Sim of the world behind the copy on screen,
        // otherwise the Sim on screen itself. Null when there is none (never throws).
        internal static SimDescription SimFor(ICASModel model)
        {
            try
            {
                SimDescription shown = model != null ? model.CurrentSimDescription as SimDescription : null;
                if ((object)ExistingSimField != null)
                {
                    // The model is Create-a-Sim's logic itself (never CASLogic.GetSingleton:
                    // it makes one when Create-a-Sim is closed). Set only when Create-a-Sim
                    // was opened on a Sim of the world: the Sim on screen is its copy then.
                    CASLogic logic = model as CASLogic;
                    SimDescription existing = logic != null ? ExistingSimField.GetValue(logic) as SimDescription : null;
                    if (existing != null)
                    {
                        if (shown != null && !ReferenceEquals(shown, existing))
                        {
                            BetterCASIdentityUndo.NoteCopy(shown.SimDescriptionId);
                        }
                        return existing;
                    }
                }
                return shown;   // a Sim being made: itself
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASIdentitySession.SimFor", bcError);
                return null;
            }
        }

        // The id the choices are stored under (0: none).
        internal static ulong IdFor(ICASModel model)
        {
            return BetterCASIdentityIds.Resolve(SimFor(model));
        }
    }

    /*
     * The id a Sim's Pronouns, Attraction and Pregnancy choices are stored under.
     *
     * The game gives a Sim a new id when its id is already taken (SimDescription.MakeUniqueId:
     * a household placed again from the bin while it still lives in the town, a Sim downloaded
     * or unpacked...), and keeps the id from before (SimDescription.OldSimDescriptionId, saved
     * with the game). A Sim with no choice under its id takes the ones stored under its old id
     * (copied, not moved: the Sim of before may still live). Each id is looked at once per game
     * session. Choices never go from one saved game to another: they are saved with the game,
     * not with the Sim (only the attraction travels, in the game's own counters).
     */
    internal static class BetterCASIdentityIds
    {
        private static Dictionary<ulong, bool> sLookedAt = new Dictionary<ulong, bool>();

        static BetterCASIdentityIds()
        {
            World.OnWorldQuitEventHandler += OnWorldQuit;
        }

        private static void OnWorldQuit(object sender, EventArgs args)
        {
            sLookedAt = new Dictionary<ulong, bool>();
        }

        internal static ulong Resolve(SimDescription sim)
        {
            if (sim == null)
            {
                return 0UL;
            }
            ulong id = sim.SimDescriptionId;
            if (id == 0UL || sLookedAt.ContainsKey(id))
            {
                return id;
            }
            sLookedAt[id] = true;
            try
            {
                ulong old = sim.OldSimDescriptionId;
                if (old != 0UL && old != id)
                {
                    BetterCASPronouns.Adopt(id, old);
                    BetterCASAttraction.Adopt(id, old);
                    BetterCASFertility.Adopt(id, old);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASIdentityIds.Resolve", bcError);
            }
            return id;
        }
    }

    /*
     * Leaving Create-a-Sim without keeping the changes ("discard"): the Pronouns, Attraction and
     * Pregnancy choices made in it go back to what they were.
     *
     * Before the first choice for a Sim in a Create-a-Sim, what the Sim had is remembered: its
     * saved choices and the game's two attraction counters. When Create-a-Sim closes
     * (CASLogic.ClosingDown), the game's own flag says how: CASChangeReporter.CasCancelled is
     * cleared when every Create-a-Sim opens (CASLogic.Activate) and set by the X once the player
     * discards the changes (CASPuck.OnCloseClick -> RequestClearChangeReport), before the
     * screen closes. Cancelled: every remembered Sim gets its values from before. Kept: nothing
     * to do, the choices are already the Sim's. Either way, what was stored under the id of
     * Create-a-Sim's copy of a Sim of the world is let go (that copy is thrown away).
     */
    internal static class BetterCASIdentityUndo
    {
        private sealed class Before
        {
            internal SimDescription Sim;
            internal ulong Id;
            internal bool HasPronoun;
            internal byte Pronoun;
            internal bool HasAttraction;
            internal byte Attraction;
            internal bool HasCarry;
            internal byte Carry;
            internal bool HasSire;
            internal byte Sire;
            internal bool HasCounters;
            internal int Male;
            internal int Female;
        }

        private static readonly List<Before> sBefore = new List<Before>();
        private static readonly List<ulong> sCopies = new List<ulong>();
        private static CASLogic sLogic;

        static BetterCASIdentityUndo()
        {
            World.OnWorldQuitEventHandler += OnWorldQuit;
        }

        private static void OnWorldQuit(object sender, EventArgs args)
        {
            Unwatch();
            sBefore.Clear();
            sCopies.Clear();
        }

        // Before a choice of Pronouns, Attraction or Pregnancy for this Sim.
        internal static void Remember(SimDescription sim)
        {
            if (sim == null)
            {
                return;
            }
            try
            {
                if (!Watch())
                {
                    return;   // no Create-a-Sim to watch: nothing could be given back
                }
                foreach (Before one in sBefore)
                {
                    if (ReferenceEquals(one.Sim, sim))
                    {
                        return;   // the values from before the first choice are kept
                    }
                }
                Before before = new Before();
                before.Sim = sim;
                before.Id = BetterCASIdentityIds.Resolve(sim);
                before.HasPronoun = BetterCASPronouns.Peek(before.Id, out before.Pronoun);
                before.HasAttraction = BetterCASAttraction.Peek(before.Id, out before.Attraction);
                before.HasCarry = BetterCASFertility.PeekCarry(before.Id, out before.Carry);
                before.HasSire = BetterCASFertility.PeekSire(before.Id, out before.Sire);
                before.HasCounters = BetterCASIdentity.ReadCounters(sim, out before.Male, out before.Female);
                sBefore.Add(before);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASIdentityUndo.Remember", bcError);
            }
        }

        // The id of Create-a-Sim's copy of a Sim of the world: let go when Create-a-Sim closes.
        internal static void NoteCopy(ulong id)
        {
            if (id == 0UL || sCopies.Contains(id))
            {
                return;
            }
            if (Watch())
            {
                sCopies.Add(id);
            }
        }

        private static bool Watch()
        {
            CASLogic logic = Responder.Instance != null ? Responder.Instance.CASModel as CASLogic : null;
            if (logic == null)
            {
                return false;
            }
            if (ReferenceEquals(logic, sLogic))
            {
                return true;
            }
            // Another Create-a-Sim than the one remembered (its closing was not seen): what was
            // remembered then is kept as it is, as if it was accepted.
            Unwatch();
            sBefore.Clear();
            sCopies.Clear();
            sLogic = logic;
            logic.ClosingDown += OnClosingDown;
            return true;
        }

        private static void Unwatch()
        {
            try
            {
                if (sLogic != null)
                {
                    sLogic.ClosingDown -= OnClosingDown;
                }
            }
            catch (Exception)
            {
            }
            sLogic = null;
        }

        private static void OnClosingDown()
        {
            bool cancelled = false;
            try
            {
                CASChangeReporter reporter = CASChangeReporter.Instance;
                cancelled = reporter != null && reporter.CasCancelled;
                if (cancelled)
                {
                    foreach (Before one in sBefore)
                    {
                        BetterCASPronouns.Restore(one.Id, one.HasPronoun, one.Pronoun);
                        BetterCASAttraction.Restore(one.Id, one.HasAttraction, one.Attraction);
                        BetterCASFertility.RestoreCarry(one.Id, one.HasCarry, one.Carry);
                        BetterCASFertility.RestoreSire(one.Id, one.HasSire, one.Sire);
                        if (one.HasCounters)
                        {
                            BetterCASIdentity.WriteRawCounters(one.Sim, one.Male, one.Female);
                        }
                    }
                }
                foreach (ulong id in sCopies)
                {
                    BetterCASPronouns.Restore(id, false, 0);
                    BetterCASAttraction.Restore(id, false, 0);
                    BetterCASFertility.RestoreCarry(id, false, 0);
                    BetterCASFertility.RestoreSire(id, false, 0);
                }
                if (cancelled && sBefore.Count > 0)
                {
                    BetterCASLog.Info("BetterCASIdentityUndo", "Create-a-Sim discarded: choices of " + sBefore.Count + " Sim(s) given back");
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASIdentityUndo.OnClosingDown", bcError);
            }
            finally
            {
                Unwatch();
                sBefore.Clear();
                sCopies.Clear();
            }
        }
    }
}
