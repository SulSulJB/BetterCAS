// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * CAS loading screen: the hairstyles, hats, hair colors and first clothing
     * pages are prepared WHILE this screen is up, so the Hair tab (and the
     * clothing tabs) open without a freeze afterwards.
     *
     * EA's loading screen waits for CASModel.IsProcessing() to become false,
     * then hides itself and starts its fade. BetterCAS does the same, but:
     *   1. as soon as EA says the Sim's data is ready, the background warm-up
     *      starts (see CASClothingCategoryPatch.WarmupClothing);
     *   2. the loading screen stays up until that warm-up is done, for at most
     *      MaxExtraWaitMs, so a huge custom content library can never make the
     *      loading screen look stuck.
     *
     * The warm-up data stays in memory for the whole game session: this wait
     * is only long the first time CAS opens after starting the game.
     *
     * Helper names must never match an EA LoadScreen method with the same
     * parameters: MonoPatcher would replace EA's method with ours.
     */
    [TypePatch(typeof(LoadScreen))]
    public class CASLoadScreenPatch_Warmup
    {
        // Never keep the loading screen up longer than this, after EA's own wait.
        // The player prefers a longer loading screen to a CAS that is still drawing.
        private const int MaxExtraWaitMs = 20000;

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly MethodInfo OnFadeTickMethod = typeof(LoadScreen).GetMethod("OnFadeTick", InstanceFlags);

        private static WindowBase sTrackedWindow;
        private static int sReadyTick;
        private static bool sWarmupStarted;
        private static bool sHairPanelDone;

        // Replaces EA LoadScreen.OnWaitTick: same end (hide the wait window, switch
        // to the fade, play the CAS sound), but only once the warm-up is done too.
        private void OnWaitTick(WindowBase sender, UIEventArgs args)
        {
            LoadScreen self = (LoadScreen)(object)this;

            // A new loading screen (new window): start over.
            if (!ReferenceEquals(sender, sTrackedWindow))
            {
                sTrackedWindow = sender;
                sWarmupStarted = false;
                sHairPanelDone = false;
                sReadyTick = 0;
                BetterCASTiming.WatchFrames();   // developer timing only
            }

            bool processing = false;
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                processing = model != null && model.IsProcessing();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASLoadScreenWarmup.OnWaitTick", bcError);
                processing = false;
            }

            // EA's own wait: the Sim's data is not ready yet.
            if (processing)
            {
                return;
            }

            // EA says the data is ready: start preparing the catalogs now.
            if (!sWarmupStarted)
            {
                sWarmupStarted = true;
                sReadyTick = System.Environment.TickCount;
                try
                {
                    CASClothingCategoryPatch.WarmupClothing(sender);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASLoadScreenWarmup.OnWaitTick", bcError);
                    // Warm-up is a bonus: never block the CAS because of it.
                }
            }

            // Create the Hair panel now, hidden (EA would do it at the first Hair click).
            if (!sHairPanelDone)
            {
                sHairPanelDone = true;
                try
                {
                    CASHairPatch_Pagination.PrecreateHairPanel();
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASLoadScreenWarmup.OnWaitTick", bcError);
                }
            }

            // Move the warm-up along from this screen's own tick too, twice: nothing else
            // moves on this screen, so it can take a bigger share of each frame.
            try
            {
                CASClothingCategoryPatch.WarmupPump();
                CASClothingCategoryPatch.WarmupPump();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASLoadScreenWarmup.OnWaitTick", bcError);
            }

            bool warmupDone = CASClothingCategoryPatch.AllWarmupDone;
            bool timedOut = unchecked(System.Environment.TickCount - sReadyTick) > MaxExtraWaitMs;
            if (!warmupDone && !timedOut)
            {
                return;   // keep the loading screen up a little longer
            }

            // Exactly what EA's OnWaitTick does when it is ready.
            sender.Visible = false;
            sender.Tick -= OnWaitTick;
            if (OnFadeTickMethod != null)
            {
                try
                {
                    UIEventHandler<UIEventArgs> fadeHandler = (UIEventHandler<UIEventArgs>)Delegate.CreateDelegate(
                        typeof(UIEventHandler<UIEventArgs>), self, OnFadeTickMethod);
                    sender.Tick += fadeHandler;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASLoadScreenWarmup.OnWaitTick", bcError);
                }
            }
            Audio.StartSound("ui_cas_enter");
        }
    }
}
