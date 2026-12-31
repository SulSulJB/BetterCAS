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
     * Keeps Quick Remove (and the CAS hover preview) bound whenever EA
     * activates a CAS screen.
     *
     * EA's CASController.Activate(bool) only does:
     *     if (mActivateChild != null) mActivateChild.Activate(fastTransition);
     * This patch does exactly the same, then rebinds our handlers.
     *
     * The child is called through the game's own interface (ICASUINode, private to the
     * game, so through reflection): the same call as EA's. The child's own method is the
     * fallback. Unlike BetterCASCall, a refused call is not given up for the rest of the
     * game: without it, the CAS screen that opens would never be activated.
     */
    [TypePatch(typeof(CASController))]
    public class CASControllerQuickRemoveHookPatch
    {
        private const BindingFlags InstanceFlags =
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo ActivateChildField =
            typeof(CASController).GetField("mActivateChild", InstanceFlags);

        private static readonly Type NodeType = typeof(CASController).Assembly.GetType("Sims3.UI.CAS.ICASUINode");
        private static readonly MethodInfo NodeActivate = NodeType != null
            ? NodeType.GetMethod("Activate", InstanceFlags, null, new Type[] { typeof(bool) }, null) : null;

        private static Type sChildType;
        private static MethodInfo sChildActivate;

        public void Activate(bool fastTransition)
        {
            CASController controller = (CASController)(object)this;

            if (controller != null && ActivateChildField != null)
            {
                object child = ActivateChildField.GetValue(controller);
                if (child != null)
                {
                    object[] arguments = new object[] { fastTransition };
                    bool done = false;
                    if (NodeActivate != null)
                    {
                        try
                        {
                            NodeActivate.Invoke(child, arguments);
                            done = true;
                        }
                        catch (TargetException bcError)
                        {
                            BetterCASLog.Error("QuickRemove.Activate (interface)", bcError);
                        }
                    }
                    if (!done)
                    {
                        // The child's own method, as before.
                        Type type = child.GetType();
                        if (type != sChildType)
                        {
                            sChildType = type;
                            sChildActivate = type.GetMethod("Activate", InstanceFlags, null, new Type[] { typeof(bool) }, null);
                        }
                        if (sChildActivate == null)
                        {
                            BetterCASLog.Error("QuickRemove.Activate", new MissingMethodException(type.FullName, "Activate"));
                        }
                        else
                        {
                            try
                            {
                                sChildActivate.Invoke(child, arguments);
                            }
                            catch (TargetException bcError)
                            {
                                BetterCASLog.Error("QuickRemove.Activate", bcError);
                            }
                        }
                    }
                }
            }

            CASSceneQuickRemove.Attach();
            BetterCASCastHoverPreview.Attach();
        }
    }

    /*
     * Quick Remove: right-click a piece of clothing, an accessory or the hair
     * on the Sim to take it off (Create-a-Pet: collar, bridle, saddle, blanket).
     *
     * - Accessories and hair are removed.
     * - Tops, bottoms and outfits/dresses are replaced by EA's base
     *   underwear parts (removing them directly would remove body geometry).
     * - Shoes are replaced by bare feet.
     *
     * Ctrl + right-click is left alone, and so is a right-click in Create-a-Style.
     *
     * Create-a-Style: a left click on a piece of clothing or an accessory worn
     * by the Sim edits that piece. EA always opens the FIRST part worn in a
     * slot (with several necklaces or rings: always the first one) and only
     * changes parts when a pattern is dropped on the Sim. A click is a press
     * and a release at the same place: dragging to turn the Sim changes nothing.
     */
    public static class CASSceneQuickRemove
    {
        private const uint CASPartTypeId = 0x034AEECBU;

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        // Create-a-Style's current design object and the CAS part it edits.
        private static readonly FieldInfo DesignObjectField = typeof(CASCompositorController).GetField("mCurrentDesignObject", InstanceFlags);
        private static readonly Type CASDesignObjectType = typeof(CASCompositorController).GetNestedType("CASCompositorObject", InstanceFlags);
        private static readonly FieldInfo DesignPartField = CASDesignObjectType != null ? CASDesignObjectType.GetField("mCASPart", InstanceFlags) : null;

        // A left click in Create-a-Style: released within this time and this distance.
        private const int StyleClickMaxMs = 500;
        private const float StyleClickMaxMove = 4f;

        private static SceneMgrWindow sSceneWindow;

        private static bool sStyleClickDown;
        private static int sStyleClickTick;
        private static Vector2 sStyleClickPos;

        public static void Attach()
        {
            SceneMgrWindow scene = UIManager.GetSceneWindow();
            if (scene == null)
            {
                return;
            }

            if (sSceneWindow != null && !ReferenceEquals(sSceneWindow, scene))
            {
                sSceneWindow.MouseDown -= OnSceneMouseDown;
                sSceneWindow.MouseUp -= OnSceneMouseUp;
            }

            // Always rebind: some CAS transitions rebuild the input handlers
            // while keeping the same SceneMgrWindow.
            sSceneWindow = scene;
            sSceneWindow.MouseDown -= OnSceneMouseDown;
            sSceneWindow.MouseDown += OnSceneMouseDown;
            sSceneWindow.MouseUp -= OnSceneMouseUp;
            sSceneWindow.MouseUp += OnSceneMouseUp;

            // The right button held down moves the camera (BetterCASCameraPan).
            BetterCASCameraPan.Attach(scene);
        }

        private static void OnSceneMouseDown(WindowBase sender, UIMouseEventArgs eventArgs)
        {
            try
            {
                if (eventArgs == null)
                {
                    return;
                }
                if (eventArgs.MouseKey == MouseKeys.kMouseLeft)
                {
                    // Maybe the start of a click in Create-a-Style (never handled here:
                    // EA still turns the Sim).
                    sStyleClickDown = IsCreateAStyleOpen();
                    sStyleClickTick = System.Environment.TickCount;
                    sStyleClickPos = UIManager.GetCursorPosition();
                    return;
                }
                if (eventArgs.MouseKey != MouseKeys.kMouseRight)
                {
                    return;
                }
                if ((eventArgs.Modifiers & Modifiers.kModifierMaskControl) != Modifiers.kModifierMaskNone)
                {
                    return;
                }
                // A right press can be the start of a drag that moves the camera
                // (BetterCASCameraPan): the clothing is taken off at the release, if the
                // mouse did not move (a click).
                sRemoveDown = true;
                sRemoveTick = System.Environment.TickCount;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("QuickRemove.OnSceneMouseDown", bcError);
                // Quick Remove must never break CAS input.
            }
        }

        private static bool sRemoveDown;
        private static int sRemoveTick;
        private const int RemoveClickMaxMs = 800;

        // Quick Remove, at the release of a right click that did not move the camera.
        private static void RemoveAtRelease(WindowBase sender, UIMouseEventArgs eventArgs)
        {
            try
            {
                if (!sRemoveDown)
                {
                    return;
                }
                sRemoveDown = false;
                if (BetterCASCameraPan.Dragging
                    || System.Environment.TickCount - sRemoveTick > RemoveClickMaxMs)
                {
                    return;   // the camera was moved, or the button held long: not a click
                }
                if (Responder.Instance == null || Responder.Instance.CASModel == null || CASController.Singleton == null)
                {
                    return;
                }
                // Never in Create-a-Style: it is editing a part the Sim wears, and taking
                // that part off under it would leave it editing a part no longer worn.
                if (CASController.Singleton.CurrentState.mTopState == CASTopState.Designer)
                {
                    return;
                }

                ICASModel model = Responder.Instance.CASModel;
                CASPart pickedPart = PickWornPart(model, sender);
                if (pickedPart.Key == ResourceKey.kInvalidResourceKey)
                {
                    return;
                }

                if (HandlePickedPart(model, pickedPart))
                {
                    Audio.StartSound("ui_tertiary_button");
                    eventArgs.Handled = true;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("QuickRemove.RemoveAtRelease", bcError);
                // Quick Remove must never break CAS input.
            }
        }

        private static void OnSceneMouseUp(WindowBase sender, UIMouseEventArgs eventArgs)
        {
            if (eventArgs != null && eventArgs.MouseKey == MouseKeys.kMouseRight)
            {
                RemoveAtRelease(sender, eventArgs);
                return;
            }
            try
            {
                if (eventArgs == null || eventArgs.MouseKey != MouseKeys.kMouseLeft || !sStyleClickDown)
                {
                    return;
                }
                sStyleClickDown = false;

                Vector2 position = UIManager.GetCursorPosition();
                if (System.Environment.TickCount - sStyleClickTick > StyleClickMaxMs
                    || Math.Abs(position.x - sStyleClickPos.x) > StyleClickMaxMove
                    || Math.Abs(position.y - sStyleClickPos.y) > StyleClickMaxMove)
                {
                    return;   // the Sim was turned: not a click
                }
                SelectStylePart(sender);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("QuickRemove.OnSceneMouseUp", bcError);
                // Never break CAS input.
            }
        }

        // Create-a-Style edits the clothing or accessory under the mouse, when it is not
        // the one already edited. Only between clothing and accessories (not from makeup
        // or hair), and only parts EA itself lets the player design.
        private static void SelectStylePart(WindowBase sender)
        {
            CASCompositorController controller = CASCompositorController.Instance;
            if (controller == null || !IsCreateAStyleOpen() || controller.Dragging || !controller.Enabled
                || Responder.Instance == null || Responder.Instance.CASModel == null || CASController.Singleton == null)
            {
                return;
            }

            object designObject = DesignObjectField != null ? DesignObjectField.GetValue(controller) : null;
            if (designObject == null || CASDesignObjectType == null || DesignPartField == null
                || !CASDesignObjectType.IsInstanceOfType(designObject))
            {
                return;   // an object, a wall or a floor
            }
            CASPart current = (CASPart)DesignPartField.GetValue(designObject);
            if (!IsStylePart(current.BodyType))
            {
                return;
            }

            CASPart picked = PickWornPart(Responder.Instance.CASModel, sender);
            if (picked.Key == ResourceKey.kInvalidResourceKey || picked.Key == current.Key || !IsStylePart(picked.BodyType))
            {
                return;
            }
            if (CompositorUtil.GetNumPatternsInPart(CompositorUtil.GetPatternsFromCASPart(picked)) <= 0)
            {
                return;
            }

            // EA's own switch: it saves the part being edited, then edits the new one.
            controller.SetTargetObject((object)picked);
        }

        // EA's design controller exists during the whole CAS: Create-a-Style is open when
        // the CAS is in EA's "Designer" state (what EA's OnEnterFullEditMode sets).
        private static bool IsCreateAStyleOpen()
        {
            try
            {
                CASController cas = CASController.Singleton;
                return cas != null && CASCompositorController.Instance != null
                    && cas.CurrentState.mTopState == CASTopState.Designer;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("QuickRemove.IsCreateAStyleOpen", bcError);
                return false;
            }
        }

        private static bool IsStylePart(BodyTypes bodyType)
        {
            return BodyTypeCategoryUtils.IsTypeAccessory(bodyType)
                || IsBodyClothing(bodyType)
                || bodyType == BodyTypes.Shoes
                || IsPetAccessory(bodyType);
        }

        // The part the Sim wears under the mouse, or an invalid part.
        private static CASPart PickWornPart(ICASModel model, WindowBase sender)
        {
            CASPart pickedPart = default(CASPart);
            pickedPart.Key = ResourceKey.kInvalidResourceKey;
            int sceneCasId = 0;   // body type under the mouse (0 = not on the Sim)

            // Main pick: the same CAS picker EA uses in Create-a-Style.
            try
            {
                pickedPart = CASController.Singleton.GetCASPickData().part;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("QuickRemove.PickWornPart", bcError);
            }

            // Fallback: the scene's body type, resolved to the part worn there.
            if (pickedPart.Key == ResourceKey.kInvalidResourceKey)
            {
                SceneMgrWindow scene = sender as SceneMgrWindow ?? UIManager.GetSceneWindow();
                if (scene != null)
                {
                    ScenePickArgs args = scene.GetPickArgs();
                    sceneCasId = (int)args.mCASId;
                    if (args.mCASId != 0)
                    {
                        List<CASPart> worn = model.GetWornParts((BodyTypes)args.mCASId);
                        if (worn != null && worn.Count > 0)
                        {
                            pickedPart = worn[0];
                        }
                    }
                }
            }

            // The picker can return a variant key that differs from the one worn
            // (often on bottoms). Use what the Sim really wears in that slot.
            if (pickedPart.Key != ResourceKey.kInvalidResourceKey && !IsWearingPart(model, pickedPart)
                && IsBodyClothing(pickedPart.BodyType))
            {
                List<CASPart> sameSlot = model.GetWornParts(pickedPart.BodyType);
                if (sameSlot != null && sameSlot.Count > 0 && sameSlot[0].Key != ResourceKey.kInvalidResourceKey)
                {
                    pickedPart = sameSlot[0];
                }
            }

            // Outfits / dresses: a click on the top or bottom half of a dress can
            // report UpperBody / LowerBody (or nothing). If the Sim wears a full
            // outfit and the click was on body clothing, the outfit is the target.
            if (pickedPart.Key == ResourceKey.kInvalidResourceKey || !IsWearingPart(model, pickedPart))
            {
                bool aimedAtBodyClothing =
                    (pickedPart.Key != ResourceKey.kInvalidResourceKey && IsBodyClothing(pickedPart.BodyType))
                    || IsBodyClothing((BodyTypes)sceneCasId);

                CASPart fullBody;
                if (aimedAtBodyClothing && TryGetWornFullBody(model, out fullBody))
                {
                    pickedPart = fullBody;
                }
            }

            if (pickedPart.Key == ResourceKey.kInvalidResourceKey || !IsWearingPart(model, pickedPart))
            {
                pickedPart = default(CASPart);
                pickedPart.Key = ResourceKey.kInvalidResourceKey;
            }
            return pickedPart;
        }

        private static bool IsBodyClothing(BodyTypes bodyType)
        {
            return bodyType == BodyTypes.UpperBody
                || bodyType == BodyTypes.LowerBody
                || bodyType == BodyTypes.FullBody;
        }

        private static bool TryGetWornFullBody(ICASModel model, out CASPart part)
        {
            part = default(CASPart);
            List<CASPart> worn = model.GetWornParts(BodyTypes.FullBody);
            if (worn == null || worn.Count == 0 || worn[0].Key == ResourceKey.kInvalidResourceKey)
            {
                return false;
            }
            part = worn[0];
            return true;
        }

        private static bool IsWearingPart(ICASModel model, CASPart part)
        {
            List<CASPart> worn = model.GetWornParts(part.BodyType);
            if (worn == null)
            {
                return false;
            }
            for (int i = 0; i < worn.Count; i++)
            {
                if (worn[i].Key == part.Key)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HandlePickedPart(ICASModel model, CASPart pickedPart)
        {
            BodyTypes bodyType = pickedPart.BodyType;

            // Accessories and hair have no body geometry: remove the exact part.
            if (BodyTypeCategoryUtils.IsTypeAccessory(bodyType) || bodyType == BodyTypes.Hair || IsPetAccessory(bodyType))
            {
                CASLogicMultiAccessoryPatch.BeforeRemoval(bodyType);
                model.RequestRemoveCASPart(pickedPart);
                AccessoryArrowRefresh.Request("quick remove");
                return true;
            }

            // Babies, toddlers and children keep what they wear on the body (tops, bottoms,
            // outfits, shoes): the base parts below are looked up by name, so other content
            // that replaces them must never be able to undress a young Sim from here.
            if (IsYoungAge(model.Age))
            {
                return false;
            }

            switch (bodyType)
            {
                case BodyTypes.UpperBody:
                    return ReplaceUpperBody(model);
                case BodyTypes.LowerBody:
                    return ReplaceLowerBody(model);
                case BodyTypes.FullBody:
                    return ReplaceFullBody(model);
                case BodyTypes.Shoes:
                    return ReplaceShoesWithBareFeet(model);
                default:
                    return false;
            }
        }

        private static bool ReplaceUpperBody(ICASModel model)
        {
            CASPart top;
            if (!IsHuman(model) || !TryCreateBasePart(GetBaseTopName(model.Age, model.Gender), out top))
            {
                return false;
            }
            model.RequestAddCASPart(top, false);
            return true;
        }

        private static bool ReplaceLowerBody(ICASModel model)
        {
            CASPart briefs;
            if (!IsHuman(model) || !TryCreateBasePart(GetBriefsName(model.Age, model.Gender), out briefs))
            {
                return false;
            }
            model.RequestAddCASPart(briefs, false);
            return true;
        }

        // Briefs first: adding a bottom makes EA split the outfit into separates.
        // Then the base top. (The game only queues each request: what the Sim wears
        // cannot show the briefs' result yet, so both requests are always made.)
        private static bool ReplaceFullBody(ICASModel model)
        {
            CASPart top;
            CASPart briefs;
            if (!IsHuman(model)
                || !TryCreateBasePart(GetBaseTopName(model.Age, model.Gender), out top)
                || !TryCreateBasePart(GetBriefsName(model.Age, model.Gender), out briefs))
            {
                return false;
            }

            model.RequestAddCASPart(briefs, false);
            model.RequestAddCASPart(top, false);
            return true;
        }

        private static bool ReplaceShoesWithBareFeet(ICASModel model)
        {
            if (!IsHuman(model))
            {
                return false;
            }

            string agePrefix = GetAgePrefix(model.Age);
            bool unisexAge = model.Age == CASAgeGenderFlags.Baby
                || model.Age == CASAgeGenderFlags.Toddler
                || model.Age == CASAgeGenderFlags.Child;
            string genderPrefix = unisexAge ? "u" : GetGenderPrefix(model.Gender);

            CASPart barefoot;
            if (agePrefix == null || genderPrefix == null
                || !TryCreateBasePart(agePrefix + genderPrefix + "ShoesNude", out barefoot))
            {
                return false;
            }
            model.RequestAddCASPart(barefoot, false);
            return true;
        }

        // Create-a-Pet: what a pet wears on top of its body. The body, coat, tail, ears
        // and mane are never removed.
        private static bool IsPetAccessory(BodyTypes bodyType)
        {
            return bodyType == BodyTypes.PetCollar
                || bodyType == BodyTypes.PetBreastCollar
                || bodyType == BodyTypes.PetBridle
                || bodyType == BodyTypes.PetSaddle
                || bodyType == BodyTypes.PetBlanket;
        }

        private static bool IsYoungAge(CASAgeGenderFlags age)
        {
            return age == CASAgeGenderFlags.Baby
                || age == CASAgeGenderFlags.Toddler
                || age == CASAgeGenderFlags.Child;
        }

        private static bool IsHuman(ICASModel model)
        {
            return model.Species == CASAgeGenderFlags.Human || model.Species == CASAgeGenderFlags.None;
        }

        // ---------------------------------------------------------------- EA base part names

        private static string GetBriefsName(CASAgeGenderFlags age, CASAgeGenderFlags gender)
        {
            string prefix = GetAgePrefix(age) + GetGenderPrefix(gender);
            return prefix.Length == 2 ? prefix + "BottomBriefs" : null;
        }

        private static string GetBaseTopName(CASAgeGenderFlags age, CASAgeGenderFlags gender)
        {
            string prefix = GetAgePrefix(age) + GetGenderPrefix(gender);
            if (prefix.Length != 2)
            {
                return null;
            }

            if (gender == CASAgeGenderFlags.Male)
            {
                return prefix + "TopNude";
            }
            if (age == CASAgeGenderFlags.Child)
            {
                return prefix + "TopNude_tank";
            }
            if (age == CASAgeGenderFlags.Teen || age == CASAgeGenderFlags.YoungAdult
                || age == CASAgeGenderFlags.Adult || age == CASAgeGenderFlags.Elder)
            {
                return prefix + "TopBra";
            }
            return null;
        }

        private static string GetAgePrefix(CASAgeGenderFlags age)
        {
            switch (age)
            {
                case CASAgeGenderFlags.Baby: return "b";
                case CASAgeGenderFlags.Toddler: return "p";
                case CASAgeGenderFlags.Child: return "c";
                case CASAgeGenderFlags.Teen: return "t";
                case CASAgeGenderFlags.YoungAdult:
                case CASAgeGenderFlags.Adult: return "a";
                case CASAgeGenderFlags.Elder: return "e";
                default: return null;
            }
        }

        private static string GetGenderPrefix(CASAgeGenderFlags gender)
        {
            if (gender == CASAgeGenderFlags.Female)
            {
                return "f";
            }
            if (gender == CASAgeGenderFlags.Male)
            {
                return "m";
            }
            return null;
        }

        // Builds an EA base part from its name. If the part does not exist for
        // this age / gender, nothing happens (the Sim never loses geometry).
        private static bool TryCreateBasePart(string partName, out CASPart part)
        {
            part = default(CASPart);
            if (string.IsNullOrEmpty(partName))
            {
                return false;
            }
            try
            {
                ResourceKey key = new ResourceKey(ResourceUtils.HashString64(partName), CASPartTypeId, 0U);
                if (string.IsNullOrEmpty(CASUtils.PartDataGetName(key)))
                {
                    return false;
                }
                part = new CASPart(key);
                return true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("QuickRemove.TryCreateBasePart", bcError);
                return false;
            }
        }
    }
}
