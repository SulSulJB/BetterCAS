// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Diagnostics;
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
     * "One hair colour per outfit": a button of the Hair panel, left of the game's padlock.
     * Off (the default), the game's way: one hair colour for the Sim, on every outfit.
     *
     * Each outfit already holds its own hair colours: they are written in its hairstyle
     * (the hairstyle's preset). The game keeps one hair colour per Sim
     * (SimDescriptionCore.ActiveHairColors) and paints it over the outfits' own at two
     * moments (read in Sims3GameplaySystems.dll):
     *   1. when an outfit is left (CASLogic.CommitBuilder -> PropagatePhysicalProperties),
     *      the Sim's other outfits are rebuilt one by one: each gets its own hairstyle with
     *      its own preset back, then ExecuteUpdateHairColors(Hair) paints the Sim's colour
     *      over it (seen in game: the colour chosen on the everyday outfit showed on every
     *      outfit);
     *   2. when an outfit is put on the Sim on screen (CASLogic.ExecuteSetOutfit, used by
     *      ExecuteSetOutfitIndex / ExecuteSetCategory and when a Sim is loaded),
     *      OutfitUtils.SetOutfit -> AdjustPresetForHairColor paints the Sim's colour on it.
     *
     * With the button on:
     *   1. ExecuteUpdateHairColors(Hair) called from PropagatePhysicalProperties (read on
     *      the call stack) still runs the game's step, but with the colours of the outfit's
     *      own hairstyle lent in place of the Sim's: the outfit being rebuilt keeps its
     *      colour. That step must never be skipped: it is the one that puts the hairstyle
     *      on the outfit (InjectHairColor -> ApplyPresetStringToPart). Skipped (tests 24 to
     *      38), every outfit but the one left was saved with a hairstyle never put on: the
     *      Sim was bald in them. When the game gives the other outfits the hairstyle on
     *      screen (a new hairstyle with the padlock closed), it gives them its preset too,
     *      with the colours on screen: those stay, as in the game.
     *   2. ExecuteSetOutfit first makes the Sim's colour the one of the outfit put on
     *      (read from its hairstyle's preset with the game's CASUtils.ExtractHairColor),
     *      then does the game's same two steps: the outfit shows its own colour, the Hair
     *      panel shows it too, and a colour chosen goes to that outfit only.
     * Every other moment is the game's (a colour chosen, a new hairstyle on the outfit on
     * screen: they take the Sim's colour, which is the outfit's).
     *
     * Human Sims only. Off again, the game's way comes back: the next outfit left paints
     * the colour on screen on every outfit.
     */
    internal static class BetterCASHairColors
    {
        private static bool sEnabled;
        private static bool sBroken;
        private static int sKept;      // outfits rebuilt with their own colour (report)
        private static int sShown;     // outfits shown with their own colour (report)

        internal static bool Enabled
        {
            get { return sEnabled; }
        }

        internal static void Toggle()
        {
            sEnabled = !sEnabled;
        }

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo BuilderField = typeof(CASLogic).GetField("mBuilder", InstanceFlags);
        private static readonly FieldInfo DataField = typeof(CASLogic).GetField("mCurrentSimData", InstanceFlags);
        private const string PropagateMethodName = "PropagatePhysicalProperties";
        private const int MostFrames = 16;   // room for another mod's hook between the game's steps

        // For the report (cheat console).
        internal static string Describe()
        {
            string padlock = "padlock ?";
            try
            {
                ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
                if (model != null)
                {
                    padlock = model.PropagateHairStyles ? "padlock closed" : "padlock open";
                }
            }
            catch (Exception)
            {
            }
            return (sEnabled ? "on" : "off") + (sBroken ? ", stopped after an error" : string.Empty)
                + ", outfits kept with their colour: " + sKept + ", shown with their colour: " + sShown + ", " + padlock;
        }

        // Replaces EA's CASLogic.ExecuteUpdateHairColors(BodyTypes).
        internal static void Update(CASLogic logic, BodyTypes bodyType)
        {
            SimBuilder builder = BuilderField != null ? BuilderField.GetValue(logic) as SimBuilder : null;
            SimDescriptionCore data = DataField != null ? DataField.GetValue(logic) as SimDescriptionCore : null;
            if (sEnabled && !sBroken && bodyType == BodyTypes.Hair && builder != null && data != null)
            {
                try
                {
                    if (logic.Species == CASAgeGenderFlags.Human && FromPropagation()
                        && PaintWithOwnColours(builder, data))
                    {
                        sKept++;
                        return;   // the outfit being rebuilt keeps the colours of its own hairstyle
                    }
                }
                catch (Exception bcError)
                {
                    sBroken = true;   // the game's way from now on
                    BetterCASLog.Error("BetterCASHairColors.Update", bcError);
                }
            }
            CASLogic.ExecuteUpdateHairColors(bodyType, builder, data);
        }

        // The game's step for the outfit being rebuilt, with the colours of its own hairstyle
        // (read from the preset the game just gave it) lent in place of the Sim's, then the
        // Sim's given back. False, nothing done: the game's step runs as usual (the Sim's
        // colour, the hairstyle put on all the same). The Sim's colours need 4 of them: the
        // game ignores fewer.
        private static bool PaintWithOwnColours(SimBuilder builder, SimDescriptionCore data)
        {
            Color[] own = OutfitUtils.ExtractHairColor(builder, BodyTypes.Hair);
            if (own == null || own.Length < 4)
            {
                return false;
            }
            Color[] sims = data.ActiveHairColors;
            data.ActiveHairColors = own;
            try
            {
                CASLogic.ExecuteUpdateHairColors(BodyTypes.Hair, builder, data);
            }
            finally
            {
                data.ActiveHairColors = sims;
            }
            return true;
        }

        // Whether the game is rebuilding the Sim's other outfits (CASLogic.PropagatePhysicalProperties
        // on the call stack). Another mod may have swapped that method for its own (Ts3Fixes
        // does, in every game): the stack then shows the other mod's methods, still named
        // "Propagate..." and of a class made from CASLogic (not CASLogic itself), so those
        // count too; not the game's other step of that name, PropagateHairStyle(s).
        internal static bool FromPropagation()
        {
            StackTrace trace = new StackTrace();
            int count = Math.Min(trace.FrameCount, MostFrames);
            for (int i = 1; i < count; i++)
            {
                StackFrame frame = trace.GetFrame(i);
                MethodBase method = frame != null ? frame.GetMethod() : null;
                if ((object)method == null)
                {
                    continue;
                }
                if (method.Name == PropagateMethodName)
                {
                    return true;
                }
                Type owner = method.DeclaringType;
                if ((object)owner != null && owner != typeof(CASLogic) && typeof(CASLogic).IsAssignableFrom(owner)
                    && method.Name.StartsWith("Propagate", StringComparison.Ordinal)
                    && !method.Name.StartsWith("PropagateHairStyle", StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        // Replaces EA's CASLogic.ExecuteSetOutfit(SimOutfit): the game's two steps, the
        // Sim's colour first made the one of the outfit put on.
        internal static void SetOutfit(CASLogic logic, SimOutfit outfit)
        {
            SimBuilder builder = BuilderField != null ? BuilderField.GetValue(logic) as SimBuilder : null;
            SimDescriptionCore data = DataField != null ? DataField.GetValue(logic) as SimDescriptionCore : null;
            if (sEnabled && !sBroken && data != null && outfit != null)
            {
                try
                {
                    TakeOutfitColors(logic, data, outfit);
                }
                catch (Exception bcError)
                {
                    sBroken = true;   // the game's way from now on
                    BetterCASLog.Error("BetterCASHairColors.SetOutfit", bcError);
                }
            }
            // EA: a whole outfit clears the builder first (ClearBuilder), then the outfit.
            if (outfit.GetComponents() == ulong.MaxValue)
            {
                OutfitUtils.ClearPreservedUniforms();
                builder.Clear(false);
            }
            OutfitUtils.SetOutfit(builder, outfit, data);
        }

        private static void TakeOutfitColors(CASLogic logic, SimDescriptionCore data, SimOutfit outfit)
        {
            if (logic.Species != CASAgeGenderFlags.Human || !outfit.IsValid)
            {
                return;
            }
            Color[] own = ColorsOf(outfit);
            if (own != null && !Same(own, data.ActiveHairColors))
            {
                data.ActiveHairColors = own;
                sShown++;
            }
        }

        // The hair colours written in an outfit's hairstyle, as the game reads a hairstyle's
        // colours (OutfitUtils.ExtractHairColor -> CASUtils.ExtractHairColor). Nothing is
        // loaded: loading the outfit would first paint it with the Sim's colour.
        private static Color[] ColorsOf(SimOutfit outfit)
        {
            foreach (CASPart part in outfit.Parts)
            {
                if (part.BodyType != BodyTypes.Hair)
                {
                    continue;
                }
                string preset = outfit.GetPartPreset(part.Key);
                if (string.IsNullOrEmpty(preset))
                {
                    return null;
                }
                Color[] colors = CASUtils.ExtractHairColor(preset);
                return colors != null && colors.Length > 0 ? colors : null;
            }
            return null;
        }

        // When the Hair panel opens or the button is turned on: the Sim's colour becomes the
        // one the hair on screen has (the panel shows it; a colour chosen goes to this outfit).
        internal static void ShowOwn()
        {
            if (!sEnabled || sBroken)
            {
                return;
            }
            try
            {
                // CASLogic.Instance, not GetSingleton(): GetSingleton makes a new CASLogic
                // when Create-a-Sim is not open. Instance is only read (null outside it).
                CASLogic logic = CASLogic.Instance;
                SimBuilder builder = logic != null && BuilderField != null ? BuilderField.GetValue(logic) as SimBuilder : null;
                SimDescriptionCore data = logic != null && DataField != null ? DataField.GetValue(logic) as SimDescriptionCore : null;
                if (builder == null || data == null || logic.Species != CASAgeGenderFlags.Human)
                {
                    return;
                }
                Color[] shown = OutfitUtils.ExtractHairColor(builder, BodyTypes.Hair);
                if (shown != null && shown.Length > 0 && !Same(shown, data.ActiveHairColors))
                {
                    data.ActiveHairColors = shown;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHairColors.ShowOwn", bcError);
            }
        }

        private static bool Same(Color[] a, Color[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return a == b;
            }
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i].ARGB != b[i].ARGB)
                {
                    return false;
                }
            }
            return true;
        }
    }

    /*
     * Only these two methods: any other method in this class with the name and parameters
     * of an EA CASLogic method would replace it too.
     */
    [TypePatch(typeof(CASLogic))]
    public class CASLogicHairColorsPatch
    {
        // Replaces EA CASLogic.ExecuteUpdateHairColors(BodyTypes): the game's two lines when
        // the option is off.
        protected void ExecuteUpdateHairColors(BodyTypes bodyType)
        {
            BetterCASHairColors.Update((CASLogic)(object)this, bodyType);
        }

        // Replaces EA CASLogic.ExecuteSetOutfit(SimOutfit): the game's same steps when the
        // option is off.
        protected void ExecuteSetOutfit(SimOutfit outfit)
        {
            BetterCASHairColors.SetOutfit((CASLogic)(object)this, outfit);
        }
    }
}
