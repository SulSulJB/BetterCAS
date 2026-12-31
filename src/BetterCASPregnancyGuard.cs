// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace BetterCAS
{
    /*
     * The "No" of the Pregnancy choices, for the pregnancies other mods start.
     *
     * The game starts every pregnancy with Pregnancy.Start: BetterCASPregnancyPatch refuses
     * there. NRaas's mods (Woohooer, StoryProgression, MasterController) never call it: they
     * make the Pregnancy object themselves and give it to the Sim, so a "No" was not heard
     * and "Try for Baby" of Woohooer made the Sim pregnant (a player, 2.2).
     *
     *  1. Every one of them then sends the game's own event "a Sim got pregnant"
     *     (EventTypeId.kGotPregnant), at the start of the pregnancy only. BetterCAS listens to
     *     it: a new pregnancy the player's "No" forbids is ended on the next game tick (the mod
     *     that started it finishes its work first), with the game's own ClearPregnancyData.
     *     Nothing shows yet at that time: the first signs come hours later.
     *  2. Woohooer has a door for other mods, the public delegate
     *     CommonPregnancy.sGetChanceOfSuccess (the chance of a baby). BetterCAS answers 0 there
     *     when a "No" forbids the baby, and lets Woohooer answer otherwise. No lullaby is
     *     played for a baby that will not come. Woohooer tests its menu itself: its "Try for
     *     Baby" stays in the menu.
     *
     * Nothing is set up as long as no Sim of the saved game has a "No". A pregnancy that began
     * before the "No" goes on. No code of these mods is used, and nothing changes without them.
     */
    internal static class BetterCASPregnancyGuard
    {
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly FieldInfo HourField = typeof(Pregnancy).GetField("mHourOfPregnancy", AnyInstance);

        private static EventListener sListener;
        private static bool sWoohooerDone;
        private static FieldInfo sChanceField;     // CommonPregnancy.sGetChanceOfSuccess
        private static Delegate sTheirChance;      // what Woohooer had there

        static BetterCASPregnancyGuard()
        {
            World.OnWorldQuitEventHandler += OnWorldQuit;
        }

        // At every world load (BetterCASEditSimInstaller), and when the player answers "No".
        internal static void Ensure()
        {
            try
            {
                if (!BetterCASFertility.AnyNo())
                {
                    return;
                }
                if (sListener == null)
                {
                    sListener = EventTracker.AddListener(EventTypeId.kGotPregnant, new ProcessEventDelegate(OnGotPregnant));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnancyGuard.Ensure", bcError);
            }
            JoinWoohooer();
        }

        // A new world: the listener of the one before is not used again.
        internal static void WorldLoaded()
        {
            RemoveListener();
            Ensure();
        }

        private static void OnWorldQuit(object sender, EventArgs args)
        {
            RemoveListener();
        }

        private static void RemoveListener()
        {
            EventListener listener = sListener;
            sListener = null;
            if (listener == null)
            {
                return;
            }
            try
            {
                EventTracker.RemoveListener(listener);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnancyGuard.RemoveListener", bcError);
            }
        }

        // ------------------------------------------------------------ a Sim got pregnant

        private static ListenerAction OnGotPregnant(Event e)
        {
            try
            {
                Sim mother = e != null ? e.Actor as Sim : null;
                SimDescription desc = mother != null ? mother.SimDescription : null;
                Pregnancy pregnancy = desc != null ? desc.Pregnancy : null;
                if (pregnancy != null && IsNew(pregnancy) && Forbidden(desc, pregnancy))
                {
                    Simulator.AddObject(new OneShotFunctionTask(delegate { End(desc, pregnancy); }));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnancyGuard.OnGotPregnant", bcError);
            }
            return ListenerAction.Keep;
        }

        private static bool IsNew(Pregnancy pregnancy)
        {
            object hour = (object)HourField != null ? HourField.GetValue(pregnancy) : null;
            return !(hour is int) || (int)hour <= 0;
        }

        private static bool Forbidden(SimDescription mother, Pregnancy pregnancy)
        {
            if (BetterCASFertility.CarryBlocked(mother))
            {
                return true;
            }
            ulong father = pregnancy.DadDescriptionId;
            return father != 0UL && BetterCASFertility.SireBlocked(SimDescription.Find(father));
        }

        private static void End(SimDescription mother, Pregnancy pregnancy)
        {
            try
            {
                if (!ReferenceEquals(mother.Pregnancy, pregnancy))
                {
                    return;   // already ended by someone else
                }
                mother.ClearPregnancyData();
                BetterCASLog.Info("BetterCASPregnancyGuard", "a pregnancy started by another mod was ended: the Sim's Pregnancy choices say No");
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnancyGuard.End", bcError);
            }
        }

        // ------------------------------------------------------------ NRaas Woohooer

        private static void JoinWoohooer()
        {
            if (sWoohooerDone)
            {
                return;
            }
            try
            {
                Type type = null;
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    type = assembly.GetType("NRaas.WoohooerSpace.Helpers.CommonPregnancy", false);
                    if (type != null)
                    {
                        break;
                    }
                }
                sWoohooerDone = true;   // looked for once: script mods are all loaded before a world
                FieldInfo field = type != null ? type.GetField("sGetChanceOfSuccess", AnyStatic) : null;
                Delegate theirs = field != null ? field.GetValue(null) as Delegate : null;
                if ((object)theirs == null)
                {
                    return;
                }
                MethodInfo shape = field.FieldType.GetMethod("Invoke");
                ParameterInfo[] parameters = shape.GetParameters();
                if (shape.ReturnType != typeof(float) || parameters.Length != 3
                    || parameters[0].ParameterType != typeof(Sim) || parameters[1].ParameterType != typeof(Sim))
                {
                    BetterCASLog.Info("BetterCASPregnancyGuard", "this Woohooer version is left as it is (another chance function)");
                    return;
                }
                MethodInfo mine = typeof(BetterCASPregnancyGuard).GetMethod("Chance", AnyStatic)
                    .MakeGenericMethod(new Type[] { parameters[2].ParameterType });
                Delegate ours = Delegate.CreateDelegate(field.FieldType, mine);
                sChanceField = field;
                sTheirChance = theirs;
                field.SetValue(null, ours);
            }
            catch (Exception bcError)
            {
                sWoohooerDone = true;   // the event above still ends the pregnancy
                BetterCASLog.Error("BetterCASPregnancyGuard.JoinWoohooer", bcError);
            }
        }

        // Woohooer's "chance of a baby", in percent. TStyle: Woohooer's own list of WooHoo styles.
        private static float Chance<TStyle>(Sim a, Sim b, TStyle style)
        {
            if (NoBaby(a, b))
            {
                return 0f;
            }
            object chance = BetterCASCall.Invoke(sTheirChance.Method, sTheirChance.Target, new object[] { a, b, style });
            if (chance is float)
            {
                return (float)chance;
            }
            // Its function cannot be called from here: given back, Woohooer goes on without us.
            sChanceField.SetValue(null, sTheirChance);
            return 0f;
        }

        // Does a "No" forbid every baby of this couple?
        private static bool NoBaby(Sim a, Sim b)
        {
            try
            {
                SimDescription one = a != null ? a.SimDescription : null;
                SimDescription two = b != null ? b.SimDescription : null;
                if (one == null || two == null)
                {
                    return false;
                }
                if (one.Gender == two.Gender)
                {
                    // Woohooer's settings choose who carries: both ways must be forbidden. If it
                    // then takes the forbidden one, OnGotPregnant ends it.
                    return CoupleBlocked(one, two) && CoupleBlocked(two, one);
                }
                return one.IsFemale ? CoupleBlocked(one, two) : CoupleBlocked(two, one);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnancyGuard.NoBaby", bcError);
                return false;
            }
        }

        private static bool CoupleBlocked(SimDescription mother, SimDescription father)
        {
            return BetterCASFertility.CarryBlocked(mother) || BetterCASFertility.SireBlocked(father);
        }
    }
}
