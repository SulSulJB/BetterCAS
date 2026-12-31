// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * "BetterCAS > Maternity clothes" interaction on a Sim whose pregnancy shows: opens the
     * dresser's Create-a-Sim ("Plan Outfit") on the clothes she wears while pregnant, and
     * the Clothing catalog lists only the clothes made for a pregnant body.
     *
     * The outfits: while a pregnancy shows, the game dresses the Sim from a second set of
     * outfits (the maternity outfits). BetterCASPregnantEdit already knows how to hand that
     * set to Create-a-Sim and how to put everything back when it closes (see that file);
     * this interaction uses the same two calls as "Edit Sim", Begin and Hook. As there, the
     * Sim is shown without her belly while Create-a-Sim is open, and gets it back at the end.
     *
     * The catalog: every garment says whether it is valid for maternity (EA's
     * OutfitCategoriesExtended.ValidForMaternity, the mark the game itself reads when it
     * dresses a pregnant Sim). While this edit runs, Filter() keeps the Tops, Bottoms and
     * Outfits that carry the mark. Shoes and accessories are not changed (they do not
     * depend on the belly). If nothing in a list carries the mark, the list is left as it
     * is: an empty catalog would help nobody.
     *
     * The interaction is not shown for a Sim that is not pregnant, and is greyed out, with
     * a tooltip saying why, while the pregnancy does not show yet (the game has not made
     * the maternity outfits yet).
     *
     * Added to the Sims by BetterCASEditSimInstaller (BetterCASEditSim.cs).
     */
    public sealed class BetterCASMaternity : ImmediateInteraction<Sim, Sim>
    {
        public static readonly InteractionDefinition Singleton = new Definition();

        // ------------------------------------------------------------------ catalog

        // The parts of the Clothing catalog during a "Maternity clothes" edit: the ones
        // valid for maternity. Gives back the SAME list outside that edit, for a list
        // that is not clothes, and when no part of the list is valid for maternity.
        internal static ArrayList Filter(ArrayList parts)
        {
            if (parts == null || !BetterCASPregnantEdit.MaternityCatalog || !BetterCASPregnantEdit.IsActive)
            {
                return parts;
            }
            try
            {
                if (BetterCASPetCatalog.IsPetSession())
                {
                    return parts;
                }
                uint maternity = (uint)OutfitCategoriesExtended.ValidForMaternity;
                ArrayList kept = new ArrayList(parts.Count);
                bool clothes = false;
                bool anyValid = false;
                for (int i = 0; i < parts.Count; i++)
                {
                    object item = parts[i];
                    if (!(item is CASPart))
                    {
                        kept.Add(item);   // a store row: left to EA
                        continue;
                    }
                    CASPart part = (CASPart)item;
                    if (part.BodyType != BodyTypes.UpperBody && part.BodyType != BodyTypes.LowerBody
                        && part.BodyType != BodyTypes.FullBody)
                    {
                        kept.Add(item);
                        continue;
                    }
                    clothes = true;
                    if ((part.CategoryFlags & maternity) != 0U)
                    {
                        anyValid = true;
                        kept.Add(item);
                    }
                }
                if (!clothes || !anyValid)
                {
                    return parts;
                }
                return kept;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMaternity.Filter", bcError);
                return parts;   // never break the catalog: EA's list
            }
        }

        // ------------------------------------------------------------------ interaction

        protected override bool Run()
        {
            Sim target = Target;
            if (target == null || target.SimDescription == null)
            {
                return false;
            }
            SimDescription desc = target.SimDescription;
            if (!desc.IsVisuallyPregnant || !BetterCASPregnantEdit.CanHandle(desc))
            {
                SimpleMessageDialog.Show("BetterCAS",
                    BetterCASText.Get("BetterCAS/EditSim:CannotEdit", "This Sim cannot be edited right now."));
                return false;
            }

            // The outfit to open on: the one she wears when it is a usual category,
            // everyday clothes otherwise (work outfit, towel...).
            OutfitCategories outfit = target.CurrentOutfitCategory;
            if (outfit != OutfitCategories.Everyday && outfit != OutfitCategories.Formalwear
                && outfit != OutfitCategories.Sleepwear && outfit != OutfitCategories.Swimwear
                && outfit != OutfitCategories.Athletic && outfit != OutfitCategories.Outerwear)
            {
                outfit = OutfitCategories.Everyday;
            }

            // The maternity outfits take the place of the regular ones until Create-a-Sim ends.
            if (!BetterCASPregnantEdit.Begin(desc, ref outfit) || !BetterCASPregnantEdit.IsActive)
            {
                BetterCASPregnantEdit.Abort();
                SimpleMessageDialog.Show("BetterCAS",
                    BetterCASText.Get("BetterCAS/EditSim:CannotEdit", "This Sim cannot be edited right now."));
                return false;
            }

            try
            {
                // The days lived in her age are kept, as EA's dresser does (BetterCASEditSimAge).
                BetterCASEditSimAge.Begin(desc);
                // The same two steps as EA's dresser (Dresser.PlanOutfit.Run).
                CASLogic.GetSingleton().LoadSim(desc, outfit, 0);
                BetterCASPregnantEdit.Hook();
                if (!BetterCASPregnantEdit.IsActive)
                {
                    BetterCASEditSimAge.Cancel();
                    return false;   // the end of the edit could not be watched: nothing was opened
                }
                BetterCASPregnantEdit.MaternityCatalog = true;
                GameStates.TransitionToCASDresserMode();
                if (!BetterCASPregnantEdit.CasModeAsked())
                {
                    // The game did not take the request (it says nothing then): Create-a-Sim
                    // will not open, the Sim is put back at once (BetterCASPregnantEdit).
                    BetterCASPregnantEdit.Abort();
                    BetterCASEditSimAge.Cancel();
                    return false;
                }
            }
            catch (Exception bcError)
            {
                BetterCASPregnantEdit.Abort();
                BetterCASEditSimAge.Cancel();
                BetterCASLog.Error("BetterCASMaternity.Run", bcError);
                return false;
            }
            return true;
        }

        [DoesntRequireTuning]
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, BetterCASMaternity>, IOverridesAgeTests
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
                return BetterCASText.Get("BetterCAS/Maternity:Name", "Maternity clothes");
            }

            protected override bool Test(Sim actor, Sim target, bool autonomous, ref GreyedOutTooltipCallback callback)
            {
                // Kept light: the game runs this for menus. The full check is in Run().
                if (autonomous || target == null || target.SimDescription == null)
                {
                    return false;
                }
                SimDescription desc = target.SimDescription;
                if (desc.IsVisuallyPregnant)
                {
                    return true;
                }
                if (desc.IsPregnant)
                {
                    // Shown greyed out, with the reason.
                    callback = InteractionInstance.CreateTooltipCallback(
                        BetterCASText.Get("BetterCAS/Tooltip/Maternity:NotYet",
                            "The pregnancy does not show yet: the maternity clothes are not ready."));
                }
                return false;
            }
        }
    }
}
