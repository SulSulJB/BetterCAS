// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;
using Sims3.UI.Hud;

namespace BetterCAS
{
    /*
     * Babyborn: a "Baby" button in the Age row of "Name, age and gender" (CASBasics), before
     * Toddler. The baby is the game's own (its body, its swaddle, its skeleton).
     *
     * The click does what EA's OnAgeButtonClick does for the other ages. The exact signature
     * and visibility of each game method called is written next to the call.
     * Nothing below is confirmed to work in game yet.
     *
     * Needs the BetterCAS CASBasics LAYO (the new button, ID 0x0bca5104, in the same button
     * group -- 125 -- as EA's six age buttons, which is how the engine itself keeps exactly
     * one of the seven "Selected" without any extra code here: EA's own OnAgeButtonClick does
     * not touch .Selected for its six buttons either, for the same reason). Without that LAYO,
     * Attach() finds no button and does nothing, like the rest of BetterCASBasics's optional
     * rows.
     *
     * Called from BetterCASBasicsPatch.PopulateGrid(), the same hook point BetterCASBodySliders
     * and BetterCASThemeText already use (EA calls PopulateGrid at the end of Init, so this
     * also covers "Modify Sim" opening directly on an existing baby -- see BetterCASEditSim.cs).
     *
     * Known, accepted gap: UpdateAgeSelectionButtons/UpdateAgeTooltip also react to occult-type
     * changes made *after* the panel is already open (switching supernatural type without
     * reopening CAS). This file only refreshes Enabled/Selected/tooltip at Attach() time and on
     * its own click, the same gap BetterCAS already accepts for not patching those two EA
     * methods at all. Not expected to matter much in practice (a baby cannot have a
     * supernatural type to begin with), but noted rather than silently assumed away.
     */
    internal static class BetterCASBabyAge
    {
        private const uint BabyButtonID = 0x0BCA5104;
        private const string BabyTooltipKey = "UI/Feedback/CAS:Baby";   // ui_findings.md section 1: ships with the game

        private const BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

        // Reflection targets, resolved once. Every one of these was confirmed by reflecting
        // the game's own UI.dll/SimIFace.dll on 2026-12-02 (signature, visibility and
        // declaring type all checked directly, not assumed from the brief):
        //   CASBasics.SetupTertiarySliderVisibility(CASAgeGenderFlags age, CASAgeGenderFlags gender) -- private instance
        //   CASPuck.UpdateWerewolfButton(OccultTypes type) -- private instance (not static, unlike CASPuck.ShowInputBlocker)
        //   CASController.RefreshCamera(CASCameraLerp lerp) -- private instance
        //   CASBasics.SetupWindowHeight() is NOT reflected any more: BetterCASBasicsPatch replaces it,
        //     and the reflected call failed in game (TargetException, Babyborn test 1). The click
        //     calls the static BetterCASBasicsPatch.BCApplySliderHeight instead (its non-ghost path).
        //
        // Test 38 looked these up with GetMethod(name, Instance | NonPublic) and one of them came
        // back null in game (log: "One or more reflected CAS methods were not found"), although
        // all four exist with exactly these signatures in the game's own UI.dll (checked again
        // on 2026-12-02 by reflecting the copy extracted from gameplay.package). The game's
        // runtime does not answer that call the way desktop .NET does, so each method is now
        // found by walking GetMethods() for the name and parameter types, with any visibility,
        // and each one is logged. Only model.Age is essential: a missing helper is skipped and
        // logged instead of blocking the whole click.
        private static MethodInfo sSetupTertiarySliderVisibility;
        private static MethodInfo sUpdateWerewolfButton;
        private static MethodInfo sRefreshCamera;
        private static bool sLookedUp;

        private static MethodInfo FindMethod(Type type, string name, Type[] parameters)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo found = null;
            try
            {
                foreach (MethodInfo method in type.GetMethods(any))
                {
                    if (method.Name != name)
                    {
                        continue;
                    }
                    ParameterInfo[] have = method.GetParameters();
                    if (have.Length != parameters.Length)
                    {
                        continue;
                    }
                    bool same = true;
                    for (int i = 0; i < have.Length; i++)
                    {
                        if (have[i].ParameterType != parameters[i])
                        {
                            same = false;
                            break;
                        }
                    }
                    if (same)
                    {
                        found = method;
                        break;
                    }
                }
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("AGE", "lookup " + type.Name + "." + name, error);
            }
            BetterCASBabyLog.Step("AGE", "lookup " + type.Name + "." + name + ": " + (found != null ? "found" : "NOT FOUND"));
            return found;
        }

        private static void LookUp()
        {
            if (sLookedUp)
            {
                return;
            }
            sLookedUp = true;
            sSetupTertiarySliderVisibility = FindMethod(typeof(CASBasics), "SetupTertiarySliderVisibility",
                new Type[] { typeof(CASAgeGenderFlags), typeof(CASAgeGenderFlags) });
            sUpdateWerewolfButton = FindMethod(typeof(CASPuck), "UpdateWerewolfButton", new Type[] { typeof(OccultTypes) });
            sRefreshCamera = FindMethod(typeof(CASController), "RefreshCamera", new Type[] { typeof(CASCameraLerp) });
        }

        private static void Invoke(MethodInfo method, object target, object[] args, string label)
        {
            if (method == null || target == null)
            {
                BetterCASBabyLog.Step("AGE", "skipped " + label + (method == null ? " (method not found)" : " (no target)"));
                return;
            }
            try
            {
                method.Invoke(target, args);
                BetterCASBabyLog.Step("AGE", label + " done");
            }
            catch (Exception error)
            {
                Exception inner = error is TargetInvocationException && error.InnerException != null ? error.InnerException : error;
                BetterCASBabyLog.Fail("AGE", label, inner);
            }
        }

        // The panel the Baby button's click handler acts on. Reassigned on every Attach(): the
        // game reuses window handles when a panel is rebuilt, so "already wired" is never
        // trusted (same reasoning as BetterCASBasicsPatch.BCWire).
        private static CASBasics sPanel;

        // Called from BetterCASBasicsPatch.PopulateGrid(). Finds the Baby button, wires its
        // click handler once, and syncs its Selected/Enabled/tooltip state for this panel.
        internal static void Attach(CASBasics self)
        {
            if (self == null)
            {
                return;
            }
            Button button = self.GetChildByID(BabyButtonID, true) as Button;
            if (button == null)
            {
                BetterCASBabyLog.Step("AGE", "Babyborn button not in the Basics layout (old or other layout)");
                return;   // EA layout, or an older BetterCAS LAYO without the Baby button
            }
            BetterCASBabyLog.Step("AGE", "Basics panel opened, Babyborn button wired");

            sPanel = self;
            button.Click -= OnBabyButtonClick;
            button.Click += OnBabyButtonClick;

            try
            {
                RefreshState(self, button);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBabyAge.Attach", bcError);
            }
            BetterCASBabyScene.OnBasicsShown();   // "Modify Sim" on an existing baby: cushion, pose, camera
        }

        // Mirrors CASBasics.SetupControlValues's Selected rule and UpdateAgeSelectionButtons's
        // Enabled rule (ui_findings.md section 1 table) for this one extra button, since EA's
        // own methods only know about its six.
        private static void RefreshState(CASBasics self, Button button)
        {
            ICASModel model = Responder.Instance.CASModel;

            button.Selected = model.Age == CASAgeGenderFlags.Baby;
            button.TooltipText = Responder.Instance.LocalizationModel.LocalizeString(BabyTooltipKey);

            OccultTypes occult = model.CurrentOccultType;
            bool alwaysEnabled = occult == OccultTypes.None || occult == OccultTypes.Vampire
                || occult == OccultTypes.Genie || occult == OccultTypes.Ghost || occult == OccultTypes.Fairy
                || occult == OccultTypes.Witch || occult == OccultTypes.Mermaid || occult == OccultTypes.TimeTraveler;
            if (alwaysEnabled)
            {
                button.Enabled = true;
            }
            else if (occult == OccultTypes.Werewolf)
            {
                // EA disables all six of its own buttons only while actually transformed, not
                // merely while the Werewolf type is selected (ui_findings.md section 1: "If
                // ICASModel.CurrentlyEditingTransformedWerewolf() is true" in Init).
                button.Enabled = !model.CurrentlyEditingTransformedWerewolf();
            }
            // Mummy, Frankenstein, ImaginaryFriend, Unicorn, PlantSim, Robot: EA's own
            // UpdateAgeSelectionButtons leaves its six buttons exactly as they were for these
            // types (an early return in its own code) -- so this leaves Enabled untouched too,
            // on purpose, rather than guessing a value EA itself never sets here.
        }

        private static void OnBabyButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            BetterCASBabyLog.Step("AGE", "Babyborn button clicked");
            CASBasics self = sPanel;
            if (self == null)
            {
                BetterCASBabyLog.Step("AGE", "no Basics panel attached, click ignored");
                return;
            }
            LookUp();

            ICASModel model;
            try
            {
                model = Responder.Instance.CASModel;
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("AGE", "read CASModel", error);
                return;
            }
            if (model.Age == CASAgeGenderFlags.Baby)
            {
                BetterCASBabyLog.Step("AGE", "already Baby, nothing to do");
                return;   // EA's own OnAgeButtonClick guard: "if (model.Age != newAge)"
            }
            BetterCASBabyLog.Step("AGE", "from " + model.Age + " " + model.Gender + ", occult " + model.CurrentOccultType);

            // The six steps of EA's OnAgeButtonClick (ui_findings.md section 1), with
            // CASAgeGenderFlags.Baby in place of the switch-selected age.
            Invoke(sSetupTertiarySliderVisibility, self, new object[] { CASAgeGenderFlags.Baby, model.Gender }, "SetupTertiarySliderVisibility");
            Invoke(sUpdateWerewolfButton, CASPuck.Instance, new object[] { model.CurrentOccultType }, "UpdateWerewolfButton");
            try
            {
                CASPuck.ShowInputBlocker();
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("AGE", "ShowInputBlocker", error);
            }

            try
            {
                model.Age = CASAgeGenderFlags.Baby;
                BetterCASBabyLog.Step("AGE", "model.Age set, now " + model.Age);
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("AGE", "set model.Age = Baby", error);
                try
                {
                    CASPuck.HideInputBlockerWhenReady();   // no rebuild comes to lift it: Create-a-Sim would stay frozen
                }
                catch (Exception)
                {
                }
                return;
            }

            CASController controller = CASController.Singleton;
            if (controller != null)
            {
                try
                {
                    if (controller.OnSimFirstNameChanged != null)
                    {
                        controller.OnSimFirstNameChanged.Invoke(
                            model.FirstName, model.LastName, CASAgeGenderFlags.Baby, model.Gender, "Gemini");
                    }
                }
                catch (Exception error)
                {
                    BetterCASBabyLog.Fail("AGE", "OnSimFirstNameChanged", error);
                }
                Invoke(sRefreshCamera, controller, new object[] { CASCameraLerp.AutoLerp }, "RefreshCamera");
            }
            else
            {
                BetterCASBabyLog.Step("AGE", "no CASController, camera not refreshed");
            }

            // EA calls SetupWindowHeight here. BetterCAS replaces that method (MonoPatcher), and a
            // reflected call to it fails in game (TargetException, test 1), so call the replacement's
            // non-ghost path directly. A Baby is never a ghost.
            try
            {
                BetterCASBasicsPatch.BCApplySliderHeight(self);
                BetterCASBabyLog.Step("AGE", "panel height applied");
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("AGE", "panel height", error);
            }

            try
            {
                BetterCASBabyScene.OnBabySelected();
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("INIT", "OnBabySelected", error);
            }
        }
    }
}
