// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Text;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * Cheat "bettercas_occult": what the game itself says of the Sims of the active household
     * (and of the selected Sim), to check in game the alien, mermaid and PlantSim choices of
     * the "Supernatural type" popup (BetterCASOccultExtras):
     *   - alien: SimDescription.IsAlien and its alien DNA (the game's own test for an alien);
     *   - mermaid: OccultManager.HasOccultType(Mermaid), the hidden trait the game makes it
     *     from, the tail (the special outfit "MermaidTail") and the outfits with scales;
     *   - PlantSim: OccultManager.HasOccultType(PlantSim) and the PlantSim trait.
     * Nothing is changed: it only reads. The same lines go to the BetterCAS error log
     * (BetterCASLog.Info), so a report sent by a player carries them.
     */
    internal static class BetterCASOccultCheck
    {
        internal const string CommandName = "bettercas_occult";
        private static CommandHandler sCommand;

        // Called on every world load (MainClass).
        internal static void Register()
        {
            if (sCommand == null)
            {
                sCommand = OnCommand;
            }
            CommandSystem.UnregisterCommand(CommandName);
            CommandSystem.RegisterCommand(CommandName,
                "BetterCAS: alien, mermaid and PlantSim state of the active household, as the game sees it.", sCommand);
        }

        private static int OnCommand(object[] parameters)
        {
            try
            {
                List<SimDescription> sims = new List<SimDescription>();
                Sim selected = PlumbBob.SelectedActor;
                Household household = Household.ActiveHousehold;
                if (household != null)
                {
                    foreach (SimDescription desc in household.SimDescriptions)
                    {
                        if (desc != null && !sims.Contains(desc))
                        {
                            sims.Add(desc);
                        }
                    }
                }
                if (selected != null && selected.SimDescription != null && !sims.Contains(selected.SimDescription))
                {
                    sims.Add(selected.SimDescription);
                }
                StringBuilder text = new StringBuilder();
                foreach (SimDescription desc in sims)
                {
                    string line = Describe(desc);
                    text.Append(line).Append('\n');
                    BetterCASLog.Info("BetterCASOccultCheck", line);
                }
                SimpleMessageDialog.Show("BetterCAS", text.Length > 0 ? text.ToString() : "No Sim.");
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultCheck.OnCommand", bcError);
            }
            return 1;
        }

        private static string Describe(SimDescription desc)
        {
            StringBuilder line = new StringBuilder();
            line.Append(desc.FullName).Append(" (").Append(desc.Age).Append("): ");
            try
            {
                line.Append("alien ").Append(desc.IsAlien ? "YES" : "no")
                    .Append(" (DNA ").Append(Math.Round(desc.AlienDNAPercentage * 100f)).Append("%)");
            }
            catch (Exception)
            {
                line.Append("alien ?");
            }
            OccultManager occult = desc.OccultManager;
            TraitManager traits = desc.TraitManager;
            try
            {
                bool mermaid = occult != null && occult.HasOccultType(Sims3.UI.Hud.OccultTypes.Mermaid);
                line.Append(", mermaid ").Append(mermaid ? "YES" : "no");
                if (traits != null && traits.HasElement(TraitNames.MermaidHiddenTrait))
                {
                    line.Append(" (hidden trait)");
                }
                if (mermaid)
                {
                    line.Append(desc.HasSpecialOutfit("MermaidTail") ? " tail ok" : " NO TAIL");
                    line.Append(", ").Append(BetterCASMermaidOutfits.Describe(desc));
                }
            }
            catch (Exception)
            {
                line.Append(", mermaid ?");
            }
            try
            {
                bool plant = occult != null && occult.HasOccultType(Sims3.UI.Hud.OccultTypes.PlantSim);
                line.Append(", PlantSim ").Append(plant ? "YES" : "no");
                if (traits != null && traits.HasElement(TraitNames.PlantSim))
                {
                    line.Append(" (trait)");
                }
            }
            catch (Exception)
            {
                line.Append(", PlantSim ?");
            }
            try
            {
                if (occult != null)
                {
                    line.Append(", types ").Append(occult.CurrentOccultTypes);
                }
                line.Append(", ghost ").Append(desc.IsGhost ? "YES (" + desc.DeathStyle + ")" : "no");
                Sims3.UI.Hud.OccultTypes coming;
                bool ghost;
                if (BetterCASOccultWorld.Coming(desc, out coming, out ghost))
                {
                    line.Append(", chosen in Create-a-Sim, not given yet: ").Append(ghost ? "Ghost" : coming.ToString());
                }
            }
            catch (Exception)
            {
            }
            return line.ToString();
        }
    }
}
