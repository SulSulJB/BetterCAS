// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Multiple accessories: several accessories of the same type can be worn
     * together (several necklaces, rings, bracelets...).
     *
     * Three parts:
     *   1. CASLogic.RemoveSlotParts: adding an accessory no longer removes the
     *      ones already worn in that slot.
     *   2. Undo safety: when EA removes one accessory and also wipes the other
     *      layers of that slot, those other layers are put back. Only with what
     *      was worn in THIS outfit of THIS Sim: the remembered list is dropped as
     *      soon as the Sim, the outfit category or the outfit number changes
     *      (EA loads another outfit in the same SimBuilder, without any event).
     *   3. CASClothingCategory.RemoveItem: clicking an active accessory in the
     *      catalog removes only THAT accessory, not every one in the slot.
     */
    internal static class MultiAccessorySlots
    {
        // Slots where several accessories can be stacked: every accessory type
        // the game knows (EA's own list), plus the ones below to be safe.
        public static bool IsLayered(BodyTypes slot)
        {
            if (BodyTypeCategoryUtils.IsTypeAccessory(slot) || MultiMakeupSlots.IsLayered(slot))
            {
                return true;
            }
            switch (slot)
            {
                case BodyTypes.Necklace:
                case BodyTypes.NoseRing:
                case BodyTypes.Earrings:
                case BodyTypes.Glasses:
                case BodyTypes.Bracelet:
                case BodyTypes.Ring:
                case BodyTypes.WeddingRing:
                case BodyTypes.LeftEarring:
                case BodyTypes.RightEarring:
                case BodyTypes.Armband:
                case BodyTypes.Gloves:
                case BodyTypes.Socks:
                case BodyTypes.LeftGarter:
                case BodyTypes.RightGarter:
                    return true;
                default:
                    return false;
            }
        }

        public static bool Contains(List<CASPart> parts, CASPart wanted)
        {
            if (parts == null)
            {
                return false;
            }
            foreach (CASPart part in parts)
            {
                if (part.Key == wanted.Key)
                {
                    return true;
                }
            }
            return false;
        }
    }

    // Parts 1 and 2: stacking + undo safety.
    [TypePatch(typeof(CASLogic))]
    public class CASLogicMultiAccessoryPatch
    {
        private sealed class WornSnapshot
        {
            public CASPart Part;
            public string Preset;

            public WornSnapshot(CASPart part, string preset)
            {
                Part = part;
                Preset = preset;
            }
        }

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo BuilderField = typeof(CASLogic).GetField("mBuilder", InstanceFlags);
        private static readonly MethodInfo ExecuteAddPartMethod = typeof(CASLogic).GetMethod(
            "ExecuteAddPart", InstanceFlags, null, new Type[] { typeof(CASPart) }, null);
        private static readonly MethodInfo ApplyPresetMethod = typeof(CASLogic).GetMethod(
            "ExecuteApplyPresetStringToPart", InstanceFlags, null, new Type[] { typeof(CASPart), typeof(string) }, null);

        private static CASLogic sObservedLogic;
        private static SimBuilder sObservedBuilder;
        private static readonly Dictionary<BodyTypes, List<WornSnapshot>> sKnown = new Dictionary<BodyTypes, List<WornSnapshot>>();
        private static bool sRestoring;

        // The Sim and outfit sKnown was taken from.
        private static object sKnownSim;
        private static OutfitCategories sKnownCategory = OutfitCategories.None;
        private static int sKnownIndex = -1;

        // Replaces EA CASLogic.RemoveSlotParts: layered slots keep what is already worn.
        public void RemoveSlotParts(BodyTypes slotType)
        {
            try
            {
                CASLogic logic = (CASLogic)(object)this;

                if (MultiAccessorySlots.IsLayered(slotType))
                {
                    Observe(logic);
                    RefreshKnown(slotType);
                    return;
                }

                List<CASPart> existing = logic.GetWornParts(slotType);
                if (existing != null && existing.Count > 0)
                {
                    logic.RequestRemovePart(existing[0]);
                }
            }
            catch (Exception bcError)
            {
                // EA calls this in the middle of its own add: an error here must not stop it.
                BetterCASLog.Error("BetterCASMultiAccessory.RemoveSlotParts", bcError);
            }
        }

        private static void Observe(CASLogic logic)
        {
            if (logic == null || ReferenceEquals(logic, sObservedLogic))
            {
                return;
            }

            if (sObservedLogic != null)
            {
                sObservedLogic.OnCASPartAdded -= OnPartAdded;
                sObservedLogic.OnCASPartRemoved -= OnPartRemoved;
                sObservedLogic.OnPresetAppliedToPart -= OnPresetApplied;
            }

            sKnown.Clear();
            sObservedLogic = logic;
            sObservedBuilder = CurrentBuilder();
            logic.OnCASPartAdded += OnPartAdded;
            logic.OnCASPartRemoved += OnPartRemoved;
            logic.OnPresetAppliedToPart += OnPresetApplied;
        }

        private static SimBuilder CurrentBuilder()
        {
            return BuilderField != null && sObservedLogic != null ? BuilderField.GetValue(sObservedLogic) as SimBuilder : null;
        }

        // Remembers what is worn in a layered slot (part + preset).
        private static void RefreshKnown(BodyTypes slotType)
        {
            if (!MultiAccessorySlots.IsLayered(slotType) || sRestoring || sObservedLogic == null)
            {
                return;
            }
            List<CASPart> worn = sObservedLogic.GetWornParts(slotType);
            if (worn == null)
            {
                return;
            }

            // A new SimBuilder, Sim or outfit: what was remembered belongs to another outfit.
            SimBuilder builder = CurrentBuilder();
            if (!ReferenceEquals(builder, sObservedBuilder) || !SameOutfit())
            {
                sKnown.Clear();
                sObservedBuilder = builder;
                StampOutfit();
            }

            List<WornSnapshot> now = new List<WornSnapshot>();
            foreach (CASPart part in worn)
            {
                string preset = null;
                if (builder != null)
                {
                    try
                    {
                        preset = builder.GetDesignPresetString(part);
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("BetterCASMultiAccessory.RefreshKnown", bcError);
                        // Keep the part even if its preset cannot be read.
                    }
                }
                now.Add(new WornSnapshot(part, preset));
            }
            sKnown[slotType] = now;
        }

        private static bool SameOutfit()
        {
            try
            {
                return sObservedLogic != null
                    && ReferenceEquals(sObservedLogic.CurrentSimDescription, sKnownSim)
                    && sObservedLogic.OutfitCategory == sKnownCategory
                    && sObservedLogic.OutfitIndex == sKnownIndex;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.SameOutfit", bcError);
                return false;
            }
        }

        private static void StampOutfit()
        {
            try
            {
                sKnownSim = sObservedLogic != null ? sObservedLogic.CurrentSimDescription : null;
                sKnownCategory = sObservedLogic != null ? sObservedLogic.OutfitCategory : OutfitCategories.None;
                sKnownIndex = sObservedLogic != null ? sObservedLogic.OutfitIndex : -1;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.StampOutfit", bcError);
                sKnownSim = null;
                sKnownCategory = OutfitCategories.None;
                sKnownIndex = -1;
            }
        }

        // Called right before BetterCAS asks EA to take an accessory off (catalog click,
        // Quick Remove): remembers what this outfit wears in that slot, so the undo safety
        // knows it even when nothing was added since the outfit was loaded.
        internal static void BeforeRemoval(BodyTypes slotType)
        {
            try
            {
                if (!MultiAccessorySlots.IsLayered(slotType))
                {
                    return;
                }
                Observe(CASLogic.GetSingleton());
                RefreshKnown(slotType);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.BeforeRemoval", bcError);
            }
        }

        // The game's events (CASLogic): an error is written down, never thrown back into EA's
        // add / remove.
        private static void OnPartAdded(CASPart part)
        {
            try
            {
                RefreshKnown(part.BodyType);
                // The part is really worn now: show its remove arrow. Only for the parts the
                // catalog shows as accessories: for any other part (hair, a top...) the rows
                // were refreshed ten times a second for three seconds or more, while the lit
                // cell of those rows is the row's selected one, which EA sets itself.
                if (AccessoryArrowRefresh.Follows(part.BodyType))
                {
                    AccessoryArrowRefresh.Request("added");
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.OnPartAdded", bcError);
            }
        }

        private static void OnPresetApplied(CASPart part, string preset)
        {
            try
            {
                RefreshKnown(part.BodyType);
                if (!AccessoryArrowRefresh.Follows(part.BodyType))
                {
                    return;
                }
                // Other colors put on this accessory (Undo, Create-a-Style...): the cell the
                // player clicked for it no longer shows what is worn. Not while the undo
                // safety below puts back what was worn: those are the same colors.
                if (!sRestoring)
                {
                    AccessoryArrowRefresh.PresetApplied(part, preset);
                }
                // The colors / design are applied last: the arrow compares them.
                AccessoryArrowRefresh.Request("colors");
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.OnPresetApplied", bcError);
            }
        }

        // Starts listening to the CAS (parts added / removed) as soon as a
        // catalog is shown, not only after the first accessory change.
        internal static void EnsureObserved()
        {
            try
            {
                Observe(CASLogic.GetSingleton());
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.EnsureObserved", bcError);
            }
        }

        // Create-a-Sim is closing (CASClothingCategoryPatch.BetterStopBackgroundWork, called
        // by BetterCASMemory): its CASLogic (a new one is made for each Create-a-Sim), its Sim
        // builder and what was remembered of its outfits are let go, instead of being kept
        // in the world until the next Create-a-Sim. That one is observed afresh.
        internal static void BetterForgetSession()
        {
            try
            {
                if (sObservedLogic != null)
                {
                    sObservedLogic.OnCASPartAdded -= OnPartAdded;
                    sObservedLogic.OnCASPartRemoved -= OnPartRemoved;
                    sObservedLogic.OnPresetAppliedToPart -= OnPresetApplied;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.BetterForgetSession", bcError);
            }
            sObservedLogic = null;
            sObservedBuilder = null;
            sKnown.Clear();
            sKnownSim = null;
            sKnownCategory = OutfitCategories.None;
            sKnownIndex = -1;
        }

        // Runs AFTER EA removed the part. If EA also wiped other layers of the
        // slot (e.g. during Undo), put those other layers back.
        private static void OnPartRemoved(CASPart removed)
        {
            try
            {
                RestoreOtherLayers(removed);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.OnPartRemoved", bcError);
            }
        }

        private static void RestoreOtherLayers(CASPart removed)
        {
            // The part is really gone now: hide its remove arrow.
            if (AccessoryArrowRefresh.Follows(removed.BodyType))
            {
                AccessoryArrowRefresh.Request("removed");
            }

            if (sRestoring || sObservedLogic == null || !MultiAccessorySlots.IsLayered(removed.BodyType))
            {
                return;
            }

            List<WornSnapshot> before;
            bool canRestore = ReferenceEquals(CurrentBuilder(), sObservedBuilder)   // same outfit context
                && SameOutfit()                                                      // same Sim and outfit
                && sKnown.TryGetValue(removed.BodyType, out before)
                && before != null && before.Count >= 2
                && WasTracked(before, removed)
                && CurrentBuilder() != null && ExecuteAddPartMethod != null;

            if (canRestore)
            {
                sRestoring = true;
                try
                {
                    foreach (WornSnapshot old in sKnown[removed.BodyType])
                    {
                        if (old.Part.Key == removed.Key
                            || MultiAccessorySlots.Contains(sObservedLogic.GetWornParts(removed.BodyType), old.Part))
                        {
                            continue;
                        }

                        // EA's internal add: does NOT create a new Undo step.
                        try
                        {
                            BetterCASCall.Invoke(ExecuteAddPartMethod, sObservedLogic, new object[] { old.Part });
                            if (!string.IsNullOrEmpty(old.Preset) && ApplyPresetMethod != null)
                            {
                                BetterCASCall.Invoke(ApplyPresetMethod, sObservedLogic, new object[] { old.Part, old.Preset });
                            }
                        }
                        catch (Exception bcError)
                        {
                            BetterCASLog.Error("BetterCASMultiAccessory.OnPartRemoved", bcError);
                            // No retry and no new CAS step.
                        }
                    }
                }
                finally
                {
                    sRestoring = false;
                }
            }

            RefreshKnown(removed.BodyType);
        }

        private static bool WasTracked(List<WornSnapshot> before, CASPart removed)
        {
            foreach (WornSnapshot snapshot in before)
            {
                if (snapshot.Part.Key == removed.Key)
                {
                    return true;
                }
            }
            return false;
        }
    }

    // Part 3: clicking an active accessory removes only that one.
    // Separate patch class: it does not replace CASClothingCategoryPatch's methods.
    [TypePatch(typeof(CASClothingCategory))]
    public class CASClothingCategoryMultiAccessoryPatch
    {
        // Set by the catalog cell click just before RemoveItem, cleared right after.
        internal static CASPart ClickedTarget;
        internal static bool ClickedTargetValid;

        // True when the clicked accessory was put on a moment ago and the game has not
        // applied it yet: the game runs requests in order, so the removal is queued too.
        internal static bool ClickedTargetQueued;

        // Replaces EA CASClothingCategory.RemoveItem(BodyTypes), which removes
        // EVERY worn part of the type (RemoveAllPartsOfType).
        public void RemoveItem(BodyTypes partType)
        {
            try
            {
                RemoveItemOfType((CASClothingCategory)(object)this, partType);
            }
            catch (Exception bcError)
            {
                // A click of the catalog: written down, the click then does nothing.
                BetterCASLog.Error("BetterCASMultiAccessory.RemoveItem", bcError);
            }
        }

        // The work of RemoveItem above (static, the catalog given, like this class's other helpers).
        private static void RemoveItemOfType(CASClothingCategory controller, BodyTypes partType)
        {
            ICASModel model = Responder.Instance.CASModel;
            if (model == null)
            {
                return;
            }

            List<CASPart> worn = model.GetWornParts(partType);
            CASLogicMultiAccessoryPatch.BeforeRemoval(partType);

            // The player clicked a cell: take off exactly that accessory and nothing else,
            // whatever else is worn and whatever order things were put on in.
            if (ClickedTargetValid && ClickedTarget.BodyType == partType && MultiAccessorySlots.IsLayered(partType))
            {
                bool removed = false;
                if (worn != null)
                {
                    // Every worn entry of this accessory (normally exactly one).
                    foreach (CASPart part in new List<CASPart>(worn))
                    {
                        if (part.Key == ClickedTarget.Key)
                        {
                            model.RequestRemoveCASPart(part);
                            removed = true;
                        }
                    }
                }
                if (!removed && ClickedTargetQueued)
                {
                    // Put on a moment ago and not applied yet: remove it right after.
                    model.RequestRemoveCASPart(ClickedTarget);
                }
                Audio.StartSound("ui_tertiary_button");
                return;
            }

            if (worn == null || worn.Count == 0)
            {
                Audio.StartSound("ui_tertiary_button");
                return;
            }

            if (!MultiAccessorySlots.IsLayered(partType) || worn.Count == 1)
            {
                // Same as EA.
                foreach (CASPart part in new List<CASPart>(worn))
                {
                    model.RequestRemoveCASPart(part);
                }
            }
            else
            {
                CASPart target;
                if (ClickedTargetValid && ClickedTarget.BodyType == partType && MultiAccessorySlots.Contains(worn, ClickedTarget))
                {
                    // The exact cell the player clicked (its remove arrow).
                    target = ClickedTarget;
                }
                else if (!TryFindSelectedWornPart(controller, partType, worn, out target))
                {
                    // Rows that do not expose their selected part: the last one added.
                    target = worn[worn.Count - 1];
                }
                // Exactly ONE undoable removal.
                model.RequestRemoveCASPart(target);
            }

            Audio.StartSound("ui_tertiary_button");
        }

        // ---------------------------------------------------------------- Create-a-Style

        private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo CurrentPartField = typeof(CASClothingCategory).GetField("mCurrentPart", MemberFlags);
        private static readonly FieldInfo InvalidPartField = typeof(CASClothingCategory).GetField("mInvalidCASPart", MemberFlags);
        private static readonly FieldInfo AccessoryCategoriesField = typeof(CASClothingCategory).GetField("mAccessoryCategories", MemberFlags);
        private static readonly FieldInfo AccessoriesSelectionField = typeof(CASClothingCategory).GetField("sAccessoriesSelection",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        // The accessory the player put on (or picked another color of) last in the catalog.
        private static CASPart sChosenAccessory;
        private static bool sChosenAccessoryValid;

        internal static void RememberChosenAccessory(CASPart part)
        {
            if (part.Key == ResourceKey.kInvalidResourceKey)
            {
                return;
            }
            sChosenAccessory = part;
            sChosenAccessoryValid = true;
        }

        // Safety limits of the multiple accessories. The game was built for one accessory
        // per type and rebuilds the whole Sim for each one put on: many accessories, or a
        // burst of quick clicks, can make it run out of memory and close. Above these, the
        // click is refused (EA's error sound).
        private const int MaxPerType = 5;
        private const int MaxTotal = 15;
        private const int MaxStillComing = 2;   // put on by a click, not applied by the game yet

        // Why the last CanPutOn said no (the player is told: BetterCASLimitNote).
        internal enum Refusal
        {
            None,
            StillComing,
            PerType,
            Total
        }

        internal static Refusal LastRefusal;

        internal static bool CanPutOn(CASPart part)
        {
            LastRefusal = Refusal.None;
            try
            {
                ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
                if (model == null || !MultiAccessorySlots.IsLayered(part.BodyType))
                {
                    return true;   // one-per-type accessories replace the one worn
                }
                if (AccessoryArrowRefresh.UnappliedAddCount(model) >= MaxStillComing)
                {
                    LastRefusal = Refusal.StillComing;
                    return false;
                }
                List<CASPart> sameType = model.GetWornParts(part.BodyType);
                if (sameType != null && sameType.Count >= MaxPerType)
                {
                    LastRefusal = Refusal.PerType;
                    return false;
                }
                int total = 0;
                List<ResourceKey> seen = new List<ResourceKey>();
                foreach (BodyTypes type in Enum.GetValues(typeof(BodyTypes)))
                {
                    if (!BodyTypeCategoryUtils.IsTypeAccessory(type))
                    {
                        continue;
                    }
                    List<CASPart> worn = model.GetWornParts(type);
                    if (worn == null)
                    {
                        continue;
                    }
                    foreach (CASPart item in worn)
                    {
                        if (!seen.Contains(item.Key))
                        {
                            seen.Add(item.Key);
                            total++;
                        }
                    }
                }
                if (total >= MaxTotal)
                {
                    LastRefusal = Refusal.Total;
                    return false;
                }
                return true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.CanPutOn", bcError);
                return true;   // never block the catalog because of the check itself
            }
        }

        // The worn accessory with the same key as this catalog part (another color of an
        // accessory already worn).
        internal static bool TryGetWornSamePart(CASPart part, out CASPart worn)
        {
            worn = default(CASPart);
            try
            {
                ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
                if (model == null || part.Key == ResourceKey.kInvalidResourceKey || !MultiAccessorySlots.IsLayered(part.BodyType))
                {
                    return false;
                }
                List<CASPart> parts = model.GetWornParts(part.BodyType);
                if (parts == null)
                {
                    return false;
                }
                foreach (CASPart candidate in parts)
                {
                    if (candidate.Key == part.Key)
                    {
                        worn = candidate;
                        return true;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.TryGetWornSamePart", bcError);
            }
            return false;
        }

        // Replaces EA CASClothingCategory.OnDesignButtonClick. Same as EA, except in the
        // accessories: Create-a-Style opens the accessory the player put on or recolored
        // last. EA opened the first accessory worn in its own type order: with a nose ring
        // and earrings, always the nose ring; with two necklaces, always the first one.
        private void OnDesignButtonClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            try
            {
                OpenDesignOnChosenPart((CASClothingCategory)(object)this);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.OnDesignButtonClick", bcError);
            }
        }

        private static void OpenDesignOnChosenPart(CASClothingCategory controller)
        {
            ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
            CASCompositorController compositor = CASCompositorController.Instance;
            if (model == null || compositor == null)
            {
                return;
            }

            BodyTypes current = CurrentPartField != null ? (BodyTypes)CurrentPartField.GetValue(controller) : BodyTypes.None;
            CASPart invalid = InvalidPart(controller);
            CASPart part = FirstWorn(model, current, invalid);

            if (current == BodyTypes.Accessories && !TryGetChosenAccessory(model, out part))
            {
                // EA: the accessory type shown, then the first one that can be designed,
                // in EA's type order.
                part = AccessoriesSelectionField != null
                    ? FirstWorn(model, (BodyTypes)(int)AccessoriesSelectionField.GetValue(null), invalid) : invalid;
                ArrayList types = AccessoryCategoriesField != null ? AccessoryCategoriesField.GetValue(controller) as ArrayList : null;
                if (!CanDesign(part, invalid) && types != null)
                {
                    foreach (object type in types)
                    {
                        part = FirstWorn(model, (BodyTypes)type, invalid);
                        if (CanDesign(part, invalid))
                        {
                            break;
                        }
                    }
                }
            }

            // EA: otherwise the top, the bottom, then the outfit.
            if (!CanDesign(part, invalid))
            {
                part = FirstWorn(model, BodyTypes.UpperBody, invalid);
                if (!CanDesign(part, invalid))
                {
                    part = FirstWorn(model, BodyTypes.LowerBody, invalid);
                    if (!CanDesign(part, invalid))
                    {
                        part = FirstWorn(model, BodyTypes.FullBody, invalid);
                    }
                }
            }

            if (part.Key != invalid.Key)
            {
                compositor.SetTargetObject((object)part);
            }
        }

        // The remembered accessory, if the Sim still wears it and it can be designed.
        private static bool TryGetChosenAccessory(ICASModel model, out CASPart part)
        {
            part = default(CASPart);
            if (!sChosenAccessoryValid)
            {
                return false;
            }
            try
            {
                List<CASPart> worn = model.GetWornParts(sChosenAccessory.BodyType);
                if (worn == null)
                {
                    return false;
                }
                foreach (CASPart wornPart in worn)
                {
                    if (wornPart.Key == sChosenAccessory.Key
                        && CompositorUtil.GetNumPatternsInPart(CompositorUtil.GetPatternsFromCASPart(wornPart)) > 0)
                    {
                        part = wornPart;
                        return true;
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.TryGetChosenAccessory", bcError);
                // EA's choice below.
            }
            return false;
        }

        private static CASPart InvalidPart(CASClothingCategory controller)
        {
            object value = InvalidPartField != null ? InvalidPartField.GetValue(controller) : null;
            if (value is CASPart)
            {
                return (CASPart)value;
            }
            CASPart part = default(CASPart);
            part.Key = ResourceKey.kInvalidResourceKey;
            return part;
        }

        // EA's GetWornPart: the first part worn of that type.
        private static CASPart FirstWorn(ICASModel model, BodyTypes type, CASPart invalid)
        {
            List<CASPart> worn = model.GetWornParts(type);
            return worn != null && worn.Count > 0 ? worn[0] : invalid;
        }

        private static bool CanDesign(CASPart part, CASPart invalid)
        {
            return part.Key != invalid.Key
                && CompositorUtil.GetNumPatternsInPart(CompositorUtil.GetPatternsFromCASPart(part)) > 0;
        }

        private static readonly MethodInfo UpdateDesignModeMethod = typeof(CASClothingCategory).GetMethod("UpdateDesignModeAvailability",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);

        // Replaces EA CASClothingCategory.OnCASPartAddedRemoved (EA only updates the
        // design-mode button). Also refreshes the remove arrows of the visible rows,
        // so every worn accessory keeps its arrow, even after an Undo or a Quick Remove.
        private void OnCASPartAddedRemoved(CASPart part)
        {
            CASClothingCategory controller = (CASClothingCategory)(object)this;
            try
            {
                if (UpdateDesignModeMethod != null)
                {
                    BetterCASCall.Invoke(UpdateDesignModeMethod, controller, null);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMultiAccessory.OnCASPartAddedRemoved", bcError);
            }

            try
            {
                if (!controller.IsAccessoryType(part.BodyType))
                {
                    return;   // nothing of an accessory to show again (a top, hair...)
                }
                // And again once the change is really applied.
                AccessoryArrowRefresh.Request("panel");
                if (controller.ContainerGrid == null || controller.ContainerGrid.Items == null)
                {
                    return;
                }
                foreach (ItemGridCellItem cell in controller.ContainerGrid.Items)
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
                BetterCASLog.Error("BetterCASMultiAccessory.OnCASPartAddedRemoved", bcError);
                // Cosmetic only.
            }
        }

        // During the click, the row's SelectedItem is still the clicked thumbnail
        // (it is reset to -1 after RemoveItem).
        private static bool TryFindSelectedWornPart(CASClothingCategory controller, BodyTypes slot, List<CASPart> worn, out CASPart part)
        {
            part = default(CASPart);
            if (controller == null || controller.ContainerGrid == null || controller.ContainerGrid.Items == null)
            {
                return false;
            }

            foreach (ItemGridCellItem cell in controller.ContainerGrid.Items)
            {
                CASClothingRow row = cell.mWin as CASClothingRow;
                if (row == null || row.SelectedItem < 0)
                {
                    continue;
                }

                object selection = row.Selection;
                CASPartPreset preset = selection as CASPartPreset;
                CASPart candidate;
                if (preset != null)
                {
                    candidate = preset.mPart;
                }
                else if (selection is CASPart)
                {
                    candidate = (CASPart)selection;
                }
                else
                {
                    continue;
                }

                if (candidate.BodyType == slot && MultiAccessorySlots.Contains(worn, candidate))
                {
                    part = candidate;
                    return true;
                }
            }
            return false;
        }
    }
}

namespace BetterCAS
{
    /*
     * What the player is told when a click on an accessory or a face paint does not put
     * one more on (a limit of BetterCASMultiAccessory, or another design of a face paint
     * already worn). Once every few seconds at most: a burst of clicks gives one note.
     */
    internal static class BetterCASLimitNote
    {
        private const int QuietMs = 4000;
        private static int sLastAt;
        private static string sLastKey;

        internal static void Refused(CASClothingCategoryMultiAccessoryPatch.Refusal why)
        {
            switch (why)
            {
                case CASClothingCategoryMultiAccessoryPatch.Refusal.StillComing:
                    Say("BetterCAS/Limits:StillComing", "BetterCAS: wait a moment, the last one is still being put on.");
                    break;
                case CASClothingCategoryMultiAccessoryPatch.Refusal.PerType:
                    Say("BetterCAS/Limits:PerType", "BetterCAS: 5 of this kind at most. Take one off to put on another.");
                    break;
                case CASClothingCategoryMultiAccessoryPatch.Refusal.Total:
                    Say("BetterCAS/Limits:Total", "BetterCAS: 15 accessories at most. Take one off to put on another.");
                    break;
            }
        }

        internal static void SameFacePaint()
        {
            Say("BetterCAS/Limits:SameFacePaint",
                "BetterCAS: this face paint is already worn, its design was changed. The same face paint cannot be worn twice.");
        }

        private static void Say(string key, string fallback)
        {
            try
            {
                int now = System.Environment.TickCount;
                if (key == sLastKey && now - sLastAt >= 0 && now - sLastAt < QuietMs)
                {
                    return;
                }
                sLastKey = key;
                sLastAt = now;
                Sims3.UI.StyledNotification.Show(new Sims3.UI.StyledNotification.Format(BetterCASText.Get(key, fallback),
                    Sims3.UI.StyledNotification.NotificationStyle.kGameMessagePositive));
            }
            catch (System.Exception bcError)
            {
                BetterCASLog.Error("BetterCASLimitNote.Say", bcError);
            }
        }
    }
}
