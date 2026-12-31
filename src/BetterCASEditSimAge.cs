// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace BetterCAS
{
    /*
     * "BetterCAS > Edit Sim": the Sim keeps the days already lived in its age.
     *
     * The bug: after Create-a-Sim opened with "Edit Sim", the Sim's age started again (the
     * days lived in the current age were lost).
     *
     * "Edit Sim" opens Create-a-Sim with the same three calls as EA's own cheat "Edit in
     * Create-a-Sim" (LoadSim, UseTempSimDesc, TransitionToCASMode), and EA's cheat does the
     * same to the age. EA knows it: its own interactions that open Create-a-Sim on a Sim of
     * the world (EditOutfit, CustomizeCollarAndCoats) read
     * SimDescription.AgingYearsSinceLastAgeTransition before Create-a-Sim and write it back
     * after. This file does the same for "Edit Sim":
     *   - Begin() keeps the Sim's age (Teen, Adult...) and its years lived in that age;
     *   - when Create-a-Sim has closed, the years are written back, but only when the Sim
     *     still has the same age. A Sim whose age the player changed in Create-a-Sim starts
     *     that new age as the game decides.
     *
     * Kept in its own file. BetterCASEditSim calls Begin() and Cancel(), nothing else.
     * Nothing here is saved with the game.
     */
    internal static class BetterCASEditSimAge
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // EA: the years lived in the current age (a field of SimDescriptionCore).
        private static readonly FieldInfo YearsField =
            typeof(SimDescriptionCore).GetField("AgingYearsSinceLastAgeTransition", InstanceFlags);

        // Ticks (one Sim minute each) without Create-a-Sim ever starting before the watch
        // is given up.
        private const int GiveUpTicks = 30;

        private static bool sActive;
        private static SimDescription sDesc;
        private static CASAgeGenderFlags sAge;
        private static float sYears;

        private static bool sSawCas;
        private static int sTicks;
        private static AlarmHandle sAlarm;
        private static bool sHasAlarm;
        // The Create-a-Sim logic watched: the one unwatched at the end (asked for again once
        // Create-a-Sim has closed, CASLogic.GetSingleton made a new one in the live game).
        private static CASLogic sLogic;

        static BetterCASEditSimAge()
        {
            World.OnWorldQuitEventHandler += OnWorldQuit;
        }

        // Call right before Create-a-Sim is asked to load the Sim.
        internal static void Begin(SimDescription desc)
        {
            try
            {
                if (sActive && sSawCas && !GameStates.IsCasState)
                {
                    // The Sim before (Edit family, or a second Edit Sim while the game is in
                    // pause): Create-a-Sim has closed but the alarm has not rung yet.
                    Restore();
                }
                Stop();
                if (desc == null || (object)YearsField == null)
                {
                    return;
                }
                sDesc = desc;
                sAge = desc.Age;
                sYears = (float)YearsField.GetValue(desc);
                sSawCas = false;
                sTicks = 0;
                sActive = true;

                // The Create-a-Sim about to open ("Edit Sim" asks the game for it right after).
                CASLogic logic = CASLogic.GetSingleton();
                if (logic != null)
                {
                    logic.OnSimPreviewLoadFinished += OnPreviewLoadFinished;
                    sLogic = logic;
                }
                // Every Sim minute. NEVER a repeat length in TimeUnit.Seconds below 2: the game
                // counts 0.625 tick per second, so 1 second is 0 ticks, and EA's
                // AlarmManager.Simulate then loops for ever ("while (next < now) next += 0")
                // the first time the alarm rings: the game freezes, sound still playing. That
                // was the freeze when leaving Create-a-Sim after "Edit Sim".
                sAlarm = AlarmManager.Global.AddAlarmRepeating(1f, TimeUnit.Minutes, new AlarmTimerCallback(OnTick),
                    1f, TimeUnit.Minutes, "BetterCAS edit Sim age", AlarmType.NeverPersisted, null);
                sHasAlarm = true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditSimAge.Begin", bcError);
                Stop();
            }
        }

        // Call when Create-a-Sim could not be opened.
        internal static void Cancel()
        {
            Stop();
        }

        private static void OnPreviewLoadFinished()
        {
            // Only fires while Create-a-Sim is running.
            if (sActive)
            {
                sSawCas = true;
            }
        }

        private static void OnTick()
        {
            try
            {
                if (!sActive)
                {
                    Stop();
                    return;
                }
                if (GameStates.IsCasState)
                {
                    sSawCas = true;
                    return;
                }
                if (sSawCas)
                {
                    Restore();
                    return;
                }
                sTicks++;
                if (sTicks > GiveUpTicks)
                {
                    Stop();   // Create-a-Sim never started
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditSimAge.OnTick", bcError);
            }
        }

        // Create-a-Sim has closed: the years lived in the age, as they were.
        private static void Restore()
        {
            SimDescription desc = sDesc;
            CASAgeGenderFlags age = sAge;
            float years = sYears;
            Stop();
            try
            {
                if (desc == null || (object)YearsField == null || desc.Age != age)
                {
                    return;   // the player changed the Sim's age: the game's own start of that age
                }
                float now = (float)YearsField.GetValue(desc);
                if (now != years)
                {
                    YearsField.SetValue(desc, years);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditSimAge.Restore", bcError);
            }
        }

        // The world is quitting: nothing more to watch, and its alarms go with it (an alarm
        // of this world taken off in the next one could take off one of the game's there:
        // the handles of a new world count from the start again).
        private static void OnWorldQuit(object sender, EventArgs args)
        {
            sHasAlarm = false;
            Stop();
        }

        private static void Stop()
        {
            sActive = false;
            sDesc = null;
            try
            {
                CASLogic logic = sLogic;
                sLogic = null;
                if (logic != null)
                {
                    logic.OnSimPreviewLoadFinished -= OnPreviewLoadFinished;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditSimAge.Stop", bcError);
            }
            try
            {
                if (sHasAlarm)
                {
                    sHasAlarm = false;
                    AlarmManager.Global.RemoveAlarm(sAlarm);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASEditSimAge.Stop (alarm)", bcError);
            }
        }
    }
}
