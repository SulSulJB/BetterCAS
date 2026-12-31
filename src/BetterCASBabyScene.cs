// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.SimIFace.SACS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Babyborn in Create-a-Sim: what the scene shows around a Baby.
     *   - the nest cushion (BetterCASBabyNest: our own object, two seats, free legs and swaddled),
     *     under the baby, following its position and facing, destroyed as soon as the age is not
     *     Baby any more, the previewed Sim changes, or CAS closes;
     *   - the pose clip (our own CLIP, one per seat) on the preview Sim, with small idles;
     *   - the outfit watch (BetterCASBabyOutfit), the camera (BetterCASBabyCamera) and the panels
     *     (BetterCASBabyPanels).
     *
     * How:
     *   - The preview Sim is CASLogic.mPreviewSimScriptHandle (protected ObjectGuid, read by
     *     reflection like BetterCASCameraPan reads mPosition); its proxy target is a CASSim.
     *   - The pose: the "cas" Jazz graph has a "Traits" state that plays {AnimationName}
     *     (EA's own trait animations, CASSim.SetTrait). The graph goes back to its idle on the next
     *     CASSim.RestartIdle (outfit change, zoom...), so the pose is asked again after those
     *     events and every few seconds.
     * Every step is written to the Babyborn log (BetterCASBabyLog). The cheat "bettercas_baby"
     * shows the scene's state and turns the cushion or the idles off and on.
     */
    internal static class BetterCASBabyScene
    {
        // Our two nest objects (OBJD instances, group 0), CAS only (not in the Buy catalogue), built by
        // "BetterCAS Newborn - Phase1\scripts\build_cushion_package.ps1" (model A, 1024x1024 textures).
        internal const ulong CushionFreeObjd = 0xB629CEB2D0C9519DUL;      // BetterCAS_NewbornNest_v2
        internal const ulong CushionSwaddleObjd = 0x26D58DA5F0A2E847UL;   // BetterCAS_NewbornNestSwaddle_v2
        private const uint ClipType = 0x6B20C4F3;

        internal const string PoseFreeClip = "b_BetterCAS_newbornPoseFree_x";
        internal const string PoseSwaddleClip = "b_BetterCAS_newbornPoseSwaddle_x";

        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo PreviewHandleField = typeof(CASLogic).GetField("mPreviewSimScriptHandle", AnyInstance);

        // Cushion origin relative to the Sim's origin, in the Sim's own frame: x = Sim's right,
        // y = up, z = Sim's forward; yaw in degrees about up. They come from the pose clips.
        private const float OffsetX = BetterCASBabyPoseData.CushionOffsetX;
        private const float OffsetY = BetterCASBabyPoseData.CushionOffsetY;
        private const float OffsetZ = BetterCASBabyPoseData.CushionOffsetZ;
        private const float OffsetYaw = BetterCASBabyPoseData.CushionOffsetYaw;
        private const int PoseRepeatMs = 3000;          // the pose is asked again this often
        private static bool sCushionEnabled = true;    // "bettercas_baby cushion off" turns it off

        private static CASLogic sSession;
        private static WindowBase sHost;
        private static bool sActive;
        private static int sNextPoseAt;
        private static int sPoseAgainAt;
        private static int sLastTick;
        private static string sLastPoseClip;
        private static string sLastIdleClip;
        private static bool sCommandRegistered;
        private static CommandHandler sCommand;

        // ------------------------------------------------------------------ entry points

        // The Babyborn button set the age (BetterCASBabyAge.OnBabyButtonClick).
        internal static void OnBabySelected()
        {
            BetterCASBabyLog.Step("INIT", "Baby selected, preparing the scene");
            Hook();
            sActive = true;
            BetterCASBabyOutfit.OnBabySelected();
            BetterCASBabyCamera.OnBabySelected();
            Refresh("baby selected");
        }

        // The Basics panel was (re)built: also covers "Modify Sim" opening on an existing baby.
        // 2026-12-15: in "Modify Sim" (BetterCAS > Edit Sim on a baby in the world) the Basics
        // panel is built before Create-a-Sim has loaded the Sim: the age is not Baby yet, and
        // nothing was hooked, so the cushion never came (the log stopped at "Babyborn button
        // wired"). The watch (OnTick) is hooked for every Create-a-Sim now: it notices the
        // baby once loaded ("Baby detected by the watch") and builds the scene then.
        internal static void OnBasicsShown()
        {
            try
            {
                Hook();
                ICASModel model = Responder.Instance.CASModel;
                if (model != null && model.Age == CASAgeGenderFlags.Baby)
                {
                    BetterCASBabyLog.Step("INIT", "Basics shown with a Baby already selected");
                    sActive = true;
                    BetterCASBabyCamera.OnBabySelected();
                    Refresh("basics shown");
                }
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("INIT", "OnBasicsShown", error);
            }
        }

        // ------------------------------------------------------------------ hooks

        private static void Hook()
        {
            RegisterCommand();
            CASLogic session = CASLogic.Instance;
            if (session == null)
            {
                BetterCASBabyLog.Step("INIT", "no CAS session (CASLogic.Instance is null)");
                return;
            }
            if (!ReferenceEquals(session, sSession))
            {
                Unhook();
                sSession = session;
                session.ClosingDown += OnClosingDown;
                session.OnSimAgeGenderChanged += OnAgeGenderChanged;
                session.OnCASPartAdded += OnPartAdded;
                session.OnCASPartRemoved += OnPartRemoved;
                session.OnSimPreviewChange += OnPreviewChange;
                session.OnSimOutfitCategoryChanged += OnOutfitCategoryChanged;
                BetterCASBabyLog.Step("INIT", "CAS events hooked");
            }
            WindowBase host = BetterCASFrame.Host(null);
            if (host != null && !ReferenceEquals(host, sHost))
            {
                if (sHost != null)
                {
                    sHost.Tick -= OnTick;
                }
                sHost = host;
                host.Tick -= OnTick;
                host.Tick += OnTick;
                BetterCASBabyLog.Step("INIT", "scene tick hooked");
            }
            else if (host == null)
            {
                BetterCASBabyLog.Step("INIT", "no scene window for the tick: the cushion will not follow rotations");
            }
        }

        private static void Unhook()
        {
            if (sSession != null)
            {
                try
                {
                    sSession.ClosingDown -= OnClosingDown;
                    sSession.OnSimAgeGenderChanged -= OnAgeGenderChanged;
                    sSession.OnCASPartAdded -= OnPartAdded;
                    sSession.OnCASPartRemoved -= OnPartRemoved;
                    sSession.OnSimPreviewChange -= OnPreviewChange;
                    sSession.OnSimOutfitCategoryChanged -= OnOutfitCategoryChanged;
                }
                catch (Exception)
                {
                }
                sSession = null;
            }
        }

        private static void OnClosingDown()
        {
            BetterCASBabyLog.Step("DESTROY", "CAS closing");
            Shutdown();
        }

        private static void Shutdown()
        {
            DestroyCushion("CAS closed");
            BetterCASBabyCamera.Restore("CAS closed");
            BetterCASBabyPanels.Restore("CAS closed");
            sActive = false;
            if (sHost != null)
            {
                try
                {
                    sHost.Tick -= OnTick;
                }
                catch (Exception)
                {
                }
                sHost = null;
            }
            Unhook();
        }

        private static void OnAgeGenderChanged(CASAgeGenderFlags age, CASAgeGenderFlags gender)
        {
            BetterCASBabyLog.Step("AGE", "age/gender changed to " + age + " " + gender);
            if ((age & CASAgeGenderFlags.AgeMask) == CASAgeGenderFlags.Baby)
            {
                sActive = true;
                Refresh("age is Baby");
            }
            else
            {
                Leave("age changed to " + age);
            }
        }

        private static void OnPreviewChange(int index)
        {
            BetterCASBabyLog.Step("INIT", "previewed Sim changed (index " + index + ")");
            Refresh("previewed Sim changed");
        }

        private static void OnPartAdded(CASPart part)
        {
            BetterCASBabyOutfit.OnPartChanged(part, true);
            sPoseAgainAt = System.Environment.TickCount + 400;   // RestartIdle follows AddPart: ask the pose again after it
        }

        private static void OnPartRemoved(CASPart part)
        {
            BetterCASBabyOutfit.OnPartChanged(part, false);
        }

        private static void OnOutfitCategoryChanged(OutfitCategories category)
        {
            BetterCASBabyLog.Step("OUTFIT", "outfit category now " + category);
            sPoseAgainAt = System.Environment.TickCount + 400;
        }

        // ------------------------------------------------------------------ state

        private static bool IsBaby()
        {
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                return model != null && model.Age == CASAgeGenderFlags.Baby;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void Leave(string why)
        {
            BetterCASBabyPanels.Restore(why);
            if (HasCushion() || sActive)
            {
                DestroyCushion(why);
                BetterCASBabyCamera.Restore(why);
            }
            sActive = false;
        }

        // Puts the scene in the state the current Sim needs.
        private static void Refresh(string why)
        {
            try
            {
                if (CASLogic.Instance == null || !ReferenceEquals(CASLogic.Instance, sSession))
                {
                    Shutdown();
                    return;
                }
                if (!IsBaby())
                {
                    Leave(why + ", not a Baby");
                    return;
                }
                sActive = true;
                bool swaddled = BetterCASBabyOutfit.IsSwaddled();
                if (HasCushion() && swaddled != SeatSwaddled())
                {
                    BetterCASBabyLog.Step("SEAT", "seat change: " + (swaddled ? "swaddled" : "free legs"));
                    DestroyCushion("seat change");
                }
                if (sCushionEnabled && !HasCushion())
                {
                    CreateCushion(swaddled);
                }
                sNextPoseAt = System.Environment.TickCount + 300;
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("INIT", "Refresh (" + why + ")", error);
            }
        }

        // ------------------------------------------------------------------ preview Sim

        internal static ObjectGuid PreviewSimId()
        {
            try
            {
                CASLogic session = CASLogic.Instance;
                if (session == null || PreviewHandleField == null)
                {
                    return ObjectGuid.InvalidObjectGuid;
                }
                return (ObjectGuid)PreviewHandleField.GetValue(session);
            }
            catch (Exception)
            {
                return ObjectGuid.InvalidObjectGuid;
            }
        }

        internal static CASSim PreviewSim()
        {
            ObjectGuid id = PreviewSimId();
            if (id == ObjectGuid.InvalidObjectGuid)
            {
                return null;
            }
            try
            {
                IScriptProxy proxy = Simulator.GetProxy(id);
                return proxy == null ? null : proxy.Target as CASSim;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // ------------------------------------------------------------------ cushion

        private static void CreateCushion(bool swaddled)
        {
            ObjectGuid simId = PreviewSimId();
            if (simId == ObjectGuid.InvalidObjectGuid)
            {
                BetterCASBabyLog.Step("CUSHION", "preview Sim not ready yet, cushion postponed");
                return;
            }
            if (!BetterCASBabyNest.Create(swaddled, simId))
            {
                sCushionEnabled = false;   // do not retry every tick; "bettercas_baby cushion on" retries
            }
        }

        private static bool HasCushion()
        {
            return BetterCASBabyNest.Active;
        }

        private static bool SeatSwaddled()
        {
            return BetterCASBabyNest.Swaddled;
        }

        private static void Place()
        {
            BetterCASBabyNest.Follow(PreviewSimId());
        }

        // Where the cushion goes for the preview Sim: its position and flattened facing, plus the
        // offsets from the pose clips.
        internal static bool CushionTransform(ObjectGuid simId, out Vector3 target, out Vector3 cushionForward)
        {
            target = Vector3.Zero;
            cushionForward = new Vector3(0f, 0f, 1f);
            if (simId == ObjectGuid.InvalidObjectGuid)
            {
                return false;
            }
            Vector3 position = Objects.GetPosition(simId);
            Vector3 forward = Objects.GetForward(simId);
            forward.y = 0f;
            float length = (float)Math.Sqrt(forward.x * forward.x + forward.z * forward.z);
            if (length < 0.0001f)
            {
                forward = new Vector3(0f, 0f, 1f);
            }
            else
            {
                forward = new Vector3(forward.x / length, 0f, forward.z / length);
            }
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);   // forward turned -90 degrees about up
            target = new Vector3(
                position.x + right.x * OffsetX + forward.x * OffsetZ,
                position.y + OffsetY,
                position.z + right.z * OffsetX + forward.z * OffsetZ);
            float yaw = OffsetYaw * (float)Math.PI / 180f;
            float cos = (float)Math.Cos(yaw);
            float sin = (float)Math.Sin(yaw);
            cushionForward = new Vector3(forward.x * cos + forward.z * sin, 0f, -forward.x * sin + forward.z * cos);
            return true;
        }

        private static void DestroyCushion(string why)
        {
            BetterCASBabyNest.Destroy(why);
        }
        // ------------------------------------------------------------------ pose

        /*
         * CAS idles. Every idle clip is a full-pose variant of the pose clip
         * (Phase1 scripts\make_baby_idles.py): same seat, same 90 frames, same breathing, and frames 0
         * and 89 are exactly the pose, so one can follow another without a jump and the nest (an
         * object of its own) never moves. On each pose request the next clip is drawn here:
         *   - a babble (the mouth motion of EA's stroller idle, no sound) every 12-25 s;
         *   - a gesture (hand, legs, feet from EA's stroller idles; the right hand up to the cheek) every 5-10 s;
         *   - otherwise a blink clip (EA's blink at frame 14, 52, or two) every 2.5-7 s;
         *   - otherwise the plain breathing pose.
         * Head and neck never move in these clips, so the face sliders stay usable. Requests made
         * after an event (outfit change, swaddle switch) always use the plain pose.
         * BetterCAS plays no sound here: voice tests were removed on 2026-12-14.
         */
        private static bool sIdleEnabled = true;
        private static readonly string[] FreeBlinks = { "b_BetterCAS_nbFree_blinkA_x", "b_BetterCAS_nbFree_blinkB_x", "b_BetterCAS_nbFree_blink2_x" };
        private static readonly string[] FreeGestures = { "b_BetterCAS_nbFree_handR_x", "b_BetterCAS_nbFree_handL_x", "b_BetterCAS_nbFree_legs_x", "b_BetterCAS_nbFree_feet_x", "b_BetterCAS_nbFree_cheek_x" };
        private static readonly string[] SwaddleBlinks = { "b_BetterCAS_nbSwad_blinkA_x", "b_BetterCAS_nbSwad_blinkB_x", "b_BetterCAS_nbSwad_blink2_x" };
        private static readonly string[] SwaddleGestures = { "b_BetterCAS_nbSwad_hands_x", "b_BetterCAS_nbSwad_legs_x" };
        private static readonly string[] FreeBabbles = { "b_BetterCAS_nbFree_babbleA_x", "b_BetterCAS_nbFree_babbleB_x" };
        private static readonly string[] SwaddleBabbles = { "b_BetterCAS_nbSwad_babbleA_x", "b_BetterCAS_nbSwad_babbleB_x" };
        private static readonly Random sRandom = new Random();
        private static int sNextBlinkAt;
        private static int sNextGestureAt;
        private static int sNextBabbleAt;
        private static string sLastGesture;
        private static int sIdleGestures;
        private static int sIdleBlinks;
        private static int sIdleBabbles;

        private static string NextIdleClip(bool swaddled, bool allowIdle)
        {
            string pose = swaddled ? PoseSwaddleClip : PoseFreeClip;
            int now = System.Environment.TickCount;
            if (!sIdleEnabled || !allowIdle)
            {
                return pose;
            }
            if (sNextGestureAt == 0)
            {
                sNextGestureAt = now + sRandom.Next(3000, 6000);
                sNextBlinkAt = now + sRandom.Next(1500, 4000);
                sNextBabbleAt = now + sRandom.Next(6000, 10000);
            }
            if (now - sNextBabbleAt >= 0)
            {
                string[] babbles = swaddled ? SwaddleBabbles : FreeBabbles;
                string clip = babbles[sRandom.Next(babbles.Length)];
                sNextBabbleAt = now + sRandom.Next(12000, 25000);
                sNextBlinkAt = now + sRandom.Next(3000, 6000);
                if (sNextGestureAt - now < 3000)
                {
                    sNextGestureAt = now + 3000;
                }
                sIdleBabbles++;
                return clip;
            }
            if (now - sNextGestureAt >= 0)
            {
                string[] gestures = swaddled ? SwaddleGestures : FreeGestures;
                string clip = gestures[sRandom.Next(gestures.Length)];
                if (clip == sLastGesture)
                {
                    clip = gestures[sRandom.Next(gestures.Length)];   // a repeat stays possible, just rarer
                }
                sLastGesture = clip;
                sNextGestureAt = now + sRandom.Next(5000, 10000);
                sNextBlinkAt = now + sRandom.Next(2500, 6000);
                sIdleGestures++;
                return clip;
            }
            if (now - sNextBlinkAt >= 0)
            {
                string[] blinks = swaddled ? SwaddleBlinks : FreeBlinks;
                int pick = sRandom.Next(10);
                string clip = pick < 4 ? blinks[0] : pick < 8 ? blinks[1] : blinks[2];   // double blink 1 in 5
                sNextBlinkAt = now + sRandom.Next(2500, 7000);
                sIdleBlinks++;
                return clip;
            }
            return pose;
        }

        // Plays the clip through the "Traits" state of the preview Sim's "cas" graph.
        private static void ApplyPose(bool allowIdle)
        {
            CASSim sim = PreviewSim();
            if (sim == null)
            {
                return;
            }
            bool swaddled = BetterCASBabyOutfit.IsSwaddled();
            string poseClip = swaddled ? PoseSwaddleClip : PoseFreeClip;
            string clip = NextIdleClip(swaddled, allowIdle);
            bool first = poseClip != sLastPoseClip;
            try
            {
                StateMachineClient machine = sim.IdleStateMachine;
                if (machine == null)
                {
                    BetterCASBabyLog.Step("POSE", "the preview Sim has no idle state machine");
                    return;
                }
                if (first)
                {
                    ResourceKey key = new ResourceKey(BetterCASBabyPoseData.ClipInstance(clip), ClipType, 0u);
                    BetterCASBabyLog.Step("POSE", "pose " + clip + " requested, clip found: " + Animation.ClipExists(key.InstanceId, 0u));
                }
                machine.SetParameter("AnimationName", clip, ProductVersion.BaseGame);
                machine.RequestState(false, "x", "Traits", (DriverRequestFlags)0x187);
                sLastPoseClip = poseClip;
                sLastIdleClip = clip;
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("POSE", "request " + clip, error);
            }
        }
        // ------------------------------------------------------------------ per frame

        private static void OnTick(WindowBase sender, UIEventArgs args)
        {
            int now = System.Environment.TickCount;
            if (now - sLastTick < 50)
            {
                return;   // about 20 times a second is plenty
            }
            sLastTick = now;
            try
            {
                if (CASLogic.Instance == null || !ReferenceEquals(CASLogic.Instance, sSession))
                {
                    BetterCASBabyLog.Step("DESTROY", "CAS session gone");
                    Shutdown();
                    return;
                }
                bool baby = IsBaby();
                if (!baby)
                {
                    if (sActive || HasCushion())
                    {
                        Leave("age is not Baby any more");
                    }
                    return;
                }
                if (!sActive)
                {
                    sActive = true;
                    BetterCASBabyLog.Step("AGE", "Baby detected by the watch");
                    BetterCASBabyCamera.OnBabySelected();
                    Refresh("baby detected");
                }
                BetterCASBabyOutfit.Tick();
                BetterCASBabyPanels.Tick();
                if (!HasCushion() && sCushionEnabled)
                {
                    Refresh("cushion missing");
                }
                else if (HasCushion() && BetterCASBabyOutfit.IsSwaddled() != SeatSwaddled())
                {
                    Refresh("swaddle state changed");
                    sPoseAgainAt = now + 200;
                }
                Place();
                if (sNextPoseAt != 0 && now - sNextPoseAt >= 0)
                {
                    ApplyPose(true);
                    sNextPoseAt = now + PoseRepeatMs;
                }
                if (sPoseAgainAt != 0 && now - sPoseAgainAt >= 0)
                {
                    sPoseAgainAt = 0;
                    ApplyPose(false);
                    if (sNextPoseAt != 0)
                    {
                        sNextPoseAt = now + PoseRepeatMs;   // let this clip finish before the next request
                    }
                }
                BetterCASBabyCamera.Tick();
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("INIT", "tick", error);
            }
        }

        // ------------------------------------------------------------------ cheat command

        private static void RegisterCommand()
        {
            if (sCommandRegistered)
            {
                return;
            }
            try
            {
                if (sCommand == null)
                {
                    sCommand = OnCommand;
                }
                CommandSystem.UnregisterCommand("bettercas_baby");
                CommandSystem.RegisterCommand("bettercas_baby",
                    "Babyborn in Create-a-Sim: bettercas_baby info | cushion on/off | idle on/off",
                    sCommand);
                sCommandRegistered = true;
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("INIT", "register cheat command", error);
            }
        }

        private static int OnCommand(object[] parameters)
        {
            try
            {
                string[] words = new string[parameters == null ? 0 : parameters.Length];
                for (int i = 0; i < words.Length; i++)
                {
                    object arg = parameters[i];
                    words[i] = arg is bool ? ((bool)arg ? "on" : "off") : (arg == null ? string.Empty : arg.ToString().ToLowerInvariant());
                }
                string what = words.Length > 0 ? words[0] : "info";
                string value = words.Length > 1 ? words[1] : string.Empty;
                if (what == "cushion" && (value == "on" || value == "off"))
                {
                    sCushionEnabled = value == "on";
                    if (!sCushionEnabled)
                    {
                        DestroyCushion("command");
                    }
                    else
                    {
                        Refresh("command");
                    }
                }
                else if (what == "idle" && (value == "on" || value == "off"))
                {
                    sIdleEnabled = value == "on";
                }
                BetterCASBabyLog.Step("INIT", "command '" + string.Join(" ", words) + "'");
                SimpleMessageDialog.Show("BetterCAS Babyborn", Describe());
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("INIT", "cheat command", error);
            }
            return 1;
        }

        internal static string Describe()
        {
            return "Baby: " + IsBaby()
                + "\nCushion: " + (sCushionEnabled ? BetterCASBabyNest.Describe() : "off")
                + "\nPose: " + (sLastPoseClip ?? "none")
                + "\nIdles: " + (sIdleEnabled ? "on" : "off") + ", last " + (sLastIdleClip ?? "none") + ", "
                + sIdleGestures + " gestures, " + sIdleBlinks + " blinks, " + sIdleBabbles + " babbles"
                + "\nOutfit: " + BetterCASBabyOutfit.Describe()
                + "\nCamera: " + BetterCASBabyCamera.Describe();
        }
    }
}
