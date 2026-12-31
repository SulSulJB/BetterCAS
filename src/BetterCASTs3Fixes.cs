// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace.CAS;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Ts3Fixes and its option kCasGrid (read in the installed Ts3Fixes: Fixes.Apply calls
     * ApplyCasGrid in every game, the option is only read inside its hooks).
     *
     * Ts3Fixes puts its own hook on two methods that Better CAS replaces too:
     * CASHair.PopulateTypesGrid (the hairstyles) and CASMakeup.PopulatePartsGrid (the makeups).
     * Option off (the default), its hook only times the game's method and calls it. Option on,
     * it empties the list of parts, lets the game's method run (Better CAS: an empty page) and
     * then fills the whole list itself, over several frames, without pages: Better CAS's
     * pages, pager and hide list were lost under a list of every item.
     *
     * Which of the two runs is the one that replaced the method last, and that depends on the
     * order the game starts the mods in. So, when a world has loaded (before any Create-a-Sim:
     * the method has never run), when Ts3Fixes's hook is the one in place on one of these two
     * methods, Better CAS's own replacement is put back on it (MonoPatcher.ReplaceMethod, as
     * MonoPatcher did at the start). Once per game: nothing runs on a frame, nothing is retried.
     * With kCasGrid on, those two lists are Better CAS's pages (they already load page by page);
     * every other fix of Ts3Fixes, kCasGrid's included, stays as it is.
     */
    internal static class BetterCASTs3Fixes
    {
        private const BindingFlags OwnInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private const string HookName = "PopulateHook";   // Ts3Fixes.Fixes.CasHairHook / CasMakeupHook

        private static bool sDone;

        internal static string State = "not looked at yet";

        internal static void Check()
        {
            if (sDone)
            {
                return;
            }
            sDone = true;
            try
            {
                List<string> taken = new List<string>();
                Take(typeof(CASHair), typeof(CASHairPatch_Pagination), "PopulateTypesGrid", new Type[] { typeof(bool) }, taken);
                Take(typeof(CASMakeup), typeof(CASMakeupPatch_Pagination_RemoveAll), "PopulatePartsGrid", new Type[] { typeof(BodyTypes) }, taken);
                State = taken.Count == 0
                    ? "no hook of Ts3Fixes on Better CAS's lists"
                    : "Better CAS's lists put back over Ts3Fixes's hook: " + string.Join(", ", taken.ToArray());
            }
            catch (Exception bcError)
            {
                State = "error: " + bcError.GetType().Name;
                BetterCASLog.Error("BetterCASTs3Fixes.Check", bcError);
            }
        }

        // Ts3Fixes's swap copies its hook over the game's method, its name and class with it: the
        // method of the game's class is then named "PopulateHook" and belongs to a class of
        // Ts3Fixes (made from the game's). So the class's methods are walked, not looked up by name.
        private static void Take(Type game, Type ours, string name, Type[] parameters, List<string> taken)
        {
            MethodInfo mine = ours.GetMethod(name, OwnInstance, null, parameters, null);
            if (mine == null)
            {
                return;
            }
            foreach (MethodInfo theirs in game.GetMethods(OwnInstance))
            {
                Type holder = theirs.DeclaringType;
                if (holder == null || holder.FullName == null
                    || holder.FullName.IndexOf("Ts3Fixes", StringComparison.OrdinalIgnoreCase) < 0
                    || (theirs.Name != name && theirs.Name != HookName)
                    || theirs.ReturnType != typeof(void) || !SameParameters(theirs, parameters))
                {
                    continue;   // the game's, Better CAS's or another mod's: left as it is
                }
                MonoPatcher.ReplaceMethod(theirs, mine);
                taken.Add(game.Name + "." + name);
                return;
            }
        }

        private static bool SameParameters(MethodInfo method, Type[] parameters)
        {
            ParameterInfo[] own = method.GetParameters();
            if (own.Length != parameters.Length)
            {
                return false;
            }
            for (int i = 0; i < own.Length; i++)
            {
                if (own[i].ParameterType != parameters[i])
                {
                    return false;
                }
            }
            return true;
        }
    }
}
