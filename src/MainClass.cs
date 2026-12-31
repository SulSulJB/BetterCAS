// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using MonoPatcherLib;
using Sims3.SimIFace;

namespace BetterCAS
{
    // Plugin(false): MonoPatcher creates this class but does not patch on its own.
    // BetterCAS asks for its patches itself, once, right below: an error there is then
    // caught and written down, and the rest of BetterCAS still starts.
    [Plugin(false)]
    public class MainClass
    {
        private static bool sInitialized;

        public MainClass()
        {
            if (sInitialized)
            {
                return;
            }
            sInitialized = true;

            // Each step on its own: one that fails is written down and the others still run
            // (an error out of one of them skipped every step after it).

            // First: the report must be there even when something below fails.
            Run("BetterCASReport.Start", BetterCASReport.Start);

            try
            {
                MonoPatcher.PatchAll();
            }
            catch (Exception bcError)
            {
                BetterCASReport.PatchError = bcError.ToString();
                BetterCASLog.Error("MainClass (MonoPatcher.PatchAll)", bcError);
            }

            // NRaas MasterController's Create-a-Sim: its catalog methods use Better CAS's. Before
            // any Create-a-Sim, so that the game never ran MasterController's own ones.
            Run("BetterCASMasterController.Install", BetterCASMasterController.Install);

            Run("CASSceneQuickRemove.Attach", CASSceneQuickRemove.Attach);
            Run("CASBeardBodyHairCustomFilterBridge.Attach", CASBeardBodyHairCustomFilterBridge.Attach);
            Run("BetterCASSwatches.Start", BetterCASSwatches.Start);

            try
            {
                World.OnWorldLoadFinishedEventHandler -= OnWorldLoadFinished;
                World.OnWorldLoadFinishedEventHandler += OnWorldLoadFinished;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("MainClass (world load event)", bcError);
            }

            // The options the player chose last (a new game from the main menu).
            Run("BetterCASSettings.Load", BetterCASSettings.Load);
        }

        // Called by the game for every world loaded: nothing may get out of here either (the
        // game's other handlers of the event would not run).
        private static void OnWorldLoadFinished(object sender, EventArgs e)
        {
            // MasterController loaded after Better CAS started (does nothing once done).
            Run("BetterCASMasterController.Install (world)", BetterCASMasterController.Install);

            // Ts3Fixes's hook on the hairstyle and makeup lists (option kCasGrid): Better CAS's
            // pages put back once, before the first Create-a-Sim.
            Run("BetterCASTs3Fixes.Check", BetterCASTs3Fixes.Check);

            Run("CASSceneQuickRemove.Attach (world)", CASSceneQuickRemove.Attach);

            // The save has given its options back: the ones the player chose last win.
            Run("BetterCASSettings.Load (world)", BetterCASSettings.Load);

            // Adds the "BetterCAS > Edit Sim" interaction in every loaded world.
            Run("BetterCASEditSimInstaller.EnsureInstalled", BetterCASEditSimInstaller.EnsureInstalled);

            // Cheat "bettercas_occult": alien, mermaid and PlantSim as the game sees them.
            Run("BetterCASOccultCheck.Register", BetterCASOccultCheck.Register);
        }

        private delegate void Step();

        private static void Run(string what, Step step)
        {
            try
            {
                step();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("MainClass (" + what + ")", bcError);
            }
        }
    }
}