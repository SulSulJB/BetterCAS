// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Multiple makeup: several makeups of the same type can be worn together
     * (two eyeshadows, two lipsticks, several costume makeups...).
     *
     * For the player:
     *   - click a makeup that is not worn: it is ADDED on top of the others and
     *     becomes the "active layer" (the colors and the opacity slider edit it);
     *   - click a worn makeup that is not the active layer: it becomes the active layer;
     *   - click the active layer again: only that makeup is removed;
     *   - "None" and "Remove all makeup" remove every makeup, like before;
     *   - costume makeup: click a colored cell to take that costume off.
     *
     * The stacking itself and the Undo safety are shared with the multiple
     * accessories (BetterCASMultiAccessory.cs asks IsLayered below): EA only removes
     * the worn makeup of a type in CASLogic.RemoveSlotParts, and that method can only
     * be replaced once.
     */
    internal static class MultiMakeupSlots
    {
        // The worn layer the player is editing, per makeup type.
        private static readonly Dictionary<BodyTypes, ResourceKey> sActiveLayer = new Dictionary<BodyTypes, ResourceKey>();

        public static bool IsLayered(BodyTypes slot)
        {
            switch (slot)
            {
                case BodyTypes.FirstFace:   // lipstick of the makeup screen (BodyTypes.Lipstick has the same value)
                case BodyTypes.EyeShadow:
                case BodyTypes.EyeLiner:
                case BodyTypes.Blush:
                case BodyTypes.CostumeMakeup:
                    return true;
                default:
                    return false;
            }
        }

        public static void SetActive(CASPart part)
        {
            if (part.Key != ResourceKey.kInvalidResourceKey && IsLayered(part.BodyType))
            {
                sActiveLayer[part.BodyType] = part.Key;
            }
        }

        public static void ClearActive(BodyTypes type)
        {
            sActiveLayer.Remove(type);
        }

        // The layer EA's makeup screen should work on: the active layer if it is still
        // worn, otherwise the last one worn. Other types: the first worn part, like EA.
        public static CASPart GetActivePart(BodyTypes type)
        {
            return GetActivePart(type, ResourceKey.kInvalidResourceKey);
        }

        // Same, ignoring a part that is being removed.
        public static CASPart GetActivePart(BodyTypes type, ResourceKey ignored)
        {
            CASPart result = default(CASPart);
            List<CASPart> worn = Responder.Instance != null && Responder.Instance.CASModel != null
                ? Responder.Instance.CASModel.GetWornParts(type) : null;
            if (worn == null)
            {
                return result;
            }

            ResourceKey active;
            bool hasActive = IsLayered(type) && sActiveLayer.TryGetValue(type, out active) && active != ignored;
            for (int i = 0; i < worn.Count; i++)
            {
                if (worn[i].Key == ResourceKey.kInvalidResourceKey || worn[i].Key == ignored)
                {
                    continue;
                }
                if (!IsLayered(type))
                {
                    return worn[i];
                }
                result = worn[i];   // layered: the last one, unless the active one is found
                if (hasActive && worn[i].Key == sActiveLayer[type])
                {
                    return worn[i];
                }
            }
            return result;
        }

        public static bool IsWorn(BodyTypes type, ResourceKey key, out CASPart wornPart)
        {
            wornPart = default(CASPart);
            List<CASPart> worn = Responder.Instance.CASModel.GetWornParts(type);
            if (worn != null)
            {
                foreach (CASPart part in worn)
                {
                    if (part.Key == key)
                    {
                        wornPart = part;
                        return true;
                    }
                }
            }
            return false;
        }
    }

    // EA's makeup screen, made layer-aware.
    // Separate patch class: it does not replace the methods of CASMakeupPatch_Pagination_RemoveAll.
    [TypePatch(typeof(CASMakeup))]
    public class CASMakeupMultiMakeupPatch
    {
        // Replaces EA CASMakeup.GetWornPart(BodyTypes). EA uses it for the colors, the
        // opacity slider and the presets: they now follow the active layer.
        private CASPart GetWornPart(BodyTypes type)
        {
            CASPart part = MultiMakeupSlots.GetActivePart(type);
            if (part.Key == ResourceKey.kInvalidResourceKey)
            {
                return MultiMakeupUI.InvalidPart((CASMakeup)(object)this);
            }
            return part;
        }

        // Replaces EA CASMakeup.OnGridPartsClick (normal makeup catalog).
        // A right-click hides the tile (HideList); a left click is the multi-layer logic.
        private void OnGridPartsClick(ItemGrid sender, ItemGridCellClickEvent args)
        {
            ClickTile((CASMakeup)(object)this, args);
        }

        // A click on a makeup tile, from the game's grid or another mod's handler of it
        // (NRaas MasterController, BetterCASMasterController).
        internal static void ClickTile(CASMakeup controller, ItemGridCellClickEvent args)
        {
            if (controller == null)
            {
                return;
            }
            if (args.mButton == MouseKeys.kMouseRight)
            {
                CASMakeupPatch_Pagination_RemoveAll.HideClickedMakeup(args);
                return;
            }
            if (!(args.mTag is CASPart))
            {
                return;
            }
            try
            {
                HandlePartClick(controller, (CASPart)args.mTag);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiMakeup.OnGridPartsClick", bcError);
                // Never break the catalog: the click is simply ignored.
            }
        }

        private static void HandlePartClick(CASMakeup controller, CASPart clicked)
        {
            ICASModel model = Responder.Instance.CASModel;
            BodyTypes category = CASMakeup.sCategory;
            if (clicked.Key == MultiMakeupUI.InvalidPart(controller).Key)
            {
                // "None": every makeup of this type goes, like EA did with a single one.
                List<CASPart> worn = model.GetWornParts(category);
                if (worn != null)
                {
                    foreach (CASPart part in new List<CASPart>(worn))
                    {
                        model.RequestRemoveCASPart(part);
                    }
                }
                MultiMakeupSlots.ClearActive(category);
            }
            else
            {
                CASPart wornPart;
                if (MultiMakeupSlots.IsWorn(clicked.BodyType, clicked.Key, out wornPart))
                {
                    if (MultiMakeupSlots.GetActivePart(clicked.BodyType).Key == clicked.Key)
                    {
                        // Second click on the active layer: remove only this one.
                        model.RequestRemoveCASPart(wornPart);
                    }
                    else
                    {
                        // First click on a worn layer: edit this one.
                        MultiMakeupSlots.SetActive(wornPart);
                        MultiMakeupUI.ShowLayer(controller, wornPart);
                    }
                }
                else
                {
                    // Not worn: add it on top of the others.
                    MultiMakeupSlots.SetActive(clicked);
                    model.RequestAddCASPart(clicked, false);
                }
            }

            Audio.StartSound("ui_tertiary_button");
        }

        // Replaces EA CASMakeup.OnPartAdded: same as EA, and the new makeup becomes the
        // active layer. Costume rows also get their marks refreshed.
        private void OnPartAdded(CASPart part)
        {
            CASMakeup controller = (CASMakeup)(object)this;
            MultiMakeupSlots.SetActive(part);

            if (part.BodyType == BodyTypes.CostumeMakeup)
            {
                MultiMakeupUI.SetButtonEnabled(controller, MultiMakeupUI.ButtonDesignCostumeField, true);
                MultiMakeupUI.RefreshCostumeRows(controller);
                return;
            }
            if (part.BodyType == CASMakeup.sCategory)
            {
                MultiMakeupUI.ShowLayer(controller, part);
            }
        }

        // Replaces EA CASMakeup.RemoveItem (costume rows: click on a worn costume). EA
        // removes every worn part of the type; a layered type now loses only the clicked one.
        public void RemoveItem(BodyTypes partType)
        {
            CASMakeup controller = (CASMakeup)(object)this;
            ICASModel model = Responder.Instance.CASModel;
            List<CASPart> worn = model.GetWornParts(partType);

            CASPart clicked = CASClothingCategoryMultiAccessoryPatch.ClickedTarget;
            if (MultiMakeupSlots.IsLayered(partType)
                && CASClothingCategoryMultiAccessoryPatch.ClickedTargetValid
                && clicked.BodyType == partType)
            {
                // The player clicked a cell: take off exactly that one. A face paint clicked
                // again before the game had put it on (not in the worn list yet) is taken off
                // right after it is put on; the others stay (they all went before, the new one
                // then replacing them).
                bool removed = false;
                if (worn != null)
                {
                    foreach (CASPart part in new List<CASPart>(worn))
                    {
                        if (part.Key == clicked.Key)
                        {
                            model.RequestRemoveCASPart(part);
                            removed = true;
                        }
                    }
                }
                if (!removed && CASClothingCategoryMultiAccessoryPatch.ClickedTargetQueued)
                {
                    model.RequestRemoveCASPart(clicked);
                }
                if (removed && worn.Count == 1)
                {
                    MultiMakeupSlots.ClearActive(partType);   // the last one of the type
                }
            }
            else if (worn != null && worn.Count > 0)
            {
                foreach (CASPart part in new List<CASPart>(worn))
                {
                    model.RequestRemoveCASPart(part);
                }
                MultiMakeupSlots.ClearActive(partType);
            }

            MultiMakeupUI.ClearCurrentPreset(controller);
            MultiMakeupUI.UpdateCostumePresetState(controller);
            Audio.StartSound("ui_tertiary_button");
        }
    }

    // Small helpers on EA's private makeup members (reflection, read once).
    internal static class MultiMakeupUI
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        internal static readonly FieldInfo ButtonDesignCostumeField = typeof(CASMakeup).GetField("mButtonDesignCostume", InstanceFlags);
        private static readonly FieldInfo ButtonColorField = typeof(CASMakeup).GetField("mButtonColor", InstanceFlags);
        private static readonly FieldInfo ButtonFilterField = typeof(CASMakeup).GetField("mButtonFilter", InstanceFlags);
        private static readonly FieldInfo InvalidPartField = typeof(CASMakeup).GetField("kInvalidCASPart", InstanceFlags);
        private static readonly FieldInfo GridCostumePartsField = typeof(CASMakeup).GetField("mGridCostumeParts", InstanceFlags);
        private static readonly FieldInfo CurrentPresetField = typeof(CASMakeup).GetField("mCurrentPreset", InstanceFlags);
        private static readonly MethodInfo PopulatePresetsGridMethod = typeof(CASMakeup).GetMethod("PopulatePresetsGrid", InstanceFlags, null,
            new Type[] { typeof(BodyTypes), typeof(CASPart), typeof(bool) }, null);

        // EA's "no makeup" part (the "None" tile).
        public static CASPart InvalidPart(CASMakeup controller)
        {
            object value = InvalidPartField != null && controller != null ? InvalidPartField.GetValue(controller) : null;
            if (value is CASPart)
            {
                return (CASPart)value;
            }
            return default(CASPart);
        }

        // Shows the colors / presets of one layer (what EA does after adding a makeup)
        // and lights its tile in the catalog.
        public static void ShowLayer(CASMakeup controller, CASPart part)
        {
            try
            {
                Button filter = ButtonFilterField != null ? ButtonFilterField.GetValue(controller) as Button : null;
                if (PopulatePresetsGridMethod != null)
                {
                    BetterCASCall.Invoke(PopulatePresetsGridMethod, controller, new object[] { CASMakeup.sCategory, part, filter != null && filter.Selected });
                }
                SetButtonEnabled(controller, ButtonColorField, true);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiMakeup.ShowLayer", bcError);
                // Cosmetic only.
            }
            CASMakeupPatch_Pagination_RemoveAll.SelectActiveLayerTile();
        }

        public static void SetButtonEnabled(CASMakeup controller, FieldInfo field, bool enabled)
        {
            WindowBase button = field != null && controller != null ? field.GetValue(controller) as WindowBase : null;
            if (button != null)
            {
                button.Enabled = enabled;
            }
        }

        public static void ClearCurrentPreset(CASMakeup controller)
        {
            try
            {
                if (CurrentPresetField != null && controller != null)
                {
                    CurrentPresetField.SetValue(controller, null);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiMakeup.ClearCurrentPreset", bcError);
            }
        }

        public static void UpdateCostumePresetState(CASMakeup controller)
        {
            try
            {
                // Direct call: invoking the replaced EA method through reflection fails
                // in the game ("invalid target").
                CASMakeupPatch_Pagination_RemoveAll.UpdateCostumePresetStateOf(controller);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiMakeup.UpdateCostumePresetState", bcError);
            }
        }

        // Every worn costume keeps its colored cell.
        public static void RefreshCostumeRows(CASMakeup controller)
        {
            try
            {
                ItemGrid grid = GridCostumePartsField != null ? GridCostumePartsField.GetValue(controller) as ItemGrid : null;
                if (grid == null || grid.Items == null)
                {
                    return;
                }
                foreach (ItemGridCellItem cell in grid.Items)
                {
                    CASClothingRow row = cell.mWin as CASClothingRow;
                    if (row != null)
                    {
                        CASClothingRowDenseAccessoryPatch.RefreshStates(row);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiMakeup.RefreshCostumeRows", bcError);
                // Cosmetic only.
            }
        }
    }
}
