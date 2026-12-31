// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * "Is the player's mouse resting?"
     *
     * Measured in game (bettercas_timing): the game draws a catalog picture it has never
     * drawn at the very moment the picture is asked for, and with custom content that
     * takes about a tenth of a second each. Asked for while the player moves the mouse,
     * these pictures make the whole Create-a-Sim stutter.
     *
     * So the pictures prepared ahead of time (the pages the player has not reached yet)
     * are only drawn while the mouse rests: nothing on screen is following the hand at
     * that moment, and the drawing stops as soon as the mouse moves again.
     *
     * Call MouseStill() on every frame of the work that wants to know: the mouse is
     * followed from one call to the next.
     */
    internal static class BetterCASIdle
    {
        private static bool sKnown;
        private static float sX;
        private static float sY;
        private static int sSince;

        // true: the mouse has not moved for at least restMs milliseconds.
        internal static bool MouseStill(int restMs)
        {
            int now = System.Environment.TickCount;
            Vector2 cursor;
            try
            {
                cursor = UIManager.GetCursorPosition();
            }
            catch (Exception)
            {
                return true;   // unknown: do not hold the work back forever
            }
            if (!sKnown || Math.Abs(cursor.x - sX) > 0.5f || Math.Abs(cursor.y - sY) > 0.5f)
            {
                sKnown = true;
                sX = cursor.x;
                sY = cursor.y;
                sSince = now;
                return false;
            }
            return unchecked(now - sSince) >= restMs;
        }
    }
}
