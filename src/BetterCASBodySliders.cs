// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Body sliders of the "Name, age and gender" screen (CASBasics): Thin / Heavy,
     * Muscle and Breast size.
     *
     * A right-click on one of them changes how far these three sliders go:
     * x1 (EA), x2, x3, x4, then x1 again. The face sliders have their own setting
     * (BetterCASSliders.cs); the two do not change each other.
     *
     * Only the range of the slider control changes. EA's own handlers still read the
     * slider and tell the game, with the same steps as before:
     *   - Thin / Heavy: the middle of the slider (128) is "normal", EA turns the distance
     *     from the middle into thin or heavy. The range grows on both sides of the middle.
     *   - Muscle: the value is divided by 256 and given to the game. EA's own range
     *     already goes a little past 256. The range grows from 0 up.
     *   - Breast size: the value is divided by 256, between -256 and 256. The range grows
     *     on both sides of 0.
     * Muscle definition and Skin tone are not changed (they are not body shape).
     *
     * The ranges are changed when the screen is built, before EA gives the sliders the
     * values of the Sim, so a Sim made with a wider range is shown right.
     *
     * At x1 nothing is written except the tooltip (the sliders keep EA's range). An
     * error here never stops the screen. Create-a-Pet keeps EA's panels.
     *
     * Kept in its own file: BetterCASBasics.cs only calls Attach. Turn it off with Enabled.
     */
    internal static class BetterCASBodySliders
    {
        // false: the body sliders stay exactly as EA builds them.
        public static bool Enabled = true;

        // false: no tooltip added on the sliders (the right-click still works).
        public static bool ShowTooltip = true;

        // How far the body sliders go: 1 is EA's range. A right-click on a slider changes it.
        public static int Range = 1;

        private const int WidestChoice = 4;     // right-click: x1, x2, x3, x4, x1...

        private const string TooltipKey = "BetterCAS/Tooltip/Sliders:BodyRange";
        private const string WiderMessageKey = "BetterCAS/Notification/Sliders:BodyWider";
        private const string UsualMessageKey = "BetterCAS/Notification/Sliders:BodyUsual";

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo ThinHeavySliderField = typeof(CASBasics).GetField("mThinHeavySlider", InstanceFlags);
        private static readonly FieldInfo MuscleSliderField = typeof(CASBasics).GetField("mMuscleSlider", InstanceFlags);
        private static readonly FieldInfo BreastSizeSliderField = typeof(CASBasics).GetField("mBreastSizeSlider", InstanceFlags);

        private sealed class Tracked
        {
            public Slider Control;
            public bool Centered;      // the range grows on both sides of its middle
            public int BaseMin;        // EA's range
            public int BaseMax;
            public int LastMin;        // the range written last time
            public int LastMax;
            public string BaseTooltip; // EA's tooltip, if the slider has one
        }

        // The body sliders on screen (for the range change).
        private static readonly List<Tracked> sTracked = new List<Tracked>();

        // Called when the screen is built (before EA gives the sliders the Sim's values).
        internal static void Attach(CASBasics panel)
        {
            if (!Enabled || panel == null)
            {
                return;
            }
            try
            {
                if (BetterCASPetCatalog.IsPetSession())
                {
                    return;   // Create-a-Pet keeps EA's panels
                }
                ForgetDisposed();
                Add(panel, ThinHeavySliderField, true);
                Add(panel, MuscleSliderField, false);
                Add(panel, BreastSizeSliderField, true);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBodySliders.Attach", bcError);
            }
        }

        private static void Add(CASBasics panel, FieldInfo field, bool centered)
        {
            Slider slider = field != null ? field.GetValue(panel) as Slider : null;
            if (slider == null)
            {
                return;
            }

            Tracked tracked = null;
            for (int i = 0; i < sTracked.Count; i++)
            {
                if (ReferenceEquals(sTracked[i].Control, slider))
                {
                    tracked = sTracked[i];
                    break;
                }
            }
            if (tracked == null)
            {
                tracked = new Tracked();
                tracked.Control = slider;
                tracked.Centered = centered;
                tracked.BaseMin = slider.MinValue;
                tracked.BaseMax = slider.MaxValue;
                tracked.LastMin = slider.MinValue;
                tracked.LastMax = slider.MaxValue;
                tracked.BaseTooltip = slider.TooltipText;
                sTracked.Add(tracked);
                slider.MouseUp += OnSliderMouseUp;
            }
            Shape(tracked);
        }

        private static void ForgetDisposed()
        {
            for (int i = sTracked.Count - 1; i >= 0; i--)
            {
                Slider slider = sTracked[i].Control;
                if (slider == null || slider.Disposed)
                {
                    sTracked.RemoveAt(i);
                }
            }
        }

        // Gives a slider its range. Nothing is written when the range is already right,
        // which is always the case at x1.
        private static void Shape(Tracked tracked)
        {
            Slider slider = tracked.Control;

            // EA gave the slider another range since last time: that is its usual range now.
            if (slider.MinValue != tracked.LastMin || slider.MaxValue != tracked.LastMax)
            {
                tracked.BaseMin = slider.MinValue;
                tracked.BaseMax = slider.MaxValue;
            }

            int reach = Range < 1 ? 1 : Range;
            int least;
            int most;
            if (tracked.Centered)
            {
                int middle = (tracked.BaseMin + tracked.BaseMax) / 2;
                int half = (tracked.BaseMax - tracked.BaseMin) / 2;
                least = middle - half * reach;
                most = middle + half * reach;
            }
            else
            {
                least = tracked.BaseMin;
                most = tracked.BaseMax * reach;
            }

            if (slider.MaxValue != most || slider.MinValue != least)
            {
                slider.MaxValue = most;
                slider.MinValue = least;
            }
            tracked.LastMin = slider.MinValue;
            tracked.LastMax = slider.MaxValue;

            if (ShowTooltip)
            {
                string note = BetterCASText.Format(TooltipKey,
                    "BetterCAS: right-click to make the body sliders go further (x[0] now).", Range);
                slider.TooltipText = string.IsNullOrEmpty(tracked.BaseTooltip)
                    ? note
                    : tracked.BaseTooltip + "\n" + note;
            }
        }

        // A right-click on a body slider: the next range, for every body slider on screen.
        private static void OnSliderMouseUp(WindowBase sender, UIMouseEventArgs args)
        {
            try
            {
                if (!Enabled || args == null || args.MouseKey != MouseKeys.kMouseRight)
                {
                    return;
                }
                Range = Range >= WidestChoice ? 1 : Range + 1;
                BetterCASSettings.Store();   // kept for the next game

                ForgetDisposed();
                for (int i = 0; i < sTracked.Count; i++)
                {
                    Shape(sTracked[i]);
                }

                string message = Range <= 1
                    ? BetterCASText.Get(UsualMessageKey, "BetterCAS: the body sliders are back to their usual range.")
                    : BetterCASText.Format(WiderMessageKey, "BetterCAS: the body sliders now go [0] times as far.", Range);
                StyledNotification.Show(new StyledNotification.Format(message,
                    StyledNotification.NotificationStyle.kGameMessagePositive));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBodySliders.OnSliderMouseUp", bcError);
            }
        }
    }
}
