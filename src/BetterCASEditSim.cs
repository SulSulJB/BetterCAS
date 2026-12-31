// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * "BetterCAS > Edit Sim" interaction on every Sim: opens Create-a-Sim on that Sim.
     * "BetterCAS > Edit uniform" (BetterCASEditUniform.cs), "BetterCAS > Maternity
     * clothes" (BetterCASMaternity.cs), "BetterCAS > Edit family"
     * (BetterCASEditFamily.cs) and "BetterCAS > Sim identity" (BetterCASSimProfile.cs)
     * are added with it.
     *
     * MainClass calls EnsureInstalled() on every world load. The interaction is
     * added to every Sim already in the world, and to every Sim created later.
     */
    public static class BetterCASEditSimInstaller
    {
        // Lets the game load this class's tuning. Never read: the warning is expected.
#pragma warning disable 414
        [Tunable]
        private static bool kInstantiator = false;
#pragma warning restore 414

        private static EventListener sSpawnListener;

        static BetterCASEditSimInstaller()
        {
            World.OnWorldQuitEventHandler += OnWorldQuit;
        }

        public static void EnsureInstalled()
        {
            // A new world: never keep a listener from the previous one.
            RemoveSpawnListener();
            sSpawnListener = EventTracker.AddListener(EventTypeId.kSimInstantiated, new ProcessEventDelegate(OnSimInstantiated));
            BetterCASPregnancyGuard.WorldLoaded();

            foreach (Sim sim in Sims3.Gameplay.Queries.GetObjects<Sim>())
            {
                try
                {
                    AddTo(sim);
                    BetterCASOccultExtras.SimInWorld(sim);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASEditSim.EnsureInstalled", bcError);
                    // One Sim failing must not stop the others.
                }
            }
        }

        private static void OnWorldQuit(object sender, EventArgs args)
        {
            RemoveSpawnListener();
        }

        private static void RemoveSpawnListener()
        {
            if (sSpawnListener == null)
            {
                return;
            }
            try
            {
                EventTracker.RemoveListener(sSpawnListener);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditSim.RemoveSpawnListener", bcError);
                // The game may already have removed it.
            }
            sSpawnListener = null;
        }

        private static ListenerAction OnSimInstantiated(Event e)
        {
            try
            {
                if (e != null)
                {
                    Sim sim = e.TargetObject as Sim;
                    AddTo(sim);
                    BetterCASOccultExtras.SimInWorld(sim);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditSim.OnSimInstantiated", bcError);
            }
            return ListenerAction.Keep;
        }

        private static void AddTo(Sim sim)
        {
            if (sim == null || sim.SimDescription == null)
            {
                return;
            }
            bool hasEditSim = false;
            bool hasEditUniform = false;
            bool hasMaternity = false;
            bool hasFamily = false;
            bool hasProfile = false;
            foreach (InteractionObjectPair pair in sim.Interactions)
            {
                if (pair.InteractionDefinition is BetterCASEditSim.Definition)
                {
                    hasEditSim = true;
                }
                else if (pair.InteractionDefinition is BetterCASSimProfile.Definition)
                {
                    hasProfile = true;
                }
                else if (pair.InteractionDefinition is BetterCASEditUniform.Definition)
                {
                    hasEditUniform = true;
                }
                else if (pair.InteractionDefinition is BetterCASMaternity.Definition)
                {
                    hasMaternity = true;
                }
                else if (pair.InteractionDefinition is BetterCASEditFamily.Definition)
                {
                    hasFamily = true;
                }
            }
            if (!hasEditSim)
            {
                sim.AddInteraction(BetterCASEditSim.Singleton);
            }
            if (!hasEditUniform && sim.IsHuman)
            {
                sim.AddInteraction(BetterCASEditUniform.Singleton);
            }
            // Only offered while the Sim's pregnancy shows (see its Test).
            if (!hasMaternity && sim.IsHuman)
            {
                sim.AddInteraction(BetterCASMaternity.Singleton);
            }
            // The Sim's household, one Sim after the other (see that file).
            if (!hasFamily && sim.IsHuman)
            {
                sim.AddInteraction(BetterCASEditFamily.Singleton);
            }
            // "Sim identity": a read-only summary of the Sim (BetterCASSimProfile.cs).
            if (!hasProfile && sim.IsHuman)
            {
                sim.AddInteraction(BetterCASSimProfile.Singleton);
            }
        }
    }

    public sealed class BetterCASEditSim : ImmediateInteraction<Sim, Sim>
    {
        public static readonly InteractionDefinition Singleton = new Definition();

        // EA's own "Edit Sim in CAS" does not offer pregnant Sims. Here a pregnant Sim can be edited
        // when BetterCASPregnantEdit knows how to handle her (see that file).
        internal static bool CanEdit(Sim target)
        {
            if (target == null || target.SimDescription == null)
            {
                return false;
            }
            return BetterCASPregnantEdit.CanHandle(target.SimDescription);
        }

        protected override bool Run()
        {
            return Open(Target);
        }

        // Opens Create-a-Sim on this Sim, as the "Edit Sim" interaction does (also used by
        // "Edit family" for each Sim of the household). False: Create-a-Sim was not opened
        // (the player was told why when there is something to tell).
        internal static bool Open(Sim target)
        {
            if (target == null || target.SimDescription == null)
            {
                return false;
            }
            if (!CanEdit(target))
            {
                SimpleMessageDialog.Show("BetterCAS",
                    BetterCASText.Get("BetterCAS/EditSim:CannotEdit", "This Sim cannot be edited right now."));
                return false;
            }

            // CAS can only edit a standard outfit category, and the work outfit: EA's
            // CASLogic.LoadSim takes the Career category (it then loads the outfit the Sim
            // wears at work), and BetterCASCareerOutfit lets it be changed.
            OutfitCategories outfit = target.CurrentOutfitCategory;
            bool workOutfit = outfit == OutfitCategories.Career;
            bool supported = outfit == OutfitCategories.Everyday
                || outfit == OutfitCategories.Formalwear
                || outfit == OutfitCategories.Sleepwear
                || outfit == OutfitCategories.Swimwear
                || outfit == OutfitCategories.Athletic
                || outfit == OutfitCategories.Outerwear
                || workOutfit;
            if (target.IsHuman && !supported)
            {
                SimpleMessageDialog.Show("BetterCAS",
                    BetterCASText.Get("BetterCAS/EditSim:NeedStandardOutfit", "Change the Sim into a standard outfit first."));
                return false;
            }

            // A visibly pregnant Sim is prepared first (and put back when Create-a-Sim ends).
            if (!BetterCASPregnantEdit.Begin(target.SimDescription, ref outfit))
            {
                SimpleMessageDialog.Show("BetterCAS",
                    BetterCASText.Get("BetterCAS/EditSim:CannotEdit", "This Sim cannot be edited right now."));
                return false;
            }

            try
            {
                // The days lived in the Sim's age are kept (see BetterCASEditSimAge).
                BetterCASEditSimAge.Begin(target.SimDescription);
                CASLogic logic = CASLogic.GetSingleton();
                logic.LoadSim(target.SimDescription, outfit, 0);
                logic.UseTempSimDesc = true;
                bool pregnant = BetterCASPregnantEdit.IsActive;
                BetterCASPregnantEdit.Hook();
                if (pregnant && !BetterCASPregnantEdit.IsActive)
                {
                    // The end of the edit of a pregnant Sim could not be watched: Create-a-Sim
                    // would not finish loading her (see BetterCASPregnantEdit). Not opened.
                    BetterCASEditSimAge.Cancel();
                    SimpleMessageDialog.Show("BetterCAS",
                        BetterCASText.Get("BetterCAS/EditSim:CannotEdit", "This Sim cannot be edited right now."));
                    return false;
                }
                if (target.SimDescription.IsEP11Bot)
                {
                    GameStates.TransitionToCABotMode(true);
                }
                else
                {
                    GameStates.TransitionToCASMode();
                }
                if (!BetterCASPregnantEdit.CasModeAsked())
                {
                    // The game did not take the request (it says nothing then): Create-a-Sim
                    // will not open, a pregnant Sim is put back at once (BetterCASPregnantEdit).
                    BetterCASPregnantEdit.Abort();
                    BetterCASEditSimAge.Cancel();
                    return false;
                }
            }
            catch (Exception bcError)
            {
                BetterCASPregnantEdit.Abort();
                BetterCASEditSimAge.Cancel();
                BetterCASLog.Error("BetterCASEditSim.Run", bcError);
                return false;
            }
            return true;
        }

        [DoesntRequireTuning]
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, BetterCASEditSim>, IOverridesAgeTests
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

            public override string[] GetPath(bool isFemale)
            {
                return new string[] { "BetterCAS" };
            }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair interaction)
            {
                return BetterCASText.Get("BetterCAS/EditSim:Name", "Edit Sim");
            }

            protected override bool Test(Sim actor, Sim target, bool autonomous, ref GreyedOutTooltipCallback callback)
            {
                // Kept as light as possible: the game runs this for menus. The pregnancy check is in Run()
                // (BetterCAS edits a pregnant Sim, EA's "Edit in Create-a-Sim" does not).
                if (autonomous || target == null || target.SimDescription == null)
                {
                    return false;
                }
                // EA's "Edit in Create-a-Sim" (Sim.EditSimInCAS) also refuses the Grim Reaper
                // and a Sim whose outfit has fewer than four parts (an incomplete outfit
                // Create-a-Sim cannot load). It refuses every baby too, because the vanilla
                // Create-a-Sim has no baby age button at all. BetterCAS's own Baby age button
                // (BetterCASBabyAge.cs) means that reason no longer applies here.
                return Offered(target);
            }
        }

        // The checks of the menu (also used by "Edit family" for each Sim of the household).
        // A baby wears fewer parts than an older Sim (the swaddle is one full-body part,
        // there is no shoe), so the four parts EA asks of the others are not asked of a
        // baby: its head and its body are enough.
        internal static bool Offered(Sim target)
        {
            if (target == null || target.SimDescription == null)
            {
                return false;
            }
            SimDescription desc = target.SimDescription;
            if (desc.Service is Sims3.Gameplay.Services.GrimReaper)
            {
                return false;
            }
            try
            {
                SimOutfit outfit = target.CurrentOutfit;
                int needed = desc.Baby ? 2 : 4;
                return outfit != null && outfit.Parts != null && outfit.Parts.Length >= needed;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
