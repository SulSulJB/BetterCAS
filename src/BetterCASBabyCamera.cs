// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Babyborn: the CAS camera for a Baby.
     *
     * The camera itself is data, not code: CASController.RefreshCamera asks the game for the
     * poses "<age>basenew", "<age>facenew"... (age = CASAgeGenderFlags name, so "Babybasenew"),
     * read from the CAS camera ini resources (type 0x1F886EAD, instances A443A899E326F860 and
     * 0EA0B25EE03B44A6) that BetterCAS already ships. The game has no Baby sections at all, so
     * BetterCAS's copies now carry [BabyBaseNew], [BabyFaceNew]... framed low and close for a
     * small reclined baby. Every other age keeps its own sections, so choosing another age
     * restores the usual framing by itself (RefreshCamera runs on every age click).
     * This class only logs what happens, for the test.
     */
    internal static class BetterCASBabyCamera
    {
        private static bool sOn;

        internal static void OnBabySelected()
        {
            if (!sOn)
            {
                sOn = true;
                BetterCASBabyLog.Step("CAMERA", "Baby camera poses requested by the game (Babybasenew / Babyfacenew...), from BetterCAS's camera files");
            }
        }

        internal static void Restore(string why)
        {
            if (sOn)
            {
                sOn = false;
                BetterCASBabyLog.Step("CAMERA", "back to the usual camera of the age (" + why + ")");
            }
        }

        internal static void Tick()
        {
        }

        internal static string Describe()
        {
            return sOn ? "Baby framing" : "usual framing";
        }
    }
}
