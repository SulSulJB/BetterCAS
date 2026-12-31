// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * An alien's voice in the Personality panel.
     *
     * The game's aliens speak higher than any other Sim: Genetics.MakeAlien gives them a
     * voice pitch drawn between 1.2 and 1.6 (BetterCASOccultExtras gives the same to the
     * aliens made in Create-a-Sim). The panel's voice slider cannot reach it: it makes the
     * pitch "slider value / slider maximum" (CASCharacter.OnPitchSliderValueChanged), at most
     * 1, the top of a human voice. Moved once, an alien spoke as a human; the panel also
     * puts the slider at "pitch x maximum", held to the maximum, when it shows a Sim and on
     * an undo, which writes 1 back for an alien.
     *
     * For an alien (100% alien DNA: a hybrid keeps the human range), this file makes the
     * slider cover the aliens' own range: its left end is 1.2, its right end 1.6. It runs
     * after the game's handler of the slider (subscribed later) and before the game's voice
     * sample, played when the slider is let go, which so speaks with the alien pitch. The
     * pitch of each alien is remembered while Create-a-Sim is open: one the panel brought
     * down (when it shows the Sim) is given back, and the slider is put at its place.
     *
     * Started when the Basics panel is wired (BetterCASOccultExtras.Wire); a check every 10
     * frames on the scene window while Create-a-Sim is open, stopped when it closes.
     */
    internal static class BetterCASAlienVoice
    {
        // Genetics.MakeAlien: the aliens' voice pitch.
        internal const float PitchLow = 1.2f;
        internal const float PitchHigh = 1.6f;
        private const float FullAlien = 0.99f;
        private const int CheckFrames = 10;

        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo PanelField = typeof(CASCharacter).GetField("gSingleton", StaticFlags);
        private static readonly FieldInfo SliderField = typeof(CASCharacter).GetField("mPitchSlider", InstanceFlags);

        private static WindowBase sHost;
        private static int sFrames;
        private static Slider sSlider;
        private static UIEventHandler<UIValueChangedEventArgs> sOnChange;
        private static bool sSetting;
        // What the slider was last put in place for: the panel shown, for that Sim.
        private static bool sShown;
        private static SimDescription sShownSim;
        // The alien pitch of each alien seen in this Create-a-Sim.
        private static readonly Dictionary<SimDescription, float> sPitches = new Dictionary<SimDescription, float>();

        internal static void Watch()
        {
            if (sHost != null || PanelField == null || SliderField == null)
            {
                return;
            }
            try
            {
                WindowBase host = BetterCASFrame.Host(null);
                if (host == null)
                {
                    return;
                }
                sHost = host;
                sFrames = 0;
                host.Tick += OnTick;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASAlienVoice.Watch", bcError);
                sHost = null;
            }
        }

        // Create-a-Sim closed (BetterCASMemory.Release): nothing kept.
        internal static void Release()
        {
            try
            {
                if (sHost != null)
                {
                    sHost.Tick -= OnTick;
                }
            }
            catch (Exception)
            {
            }
            sHost = null;
            Detach();
            sShown = false;
            sShownSim = null;
            sPitches.Clear();
        }

        private static void OnTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
                if (model == null)
                {
                    Release();
                    return;
                }
                if (++sFrames % CheckFrames != 0)
                {
                    return;
                }
                Check(model);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASAlienVoice.OnTick", bcError);
                Release();
            }
        }

        private static void Check(ICASModel model)
        {
            object panel = PanelField.GetValue(null);
            Slider slider = panel != null ? SliderField.GetValue(panel) as Slider : null;
            if (!ReferenceEquals(slider, sSlider))
            {
                Detach();
                if (slider != null)
                {
                    sSlider = slider;
                    if (sOnChange == null)
                    {
                        sOnChange = OnPitchChange;
                    }
                    slider.SliderValueChange += sOnChange;   // after the game's own
                }
                sShown = false;
            }

            SimDescription desc = model.CurrentSimDescription as SimDescription;
            bool alien = IsFullAlien(desc);
            float pitch = model.VoicePitchModifier;
            bool shown = sSlider != null && !sSlider.Disposed && sSlider.Visible && IsShown(panel as WindowBase);
            if (!shown || !alien)
            {
                if (alien && pitch >= PitchLow)
                {
                    sPitches[desc] = pitch;
                }
                sShown = shown;
                sShownSim = shown ? desc : null;
                return;
            }
            if (sShown && ReferenceEquals(sShownSim, desc))
            {
                if (pitch >= PitchLow)
                {
                    sPitches[desc] = pitch;
                }
                return;
            }
            // The panel just shown for this alien: the pitch it brought down given back,
            // and the slider put at its place in the aliens' range.
            sShown = true;
            sShownSim = desc;
            float known;
            if (pitch < PitchLow && sPitches.TryGetValue(desc, out known))
            {
                pitch = known;
            }
            if (pitch >= PitchLow)
            {
                Place(model, pitch);
                sPitches[desc] = pitch;
            }
        }

        // The slider at the place of this pitch in the aliens' range, the pitch kept exact
        // (the game's handler of the slider writes "value / maximum" meanwhile).
        private static void Place(ICASModel model, float pitch)
        {
            int min = sSlider.MinValue;
            int max = sSlider.MaxValue;
            if (max <= min)
            {
                return;
            }
            float share = Math.Max(0f, Math.Min(1f, (pitch - PitchLow) / (PitchHigh - PitchLow)));
            int value = min + (int)Math.Round(share * (max - min));
            sSetting = true;
            try
            {
                if (sSlider.Value != value)
                {
                    sSlider.Value = value;
                }
            }
            finally
            {
                sSetting = false;
            }
            model.VoicePitchModifier = pitch;
        }

        // The player moved the slider (or the game put it after an undo): for an alien, the
        // aliens' pitch at that place.
        private static void OnPitchChange(WindowBase sender, UIValueChangedEventArgs args)
        {
            if (sSetting)
            {
                return;
            }
            try
            {
                ICASModel model = Responder.Instance != null ? Responder.Instance.CASModel : null;
                SimDescription desc = model != null ? model.CurrentSimDescription as SimDescription : null;
                Slider slider = sender as Slider;
                if (slider == null || !IsFullAlien(desc))
                {
                    return;
                }
                int min = slider.MinValue;
                int max = slider.MaxValue;
                if (max <= min)
                {
                    return;
                }
                float share = Math.Max(0f, Math.Min(1f, (float)(slider.Value - min) / (max - min)));
                float pitch = PitchLow + share * (PitchHigh - PitchLow);
                model.VoicePitchModifier = pitch;
                sPitches[desc] = pitch;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASAlienVoice.OnPitchChange", bcError);
            }
        }

        private static bool IsFullAlien(SimDescription desc)
        {
            return desc != null && desc.IsAlien && desc.AlienDNAPercentage >= FullAlien;
        }

        // The panel and every window above it visible.
        private static bool IsShown(WindowBase window)
        {
            for (WindowBase w = window; w != null; w = w.Parent)
            {
                if (w.Disposed || !w.Visible)
                {
                    return false;
                }
            }
            return window != null;
        }

        private static void Detach()
        {
            try
            {
                if (sSlider != null && sOnChange != null && !sSlider.Disposed)
                {
                    sSlider.SliderValueChange -= sOnChange;
                }
            }
            catch (Exception)
            {
            }
            sSlider = null;
        }
    }
}
