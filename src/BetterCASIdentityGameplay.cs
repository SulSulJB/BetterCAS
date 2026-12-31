// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI.CAS;
using Sims3.UI.Hud;

namespace BetterCAS
{
    /*
     * In-game effects of the Pronouns, Attraction and Pregnancy choices made in
     * "Name, age and gender".
     *
     * ATTRACTION (Men / Women / Both)
     *   The Sims 3 already has a hidden orientation: two counters per Sim,
     *   SimDescription.mGenderPreferenceMale and mGenderPreferenceFemale.
     *     > 0  : the Sim can flirt on its own with that gender (autonomy)
     *     >= 0 : the Sim does not refuse romance with that gender
     *   After each romantic interaction, EA adds +2 to the partner's gender and
     *   -1 to the other one, so the orientation drifts over time.
     *   BetterCAS: the player's choice sets these counters (+50 / -50) and LOCKS
     *   them: the drift is replaced by the chosen value. No choice = EA behavior, and
     *   Create-a-Sim shows what the counters say (Reading below).
     *
     * PRONOUNS (He / She / They)
     *   Game texts exist in masculine and feminine forms; EA picks one from the
     *   Sim's gender. BetterCAS picks from the pronoun when the text is about this Sim:
     *     He -> masculine texts, She -> feminine texts.
     *     They -> EA has no neutral texts: the game keeps the Sim's gender form.
     *   Only the TEXT changes: the Sim's gender (clothes, animations, pregnancy...)
     *   stays the same.
     *
     * PREGNANCY (Can get pregnant / Can get others pregnant: Yes / No)
     *   A "No" chosen by the player prevents any conception ("Try for baby" is
     *   gone, and woohoo no longer gives a baby). No choice = EA behavior.
     *   Pregnancies that other mods start: BetterCASPregnancyGuard.cs.
     */
    public static class BetterCASIdentity
    {
        private const int Attracted = 50;
        private const int NotAttracted = -50;

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo PrefMaleField = typeof(SimDescription).GetField("mGenderPreferenceMale", InstanceFlags);
        private static readonly FieldInfo PrefFemaleField = typeof(SimDescription).GetField("mGenderPreferenceFemale", InstanceFlags);

        // The two counters ARE the orientation. They travel with the Sim (saved game, copies,
        // CAS), unlike the SimDescriptionId, which the game can change (MakeUniqueId on import,
        // new household...). So the counters are the source of truth:
        //   (-50, +50) = Women, (+50, -50) = Men, (+50, +50) = Both chosen by the player.
        // The saved choice (by SimDescriptionId) only restores them if something reset them.
        private static byte FromCounters(SimDescription sim)
        {
            try
            {
                if (sim == null || PrefMaleField == null || PrefFemaleField == null)
                {
                    return 0;
                }
                int male = (int)PrefMaleField.GetValue(sim);
                int female = (int)PrefFemaleField.GetValue(sim);
                if (male == NotAttracted && female == Attracted)
                {
                    return BetterCASAttraction.Women;
                }
                if (male == Attracted && female == NotAttracted)
                {
                    return BetterCASAttraction.Men;
                }
                if (male == Attracted && female == Attracted)
                {
                    return BetterCASAttraction.Both;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASIdentityGameplay.FromCounters", bcError);
            }
            return 0;
        }

        // The Sim's orientation as the game has it now, for a Sim with no choice: Men, Women, Both,
        // Neither, or 0 when nothing was decided yet (0 / 0, the game's start value).
        //   > 0 : flirts on its own with that gender (NRaas's mods read the counters the same way).
        //   None above 0: the gender it does not refuse (0), or Neither when it refuses both.
        private static byte Reading(SimDescription sim)
        {
            int male;
            int female;
            if (!ReadCounters(sim, out male, out female) || (male == 0 && female == 0))
            {
                return 0;
            }
            if (male > 0 || female > 0)
            {
                return female <= 0 ? BetterCASAttraction.Men : male <= 0 ? BetterCASAttraction.Women : BetterCASAttraction.Both;
            }
            return male == 0 ? BetterCASAttraction.Men : female == 0 ? BetterCASAttraction.Women : BetterCASAttraction.Neither;
        }

        // The saved choice, unless the counters now say something else: another mod (NRaas
        // MasterController's "Gender Preference") changed the Sim after the choice, and the last
        // change wins. Counters back at 0 / 0 were only reset: the choice still holds.
        private static byte StillChosen(SimDescription sim, byte saved)
        {
            byte now = Reading(sim);
            return now == 0 || now == saved ? saved : (byte)0;
        }

        // EA's SetNeutralGenderPreference (called when a Sim is imported into a world) resets the
        // counters to 0 / 0. A Sim with a chosen orientation keeps it; any other Sim is reset as in EA.
        public static void ResetNeutral(SimDescription sim)
        {
            if (sim == null || PrefMaleField == null || PrefFemaleField == null)
            {
                return;
            }
            if (FromCounters(sim) != 0)
            {
                return;
            }
            PrefMaleField.SetValue(sim, 0);
            PrefFemaleField.SetValue(sim, 0);
        }

        // The player's choice for this Sim, 0 if none: the counters first, then the saved choice.
        public static byte GetChoice(SimDescription sim)
        {
            if (sim == null)
            {
                return 0;
            }
            byte choice = FromCounters(sim);
            if (choice != 0)
            {
                return choice;
            }
            return BetterCASAttraction.TryGetChoice(BetterCASIdentityIds.Resolve(sim), out choice) ? StillChosen(sim, choice) : (byte)0;
        }

        // What CAS shows: the choice, otherwise the Sim's orientation in the game, otherwise
        // "Both" (nothing decided yet: the game refuses nobody).
        public static byte GetShown(SimDescription sim)
        {
            return Shown(sim, GetChoice(sim));
        }

        private static byte Shown(SimDescription sim, byte choice)
        {
            if (choice == 0)
            {
                choice = Reading(sim);
            }
            return choice != 0 ? choice : BetterCASAttraction.Default;
        }

        // Same as GetShown, without writing anything (the Sim's identity panel only reads):
        // the counters first, then the choice saved under 'id' (the id the caller found the
        // choice under, see BetterCASSimProfileData), then the Sim's orientation in the game.
        internal static byte PeekShown(SimDescription sim, ulong id)
        {
            return Shown(sim, PeekChoice(sim, id));
        }

        // The choice alone, 0 if none.
        internal static byte PeekChoice(SimDescription sim, ulong id)
        {
            byte choice = FromCounters(sim);
            if (choice == 0)
            {
                choice = BetterCASAttraction.TryGetChoice(id, out choice) ? StillChosen(sim, choice) : (byte)0;
            }
            return choice;
        }

        // The player picks an orientation: counters + saved choice.
        public static void SetChoice(SimDescription sim, byte choice)
        {
            if (sim == null)
            {
                return;
            }
            BetterCASAttraction.Set(BetterCASIdentityIds.Resolve(sim), choice);
            WriteCounters(sim, choice);
        }

        // "Still figuring it out" (teens): no choice, and the counters at the game's start value.
        // They then follow the Sim's romances, as in the game without BetterCAS.
        public static void ClearChoice(SimDescription sim)
        {
            if (sim == null)
            {
                return;
            }
            BetterCASAttraction.Set(BetterCASIdentityIds.Resolve(sim), 0);
            WriteRawCounters(sim, 0, 0);
        }

        // The game's two counters as they are (BetterCASIdentityUndo). False if unreadable.
        internal static bool ReadCounters(SimDescription sim, out int male, out int female)
        {
            male = 0;
            female = 0;
            if (sim == null || PrefMaleField == null || PrefFemaleField == null)
            {
                return false;
            }
            male = (int)PrefMaleField.GetValue(sim);
            female = (int)PrefFemaleField.GetValue(sim);
            return true;
        }

        internal static void WriteRawCounters(SimDescription sim, int male, int female)
        {
            if (sim == null || PrefMaleField == null || PrefFemaleField == null)
            {
                return;
            }
            PrefMaleField.SetValue(sim, male);
            PrefFemaleField.SetValue(sim, female);
        }

        private static void WriteCounters(SimDescription sim, byte choice)
        {
            if (sim == null || PrefMaleField == null || PrefFemaleField == null || choice == 0)
            {
                return;
            }
            PrefMaleField.SetValue(sim, choice == BetterCASAttraction.Women ? NotAttracted : Attracted);
            PrefFemaleField.SetValue(sim, choice == BetterCASAttraction.Men ? NotAttracted : Attracted);
        }

        // Re-applies the chosen attraction to EA's counters. False if the player chose nothing.
        public static bool ApplyAttraction(SimDescription sim)
        {
            byte choice = GetChoice(sim);
            if (choice == 0)
            {
                return false;
            }
            WriteCounters(sim, choice);
            return true;
        }

        // EA's own drift (+2 to the partner's gender, -1 to the other).
        public static void EaDrift(SimDescription sim, bool towardMales)
        {
            if (sim == null || PrefMaleField == null || PrefFemaleField == null)
            {
                return;
            }
            int male = (int)PrefMaleField.GetValue(sim);
            int female = (int)PrefFemaleField.GetValue(sim);
            if (towardMales)
            {
                male += 2;
                female -= 1;
            }
            else
            {
                female += 2;
                male -= 1;
            }
            PrefMaleField.SetValue(sim, male);
            PrefFemaleField.SetValue(sim, female);
        }

        public static void SendPreferenceChanged(SimDescription sim)
        {
            try
            {
                Sim created = sim != null ? sim.CreatedSim : null;
                if (created != null)
                {
                    EventTracker.SendEvent(EventTypeId.kGenderPreferencesChanged, created);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASIdentityGameplay.SendPreferenceChanged", bcError);
            }
        }

        // ---------------------------------------------------------------- pronouns

        private static SimDescription DescriptionOf(object o)
        {
            SimDescription description = o as SimDescription;
            if (description != null)
            {
                return description;
            }
            Sim sim = o as Sim;
            return sim != null ? sim.SimDescription : null;
        }

        // Should the text be feminine for this parameter? "current" = EA's choice.
        // Only changed when EA's bool matches THIS Sim's gender (otherwise the text
        // is about someone else) and the player chose He or She.
        public static bool ResolveFemale(bool current, object param)
        {
            try
            {
                SimDescription description = DescriptionOf(param);
                if (description == null || current != description.IsFemale)
                {
                    return current;
                }
                byte pronoun = BetterCASPronouns.Get(description);
                if (pronoun == BetterCASPronouns.She)
                {
                    return true;
                }
                if (pronoun == BetterCASPronouns.He)
                {
                    return false;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASIdentityGameplay.ResolveFemale", bcError);
            }
            return current;
        }

        public static bool ResolveFemale(bool current, object[] parms, int index)
        {
            return parms == null || index < 0 || index >= parms.Length ? current : ResolveFemale(current, parms[index]);
        }
    }

    // Attraction: locks EA's drift.
    [TypePatch(typeof(SimDescription))]
    public class BetterCASGenderPreferencePatch
    {
        // Import into a world: keeps a chosen orientation (see ResetNeutral).
        private void SetNeutralGenderPreference()
        {
            BetterCASIdentity.ResetNeutral((SimDescription)(object)this);
        }

        private void InternalIncreaseGenderPreferenceMale()
        {
            SimDescription self = (SimDescription)(object)this;
            if (!BetterCASIdentity.ApplyAttraction(self))
            {
                BetterCASIdentity.EaDrift(self, true);
            }
            BetterCASIdentity.SendPreferenceChanged(self);
        }

        private void InternalIncreaseGenderPreferenceFemale()
        {
            SimDescription self = (SimDescription)(object)this;
            if (!BetterCASIdentity.ApplyAttraction(self))
            {
                BetterCASIdentity.EaDrift(self, false);
            }
            BetterCASIdentity.SendPreferenceChanged(self);
        }
    }

    // Pronouns: game texts.
    [TypePatch(typeof(Localization))]
    public class BetterCASLocalizationPatch
    {
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly MethodInfo FindStringMethod = typeof(Localization).GetMethod("FindString", StaticFlags, null,
            new Type[] { typeof(bool), typeof(bool), typeof(string), typeof(object[]) }, null);
        private static readonly MethodInfo FillInTokensMethod = typeof(Localization).GetMethod("FillInTokens", StaticFlags);
        // The type of FillInTokens' first parameter (EA's gender flags), read once: these two
        // functions run for every gendered text of the game.
        private static readonly Type sGenderFlagsType = BCGenderType();

        private static Type BCGenderType()
        {
            try
            {
                return (object)FillInTokensMethod != null ? FillInTokensMethod.GetParameters()[0].ParameterType : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // EA's two private steps were found (always, in game 1.67 / 1.69).
        private static bool BCIsReady()
        {
            return (object)FindStringMethod != null && (object)FillInTokensMethod != null && (object)sGenderFlagsType != null;
        }

        private static string BCFind(bool female, bool targetFemale, string key, object[] parms)
        {
            return (string)BetterCASCall.Invoke(FindStringMethod, null, new object[] { female, targetFemale, key, parms });
        }

        private static string BCFill(int genderBits, string key, string text, object[] parms)
        {
            return (string)BetterCASCall.Invoke(FillInTokensMethod, null, new object[] { Enum.ToObject(sGenderFlagsType, genderBits), key, text, parms });
        }

        // EA: LocalizeString(sim.IsFemale, key, sim, ...)
        public static string LocalizeString(bool isFemale, string entryKey, params object[] parameters)
        {
            if (!BCIsReady())
            {
                return Localization.LocalizeString(entryKey, parameters);   // EA's plain text, no gender
            }
            bool female = BetterCASIdentity.ResolveFemale(isFemale, parameters, 0);
            string text = BCFind(female, false, entryKey, parameters);
            return BCFill(female ? 1 : 0, entryKey, text, parameters);
        }

        // EA: LocalizeString(new bool[] { actor.IsFemale, target.IsFemale }, key, actor, target, ...)
        public static string LocalizeString(bool[] isFemale, string entryKey, params object[] parameters)
        {
            if (!BCIsReady())
            {
                return Localization.LocalizeString(entryKey, parameters);   // EA's plain text, no gender
            }
            bool[] genders = isFemale != null && isFemale.Length > 0 ? (bool[])isFemale.Clone() : new bool[] { false };
            int bits = 0;
            for (int i = 0; i < genders.Length; i++)
            {
                genders[i] = BetterCASIdentity.ResolveFemale(genders[i], parameters, i);
                if (genders[i])
                {
                    bits += 1 << (i & 31);
                }
            }
            string text = BCFind(genders[0], genders.Length > 1 && genders[1], entryKey, parameters);
            return BCFill(bits, entryKey, text, parameters);
        }

        // EA: gender of one parameter ({M0.} / {F0.} tokens of LocalizeGenderString).
        private static bool ExtractGender(object genderParam)
        {
            INameProxy proxy = genderParam as INameProxy;
            if (proxy != null)
            {
                return BetterCASIdentity.ResolveFemale(proxy.IsFemale, genderParam);
            }
            if (genderParam is bool)
            {
                return (bool)genderParam;
            }
            throw new ArgumentException("Gender parameter must be an INameProxy or a bool.");
        }
    }

    // Pregnancy: the player's "No" choices.
    [TypePatch(typeof(Pregnancy))]
    public class BetterCASPregnancyPatch
    {
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly MethodInfo StartInternalSims = typeof(Pregnancy).GetMethod("StartInternal", StaticFlags, null,
            new Type[] { typeof(Sim), typeof(Sim) }, null);
        private static readonly MethodInfo StartInternalDescription = typeof(Pregnancy).GetMethod("StartInternal", StaticFlags, null,
            new Type[] { typeof(Sim), typeof(SimDescription) }, null);
        private static readonly MethodInfo CanGetPreggersMethod = typeof(Pregnancy).GetMethod("CanGetPreggers", StaticFlags, null,
            new Type[] { typeof(Sim), typeof(GreyedOutTooltipCallback).MakeByRefType() }, null);

        private static bool BCBlocked(SimDescription mother, SimDescription father)
        {
            return BetterCASFertility.CarryBlocked(mother) || BetterCASFertility.SireBlocked(father);
        }

        private static bool BCCanGetPreggers(Sim sim, ref GreyedOutTooltipCallback callback)
        {
            object[] args = new object[] { sim, callback };
            object answer = BetterCASCall.Invoke(CanGetPreggersMethod, null, args);
            bool result = answer is bool && (bool)answer;
            callback = args[1] as GreyedOutTooltipCallback;
            return result;
        }

        // EA: the woman of the couple carries the baby.
        public static bool Start(Sim a, Sim b)
        {
            Sim mother = a.SimDescription.Gender == CASAgeGenderFlags.Female ? a : b;
            Sim father = ReferenceEquals(mother, a) ? b : a;
            if (BCBlocked(mother.SimDescription, father.SimDescription))
            {
                return false;
            }
            return BCStart(StartInternalSims, mother, father);
        }

        public static bool Start(Sim mother, SimDescription father)
        {
            if (BCBlocked(mother != null ? mother.SimDescription : null, father))
            {
                return false;
            }
            return BCStart(StartInternalDescription, mother, father);
        }

        // EA's private StartInternal. Static: another mod's swap of it (Ts3Fixes swaps the
        // SimDescription one in every game) does not stop a reflected call, which then runs
        // the other mod's version, as the game's own call would. Never silent if missing.
        private static bool BCStart(MethodInfo method, Sim mother, object father)
        {
            if ((object)method == null)
            {
                BetterCASLog.Error("BetterCASPregnancyPatch.Start", new MissingMethodException("Pregnancy", "StartInternal"));
                return false;
            }
            object started = BetterCASCall.Invoke(method, null, new object[] { mother, father });
            return started is bool && (bool)started;
        }

        // Same rules as EA's CanTryForBaby, plus the BetterCAS lock at the end.
        public static bool CanTryForBaby(Sim a, Sim target, ref GreyedOutTooltipCallback callback)
        {
            if (GameUtils.IsUniversityWorld())
            {
                return false;
            }
            if (a.SimDescription.Gender == target.SimDescription.Gender
                || !a.CanGetRomantic(target, true)
                || a.Service is GrimReaper || target.Service is GrimReaper
                || a.SimDescription.IsMummy || target.SimDescription.IsMummy
                || a.SimDescription.IsRobot || target.SimDescription.IsRobot
                || IsGenieTiedToLamp(a) || IsGenieTiedToLamp(target))
            {
                return false;
            }
            if (!BCCanGetPreggers(a, ref callback) && !BCCanGetPreggers(target, ref callback))
            {
                return false;
            }

            Sim mother = a.SimDescription.Gender == CASAgeGenderFlags.Female ? a : target;
            Sim father = ReferenceEquals(mother, a) ? target : a;
            return !BCBlocked(mother.SimDescription, father.SimDescription);
        }

        private static bool IsGenieTiedToLamp(Sim sim)
        {
            if (!sim.SimDescription.IsGenie)
            {
                return false;
            }
            OccultGenie genie = sim.SimDescription.OccultManager.GetOccultType(OccultTypes.Genie) as OccultGenie;
            return genie != null && genie.IsTiedToLamp;
        }
    }
}
