// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

namespace BetterCAS
{
    /*
     * Babyborn: numbers that come from the pose clips ("BetterCAS Newborn - Phase1\clips",
     * made by scripts\make_baby_clips.py from the approved Blender poses).
     *
     * Clip keys follow the game's age-masked form: the instance of "b_<rest>" is
     * (FNV64("a_<rest>", lower case) & 0x7FFFFFFFFFFFFFFF) ^ (0x8100 << 48), group 0 (checked: it gives
     * 0xF3C4532C130F2DF0 for EA's "b_idle_breathe_x").
     *
     * Cushion offset: where the nest's origin (footprint centre, at its bottom) goes relative to
     * the preview Sim's origin, in the Sim's own frame (x = right, y = up, z = forward), and its
     * turn in degrees. All zero: the clips lift and recline the baby with transformBone so that, in
     * the Blender scene both were fitted in, the nest's origin is the Sim's origin (the nest export
     * uses the same mirrored handedness as the baby rig since 2026-12-02).
     */
    internal static class BetterCASBabyPoseData
    {
        internal const float CushionOffsetX = 0f;
        internal const float CushionOffsetY = 0f;
        internal const float CushionOffsetZ = 0f;
        internal const float CushionOffsetYaw = 0f;

        internal static ulong ClipInstance(string clipName)
        {
            string name = clipName.ToLowerInvariant();
            if (name.StartsWith("b_"))
            {
                name = "a_" + name.Substring(2);
            }
            ulong hash = 14695981039346656037UL;
            foreach (char c in name)
            {
                hash *= 1099511628211UL;
                hash ^= (byte)c;
            }
            return (hash & 0x7FFFFFFFFFFFFFFFUL) ^ (0x8100UL << 48);
        }
    }
}
