// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.SimIFace;

namespace BetterCAS
{
    /*
     * Step-by-step log of the Babyborn scene, separate from the error log:
     * "BetterCAS_Babyborn..." in the game's user folder (Documents\Electronic Arts\The Sims 3).
     * Every line names its stage (AGE, INIT, CASP, CUSHION, NEST, POSE, OUTFIT, SEAT,
     * DESTROY, CAMERA, CAST), so a tester's file shows which step went wrong. Written through the
     * game's own export call, like BetterCASLog (a script cannot open files itself). At most 600
     * lines per game session, so it can never fill the disk; repeated identical lines are dropped.
     *
     * Off in the public build: the cheat "bettercas_devlogs" turns it on for testers (type it
     * before opening Create-a-Sim). Never throws.
     */
    internal static class BetterCASBabyLog
    {
        private const string FilePrefix = "BetterCAS_Babyborn";
        private const int MaxLines = 600;
        internal static bool Enabled;   // "bettercas_devlogs" (BetterCASReport)

        private static uint sHandle;
        private static bool sFileFailed;
        private static int sLines;
        private static bool sWriting;
        private static string sLast;

        internal static void Step(string stage, string text)
        {
            if (!Enabled || sWriting || sFileFailed || sLines >= MaxLines)
            {
                return;
            }
            sWriting = true;
            try
            {
                string line = "[" + stage + "] " + text;
                if (line == sLast)
                {
                    return;
                }
                sLast = line;
                sLines++;
                string head = string.Empty;
                if (sHandle == 0)
                {
                    Simulator.CreateExportFile(ref sHandle, FilePrefix);
                    if (sHandle == 0)
                    {
                        sFileFailed = true;
                        return;
                    }
                    head = "BetterCAS Babyborn log. Send this file with your screenshots.\r\n"
                        + "Build: " + BetterCASReport.BuildStamp + "\r\n\r\n";
                }
                string stamp;
                try
                {
                    stamp = DateTime.Now.ToString("HH:mm:ss");
                }
                catch (Exception)
                {
                    stamp = "--:--:--";
                }
                Append(head + stamp + " " + line + (sLines >= MaxLines ? "\r\n(log full)" : string.Empty) + "\r\n");
            }
            catch (Exception)
            {
                sFileFailed = true;
            }
            finally
            {
                sWriting = false;
            }
        }

        internal static void Fail(string stage, string text, Exception error)
        {
            Step(stage, "FAILED " + text + ": " + (error == null ? "?" : error.GetType().Name + ": " + error.Message));
            if (error != null)
            {
                BetterCASLog.Error("Babyborn." + stage + "." + text, error);
            }
        }

        private static void Append(string text)
        {
            const int chunkSize = 400;
            char[] chunk = new char[chunkSize + 1];
            int position = 0;
            while (position < text.Length)
            {
                int count = Math.Min(chunkSize, text.Length - position);
                text.CopyTo(position, chunk, 0, count);
                chunk[count] = (char)0;
                if (!Simulator.AppendToScriptErrorFile(sHandle, chunk))
                {
                    sFileFailed = true;
                    return;
                }
                position += count;
            }
        }
    }
}
