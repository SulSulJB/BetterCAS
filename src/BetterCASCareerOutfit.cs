// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using System.Reflection;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * The work outfit of a Sim (its uniform) can be changed in Create-a-Sim.
     *
     * The game keeps the career outfit out of reach: the Clothing screen of the full
     * Create-a-Sim hides its Career tab, and the Career catalog stays empty (in the dresser
     * too, under a text saying the outfit cannot be changed), unless the controller's
     * "access career" switch is on (CASController.mAccessCareer). EA wrote that switch and
     * a command that sets it (CASController.OnAccessCareerCommand, read in UI.dll of game
     * 1.67) but never plugged the command in.
     *
     * KeepInStep() puts the switch on when the Sim in Create-a-Sim has a work outfit, and
     * off again when it has none (another Sim of the household, a Sim being made):
     *   - full Create-a-Sim: the Career tab of the Clothing screen is always shown
     *     (under the Outerwear tab; its place and icon are in the CASClothing layout of
     *     the package), usable with the switch, greyed out with a tooltip saying why
     *     when the Sim has no work outfit;
     *   - dresser: EA's "this outfit cannot be changed" text is hidden.
     * "Has a work outfit" means: a Sim that already lives in the world, has a job and a
     * Career outfit (HasWorkOutfit). A Sim being made has no job; Create-a-Sim still
     * gives it a Career outfit of its own, which is why the outfits of the Sim on screen
     * are not enough to tell.
     *
     * It is called when the BetterCAS menu of a Create-a-Sim is made and each time the
     * clothing catalog fills a page, right before the catalog reads the switch
     * (CASClothingCategoryPatch.PopulateCurrentPage): the two stay in step whatever
     * opened Create-a-Sim. Pets, and the screens without clothing categories, are left
     * alone.
     *
     * The switch goes off when Create-a-Sim closes (Reset, called by BetterCASMemory).
     *
     * "BetterCAS > Edit uniform" on a Sim (BetterCASEditUniform.cs) opens the dresser on
     * the work outfit.
     */
    internal static class BetterCASCareerOutfit
    {
        internal enum Availability
        {
            Ready,
            NoCareerOutfit,
            NotHere
        }

        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly FieldInfo AccessCareerField = typeof(CASController).GetField("mAccessCareer", AnyInstance);
        private static readonly FieldInfo ClothingSingletonField = typeof(CASClothing).GetField("gSingleton", AnyStatic);
        // EA's own reference to the Career tab of the Clothing screen (the button CareerTabId).
        private static readonly FieldInfo CareerButtonField = typeof(CASClothing).GetField("mCareerButton", AnyInstance);
        private static readonly FieldInfo DresserSingletonField = typeof(CASDresserClothing).GetField("gSingleton", AnyStatic);
        private static readonly FieldInfo DresserDefaultTextField = typeof(CASDresserClothing).GetField("mDefaultText", AnyInstance);
        // EA: the Sim of the world that Create-a-Sim was opened on (null for a Sim being made).
        private static readonly FieldInfo ExistingSimField = typeof(CASLogic).GetField("mSimDescEditExisting", AnyInstance);

        // A Sim of the world with a job and the outfit it wears there.
        internal static bool HasWorkOutfit(SimDescription sim)
        {
            return sim != null && sim.IsHuman && sim.Occupation != null
                && sim.GetOutfitCount(OutfitCategories.Career) > 0;
        }

        // The Sim of the world that this Create-a-Sim was opened on, or null.
        private static SimDescription ExistingSim()
        {
            if ((object)ExistingSimField == null)
            {
                return null;
            }
            CASLogic logic = CASLogic.GetSingleton();
            return logic != null ? ExistingSimField.GetValue(logic) as SimDescription : null;
        }

        private const uint CareerTabId = 0x05dbc509U;   // EA: the Career button of the Clothing screen

        // The tooltip the layout gives the Career tab (kept while the tab is greyed out).
        private static string sTabTooltip;

        // The switch was put on by this file (and has to go off when Create-a-Sim closes).
        private static bool sSwitchedOn;

        // The switch follows the Sim in Create-a-Sim. Never throws.
        internal static void KeepInStep()
        {
            try
            {
                CASController controller = CASController.Singleton;
                if (controller == null || (object)AccessCareerField == null)
                {
                    return;
                }
                Availability state = Check();
                if (state == Availability.NotHere)
                {
                    return;
                }
                object before = AccessCareerField.GetValue(controller);
                bool on = before is bool && (bool)before;
                if (state == Availability.Ready && !on)
                {
                    AccessCareerField.SetValue(controller, true);
                    sSwitchedOn = true;
                    on = true;
                }
                else if (state == Availability.NoCareerOutfit && on && sSwitchedOn)
                {
                    AccessCareerField.SetValue(controller, false);
                    sSwitchedOn = false;
                    on = false;
                }

                // Full Create-a-Sim: the Career tab is always there, greyed out when the
                // Sim has no work outfit (the screen itself only shows it with the switch,
                // read when the screen is made).
                CASClothing clothing = (object)ClothingSingletonField != null
                    ? ClothingSingletonField.GetValue(null) as CASClothing : null;
                if (clothing != null && !clothing.Disposed)
                {
                    clothing.SetCareerVisibility(true);
                    // EA's own field first: this runs at every page of the catalog, and the
                    // search by id goes through the whole Clothing screen.
                    Button tab = (object)CareerButtonField != null ? CareerButtonField.GetValue(clothing) as Button : null;
                    ShowTabState(tab ?? clothing.GetChildByID(CareerTabId, true) as Button, on);
                }

                // Dresser: the outfit can be changed, EA's text saying it cannot goes away.
                if (on && (object)DresserSingletonField != null && (object)DresserDefaultTextField != null)
                {
                    CASDresserClothing dresser = DresserSingletonField.GetValue(null) as CASDresserClothing;
                    if (dresser != null && !dresser.Disposed)
                    {
                        WindowBase text = DresserDefaultTextField.GetValue(dresser) as WindowBase;
                        if (text != null && text.Visible)
                        {
                            text.Visible = false;
                        }
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCareerOutfit.KeepInStep", bcError);
            }
        }

        // The Career tab: usable, or greyed out with the reason under the mouse.
        private static void ShowTabState(Button tab, bool usable)
        {
            if (tab == null || tab.Disposed)
            {
                return;
            }
            string none = BetterCASText.Get("BetterCAS/Tooltip/Menu:CareerNone", "Your Sim has no active uniform");
            string now = tab.TooltipText;
            if (now != none)
            {
                sTabTooltip = now;   // the layout's own text
            }
            string wanted = usable ? sTabTooltip : none;
            if (wanted != null && now != wanted)
            {
                tab.TooltipText = wanted;
            }
            if (tab.Enabled != usable)
            {
                tab.Enabled = usable;
            }
        }

        // For the report file (bettercas_report).
        internal static string Describe()
        {
            try
            {
                ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
                if (model == null)
                {
                    return "no Create-a-Sim";
                }
                ArrayList outfits = model.GetOutfits(OutfitCategories.Career);
                CASController controller = CASController.Singleton;
                object unlocked = controller != null && (object)AccessCareerField != null
                    ? AccessCareerField.GetValue(controller) : null;
                SimDescription existing = ExistingSim();
                return "state " + Check() + "; Sim of the world: " + (existing == null ? "none (a Sim being made)"
                    : (existing.Occupation != null ? "has a job" : "no job") + ", "
                        + existing.GetOutfitCount(OutfitCategories.Career) + " work outfit(s)")
                    + "; work outfits of the Sim in Create-a-Sim: "
                    + (outfits != null ? outfits.Count : 0) + "; outfit shown: " + model.OutfitCategory
                    + " " + model.OutfitIndex + "; EA's switch: " + (unlocked is bool && (bool)unlocked ? "on" : "off");
            }
            catch (Exception bcError)
            {
                return "(error: " + bcError.Message + ")";
            }
        }

        // Has the Sim in Create-a-Sim a work outfit that this Create-a-Sim can show?
        internal static Availability Check()
        {
            try
            {
                if ((object)AccessCareerField == null)
                {
                    return Availability.NotHere;   // another game version: nothing is tried
                }
                ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
                CASController controller = CASController.Singleton;
                if (model == null || controller == null || model.Species != CASAgeGenderFlags.Human)
                {
                    return Availability.NotHere;
                }
                CASTopState top = controller.CurrentState.mTopState;
                if (top != CASTopState.CreateASim && top != CASTopState.Dresser)
                {
                    return Availability.NotHere;
                }
                ArrayList outfits = model.GetOutfits(OutfitCategories.Career);
                return outfits != null && outfits.Count > 0 && HasWorkOutfit(ExistingSim())
                    ? Availability.Ready : Availability.NoCareerOutfit;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCareerOutfit.Check", bcError);
                return Availability.NotHere;
            }
        }

        // Create-a-Sim is closing: the switch this file put on goes off.
        internal static void Reset()
        {
            if (!sSwitchedOn)
            {
                return;
            }
            sSwitchedOn = false;
            try
            {
                CASController controller = CASController.Singleton;
                if (controller != null && (object)AccessCareerField != null)
                {
                    AccessCareerField.SetValue(controller, false);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCareerOutfit.Reset", bcError);
            }
        }
    }
}
