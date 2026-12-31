// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * "BetterCAS > Edit uniform" interaction on every human Sim: opens the dresser's
     * Create-a-Sim ("Plan Outfit") on the outfit the Sim wears at work, to change it.
     *
     * The same two steps as EA's dresser (Dresser.CreateAnOutfit.Run): CASLogic.LoadSim and
     * the dresser Create-a-Sim; only the outfit asked for is the Career one. The outfit
     * can be changed there thanks to BetterCASCareerOutfit.
     *
     * A Sim without a job or without a work outfit: the interaction is shown greyed out, with a tooltip
     * saying why.
     *
     * The Sims EA's own "Plan Outfit" refuses (Dresser.CreateAnOutfit and
     * Dresser.ChangeClothes, read in the game's Sims3GameplayObjects.dll) are refused too:
     * a Sim whose buffs forbid a change of clothes, or in a transformation (greyed out,
     * with EA's own tooltip), and a Sim whose occult form forbids it (not offered). EA's
     * checks on the outfit worn now (singed, towel) are left out: this edit does not load
     * the outfit worn now. Like EA, nothing opens while the game is being saved.
     *
     * A visibly pregnant Sim: EA refuses her (she wears her maternity outfits), and
     * Create-a-Sim opened on her as she is never finished loading. She goes through
     * BetterCASPregnantEdit, as in "Edit Sim" and "Maternity clothes": her maternity work
     * outfit is edited, and everything is put back when Create-a-Sim closes. A pregnancy
     * that class cannot handle is greyed out, with a tooltip.
     *
     * Added to the Sims by BetterCASEditSimInstaller (BetterCASEditSim.cs).
     */
    public sealed class BetterCASEditUniform : ImmediateInteraction<Sim, Sim>
    {
        public static readonly InteractionDefinition Singleton = new Definition();

        // EA's tooltip for a Sim who cannot change clothes (BuffTransformation), in the
        // player's language.
        private const string CantChangeClothesKey = "Gameplay/Buffs/BuffTransformation:CantChangeClothesTooltip";

        internal static bool HasWorkOutfit(Sim target)
        {
            try
            {
                return target != null && BetterCASCareerOutfit.HasWorkOutfit(target.SimDescription);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditUniform.HasWorkOutfit", bcError);
                return false;
            }
        }

        // EA's own refusals of "Plan Outfit", on the Sim whose clothes would change.
        // true: refused; tooltip: EA's reason when EA gives one (null otherwise).
        private static bool ClothesLocked(Sim target, out string tooltip)
        {
            tooltip = null;
            try
            {
                if (target.BuffManager != null
                    && (target.BuffManager.DisallowClothesChange() || target.BuffManager.HasTransformBuff()))
                {
                    tooltip = Localization.LocalizeString(target.IsFemale, CantChangeClothesKey, new object[] { target });
                    return true;
                }
                return target.OccultManager != null && target.OccultManager.DisallowClothesChange();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditUniform.ClothesLocked", bcError);
                return true;   // unknown: nothing is opened
            }
        }

        private static bool SaveInProgress()
        {
            try
            {
                Sims3.Gameplay.UI.Responder responder = Sims3.Gameplay.UI.Responder.Instance;
                return responder != null && responder.OptionsModel != null && responder.OptionsModel.SaveGameInProgress;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditUniform.SaveInProgress", bcError);
                return false;
            }
        }

        private static void ShowCannotEdit()
        {
            SimpleMessageDialog.Show("BetterCAS",
                BetterCASText.Get("BetterCAS/EditSim:CannotEdit", "This Sim cannot be edited right now."));
        }

        protected override bool Run()
        {
            Sim target = Target;
            string tooltip;
            if (!HasWorkOutfit(target) || ClothesLocked(target, out tooltip) || SaveInProgress())
            {
                return false;
            }
            SimDescription desc = target.SimDescription;

            // A visibly pregnant Sim: her maternity outfits take the place of the regular
            // ones until Create-a-Sim ends (BetterCASPregnantEdit). Her work outfit must be
            // among them: Begin falls back to the everyday outfit otherwise, which is not
            // what this edit is for.
            OutfitCategories outfit = OutfitCategories.Career;
            if (!BetterCASPregnantEdit.CanHandle(desc) || !BetterCASPregnantEdit.Begin(desc, ref outfit)
                || outfit != OutfitCategories.Career)
            {
                BetterCASPregnantEdit.Abort();
                ShowCannotEdit();
                return false;
            }
            bool pregnant = BetterCASPregnantEdit.IsActive;
            try
            {
                // The days lived in the Sim's age are kept, as EA's dresser does (see
                // BetterCASEditSimAge): opening Create-a-Sim on a Sim of the world restarts them.
                BetterCASEditSimAge.Begin(desc);
                CASLogic.GetSingleton().LoadSim(desc, OutfitCategories.Career, 0);
                BetterCASPregnantEdit.Hook();
                if (pregnant && !BetterCASPregnantEdit.IsActive)
                {
                    // The end of the edit could not be watched: her outfits were put back,
                    // and Create-a-Sim is not opened (it would not finish loading her).
                    BetterCASEditSimAge.Cancel();
                    ShowCannotEdit();
                    return false;
                }
                GameStates.TransitionToCASDresserMode();
            }
            catch (Exception bcError)
            {
                BetterCASPregnantEdit.Abort();
                BetterCASEditSimAge.Cancel();
                BetterCASLog.Error("BetterCASEditUniform.Run", bcError);
                return false;
            }
            return true;
        }

        [DoesntRequireTuning]
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, BetterCASEditUniform>, IOverridesAgeTests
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
                return BetterCASText.Get("BetterCAS/Menu:Career", "Edit uniform");
            }

            protected override bool Test(Sim actor, Sim target, bool autonomous, ref GreyedOutTooltipCallback callback)
            {
                if (autonomous || target == null || target.SimDescription == null)
                {
                    return false;
                }
                if (!HasWorkOutfit(target))
                {
                    // Shown greyed out, with the reason.
                    callback = InteractionInstance.CreateTooltipCallback(
                        BetterCASText.Get("BetterCAS/Tooltip/Menu:CareerNone", "Your Sim has no active uniform"));
                    return false;
                }
                string tooltip;
                if (ClothesLocked(target, out tooltip))
                {
                    if (tooltip != null)
                    {
                        callback = InteractionInstance.CreateTooltipCallback(tooltip);
                    }
                    return false;
                }
                // Light for a Sim who is not pregnant (two flags read); the pregnancy itself
                // is prepared in Run().
                if (!BetterCASPregnantEdit.CanHandle(target.SimDescription))
                {
                    callback = InteractionInstance.CreateTooltipCallback(
                        BetterCASText.Get("BetterCAS/EditSim:CannotEdit", "This Sim cannot be edited right now."));
                    return false;
                }
                return true;
            }
        }
    }
}
