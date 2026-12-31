// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * Edit Sim on a visibly pregnant Sim.
     *
     * Why EA refuses: while a Sim is pregnant, the game reads her outfits from a second set
     * (mMaternityOutfits) and the pregnancy shows in the outfits' fourth morph weight. Create-a-Sim
     * does not cope with that second set (the loading screen never ends).
     *
     * What this class does, in order:
     *   1. Begin: remember the pregnancy value and both outfit sets. Set the pregnancy value to 0
     *      and let the maternity outfits take the place of the regular set, so Create-a-Sim sees a
     *      plain, non-pregnant Sim. The maternity morph weight of each outfit is set to 0 for the editing.
     *   2. Hook: remember to undo all this when Create-a-Sim ends. Several ways to notice the end,
     *      because a missed one would leave the Sim without her pregnancy (and a save made
     *      meanwhile would keep her so): EA's ClosingDown event (accept and cancel), a repeating
     *      alarm that watches the game state, Abort() if the start fails, CasModeAsked() right
     *      after the game is asked for Create-a-Sim (the game says nothing when it does not take
     *      the request: GameStates.TransitionToCASMode does nothing while it is quitting, outside
     *      the world, or while another change of mode waits), and the world quitting.
     *   3. Restore (once only): put the pregnancy value back, give every outfit of the edited
     *      set the pregnancy morph weight again, store that set as the maternity outfits, put the
     *      regular outfits back, and refresh the body shape and the outfit the Sim wears.
     *
     * Everything is done with reflection because the fields are protected. If any field is not found
     * (another game version), IsSupported is false and the Sim is simply refused, as before.
     */
    internal static class BetterCASPregnantEdit
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static bool sInitialized;
        private static FieldInfo sOutfitsField;
        private static FieldInfo sMaternityField;
        private static FieldInfo sShapeField;
        private static FieldInfo sPregnantField;

        // State of the edit in progress. Never saved with the game (no [PersistableStatic]).
        private static bool sActive;
        private static SimDescription sDesc;
        private static float sPregnant;
        private static OutfitCategoryMap sRegularOutfits;
        private static OutfitCategoryMap sMaternityOutfits;

        private static bool sHooked;
        private static bool sSawCas;
        private static int sTicks;
        private static AlarmHandle sAlarm;
        private static bool sHasAlarm;
        // The Create-a-Sim logic watched: the one unwatched at the end (asked for again once
        // Create-a-Sim has closed, CASLogic.GetSingleton made a new one in the live game).
        private static CASLogic sLogic;
        private static bool sWatchesWorld;

        // EA: whether the game has a change of mode waiting (internal to the game).
        private static readonly PropertyInfo SwitchingProperty = typeof(GameStates).GetProperty(
            "IsCurrentlySwitchingSubStates", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        // Ticks (one Sim minute each) without Create-a-Sim ever starting before the edit is
        // given up.
        private const int GiveUpTicks = 30;

        // True while a visibly pregnant Sim is being edited (her maternity outfits stand
        // in for the regular ones).
        internal static bool IsActive
        {
            get { return sActive; }
        }

        // Set by "BetterCAS > Maternity clothes" (BetterCASMaternity.cs) once the edit has
        // begun: the Clothing catalog then lists maternity clothes only. Cleared when the
        // edit ends and when another one begins.
        internal static bool MaternityCatalog;

        // ------------------------------------------------------------------ support

        private static void Init()
        {
            if (sInitialized)
            {
                return;
            }
            sInitialized = true;
            try
            {
                sOutfitsField = typeof(SimDescriptionCore).GetField("mOutfits", InstanceFlags);
                sMaternityField = typeof(SimDescriptionCore).GetField("mMaternityOutfits", InstanceFlags);
                sShapeField = typeof(SimDescriptionCore).GetField("mCurrentShape", InstanceFlags);
                if (sShapeField != null)
                {
                    sPregnantField = sShapeField.FieldType.GetField("Pregnant", InstanceFlags);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.Init", bcError);
                sOutfitsField = null;
            }
        }

        private static bool IsSupported
        {
            get
            {
                Init();
                return sOutfitsField != null && sMaternityField != null
                    && sShapeField != null && sPregnantField != null;
            }
        }

        private static float GetPregnantValue(SimDescription desc)
        {
            object shape = sShapeField.GetValue(desc);
            return (float)sPregnantField.GetValue(shape);
        }

        private static void SetPregnantValue(SimDescription desc, float value)
        {
            // The shape is a struct: change the boxed copy, then store it back.
            object shape = sShapeField.GetValue(desc);
            sPregnantField.SetValue(shape, value);
            sShapeField.SetValue(desc, shape);
        }

        private static int CountOutfits(OutfitCategoryMap map, OutfitCategories category)
        {
            if (map == null)
            {
                return 0;
            }
            ArrayList list = map[category] as ArrayList;
            return list == null ? 0 : list.Count;
        }

        private static void SetMorphOfAllOutfits(OutfitCategoryMap map, float value)
        {
            if (map == null)
            {
                return;
            }
            ArrayList keys = new ArrayList(map.Keys);
            for (int k = 0; k < keys.Count; k++)
            {
                ArrayList list = map[keys[k]] as ArrayList;
                if (list == null)
                {
                    continue;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    SimOutfit outfit = list[i] as SimOutfit;
                    if (outfit != null)
                    {
                        outfit.MorphWeightD = value;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ who can be edited

        // True when this Sim can go through Edit Sim: not pregnant at all, a pregnancy that does
        // not show yet, or a visible pregnancy that this class knows how to handle.
        internal static bool CanHandle(SimDescription desc)
        {
            if (desc == null)
            {
                return false;
            }
            if (!desc.IsVisuallyPregnant && !desc.IsPregnant)
            {
                return true;
            }
            if (!desc.IsHuman)
            {
                return false;
            }
            if (!IsSupported)
            {
                return false;
            }
            try
            {
                if (GetPregnantValue(desc) <= 0f)
                {
                    return true;
                }
                OutfitCategoryMap maternity = sMaternityField.GetValue(desc) as OutfitCategoryMap;
                return CountOutfits(maternity, OutfitCategories.Everyday) > 0;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.CanHandle", bcError);
                return false;
            }
        }

        // ------------------------------------------------------------------ start

        // Call before CASLogic.LoadSim. Returns false (and changes nothing) when the Sim cannot be
        // edited. "outfit" is the outfit category to show: it is changed to Everyday when the
        // maternity set has no outfit in the category asked for.
        internal static bool Begin(SimDescription desc, ref OutfitCategories outfit)
        {
            if (desc == null)
            {
                return false;
            }

            // A leftover from an edit that never ended: put it right first.
            if (sActive)
            {
                Restore("Begin: leftover edit");
            }
            MaternityCatalog = false;

            if (!desc.IsVisuallyPregnant && !desc.IsPregnant)
            {
                return true;
            }
            if (!IsSupported || !desc.IsHuman)
            {
                return false;
            }

            float pregnant;
            OutfitCategoryMap regular;
            OutfitCategoryMap maternity;
            try
            {
                pregnant = GetPregnantValue(desc);
                if (pregnant <= 0f)
                {
                    // The pregnancy does not show: the outfits are the regular ones, nothing to swap.
                    return true;
                }
                regular = sOutfitsField.GetValue(desc) as OutfitCategoryMap;
                maternity = sMaternityField.GetValue(desc) as OutfitCategoryMap;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.Begin(read)", bcError);
                return false;
            }
            if (regular == null || maternity == null)
            {
                return false;
            }
            if (CountOutfits(maternity, outfit) <= 0)
            {
                outfit = OutfitCategories.Everyday;
            }
            if (CountOutfits(maternity, outfit) <= 0)
            {
                return false;
            }

            sDesc = desc;
            sPregnant = pregnant;
            sRegularOutfits = regular;
            sMaternityOutfits = maternity;
            sActive = true;
            try
            {
                SetPregnantValue(desc, 0f);
                SetMorphOfAllOutfits(maternity, 0f);
                sOutfitsField.SetValue(desc, maternity);
                sMaternityField.SetValue(desc, new OutfitCategoryMap());
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.Begin(swap)", bcError);
                Restore("Begin: swap failed");
                return false;
            }
            return true;
        }

        // Call right after LoadSim and the transition into Create-a-Sim. Does nothing when
        // Begin did not swap anything.
        internal static void Hook()
        {
            if (!sActive || sHooked)
            {
                return;
            }
            try
            {
                if (!sWatchesWorld)
                {
                    World.OnWorldQuitEventHandler += OnWorldQuit;
                    sWatchesWorld = true;
                }
                // The Create-a-Sim LoadSim was just given the Sim in.
                CASLogic logic = CASLogic.GetSingleton();
                logic.ClosingDown += OnClosingDown;
                logic.OnSimPreviewLoadFinished += OnPreviewLoadFinished;
                sLogic = logic;
                sHooked = true;
                sSawCas = false;
                sTicks = 0;
                // Every Sim minute, never TimeUnit.Seconds: a repeat length of 1 second is 0
                // game ticks and EA's AlarmManager then loops for ever when the alarm rings
                // (see BetterCASEditSimAge.Begin).
                sAlarm = AlarmManager.Global.AddAlarmRepeating(1f, TimeUnit.Minutes, new AlarmTimerCallback(OnTick),
                    1f, TimeUnit.Minutes, "BetterCAS pregnant edit", AlarmType.NeverPersisted, null);
                sHasAlarm = true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.Hook", bcError);
                // Without a way to notice the end, the Sim must not stay swapped.
                Restore("Hook failed");
            }
        }

        // Call when LoadSim or the transition throws.
        internal static void Abort()
        {
            if (sActive)
            {
                Restore("Abort");
            }
        }

        // Call right after the game was asked for Create-a-Sim (GameStates.TransitionToCASMode
        // and the like). Whether the game took the request: it is then on its way to
        // Create-a-Sim (a change of mode waits: InWorldState.GotoSubState hands it to its state
        // machine at once), or there. When it is not (the transition did nothing: the game
        // quitting, outside the world, another change of mode already waiting and kept, or the
        // live mode not willing to leave), nothing will open, and the caller puts the Sim back
        // at once (Abort) instead of after the alarm's half an hour of game time, during which
        // she could be saved without her pregnancy. A game where this cannot be read answers
        // true: the alarm decides, as before.
        internal static bool CasModeAsked()
        {
            try
            {
                if (GameStates.IsCasState || (object)SwitchingProperty == null)
                {
                    return true;
                }
                object switching = SwitchingProperty.GetValue(null, null);
                return !(switching is bool) || (bool)switching;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.CasModeAsked", bcError);
                return true;
            }
        }

        // ------------------------------------------------------------------ end

        private static void OnClosingDown()
        {
            Restore("ClosingDown");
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
                    StopWatching();
                    return;
                }
                if (GameStates.IsCasState)
                {
                    sSawCas = true;
                    return;
                }
                if (sSawCas)
                {
                    Restore("Create-a-Sim ended");
                    return;
                }
                sTicks++;
                if (sTicks > GiveUpTicks)
                {
                    Restore("Create-a-Sim never started");
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.OnTick", bcError);
            }
        }

        // The world is quitting with the Sim still swapped (Create-a-Sim never seen ending):
        // her outfits and her pregnancy back, without the refresh (her Sim goes with the
        // world), and the alarm forgotten, not taken off (it goes with the world too; taken
        // off in the next world, its handle could be one of the game's alarms there).
        private static void OnWorldQuit(object sender, EventArgs args)
        {
            try
            {
                sHasAlarm = false;
                if (sActive)
                {
                    Restore("World quit", false);
                }
                else
                {
                    StopWatching();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.OnWorldQuit", bcError);
            }
        }

        private static void StopWatching()
        {
            try
            {
                CASLogic logic = sLogic;
                sLogic = null;
                if (logic != null)
                {
                    logic.ClosingDown -= OnClosingDown;
                    logic.OnSimPreviewLoadFinished -= OnPreviewLoadFinished;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.StopWatching", bcError);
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
                BetterCASLog.Error("BetterCASPregnantEdit.RemoveAlarm", bcError);
            }
            sHooked = false;
        }

        // Puts the Sim back as she was. Safe to call twice: the second call does nothing.
        private static void Restore(string why)
        {
            Restore(why, true);
        }

        // 'refresh': her body shape and the outfit she wears shown again (not when the world
        // quits: her Sim goes with it).
        private static void Restore(string why, bool refresh)
        {
            if (!sActive)
            {
                return;
            }
            // Mark as done first, so a failure below can never run this twice.
            sActive = false;
            MaternityCatalog = false;

            SimDescription desc = sDesc;
            float pregnant = sPregnant;
            OutfitCategoryMap regular = sRegularOutfits;
            OutfitCategoryMap fallbackMaternity = sMaternityOutfits;
            sDesc = null;
            sRegularOutfits = null;
            sMaternityOutfits = null;
            StopWatching();

            if (desc == null)
            {
                return;
            }
            try
            {
                // The edited set: what Create-a-Sim saved, or the untouched original after a cancel.
                OutfitCategoryMap edited = sOutfitsField.GetValue(desc) as OutfitCategoryMap;
                if (edited == null || edited == regular)
                {
                    edited = fallbackMaternity;
                }

                SetMorphOfAllOutfits(edited, pregnant);
                sMaternityField.SetValue(desc, edited);
                sOutfitsField.SetValue(desc, regular);
                SetPregnantValue(desc, pregnant);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.Restore(" + why + ")", bcError);
                // Last resort: at least give back what was taken.
                try
                {
                    sOutfitsField.SetValue(desc, regular);
                    sMaternityField.SetValue(desc, fallbackMaternity);
                    SetPregnantValue(desc, pregnant);
                }
                catch (Exception bcError2)
                {
                    BetterCASLog.Error("BetterCASPregnantEdit.Restore(last resort)", bcError2);
                }
                return;
            }

            if (!refresh)
            {
                return;
            }

            // Refresh what the player sees. A failure here is not serious: the data is already right.
            try
            {
                // The Sim's own shape values (saved by Create-a-Sim, or untouched after a cancel).
                object shape = sShapeField.GetValue(desc);
                Type shapeType = shape.GetType();
                float fat = (float)shapeType.GetField("Fat", InstanceFlags).GetValue(shape);
                float thin = (float)shapeType.GetField("Thin", InstanceFlags).GetValue(shape);
                float fit = (float)shapeType.GetProperty("Fit", InstanceFlags).GetValue(shape, null);
                desc.ForceSetBodyShape(fat, fit, thin, pregnant);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.Restore(shape)", bcError);
            }
            try
            {
                Sim sim = desc.CreatedSim;
                if (sim != null)
                {
                    sim.SwitchToOutfitWithoutSpin(sim.CurrentOutfitCategory, sim.CurrentOutfitIndex);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPregnantEdit.Restore(outfit)", bcError);
            }
        }
    }
}
