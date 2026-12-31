// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;

namespace BetterCAS
{
    /*
     * Calls to the game's own methods through reflection (MethodInfo.Invoke), for the
     * methods the game keeps private.
     *
     * Such a call can be refused: when another script mod has replaced that method with
     * its own (a script patch), reflection no longer takes the game's object as the
     * method's owner and throws a TargetException ("Unable to invoke an invalid target",
     * seen in a player's error log: EA's AddGridItem of the clothing catalog, the page
     * change then stopped half-way). A refused method is never asked again this game
     * session: the call gives null (false for the "was it added" kind of answers) and the
     * caller goes on. It is written once in the error log, with the class the method
     * belongs to now: the other mod's class, which names it in a bug report.
     *
     * An error inside the game's method itself (TargetInvocationException) is not caught
     * here: the callers handle it as before.
     */
    internal static class BetterCASCall
    {
        private static readonly Dictionary<MethodInfo, bool> sRefused = new Dictionary<MethodInfo, bool>();

        internal static object Invoke(MethodInfo method, object target, object[] arguments)
        {
            if (method == null || sRefused.ContainsKey(method))
            {
                return null;
            }
            try
            {
                return method.Invoke(target, arguments);
            }
            catch (TargetException bcError)
            {
                if (target == null && !method.IsStatic)
                {
                    // No object given (a window gone): not a refusal, the next call may work.
                    BetterCASLog.Error("BetterCASCall: " + Describe(method, target) + " called without its object", bcError);
                    return null;
                }
                sRefused[method] = true;
                BetterCASLog.Error("BetterCASCall: " + Describe(method, target) + " refused", bcError);
                return null;
            }
        }

        // Whether a call to this method was refused this game session.
        internal static bool Refused(MethodInfo method)
        {
            return method != null && sRefused.ContainsKey(method);
        }

        private static string Describe(MethodInfo method, object target)
        {
            string owner;
            try
            {
                owner = method.DeclaringType != null ? method.DeclaringType.FullName : "?";
            }
            catch (Exception)
            {
                owner = "?";
            }
            string on = target != null ? " on " + target.GetType().FullName : string.Empty;
            return method.Name + " (owner now: " + owner + on + ")";
        }
    }
}
