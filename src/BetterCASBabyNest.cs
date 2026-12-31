// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Metadata;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace BetterCAS
{
    /*
     * The Babyborn's nest cushion in Create-a-Sim: our own object (two seats: free legs and
     * swaddled), drawn under the baby the way EA draws the CAS room.
     *
     * Why this way (confirmed in game 2026-12-02):
     * the CAS scene only draws objects registered with a SimBuilder. EA's CASLogic.MakeCASRoom does
     *   room = GlobalFunctions.CreateObjectOutOfWorld("CASRoom");
     *   mBuilder.SetupCASRoomObject(room.ObjectId);
     *   room.AddToWorld();
     * The nest does the same on a fresh SimBuilder of its own (never built: no model, no skin), so
     * it is drawn beside the real room, which stays (and so does a player's background mod).
     *
     * After AddToWorld:
     *   - the "CAS" light rig, as EA lights a Sim in CAS (ElevatorDoors.OnEnterElevator), instead
     *     of the world's lights (blue at night);
     *   - the product's default design preset, as EA's SleepingBag.SetComplates resets its design:
     *     an object made by CreateObjectOutOfWorld has none, and its Create-a-Style texture would
     *     be composited without the preset's colours.
     * The nest follows the baby (position and facing) on every tick of the scene.
     */
    internal static class BetterCASBabyNest
    {
        private const uint ObjdType = 0x319E4F1D;
        private const string Tag = "NEST";

        private static IGameObject sObject;
        private static SimBuilder sBuilder;
        private static DesignModeSwap sSwap;
        private static bool sSwaddled;

        internal static bool Active
        {
            get { return sObject != null; }
        }

        internal static bool Swaddled
        {
            get { return sObject != null && sSwaddled; }
        }

        internal static bool Create(bool swaddled, ObjectGuid simId)
        {
            Destroy("recreate");
            ResourceKey objd = new ResourceKey(swaddled ? BetterCASBabyScene.CushionSwaddleObjd : BetterCASBabyScene.CushionFreeObjd, ObjdType, 0u);
            try
            {
                IGameObject obj = GlobalFunctions.CreateObjectOutOfWorld(objd);
                if (obj == null || obj is FailureObject)
                {
                    BetterCASBabyLog.Step(Tag, "nest " + objd + " could not be created (missing from the package?)");
                    if (obj != null)
                    {
                        obj.Destroy();
                    }
                    return false;
                }
                sObject = obj;
                sSwaddled = swaddled;
                Follow(simId);
                sBuilder = new SimBuilder();
                sBuilder.SetupCASRoomObject(obj.ObjectId);
                obj.AddToWorld();
                World.ObjectSetCustomLightRig(obj.ObjectId, "CAS");
                ApplyDefaultDesign(obj, objd);
                BetterCASBabyLog.Step(Tag, (swaddled ? "swaddled" : "free legs") + " nest created");
                return true;
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail(Tag, "create the nest", error);
                Destroy("error");
                return false;
            }
        }

        // Under the baby: its position and flattened facing (BetterCASBabyScene.CushionTransform).
        internal static void Follow(ObjectGuid simId)
        {
            if (sObject == null)
            {
                return;
            }
            try
            {
                Vector3 target;
                Vector3 forward;
                if (!BetterCASBabyScene.CushionTransform(simId, out target, out forward))
                {
                    return;
                }
                sObject.SetPosition(target);
                sObject.SetForward(forward);
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail(Tag, "move the nest", error);
                Destroy("follow failed");
            }
        }

        internal static void Destroy(string why)
        {
            bool had = sObject != null;
            if (sObject != null)
            {
                IGameObject obj = sObject;
                sObject = null;
                try
                {
                    obj.Destroy();
                }
                catch (Exception error)
                {
                    BetterCASBabyLog.Fail(Tag, "destroy the nest", error);
                }
            }
            if (sSwap != null)
            {
                DesignModeSwap swap = sSwap;
                sSwap = null;
                try
                {
                    swap.Dispose();
                }
                catch (Exception error)
                {
                    BetterCASBabyLog.Fail(Tag, "dispose the design swap", error);
                }
            }
            if (sBuilder != null)
            {
                SimBuilder builder = sBuilder;
                sBuilder = null;
                try
                {
                    builder.Dispose();
                }
                catch (Exception error)
                {
                    BetterCASBabyLog.Fail(Tag, "dispose the nest's builder", error);
                }
            }
            if (had)
            {
                BetterCASBabyLog.Step(Tag, "nest removed (" + why + ")");
            }
        }

        internal static string Describe()
        {
            if (sObject == null)
            {
                return "none";
            }
            try
            {
                Vector3 p = sObject.Position;
                return (sSwaddled ? "swaddled" : "free legs") + " at (" + p.x.ToString("0.000") + ", " + p.y.ToString("0.000") + ", " + p.z.ToString("0.000") + ")";
            }
            catch (Exception error)
            {
                return "error " + error.GetType().Name;
            }
        }

        // EA's SleepingBag.SetComplates sequence: preset info, patterns, design swap applied to the object.
        private static void ApplyDefaultDesign(IGameObject obj, ResourceKey objd)
        {
            try
            {
                string preset = UserToolUtils.GetPresetString(objd);
                if (string.IsNullOrEmpty(preset))
                {
                    return;
                }
                ObjectGuid id = obj.ObjectId;
                ObjectDesigner.SetPresetInfo(id, preset);
                SortedList<string, bool> stencils = new SortedList<string, bool>();
                SortedList<string, Complate> patterns = Complate.ExtractPatterns(id, stencils);
                DesignModeSwap swap = Complate.SetupDesignSwap(id, patterns, false, stencils);
                if (swap == null)
                {
                    BetterCASBabyLog.Step(Tag, "no design swap for the nest's preset");
                    return;
                }
                swap.ApplyToObject();
                sSwap = swap;
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail(Tag, "apply the nest's default design", error);
            }
        }
    }
}
