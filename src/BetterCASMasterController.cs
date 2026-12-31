// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * NRaas MasterController (and MasterController Integration): Create-a-Sim opened through it.
     *
     * MasterController's interactions that open Create-a-Sim (Edit in CAS, its own mirror,
     * dresser, stylist, surgery, tattoo, scale colour) start a task (CASBase.CASTask, read in
     * NRaas's source and in the installed NRaasMasterController.dll) that runs on every frame while
     * Create-a-Sim is open and puts its own handlers in place of the game's: for the catalogs,
     * the clothing filters, the hair type buttons, the hairstyle clicks, undo / redo, the
     * makeup clicks and the costume tab. MasterController Integration sends the game's own
     * mirror, dresser, makeover, surgery and "Edit in Create-a-Sim" through the same task.
     * Its handlers rebuilt the catalogs their own way, without Better CAS's pages, pager,
     * hide list or multiple makeup: the catalogs fell out of step.
     *
     * Putting the game's handlers back every frame would fight MasterController's task (it
     * takes them away again on the next frame). Instead, once, when the game starts, the few
     * MasterController methods that build or click a catalog are pointed at Better CAS's
     * (MonoPatcher.ReplaceMethod, the way Better CAS replaces the game's own methods):
     *
     *   CASClothingCategoryEx.PopulateGrid      -> Better CAS's clothing pages
     *   CASHairEx.PopulateTypesGrid(CASHair)    -> Better CAS's hairstyle pages (every hair
     *                                              path of MasterController ends there:
     *                                              filters, undo / redo, hair / hats buttons)
     *   CASHairEx.InitialPopulate(CASHair)      -> MasterController's Hair / Hats buttons only:
     *                                              the catalog was just built by Better CAS
     *                                              (MasterController built it a second time)
     *   CASHairEx.OnTypesGridItemClicked        -> Better CAS's hairstyle click (right-click
     *                                              hides with Better CAS's hide list)
     *   CASMakeupEx.PopulatePartsGrid           -> Better CAS's makeup and costume pages
     *   CASMakeupEx.OnGridPartsClick            -> Better CAS's makeup click (several makeups,
     *                                              right-click hides)
     *   CASEyebrowsEx.PopulateEyebrowGrid       -> Better CAS's eyebrow pages
     *
     * The hairstyles: when it opens Create-a-Sim, MasterController takes every hairstyle and hat
     * out of the game's list (CASLogic.mCasParts) and keeps them in a list of its own
     * (CASBase.HairParts), "to stop EA from listing parts" itself. The game then answers "no
     * hairstyle" to everyone: an empty catalog, and its Hair / Hats buttons hidden (seen in
     * game with the first version of this file). So where Better CAS asks the game for the
     * hairstyles, WithHair gives MasterController's (its own filters included) when the game
     * has none.
     *
     * MasterController keeps everything else: its task, its Create-a-Sim operations (saving the
     * Sim back), its model proxy, its name, puck, dresser, design and undo handlers. Nothing runs
     * on a frame for this, nothing is looked at again once done, and nothing at all happens
     * without MasterController. The methods are matched by name and exact signature: one that
     * a MasterController version does not have (or has with another signature) is left alone,
     * and the report says which (BetterCASReport).
     * Known limit: MasterController's own blacklist (right-click in its catalogs) is not the
     * hide list of Better CAS: hidden items come from Better CAS's hide list.
     */
    public static class BetterCASMasterController
    {
        private const string Space = "NRaas.MasterControllerSpace.CAS.";
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private static readonly FieldInfo ClothingSingletonField = typeof(CASClothingCategory).GetField("gSingleton", AnyStatic);
        private static readonly FieldInfo EyebrowsSingletonField = typeof(CASEyebrows).GetField("gSingleton", AnyStatic);
        private static readonly FieldInfo HairSingletonField = typeof(CASHair).GetField("gSingleton", AnyStatic);
        private static readonly FieldInfo MakeupSingletonField = typeof(CASMakeup).GetField("gSingleton", AnyStatic);

        private static bool sDone;

        // MasterController's hairstyles (null without MasterController).
        private static MethodInfo sHairPartsMethod;      // CASHairEx.GetVisibleCASParts(CASLogic, BodyTypes, uint)
        private static MethodInfo sHairButtonsMethod;    // CASHairEx.HideUnusedIcons(CASHair)
        private static MethodInfo sHairKeptMethod;       // CASBase.HairParts (the hairstyles it keeps)
        private static FieldInfo sWrappedPartField;      // CASParts.Wrapper.mPart
        private static readonly FieldInfo BuilderField = typeof(CASLogic).GetField("mBuilder",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        // For the report: "not installed", or what was pointed at Better CAS.
        internal static string State = "not looked for yet";

        // Called when the game starts (MainClass, right after Better CAS's own patches) and
        // again at each world load if MasterController was not loaded yet. Never throws.
        internal static void Install()
        {
            if (sDone)
            {
                return;
            }
            try
            {
                Type hair = Find(Space + "CASHairEx");
                if (hair == null)
                {
                    State = "not installed";
                    return;
                }
                sDone = true;
                Assembly mc = hair.Assembly;
                List<string> done = new List<string>();
                List<string> left = new List<string>();
                sHairPartsMethod = hair.GetMethod("GetVisibleCASParts", AnyStatic, null,
                    new Type[] { typeof(CASLogic), typeof(BodyTypes), typeof(uint) }, null);
                sHairButtonsMethod = hair.GetMethod("HideUnusedIcons", AnyStatic, null, new Type[] { typeof(CASHair) }, null);
                Type casBase = Find("NRaas.MasterControllerSpace.Sims.CASBase");
                PropertyInfo kept = casBase != null ? casBase.GetProperty("HairParts", AnyStatic) : null;
                sHairKeptMethod = kept != null ? kept.GetGetMethod(true) : null;
                if (sHairPartsMethod == null)
                {
                    left.Add("CASHairEx.GetVisibleCASParts");
                }
                if (sHairButtonsMethod == null)
                {
                    left.Add("CASHairEx.HideUnusedIcons");
                }
                Point(mc, "CASClothingCategoryEx", "PopulateGrid", Type.EmptyTypes, "ClothingPopulateGrid", done, left);
                Point(mc, "CASHairEx", "PopulateTypesGrid", new Type[] { typeof(CASHair) }, "HairPopulateTypesGrid", done, left);
                Point(mc, "CASHairEx", "InitialPopulate", new Type[] { typeof(CASHair) }, "HairInitialPopulate", done, left);
                Point(mc, "CASHairEx", "OnTypesGridItemClicked", new Type[] { typeof(WindowBase), typeof(ItemGridCellClickEvent) }, "HairTileClicked", done, left);
                Point(mc, "CASMakeupEx", "PopulatePartsGrid", new Type[] { typeof(CASMakeup), typeof(BodyTypes) }, "MakeupPopulatePartsGrid", done, left);
                Point(mc, "CASMakeupEx", "OnGridPartsClick", new Type[] { typeof(ItemGrid), typeof(ItemGridCellClickEvent) }, "MakeupTileClicked", done, left);
                Point(mc, "CASEyebrowsEx", "PopulateEyebrowGrid", Type.EmptyTypes, "EyebrowsPopulate", done, left);
                State = "found: " + done.Count + " method(s) use Better CAS's catalogs (" + string.Join(", ", done.ToArray()) + ")"
                    + (left.Count > 0 ? "; left as they are: " + string.Join(", ", left.ToArray()) : string.Empty);
                if (left.Count > 0)
                {
                    BetterCASLog.Info("BetterCASMasterController", "methods of this MasterController version left as they are: " + string.Join(", ", left.ToArray()));
                }
            }
            catch (Exception bcError)
            {
                sDone = true;
                State = "error: " + bcError.GetType().Name;
                BetterCASLog.Error("BetterCASMasterController.Install", bcError);
            }
        }

        // Is MasterController installed? Asked at the opening of a screen, never on a frame.
        // Its CASBase (the class that moves buttons of the game's screens) is with its Sims
        // options, not in Space with the screens.
        internal static bool Present
        {
            get { return Find("NRaas.MasterControllerSpace.Sims.CASBase") != null; }
        }

        private static Type Find(string name)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(name, false);
                if (type != null)
                {
                    return type;
                }
            }
            return null;
        }

        // The Sim whose Create-a-Sim MasterController opened (its "Edit in CAS"): it gives the
        // Sim its new type itself afterwards. false without MasterController.
        private static bool sEditedSimSought;
        private static FieldInfo sEditedSimField;    // CASBase.sLastSim

        internal static bool IsEditing(SimDescription sim)
        {
            try
            {
                if (!sEditedSimSought)
                {
                    sEditedSimSought = true;
                    Type type = Find(Space + "CASBase");
                    sEditedSimField = type != null ? type.GetField("sLastSim", AnyStatic) : null;
                }
                return sEditedSimField != null && sim != null && ReferenceEquals(sEditedSimField.GetValue(null), sim);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMasterController.IsEditing", bcError);
                return false;
            }
        }

        private static void Point(Assembly mc, string typeName, string method, Type[] parameters, string ours, List<string> done, List<string> left)
        {
            string label = typeName + "." + method;
            try
            {
                Type type = mc.GetType(Space + typeName, false);
                MethodInfo theirs = type != null ? type.GetMethod(method, AnyStatic, null, parameters, null) : null;
                MethodInfo mine = typeof(BetterCASMasterController).GetMethod(ours, AnyStatic, null, parameters, null);
                if (theirs == null || mine == null || theirs.ReturnType != mine.ReturnType)
                {
                    left.Add(label);
                    return;
                }
                MonoPatcher.ReplaceMethod(theirs, mine);
                done.Add(label);
            }
            catch (Exception bcError)
            {
                left.Add(label);
                BetterCASLog.Error("BetterCASMasterController.Point (" + label + ")", bcError);
            }
        }

        // ============================================== the hairstyles MasterController keeps

        // 'fromGame': the hairstyles and hats the game has for this Sim, for the outfit
        // categories 'categories' (0: the ones of the outfit on screen, as the game's
        // GetVisibleCASParts(BodyTypes)). Given back as it is when it has any. Empty with
        // MasterController there: its own list for the same Sim and categories.
        internal static ArrayList WithHair(ArrayList fromGame, uint categories)
        {
            if (sHairPartsMethod == null || (fromGame != null && fromGame.Count > 0))
            {
                return fromGame;
            }
            try
            {
                CASLogic logic = CASLogic.GetSingleton();
                if (logic == null || (BuilderField != null && BuilderField.GetValue(logic) == null))
                {
                    // No Sim in Create-a-Sim yet (the loading screen can ask that early):
                    // MasterController reads the Sim's age without looking, the game does not.
                    return fromGame;
                }
                if (sHairKeptMethod != null && BetterCASCall.Invoke(sHairKeptMethod, null, null) == null)
                {
                    // Not filled yet (the first Create-a-Sim of the session, while it loads):
                    // MasterController's method reads it without looking.
                    return fromGame;
                }
                if (categories == 0U)
                {
                    categories = logic.GetForgivingCategoryMask(logic.OutfitCategory);
                }
                IEnumerable theirs = BetterCASCall.Invoke(sHairPartsMethod, null,
                    new object[] { logic, BodyTypes.Hair, categories }) as IEnumerable;
                if (theirs == null)
                {
                    return fromGame;
                }
                ArrayList parts = new ArrayList();
                foreach (object wrapped in theirs)
                {
                    if (wrapped == null)
                    {
                        continue;
                    }
                    if (sWrappedPartField == null)
                    {
                        sWrappedPartField = wrapped.GetType().GetField("mPart",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (sWrappedPartField == null)
                        {
                            sHairPartsMethod = null;   // another MasterController: not asked again
                            BetterCASLog.Info("BetterCASMasterController", "hairstyles of this MasterController version cannot be read");
                            return fromGame;
                        }
                    }
                    object part = sWrappedPartField.GetValue(wrapped);
                    if (part is CASPart)
                    {
                        parts.Add(part);
                    }
                }
                return parts;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMasterController.WithHair", bcError);
                return fromGame;
            }
        }

        // ============================================== what MasterController's methods now do
        // Each one is called by MasterController's code in place of its own: never throws.

        public static bool ClothingPopulateGrid()
        {
            try
            {
                CASClothingCategory category = ClothingSingletonField != null ? ClothingSingletonField.GetValue(null) as CASClothingCategory : null;
                if (category == null)
                {
                    return false;
                }
                CASClothingCategoryPatch.PopulateForOtherMod(category);
                return true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMasterController.ClothingPopulateGrid", bcError);
                return false;
            }
        }

        public static void HairPopulateTypesGrid(CASHair ths)
        {
            try
            {
                CASHairPatch_Pagination.RebuildForOtherMod(ths);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMasterController.HairPopulateTypesGrid", bcError);
            }
        }

        public static void HairInitialPopulate(CASHair ths)
        {
            // The game's own panel set-up has just built Better CAS's catalog, in the hair type of
            // the worn part (hat or hair), as MasterController would have chosen it. The game
            // hid the Hair and Hats buttons if it had no hairstyle in its list (see the top):
            // MasterController's own step shows them again, and Better CAS centers them.
            if (ths == null)
            {
                return;
            }
            try
            {
                if (sHairButtonsMethod != null)
                {
                    BetterCASCall.Invoke(sHairButtonsMethod, null, new object[] { ths });
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMasterController.HairInitialPopulate", bcError);
            }
            try
            {
                CASHairPatch_Pagination.AfterOtherModButtons(ths);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMasterController.HairInitialPopulate (catalog)", bcError);
            }
        }

        public static void HairTileClicked(WindowBase sender, ItemGridCellClickEvent itemClicked)
        {
            try
            {
                ItemGrid grid = sender as ItemGrid;
                CASHair controller = null;
                for (WindowBase w = sender; w != null && controller == null; w = w.Parent)
                {
                    controller = w as CASHair;
                }
                if (controller == null && HairSingletonField != null)
                {
                    controller = HairSingletonField.GetValue(null) as CASHair;
                }
                CASHairPatch_Pagination.ClickTile(controller, grid, itemClicked);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMasterController.HairTileClicked", bcError);
            }
        }

        public static void MakeupPopulatePartsGrid(CASMakeup ths, BodyTypes category)
        {
            try
            {
                CASMakeupPatch_Pagination_RemoveAll.PopulateBetterPartsGrid(ths, category);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMasterController.MakeupPopulatePartsGrid", bcError);
            }
        }

        public static void MakeupTileClicked(ItemGrid sender, ItemGridCellClickEvent args)
        {
            try
            {
                CASMakeup controller = null;
                for (WindowBase w = sender; w != null && controller == null; w = w.Parent)
                {
                    controller = w as CASMakeup;
                }
                if (controller == null && MakeupSingletonField != null)
                {
                    controller = MakeupSingletonField.GetValue(null) as CASMakeup;
                }
                CASMakeupMultiMakeupPatch.ClickTile(controller, args);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMasterController.MakeupTileClicked", bcError);
            }
        }

        public static void EyebrowsPopulate()
        {
            try
            {
                CASEyebrows panel = EyebrowsSingletonField != null ? EyebrowsSingletonField.GetValue(null) as CASEyebrows : null;
                if (panel != null)
                {
                    BetterCASFacePanels.FillEyebrows(panel);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMasterController.EyebrowsPopulate", bcError);
            }
        }
    }
}
