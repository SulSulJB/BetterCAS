// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * "BetterCAS > Edit family" on a Sim: the Sims of that Sim's household, in a sub-menu.
     *   - "Whole family": Create-a-Sim opens on the first Sim of the household; each time
     *     it closes, the game asks whether to go on with the next one (Yes / Stop).
     *   - one row per Sim: Create-a-Sim opens on that Sim.
     *
     * Each Sim is opened exactly as "BetterCAS > Edit Sim" opens it (BetterCASEditSim.Open:
     * the game's LoadSim, a pregnant Sim handled, the days lived in the age kept), one Sim
     * at a time. Why not the game's family screen: the game only builds a household there
     * for a new game or a household of the library (CASLogic keeps one household, then
     * makes its Sims when Create-a-Sim closes); the Sims of a household already living in
     * the world are game objects, and the game has no step that edits them there. One Sim
     * at a time stays on the path the game itself uses for a Sim of the world.
     *
     * Only the household's humans that are in the world (CreatedSim) are listed: a Sim at
     * work or at school has no outfit on screen to open. Babies are listed (BetterCAS's
     * Baby age). The whole-family run is never saved: a world that quits drops it.
     *
     * Added to the Sims by BetterCASEditSimInstaller (BetterCASEditSim.cs).
     */
    public sealed class BetterCASEditFamily : ImmediateInteraction<Sim, Sim>
    {
        public static readonly InteractionDefinition Singleton = new Definition(null, true);

        protected override bool Run()
        {
            Definition definition = InteractionDefinition as Definition;
            Sim target = Target;
            if (definition == null || target == null || target.SimDescription == null)
            {
                return false;
            }
            if (definition.Whole)
            {
                return FamilyRun.Start(target);
            }
            SimDescription member = definition.Member;
            Sim sim = member != null ? member.CreatedSim : null;
            if (sim == null || !BetterCASEditSim.Offered(sim))
            {
                SimpleMessageDialog.Show("BetterCAS",
                    BetterCASText.Get("BetterCAS/EditSim:CannotEdit", "This Sim cannot be edited right now."));
                return false;
            }
            FamilyRun.Stop();
            return BetterCASEditSim.Open(sim);
        }

        // The household's Sims that can be opened, in the household's order.
        internal static List<Sim> Members(Sim target)
        {
            List<Sim> list = new List<Sim>();
            try
            {
                Household household = target != null ? target.Household : null;
                if (household == null)
                {
                    return list;
                }
                foreach (SimDescription desc in household.SimDescriptions)
                {
                    Sim sim = desc != null ? desc.CreatedSim : null;
                    if (sim != null && sim.IsHuman && BetterCASEditSim.Offered(sim))
                    {
                        list.Add(sim);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditFamily.Members", bcError);
            }
            return list;
        }

        [DoesntRequireTuning]
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, BetterCASEditFamily>, IOverridesAgeTests
        {
            // EA's common tests refuse an interaction whose actor is a baby (and a toddler on another
            // floor...) unless the definition says which of those "special case age tests" it wants:
            // InteractionDefinitionUtilities.CommonTests, refusal 37 "actor is a baby". BetterCAS's
            // menu opens Create-a-Sim at once and moves nobody, so none of them is asked: the menu
            // shows also when the active Sim is a baby clicking itself (2026-12-15, the player's test).
            public SpecialCaseAgeTests GetSpecialCaseAgeTests()
            {
                return SpecialCaseAgeTests.None;
            }

            internal readonly SimDescription Member;
            internal readonly bool Whole;

            public Definition()
                : this(null, true)
            {
            }

            internal Definition(SimDescription member, bool whole)
            {
                Member = member;
                Whole = whole;
            }

            public override string[] GetPath(bool isFemale)
            {
                return new string[] { "BetterCAS", BetterCASText.Get("BetterCAS/EditFamily:Name", "Edit family") };
            }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair interaction)
            {
                if (Member != null)
                {
                    return Member.FullName;
                }
                return BetterCASText.Get("BetterCAS/EditFamily:Whole", "Whole family");
            }

            // The menu row "Edit family" is a sub-menu: "Whole family", then one row per Sim.
            protected override void AddInteractions(InteractionObjectPair iop, Sim actor, Sim target, List<InteractionObjectPair> results)
            {
                try
                {
                    List<Sim> members = Members(target);
                    if (members.Count == 0)
                    {
                        return;
                    }
                    if (members.Count > 1)
                    {
                        results.Add(new InteractionObjectPair(new Definition(null, true), target));
                    }
                    foreach (Sim sim in members)
                    {
                        results.Add(new InteractionObjectPair(new Definition(sim.SimDescription, false), target));
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASEditFamily.AddInteractions", bcError);
                }
            }

            protected override bool Test(Sim actor, Sim target, bool autonomous, ref GreyedOutTooltipCallback callback)
            {
                // Kept light: the game runs this for menus.
                if (autonomous || target == null || target.SimDescription == null || target.Household == null)
                {
                    return false;
                }
                if (Member != null)
                {
                    return Member.CreatedSim != null;
                }
                return true;
            }
        }
    }

    /*
     * "Whole family": the Sims still to open. A one-shot task of the simulator waits for
     * Create-a-Sim to open and close, then asks whether to open the next Sim and opens it.
     */
    internal static class FamilyRun
    {
        // Frames without Create-a-Sim ever starting before the run is given up.
        private const int GiveUpFrames = 18000;
        // Frames in the world before the question.
        private const int FramesBack = 30;

        private static readonly List<SimDescription> sQueue = new List<SimDescription>();
        // The Create-a-Sim followed: another number ends the task that follows the one before.
        private static int sRun;

        static FamilyRun()
        {
            World.OnWorldQuitEventHandler += OnWorldQuit;
        }

        internal static bool Start(Sim target)
        {
            Stop();
            List<Sim> members = BetterCASEditFamily.Members(target);
            if (members.Count == 0)
            {
                SimpleMessageDialog.Show("BetterCAS",
                    BetterCASText.Get("BetterCAS/EditSim:CannotEdit", "This Sim cannot be edited right now."));
                return false;
            }
            // The clicked Sim first, then the others in the household's order.
            Sim first = members.Contains(target) ? target : members[0];
            foreach (Sim sim in members)
            {
                if (!ReferenceEquals(sim, first))
                {
                    sQueue.Add(sim.SimDescription);
                }
            }
            if (!BetterCASEditSim.Open(first))
            {
                Stop();
                return false;
            }
            Watch();
            return true;
        }

        internal static void Stop()
        {
            sQueue.Clear();
            sRun++;
        }

        // Follows the Create-a-Sim that was just asked for, frame by frame. Not with a game
        // alarm: those only ring while the game's clock runs, and it stands still in
        // Create-a-Sim (and after it, when the player plays in pause). The first version
        // counted Sim minutes: it never saw Create-a-Sim, and the question never came.
        private static void Watch()
        {
            sRun++;
            if (sQueue.Count > 0)
            {
                Simulator.AddObject(new OneShotFunctionWithParams(Follow, sRun));
            }
        }

        private static void Follow(object param)
        {
            try
            {
                int run = (int)param;
                for (int frame = 0; !GameStates.IsCasState; frame++)
                {
                    if (frame > GiveUpFrames)
                    {
                        Stop();   // Create-a-Sim never started
                        return;
                    }
                    Simulator.Sleep(0U);
                    if (run != sRun)
                    {
                        return;   // stopped, or another Create-a-Sim is followed
                    }
                }
                // Create-a-Sim closed and the world back, then a moment for the game's own restoring.
                for (int back = 0; back < FramesBack;)
                {
                    back = GameStates.IsLiveState ? back + 1 : 0;
                    Simulator.Sleep(0U);
                    if (run != sRun)
                    {
                        return;
                    }
                }
                AskNext();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditFamily.Follow", bcError);
                Stop();
            }
        }

        private static void AskNext()
        {
            try
            {
                while (sQueue.Count > 0)
                {
                    SimDescription desc = sQueue[0];
                    sQueue.RemoveAt(0);
                    Sim sim = desc != null ? desc.CreatedSim : null;
                    if (sim == null || !BetterCASEditSim.Offered(sim))
                    {
                        continue;   // gone from the world meanwhile, or nothing to open
                    }
                    string question = BetterCASText.Format("BetterCAS/EditFamily:Next", "Edit [0] now?", desc.FullName);
                    if (!TwoButtonDialog.Show(question,
                        BetterCASText.Get("BetterCAS/EditFamily:Yes", "Yes"),
                        BetterCASText.Get("BetterCAS/EditFamily:Stop", "Stop")))
                    {
                        Stop();
                        return;
                    }
                    if (!BetterCASEditSim.Open(sim))
                    {
                        continue;   // the player was told why: the next one
                    }
                    Watch();
                    return;
                }
                Stop();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditFamily.AskNext", bcError);
                Stop();
            }
        }

        private static void OnWorldQuit(object sender, EventArgs args)
        {
            Stop();
        }
    }
}
