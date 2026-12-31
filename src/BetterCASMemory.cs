// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using System.Reflection;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Memory: the catalog pictures BetterCAS keeps are given back when Create-a-Sim closes.
     *
     * To make the catalogs fast, BetterCAS asks the game for pictures ahead of time when
     * Create-a-Sim opens (CASClothingCategoryPatch.WarmupClothing: 4 pages of each of
     * Tops, Bottoms, Outfits and Shoes, 6 pages of hairstyles, 6 of hats), and around the
     * page on screen in Clothing, Hair and Makeup. It keeps them in lists, because a
     * picture nobody holds is dropped by the game and drawn again later.
     *
     * Those lists were only emptied when Create-a-Sim opened again: back in the world,
     * hundreds of pictures the player could not see any more stayed in memory. This file
     * empties them at EA's own "Create-a-Sim is closing" signal (ICASModel.ClosingDown),
     * then asks for one memory collection, so the game frees the pictures right away (a
     * picture frees itself once nothing holds it: UIImage has a finalizer).
     *
     * The lists belong to the three catalog classes (private): they are reached by name.
     * A list that is not found is skipped. Nothing here changes what the catalogs show.
     *
     * The same signal lets go of the windows BetterCAS made for the screens of that
     * Create-a-Sim (icon copies, labels, pieces borrowed from the game's dialogs): see
     * Release.
     *
     * Kept in its own file. CASClothingCategoryPatch.WarmupClothing calls Watch().
     */
    internal static class BetterCASMemory
    {
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static ClosingDownDelegate sOnClosing;

        // Call when Create-a-Sim opens. Cheap, and safe to call many times.
        internal static void Watch()
        {
            try
            {
                ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
                if (model == null)
                {
                    return;
                }
                if (sOnClosing == null)
                {
                    sOnClosing = OnClosingDown;
                }
                model.ClosingDown -= sOnClosing;
                model.ClosingDown += sOnClosing;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMemory.Watch", bcError);
            }
        }

        // Called by the game's own Create-a-Sim code (CASLogic.Simulate): nothing may get out
        // of here, it would stop the game's step that leaves Create-a-Sim.
        private static void OnClosingDown()
        {
            try
            {
                Release();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMemory.OnClosingDown", bcError);
            }
        }

        private delegate void Step();

        // One step of Release: one that fails does not stop the others.
        private static void Run(string what, Step step)
        {
            try
            {
                step();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMemory.Release (" + what + ")", bcError);
            }
        }

        // Create-a-Sim is closing: nothing of it is on screen any more. ClosingDown comes
        // after its screens are shut down: as its last step, CASController.SetState asks
        // CASLogic to finish (Done), and CASLogic raises ClosingDown on its next step.
        internal static void Release()
        {
            // The pictures asked for ahead of time stop first (they would fill the lists below again).
            Run("clothing pictures", CASClothingCategoryPatch.BetterStopBackgroundWork);
            Run("hair pictures", CASHairPatch_Pagination.BetterStopBackgroundWork);
            Run("hair texts", CASHairPatch_Pagination.BetterTrimHairTexts);
            Run("makeup pictures", CASMakeupPatch_Pagination_RemoveAll.BetterStopBackgroundWork);
            Empty(typeof(CASClothingCategoryPatch), "sWarmupImages");
            Empty(typeof(CASClothingCategoryPatch), "sPrefetchImages");
            Empty(typeof(CASClothingCategoryPatch), "sWarmPages");
            Empty(typeof(CASHairPatch_Pagination), "sPrefetchImages");
            Empty(typeof(CASHairPatch_Pagination), "sEdgeImages");
            Empty(typeof(CASMakeupPatch_Pagination_RemoveAll), "sPrefetchImages");
            // The two cell backgrounds of the Clothing rows (kept so they are not read from
            // the game's files for every cell): read again by the next Create-a-Sim.
            Empty(typeof(CASClothingRowDenseAccessoryPatch), "sCellImages");
            // The pictures of the content marks read from the game's layout
            // (BetterCASLightIcons): read again by the next Create-a-Sim.
            Run("light icons", BetterCASLightIcons.Forget);
            // The BetterCAS badges of the catalog tiles (BetterCASOwnBadge): the tiles go.
            Run("own badges", BetterCASOwnBadge.Forget);

            // The windows BetterCAS made for the screens of this Create-a-Sim. The screens are
            // destroyed, but the game does not mark the plain windows in them as disposed: the
            // icon copies and labels laid over their buttons, and the pieces borrowed from the
            // game's dialogs, were kept for good, one more set at each Create-a-Sim. Their
            // layouts are shut down here (the swatches box, made once for the whole game,
            // keeps its own). The windows themselves are not touched: they went with their
            // screens.
            Run("icon copies and labels", BetterCASThemeText.Release);
            Run("borrowed dialog pieces", BetterCASBorrow.Release);
            Run("close buttons", BetterCASCloseButton.Forget);

            // The end-of-session resets of the other features go here, one Run each (a
            // feature that keeps windows or lists of a Create-a-Sim lets them go when it closes).
            // The face panels' slider rows, their lists and the slider search (a search left
            // on is not carried into the next Create-a-Sim).
            Run("face panels", BetterCASFacePanels.Release);
            Run("face sliders", BetterCASSliderTools.Release);
            // The Sim descriptions read for the "load a Sim" pages.
            Run("load a Sim pages", BetterCASLoadSimPatch.BetterForgetDescriptions);
            // The alien voice slider's watch and the alien pitches remembered.
            Run("alien voice", BetterCASAlienVoice.Release);

            // The "career outfit" switch of the BetterCAS menu goes off with this Create-a-Sim.
            Run("career outfit", BetterCASCareerOutfit.Reset);

            // The next Create-a-Sim prepares its pictures again (it skips that step for
            // the Sim it remembers).
            try
            {
                FieldInfo signature = typeof(CASClothingCategoryPatch).GetField("sWarmupSignature", AnyStatic);
                if ((object)signature != null)
                {
                    signature.SetValue(null, null);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMemory.Release (signature)", bcError);
            }

            try
            {
                GC.Collect();
            }
            catch (Exception)
            {
            }
        }

        private static void Empty(Type owner, string listName)
        {
            try
            {
                FieldInfo field = owner.GetField(listName, AnyStatic);
                object value = (object)field != null ? field.GetValue(null) : null;
                IList list = value as IList;
                if (list != null)
                {
                    list.Clear();
                }
                IDictionary map = value as IDictionary;
                if (map != null)
                {
                    map.Clear();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMemory.Empty " + listName, bcError);
            }
        }
    }
}
