// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Pools;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using OccultTypes = Sims3.UI.Hud.OccultTypes;

namespace BetterCAS
{
    /*
     * The supernatural type of a Sim of the world changed in Create-a-Sim (Edit Sim).
     *
     * What the game does by itself: Create-a-Sim leaves the type's data and its hidden trait
     * on the Sim, and once the live mode's clock runs the game makes a vampire, a genie, a
     * werewolf, a fairy or a witch from the trait (OccultManager.RestoreOccults), only if the
     * Sim has no type yet. So for a Sim who already had one nothing changed:
     *   - another type: refused (OccultBaseClass.CanAdd);
     *   - human: the old type stayed, only its trait was gone;
     *   - a ghost, or no longer one: Create-a-Sim tells its own copy only.
     *
     * Here: the type before and after Create-a-Sim is compared (Begin, Keep). When it
     * changed, back in the world (Apply, called by BetterCASOccultExtras' world step), the
     * old type is taken away, then the new one is added the way the game's restore adds it.
     * The mermaid and the PlantSim are added by that world step itself, as before.
     *
     * The look is the one made in Create-a-Sim: the game's removal of a genie, a PlantSim, a
     * vampire or a mermaid also puts an old skin and hair back on every outfit, or takes
     * fangs, birthmarks, beard or socks off them. For these four a stand-in takes the type's
     * place in the Sim's list while the game removes it, and only takes away what is not the
     * look (KeepLook). No outfit is made, changed or removed here but the mermaid's tail.
     *
     * Left alone: mummies, Simbots, imaginary friends, unicorns, Plumbots and time
     * travellers (the game gives no way back), pets, and a Sim edited by NRaas
     * MasterController, which applies the type itself.
     *
     * Coming() is for the Sim identity panel: the type chosen, while it is not applied yet
     * (the game's clock does not run while paused).
     */
    internal static class BetterCASOccultWorld
    {
        // The types that can be taken away, and the ones the game's restore gives.
        private const OccultTypes Removable = OccultTypes.Vampire | OccultTypes.Genie | OccultTypes.Werewolf
            | OccultTypes.Fairy | OccultTypes.Witch | OccultTypes.PlantSim | OccultTypes.Mermaid;
        private const OccultTypes Restored = OccultTypes.Vampire | OccultTypes.Genie | OccultTypes.Werewolf
            | OccultTypes.Fairy | OccultTypes.Witch;
        private static readonly OccultTypes[] RemovableTypes = new OccultTypes[]
        {
            OccultTypes.Vampire, OccultTypes.Genie, OccultTypes.Werewolf, OccultTypes.Fairy,
            OccultTypes.Witch, OccultTypes.PlantSim, OccultTypes.Mermaid
        };

        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly FieldInfo ExistingSimField = typeof(CASLogic).GetField("mSimDescEditExisting", AnyInstance);
        private static readonly FieldInfo OccultListField = typeof(OccultManager).GetField("mOccultList", AnyInstance);
        private static readonly FieldInfo GeniePointsField = typeof(OccultGenie).GetField("mGenieMagicPoints", AnyInstance);
        private static readonly FieldInfo VampireNightField = typeof(OccultVampire).GetField("mVampireAlarmNight", AnyInstance);
        private static readonly FieldInfo VampireDayField = typeof(OccultVampire).GetField("mVampireAlarmDay", AnyInstance);
        private static readonly FieldInfo VampireAtNightField = typeof(OccultVampire).GetField("mAppliedNightBenefits", AnyInstance);
        private static readonly MethodInfo VampireSunriseMethod = typeof(OccultVampire).GetMethod("SunriseCallback", AnyInstance, null, Type.EmptyTypes, null);
        private static readonly FieldInfo VampireBuffsField = typeof(OccultVampire).GetField("kBuffsToRemoveOnRemoval", AnyStatic);
        private static readonly MethodInfo MermaidDivingMethod = typeof(OccultMermaid).GetMethod("StopDivingDeficiencyAlarm", AnyInstance, null, Type.EmptyTypes, null);
        private static readonly MethodInfo MermaidTailMethod = typeof(OccultMermaid).GetMethod("RemoveTailOutfit", AnyStatic, null, new Type[] { typeof(SimDescription) }, null);

        private sealed class Change
        {
            internal SimDescription Sim;
            internal OccultTypes To;
            internal SimDescription.DeathType Death;   // a ghost's
            internal bool ByOther;                     // MasterController applies it
        }

        private static readonly List<Change> sChanges = new List<Change>();

        // The Sim of the world being edited, as it was when Create-a-Sim opened.
        private static object sLogic;
        private static SimDescription sSim;
        private static OccultTypes sFrom;
        private static SimDescription.DeathType sFromDeath;

        internal static bool Waiting
        {
            get { return sChanges.Count > 0; }
        }

        // ============================================================ Create-a-Sim

        // The "Name, age and gender" panel is made (where the type is chosen). true: a Sim of
        // the world is edited here, its closing is to be watched. The Sim of the world only
        // changes when Create-a-Sim is accepted, so its type now is the one from before.
        internal static bool Begin()
        {
            try
            {
                CASLogic logic = CASLogic.Instance;
                if (logic == null || ExistingSimField == null)
                {
                    return false;
                }
                SimDescription sim = ExistingSimField.GetValue(logic) as SimDescription;
                if (sim == null || !sim.IsHuman)
                {
                    return false;
                }
                if (!ReferenceEquals(sLogic, logic) || !ReferenceEquals(sSim, sim))
                {
                    sLogic = logic;
                    sSim = sim;
                    sFrom = TypeOf(sim);
                    sFromDeath = DeathOf(sim);
                }
                return true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultWorld.Begin", bcError);
                return false;
            }
        }

        // Create-a-Sim closing: an accepted Sim was just written back into the world
        // (CASLogic.SaveSimToWorld, before this event), a cancelled one is as it was.
        internal static void Keep()
        {
            SimDescription sim = sSim;
            sLogic = null;
            sSim = null;
            try
            {
                if (sim == null)
                {
                    return;
                }
                OccultTypes to = TypeOf(sim);
                SimDescription.DeathType death = DeathOf(sim);
                if (to == sFrom && (to != OccultTypes.Ghost || death == sFromDeath))
                {
                    return;
                }
                Forget(sim);
                Change change = new Change();
                change.Sim = sim;
                change.To = to;
                change.Death = death;
                change.ByOther = BetterCASMasterController.IsEditing(sim);
                sChanges.Add(change);
                BetterCASLog.Info("BetterCASOccultWorld: type changed in Create-a-Sim", sFrom + " -> " + to
                    + (change.ByOther ? " (MasterController applies it)" : string.Empty));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultWorld.Keep", bcError);
            }
        }

        // The world is quitting: its Sims go with it.
        internal static void Clear()
        {
            sChanges.Clear();
            sLogic = null;
            sSim = null;
        }

        private static void Forget(SimDescription sim)
        {
            for (int i = sChanges.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(sChanges[i].Sim, sim))
                {
                    sChanges.RemoveAt(i);
                }
            }
        }

        // The type Create-a-Sim reads and writes (CASLogic.CurrentOccultType).
        private static OccultTypes TypeOf(SimDescription sim)
        {
            return sim.SupernaturalData != null ? sim.SupernaturalData.OccultType : OccultTypes.None;
        }

        private static SimDescription.DeathType DeathOf(SimDescription sim)
        {
            CASGhostData ghost = sim.SupernaturalData as CASGhostData;
            return ghost != null ? ghost.DeathStyle : SimDescription.DeathType.None;
        }

        // ============================================================ the panel

        // true: a type chosen in Create-a-Sim waits for the game's clock. 'types': the ones
        // the Sim will have, a ghost apart.
        internal static bool Coming(SimDescription sim, out OccultTypes types, out bool ghost)
        {
            types = OccultTypes.None;
            ghost = false;
            foreach (Change change in sChanges)
            {
                if (!ReferenceEquals(change.Sim, sim))
                {
                    continue;
                }
                OccultTypes now = sim.OccultManager != null ? sim.OccultManager.CurrentOccultTypes : OccultTypes.None;
                if (IsLeftAlone(now))
                {
                    return false;
                }
                ghost = change.To == OccultTypes.Ghost;
                types = ghost ? OccultTypes.None : change.To;
                if (change.ByOther && change.To != OccultTypes.None)
                {
                    types |= now;   // MasterController keeps the old type: a hybrid
                }
                return true;
            }
            return false;
        }

        private static bool IsLeftAlone(OccultTypes now)
        {
            return (now & ~(Removable | OccultTypes.Ghost)) != OccultTypes.None;
        }

        // ============================================================ the world

        // From the world step, in the live mode, inside a task.
        internal static void ApplyAll()
        {
            List<Change> changes = new List<Change>(sChanges);
            foreach (Change change in changes)
            {
                try
                {
                    if (!change.ByOther)
                    {
                        Apply(change);
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASOccultWorld.Apply (" + change.To + ")", bcError);
                }
                finally
                {
                    sChanges.Remove(change);
                }
            }
        }

        private static void Apply(Change change)
        {
            SimDescription desc = change.Sim;
            OccultManager occult = desc.OccultManager;
            if (occult == null || desc.TraitManager == null)
            {
                return;
            }
            OccultTypes now = occult.CurrentOccultTypes;
            if (IsLeftAlone(now))
            {
                BetterCASLog.Note("BetterCASOccultWorld: type not changed", "the game has no way back from " + now);
                return;
            }
            if (desc.IsGhost && change.To != OccultTypes.Ghost)
            {
                LeaveGhost(desc);
            }
            foreach (OccultTypes type in RemovableTypes)
            {
                if (type != change.To && occult.HasOccultType(type))
                {
                    Remove(desc, occult, type);
                }
            }
            if (change.To == OccultTypes.Ghost)
            {
                MakeGhost(desc, change.Death);
            }
            else if ((change.To & Restored) != OccultTypes.None && !occult.HasOccultType(change.To))
            {
                // As the game's own restore: the look is already there.
                occult.AddOccultType(change.To, false, false, true);
            }
            bool done = change.To == OccultTypes.Ghost ? desc.IsGhost
                : change.To == OccultTypes.Mermaid || change.To == OccultTypes.PlantSim
                    ? occult.CurrentOccultTypes == OccultTypes.None || occult.HasOccultType(change.To)   // added just after
                : occult.CurrentOccultTypes == change.To && !desc.IsGhost;
            string text = "asked " + change.To + ", before " + now + ", now " + occult.CurrentOccultTypes
                + (desc.IsGhost ? " and ghost" : string.Empty);
            if (done)
            {
                BetterCASLog.Info("BetterCASOccultWorld: type changed in the world", text);
            }
            else
            {
                BetterCASLog.Note("BetterCASOccultWorld: type not changed as asked", text);
            }
            occult.UpdateOccultUI();
            Sims3.Gameplay.UI.HudModel hud = Responder.Instance.HudModel as Sims3.Gameplay.UI.HudModel;
            if (hud != null && desc.CreatedSim != null)
            {
                hud.OnSimAppearanceChanged(desc.CreatedSim.ObjectId);
            }
        }

        // ------------------------------------------------------------ ghosts

        // The game's own way for a playable ghost: a grave in the Sim's inventory carries the
        // ghost's state and effects.
        private static void MakeGhost(SimDescription desc, SimDescription.DeathType death)
        {
            Sim sim = desc.CreatedSim;
            if (sim == null)
            {
                return;
            }
            desc.SetDeathStyle(death != SimDescription.DeathType.None ? death : SimDescription.DeathType.OldAge, true);
            Urnstone grave = Urnstone.FindGhostsGrave(desc);
            if (grave != null)
            {
                grave.GhostSetup(sim, true);   // another kind of ghost
            }
            else
            {
                Urnstone.SimToPlayableGhost(sim, true);
            }
        }

        // Alive again, in the same household, at the same age.
        private static void LeaveGhost(SimDescription desc)
        {
            Sim sim = desc.CreatedSim;
            if (sim == null)
            {
                return;
            }
            Urnstone grave = Urnstone.FindGhostsGrave(desc);
            if (grave == null)
            {
                grave = Urnstone.CreateGrave(desc, false, false, true);   // GhostToSim is one of its methods, and destroys it
            }
            if (grave != null)
            {
                grave.GhostToSim(sim, false, false);
            }
        }

        // ------------------------------------------------------------ a type taken away

        private static void Remove(SimDescription desc, OccultManager occult, OccultTypes type)
        {
            KeepLook standIn = null;
            List<OccultBaseClass> list = null;
            if (type == OccultTypes.Genie || type == OccultTypes.PlantSim || type == OccultTypes.Vampire || type == OccultTypes.Mermaid)
            {
                list = OccultListField != null ? OccultListField.GetValue(occult) as List<OccultBaseClass> : null;
                for (int i = 0; list != null && i < list.Count; i++)
                {
                    if (list[i] != null && list[i].ClassOccultType == type)
                    {
                        standIn = new KeepLook(list[i], type);
                        list[i] = standIn;
                        break;
                    }
                }
                if (standIn == null)
                {
                    BetterCASLog.Note("BetterCASOccultWorld.Remove", type + " taken away by the game alone: the look may change");
                }
            }
            try
            {
                occult.RemoveOccultType(type);
            }
            finally
            {
                if (standIn != null)
                {
                    list.Remove(standIn);   // gone already, unless the game stopped on an error
                }
            }
        }

        private sealed class KeepLook : OccultBaseClass
        {
            private readonly OccultBaseClass mReal;
            private readonly OccultTypes mType;

            internal KeepLook(OccultBaseClass real, OccultTypes type)
            {
                mReal = real;
                mType = type;
            }

            public override OccultTypes ClassOccultType
            {
                get { return mType; }
            }

            public override void OnAddition(SimDescription simDes, bool addOutfit, bool isReward, bool fromRestore)
            {
            }

            public override void UpdateSimOccultInfo(ref Sims3.UI.Hud.SimInfo.SimOccultInfo info)
            {
            }

            public override void OnRemoval(SimDescription simDes)
            {
                try
                {
                    switch (mType)
                    {
                        case OccultTypes.Genie:
                            LeaveGenie(simDes, mReal as OccultGenie);
                            break;
                        case OccultTypes.PlantSim:
                            LeavePlantSim(simDes);
                            break;
                        case OccultTypes.Vampire:
                            LeaveVampire(simDes, mReal as OccultVampire);
                            break;
                        case OccultTypes.Mermaid:
                            LeaveMermaid(simDes, mReal as OccultMermaid);
                            break;
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASOccultWorld.KeepLook (" + mType + ")", bcError);
                }
            }
        }

        // The four below: the game's OnRemoval of the type, without what it does to the look.

        private static void LeaveGenie(SimDescription desc, OccultGenie genie)
        {
            OccultMagicPointSystem points = GeniePointsField != null && genie != null
                ? GeniePointsField.GetValue(genie) as OccultMagicPointSystem : null;
            if (points != null)
            {
                points.RestorePoints();
            }
            DropTrait(desc, TraitNames.ImmuneToFire);
            DropTrait(desc, TraitNames.GenieHiddenTrait);
            desc.MotivesDontDecay = false;
            desc.Marryable = true;
            desc.AgingEnabled = true;
            Sim sim = desc.CreatedSim;
            if (sim != null)
            {
                sim.SetOpacity(1f, 0f);
                sim.Motives.RestoreDecays();
            }
        }

        private static void LeavePlantSim(SimDescription desc)
        {
            DropTrait(desc, TraitNames.PlantSim);
            Sim sim = desc.CreatedSim;
            if (sim == null)
            {
                return;
            }
            sim.Motives.RemoveMotive(CommodityKind.BePlantSim);
            sim.Motives.EnableMotive(CommodityKind.Bladder);
            sim.Motives.EnableMotive(CommodityKind.Hunger);
            DropBuffs(sim, BuffNames.PlantSimHydrated, BuffNames.PlantSimDehydrated);
            ActiveTopic.RemoveTopicFromSim(sim, "PlantSim Trait Topic");
            if (sim.SimRoutingComponent != null)
            {
                sim.SimRoutingComponent.RemoveOccultWalkingEffects(OccultTypes.PlantSim);
            }
            sim.Motives.UpdateMotives(1f, sim);
        }

        private static void LeaveVampire(SimDescription desc, OccultVampire vampire)
        {
            DropTrait(desc, TraitNames.VampireHiddenTrait);
            GiveFoodBack(desc, FavoriteFoodType.VampireFood);
            Sim sim = desc.CreatedSim;
            if (sim == null)
            {
                return;
            }
            World.ObjectSetVisualOverride(sim.ObjectId, eVisualOverrideTypes.None, null);
            if (vampire != null)
            {
                DropAlarm(sim, vampire, VampireNightField);
                DropAlarm(sim, vampire, VampireDayField);
                if (VampireAtNightField != null && VampireSunriseMethod != null && (bool)VampireAtNightField.GetValue(vampire))
                {
                    BetterCASCall.Invoke(VampireSunriseMethod, vampire, null);   // the night's gifts
                }
                if (vampire.ReactionBroadcaster != null)
                {
                    vampire.ReactionBroadcaster.Dispose();
                    vampire.ReactionBroadcaster = null;
                }
            }
            sim.Motives.RemoveMotive(CommodityKind.VampireThirst);
            sim.Motives.CreateMotive(CommodityKind.Hunger);
            sim.Motives.EnableMotive(CommodityKind.Fatigue);
            ActiveTopic.RemoveTopicFromSim(sim, "Vampire Topic");
            DropBuffs(sim, VampireBuffsField != null ? VampireBuffsField.GetValue(null) as BuffNames[] : null);
        }

        private static void LeaveMermaid(SimDescription desc, OccultMermaid mermaid)
        {
            DropTrait(desc, TraitNames.MermaidHiddenTrait);
            GiveFoodBack(desc, FavoriteFoodType.Kelp);
            if (mermaid != null)
            {
                mermaid.StopMermaidReactionBroadcaster();
                if (MermaidDivingMethod != null)
                {
                    BetterCASCall.Invoke(MermaidDivingMethod, mermaid, null);
                }
            }
            Sim sim = desc.CreatedSim;
            bool inTail = sim != null && OccultMermaid.IsCurrentlyWearingTailOutfit(sim);
            if (MermaidTailMethod != null)
            {
                BetterCASCall.Invoke(MermaidTailMethod, null, new object[] { desc });
            }
            if (sim == null)
            {
                return;
            }
            SwimmingInPool swimming = sim.Posture as SwimmingInPool;
            if (swimming != null)
            {
                swimming.ForceRemoveMermaidSpecifics();
                swimming.CancelPosture(sim);
            }
            ActiveTopic.RemoveTopicFromSim(sim, "Mermaid Topic");
            if (inTail)
            {
                sim.SwitchToOutfitWithoutSpin(Sim.ClothesChangeReason.Force, OutfitCategories.Everyday, true);
            }
            sim.Motives.RemoveMotive(CommodityKind.MermaidDermalHydration);
            sim.Motives.EnableMotive(CommodityKind.Hygiene);
            DropBuffs(sim, BuffNames.MermaidDehydrated, BuffNames.MermaidFlakey, BuffNames.MermaidChapped,
                BuffNames.DivingDeficiency, BuffNames.AdaptingToLand, BuffNames.DryingUp);
        }

        // ------------------------------------------------------------ helpers

        private static void DropTrait(SimDescription desc, TraitNames trait)
        {
            if (desc.TraitManager.HasElement(trait))
            {
                desc.TraitManager.RemoveElement(trait);
            }
        }

        private static void DropBuffs(Sim sim, params BuffNames[] buffs)
        {
            if (buffs == null || sim.BuffManager == null)
            {
                return;
            }
            foreach (BuffNames buff in buffs)
            {
                sim.BuffManager.RemoveElement(buff);
            }
        }

        private static void DropAlarm(Sim sim, object owner, FieldInfo field)
        {
            if (field == null)
            {
                return;
            }
            AlarmHandle alarm = (AlarmHandle)field.GetValue(owner);
            if (alarm != AlarmHandle.kInvalidHandle)
            {
                sim.RemoveAlarm(alarm);
                field.SetValue(owner, AlarmHandle.kInvalidHandle);
            }
        }

        // The type's favorite food gives way to the one from before, unless Create-a-Sim
        // changed it since.
        private static void GiveFoodBack(SimDescription desc, FavoriteFoodType typeFood)
        {
            FavoriteFoodType before = desc.OccultManager.PreviousFavoriteFood;
            if (desc.FavoriteFood != typeFood || before == FavoriteFoodType.None)
            {
                return;
            }
            desc.FavoriteFood = before;
            Sims3.Gameplay.UI.HudModel hud = Responder.Instance.HudModel as Sims3.Gameplay.UI.HudModel;
            if (hud != null && desc.CreatedSim != null)
            {
                hud.OnSimFavoritesChanged(desc.CreatedSim.ObjectId);
            }
        }
    }
}
