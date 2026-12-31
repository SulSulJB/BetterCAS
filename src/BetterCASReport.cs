// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using MonoPatcherLib;
using Sims3.SimIFace;

namespace BetterCAS
{
    /*
     * BetterCAS report: a text file that says what the game really runs.
     *
     * "BetterCAS_Report..." is written in the game's user folder
     * (Documents\Electronic Arts\The Sims 3), like the error log:
     *   - when a world has finished loading, only if WriteAtWorldLoad is true (it is
     *     false: the game's folder gets no file the player did not ask for);
     *   - when the player types "bettercas_report" in the cheat console.
     *
     * The same command also shows a short summary in a window of the game: the build
     * stamp, whether the face and eyebrow patches are in place, the errors so far. It
     * needs no file: it is the proof on screen of which compile the game runs. Test
     * builds also show the build stamp in a notification when a world has loaded.
     *
     * The file lists:
     *   1. the build stamp of this file (BuildStamp, changed by hand): which compile runs;
     *   2. every script the game loaded, and any other copy of BetterCAS among them;
     *   3. the BetterCAS classes this script holds;
     *   4. what MonoPatcher did: whether it finished patching this script, and, for each
     *      patch class, whether its methods are in MonoPatcher's own log;
     *   5. MonoPatcher's whole log.
     *
     * Kept in its own file. Started first thing by MainClass. Nothing here can stop the
     * game: every part is tried on its own.
     */
    internal static class BetterCASReport
    {
        // Changed by hand for each test build.
        internal const string BuildStamp = "2.2.1 finale 2 (2026-12-31)";

        // Test builds: the tooltip of the BetterCAS menu button also says which script
        // (BuildStamp) and which package (its "BetterCAS/Package:Stamp" text) the game
        // really loaded. Set to false for the public release.
        internal static readonly bool StampInMenu = false;

        // true: a report file (and the build stamp on screen) at each world load, for test
        // builds that need it. false: no file is written unless the player types
        // "bettercas_report" in the cheat console. The error log (BetterCAS_Errors) is not
        // concerned: it is only written when something fails.
        internal static bool WriteAtWorldLoad = false;

        // Set by MainClass when MonoPatcher.PatchAll() failed.
        internal static string PatchError;

        private const string FilePrefix = "BetterCAS_Report";
        private const string CommandName = "bettercas_report";
        // Switches the developer timing on and off (BetterCASTiming): how long each step of
        // opening a catalog or turning a page takes. The measures go in the report file.
        private const string TimingCommandName = "bettercas_timing";
        // Switches the light content icons of Create-a-Sim off and on (BetterCASLightIcons),
        // to compare with the game's own.
        private const string LightIconsCommandName = "bettercas_lighticons";
        // Switches the developer logs on and off for testers: the Babyborn step log
        // (BetterCAS_Babyborn) and the interface probes (BetterCAS_UiProbe). Off in the public
        // build: no file is written unless the player asks.
        private const string DevLogsCommandName = "bettercas_devlogs";
        private const string NewLine = "\r\n";

        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags AnyMember = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // The classes whose presence tells which version of the code this script is.
        private static readonly string[] WatchedClasses = new string[]
        {
            "BetterCAS.MainClass",
            "BetterCAS.CASHairPatch_Pagination",
            "BetterCAS.CASClothingCategoryPatch",
            "BetterCAS.BetterCASHidePacks",
            "BetterCAS.BetterCASSliders",
            "BetterCAS.BetterCASFacePanels",
            "BetterCAS.CASFacialBlendPanelPresetsPatch",
            "BetterCAS.CASEyebrowsPresetsPatch",
            "BetterCAS.BetterCASSwatches",
            "CASSwatches.Swatches",
            "BetterCAS.OutfitUtilsKeepOtherAgesPatch",
            "BetterCAS.BetterCASEditSimAge",
            "BetterCAS.BetterCASMemory",
            "BetterCAS.BetterCASSliderTools",
            "BetterCAS.BetterCASOptions",
            "BetterCAS.BetterCASIdle",
            "BetterCAS.BetterCASPackBadges",
            "BetterCAS.CustomContentIconPackIconPatch",
            "BetterCAS.BetterCASCareerOutfit",
            "BetterCAS.BetterCASEditUniform",
            "BetterCAS.CASBeardTypesPatch",
            "BetterCAS.BetterCASLightIcons",
            "BetterCAS.CustomContentIconLightLayoutPatch",
            "BetterCAS.BetterCASTileReuse",
            "BetterCAS.BetterCASTabLeave"
        };

        private static bool sStarted;
        private static bool sWritten;
        private static EventHandler sOnWorld;
        private static CommandHandler sCommand;
        private static CommandHandler sTimingCommand;
        private static CommandHandler sLightIconsCommand;
        private static CommandHandler sDevLogsCommand;

        internal static void Start()
        {
            if (sStarted)
            {
                return;
            }
            sStarted = true;
            try
            {
                sOnWorld = OnWorldLoadFinished;
                World.OnWorldLoadFinishedEventHandler += sOnWorld;
            }
            catch (Exception)
            {
            }
        }

        private static void OnWorldLoadFinished(object sender, EventArgs e)
        {
            try
            {
                if (sCommand == null)
                {
                    sCommand = OnCommand;
                }
                CommandSystem.UnregisterCommand(CommandName);
                CommandSystem.RegisterCommand(CommandName, "Shows the state of BetterCAS and writes its report file.", sCommand);
                if (sTimingCommand == null)
                {
                    sTimingCommand = OnTimingCommand;
                }
                CommandSystem.UnregisterCommand(TimingCommandName);
                CommandSystem.RegisterCommand(TimingCommandName, "Switches the BetterCAS timing measures on or off.", sTimingCommand);
                if (sLightIconsCommand == null)
                {
                    sLightIconsCommand = OnLightIconsCommand;
                }
                CommandSystem.UnregisterCommand(LightIconsCommandName);
                CommandSystem.RegisterCommand(LightIconsCommandName, "Switches the light content icons of BetterCAS off or on.", sLightIconsCommand);
                if (sDevLogsCommand == null)
                {
                    sDevLogsCommand = OnDevLogsCommand;
                }
                CommandSystem.UnregisterCommand(DevLogsCommandName);
                CommandSystem.RegisterCommand(DevLogsCommandName, "Switches the BetterCAS developer logs (Babyborn, interface probes) on or off.", sDevLogsCommand);
            }
            catch (Exception)
            {
            }
            if (!WriteAtWorldLoad)
            {
                return;
            }
            if (!sWritten)
            {
                sWritten = Write();
            }
            // Once the game runs again: the file if it could not be made yet, and the
            // build stamp on screen.
            try
            {
                Simulator.AddObject(new Sims3.UI.OneShotFunctionTask(delegate
                {
                    AfterWorldLoad();
                }));
            }
            catch (Exception)
            {
            }
        }

        private static void AfterWorldLoad()
        {
            try
            {
                if (!sWritten)
                {
                    sWritten = Write();
                }
                Sims3.UI.StyledNotification.Show(new Sims3.UI.StyledNotification.Format(
                    "BetterCAS, build " + BuildStamp + ". Cheat console (Ctrl+Shift+C): " + CommandName,
                    Sims3.UI.StyledNotification.NotificationStyle.kSystemMessage));
            }
            catch (Exception)
            {
            }
        }

        // The cheat console command: the file, and the summary in a window of the game
        // (shown from here, like MonoPatcher's own commands).
        private static int OnCommand(object[] parameters)
        {
            bool written = false;
            try
            {
                written = Write();
            }
            catch (Exception)
            {
            }
            string text;
            try
            {
                text = Summary(written);
            }
            catch (Exception error)
            {
                text = "BetterCAS, build " + BuildStamp + "\nThe summary could not be built: " + error.Message;
            }
            try
            {
                Sims3.UI.SimpleMessageDialog.Show("BetterCAS", text);
            }
            catch (Exception)
            {
            }
            return 1;
        }

        private static int OnTimingCommand(object[] parameters)
        {
            try
            {
                BetterCASTiming.Enabled = !BetterCASTiming.Enabled;
                Sims3.UI.SimpleMessageDialog.Show("BetterCAS", BetterCASTiming.Enabled
                    ? "Timing measures: ON.\nOpen the catalogs and change category a few times, then type " + CommandName + "."
                    : "Timing measures: off.");
            }
            catch (Exception)
            {
            }
            return 1;
        }

        private static int OnDevLogsCommand(object[] parameters)
        {
            try
            {
                bool on = !BetterCASBabyLog.Enabled;
                BetterCASBabyLog.Enabled = on;
                BetterCASUiProbe.Enabled = on;
                Sims3.UI.SimpleMessageDialog.Show("BetterCAS", on
                    ? "Developer logs: ON.\nFiles BetterCAS_Babyborn and BetterCAS_UiProbe in the game's documents folder, from the next Create-a-Sim."
                    : "Developer logs: off.");
            }
            catch (Exception)
            {
            }
            return 1;
        }

        private static int OnLightIconsCommand(object[] parameters)
        {
            try
            {
                BetterCASLightIcons.ToggleOff();
                Sims3.UI.SimpleMessageDialog.Show("BetterCAS", BetterCASLightIcons.Off
                    ? "Light content icons: OFF.\nThe catalogs opened from now on use the game's own."
                    : "Light content icons: on.\nThe catalogs opened from now on use them.");
            }
            catch (Exception)
            {
            }
            return 1;
        }

        // true: the file was made and all of the text went in.
        private static bool Write()
        {
            string text;
            try
            {
                text = Compose();
            }
            catch (Exception error)
            {
                text = "BetterCAS report: it could not be built." + NewLine + error;
            }
            return WriteFile(text);
        }

        // ================================================================ the summary

        // A dozen short lines: they fit in a window of the game on any screen.
        private static string Summary(bool fileWritten)
        {
            Assembly own = typeof(BetterCASReport).Assembly;
            string log = string.Empty;
            try
            {
                log = MonoPatcher.ReplacementLog ?? string.Empty;
            }
            catch (Exception)
            {
            }

            StringBuilder text = new StringBuilder();
            text.Append("Build: ").Append(BuildStamp).Append("\n");
            text.Append("Copies of BetterCAS in the game: ").Append(Try(delegate { return CountCopies(own).ToString(); })).Append("\n");
            text.Append("MonoPatcher went through this script: ").Append(Try(delegate { return PatchingFinished(own); })).Append("\n");
            text.Append("Error from MonoPatcher: ").Append(PatchError != null ? Short(PatchError, 300) : "none").Append("\n");
            text.Append("NRaas MasterController: ").Append(BetterCASMasterController.State).Append("\n");
            text.Append("Ts3Fixes (kCasGrid): ").Append(BetterCASTs3Fixes.State).Append("\n");
            text.Append("Face presets (PopulatePresetsGrid): ").Append(InLog(log, "PopulatePresetsGrid") ? "replaced" : "NOT REPLACED").Append("\n");
            text.Append("Eyebrows (PopulateEyebrowGrid): ").Append(InLog(log, "PopulateEyebrowGrid") ? "replaced" : "NOT REPLACED").Append("\n");
            text.Append("Patch classes complete: ").Append(Try(delegate
            {
                int complete;
                int total;
                AppendPatchClasses(null, own, log, out complete, out total);
                return complete + " of " + total;
            })).Append("\n");
            text.Append("Face panels with pages now: ").Append(Try(delegate { return FacePanelsBound(own); })).Append("\n");
            text.Append("Swatches, fix for reused tiles: ").Append(Try(delegate { return SwatchesFix(own); })).Append("\n");
            text.Append("Errors written so far: ").Append(Try(delegate { return ErrorLogState(own); })).Append("\n");
            text.Append("Report file: ").Append(fileWritten ? "written" : "NOT WRITTEN (the game refused the file)");
            return text.ToString();
        }

        private delegate string Line();

        // One line of the summary: its own error instead of no summary at all.
        private static string Try(Line line)
        {
            try
            {
                return line();
            }
            catch (Exception error)
            {
                Exception inner = error;
                while (inner.InnerException != null)
                {
                    inner = inner.InnerException;
                }
                return "(error: " + inner.GetType().Name + ": " + Short(inner.Message, 200) + ")";
            }
        }

        private static string Short(string text, int length)
        {
            if (text == null)
            {
                return string.Empty;
            }
            return text.Length > length ? text.Substring(0, length) + "..." : text;
        }

        private static bool InLog(string log, string methodName)
        {
            return log.IndexOf("Replaced " + methodName + " (") >= 0;
        }

        private static int CountCopies(Assembly own)
        {
            int copies = 0;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (object.ReferenceEquals(assembly, own))
                {
                    copies++;
                    continue;
                }
                try
                {
                    if ((object)assembly.GetType("BetterCAS.MainClass") != null)
                    {
                        copies++;
                    }
                }
                catch (Exception)
                {
                }
            }
            return copies;
        }

        // MonoPatcher adds a script to this list only when it went through all of it.
        // The script is looked for by name: in the game, the entry of the list and
        // typeof(...).Assembly are not always the same object for the same script.
        private static string PatchingFinished(Assembly own)
        {
            FieldInfo field = typeof(MonoPatcher).GetField("AlreadyPatchedAssemblies", AnyStatic);
            System.Collections.IEnumerable list = (object)field != null ? field.GetValue(null) as System.Collections.IEnumerable : null;
            if (list == null)
            {
                return "unknown";
            }
            string name = own.FullName;
            foreach (object entry in list)
            {
                Assembly assembly = entry as Assembly;
                if ((object)assembly != null && (object.ReferenceEquals(assembly, own) || assembly.FullName == name))
                {
                    return "yes";
                }
            }
            return "NO (this script is not in MonoPatcher's list of fully patched scripts)";
        }

        // How many face / eyebrow panels the paging code holds: 0 after a visit to Eyes,
        // Nose, Mouth or Head means the code was not reached, or gave up.
        private static string FacePanelsBound(Assembly own)
        {
            Type type = own.GetType("BetterCAS.BetterCASFacePanels");
            if ((object)type == null)
            {
                return "the class is not in this script";
            }
            FieldInfo enabled = type.GetField("Enabled", AnyStatic);
            FieldInfo field = type.GetField("sContexts", AnyStatic);
            System.Collections.ICollection list = (object)field != null ? field.GetValue(null) as System.Collections.ICollection : null;
            string count = list != null ? list.Count.ToString() : "unknown";
            if ((object)enabled != null && !(bool)enabled.GetValue(null))
            {
                count += " (switched off)";
            }
            return count;
        }

        private static string SwatchesFix(Assembly own)
        {
            Type type = own.GetType("CASSwatches.Swatches");
            if ((object)type == null)
            {
                return "the class is not in this script";
            }
            return (object)type.GetMethod("ShownTileStillSame", AnyStatic) != null ? "in this script" : "NOT in this script";
        }

        private static string ErrorLogState(Assembly own)
        {
            Type type = own.GetType("BetterCAS.BetterCASLog");
            if ((object)type == null)
            {
                return "unknown";
            }
            FieldInfo lines = type.GetField("sLines", AnyStatic);
            FieldInfo failed = type.GetField("sFileFailed", AnyStatic);
            string text = (object)lines != null ? lines.GetValue(null).ToString() : "unknown";
            if ((object)failed != null && (bool)failed.GetValue(null))
            {
                text += " (the game refused the error file: errors are not written)";
            }
            return text;
        }

        // ================================================================ the text

        private static string Compose()
        {
            StringBuilder text = new StringBuilder();
            text.Append("BetterCAS report. Send this file with your bug report.").Append(NewLine);
            text.Append("Build stamp: ").Append(BuildStamp).Append(NewLine);

            Assembly own = typeof(BetterCASReport).Assembly;
            string log = string.Empty;
            try
            {
                log = MonoPatcher.ReplacementLog ?? string.Empty;
            }
            catch (Exception error)
            {
                text.Append("MonoPatcher's log could not be read: ").Append(error.Message).Append(NewLine);
            }

            Section(text, "This script");
            try
            {
                text.Append("  ").Append(own.FullName).Append(NewLine);
            }
            catch (Exception error)
            {
                text.Append("  (error: ").Append(error.Message).Append(")").Append(NewLine);
            }

            Section(text, "Scripts the game loaded");
            try
            {
                AppendScripts(text, own);
            }
            catch (Exception error)
            {
                text.Append("  (error: ").Append(error).Append(")").Append(NewLine);
            }

            Section(text, "BetterCAS classes in this script");
            try
            {
                AppendClasses(text, own);
            }
            catch (Exception error)
            {
                text.Append("  (error: ").Append(error).Append(")").Append(NewLine);
            }

            Section(text, "MonoPatcher");
            try
            {
                AppendPatcher(text, own);
            }
            catch (Exception error)
            {
                text.Append("  (error: ").Append(error).Append(")").Append(NewLine);
            }

            Section(text, "Patch classes of this script, in MonoPatcher's order");
            try
            {
                int complete;
                int total;
                AppendPatchClasses(text, own, log, out complete, out total);
            }
            catch (Exception error)
            {
                text.Append("  (error: ").Append(error).Append(")").Append(NewLine);
            }

            Section(text, "State");
            text.Append("  Face panels with pages now: ").Append(Try(delegate { return FacePanelsBound(own); })).Append(NewLine);
            text.Append("  Swatches, fix for reused tiles: ").Append(Try(delegate { return SwatchesFix(own); })).Append(NewLine);
            text.Append("  Errors written so far: ").Append(Try(delegate { return ErrorLogState(own); })).Append(NewLine);
            text.Append("  Menu rows: ").Append(Try(delegate { return BetterCASHideListCornerButton.DescribeRows(); })).Append(NewLine);
            text.Append("  Memory, as the game counts it: ").Append(Try(delegate { return GameUtils.GetCurrentMemoryUsage().ToString(); }))
                .Append("; scripts ").Append(Try(delegate { return (GC.GetTotalMemory(false) / 1048576L).ToString(); })).Append(" MB").Append(NewLine);
            text.Append("  Edit uniform: ").Append(Try(delegate { return BetterCASCareerOutfit.Describe(); })).Append(NewLine);
            text.Append("  Category window, Hair: ").Append(Try(delegate { return BetterCASOutfitCategory.LastState; })).Append(NewLine);
            text.Append("  Category window, Makeup: ").Append(Try(delegate { return BetterCASMakeupOutfit.LastState; })).Append(NewLine);
            text.Append("  Light content icons: ").Append(Try(delegate { return BetterCASLightIcons.Describe(); })).Append(NewLine);
            text.Append("  Button states from native twins: ").Append(Try(delegate { return BetterCASTwinStyle.Describe(); })).Append(NewLine);
            text.Append("  Screens the theme left out, buttons recoloured: ").Append(Try(delegate { return BetterCASThemeGap.Describe(); })).Append(NewLine);
            text.Append("  Hair, colour buttons row: ").Append(Try(delegate { return CASHairPatch_Pagination.DescribeColorRow(); })).Append(NewLine);
            text.Append("  Hair, one hair colour per outfit: ").Append(Try(delegate { return BetterCASHairColors.Describe(); })).Append(NewLine);

            Section(text, "Timing (" + TimingCommandName + ")");
            try
            {
                text.Append(BetterCASTiming.History.Replace("\r\n", "\n").Replace("\n", NewLine)).Append(NewLine);
            }
            catch (Exception error)
            {
                text.Append("  (error: ").Append(error.Message).Append(")").Append(NewLine);
            }

            Section(text, "MonoPatcher's log");
            text.Append(log.Replace("\r\n", "\n").Replace("\n", NewLine)).Append(NewLine);
            return text.ToString();
        }

        private static void Section(StringBuilder text, string title)
        {
            text.Append(NewLine).Append("== ").Append(title).Append(NewLine);
        }

        // Every script, and whether it holds BetterCAS too (two copies: the game runs
        // only one of them, not always the newer).
        private static void AppendScripts(StringBuilder text, Assembly own)
        {
            Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
            int copies = 0;
            foreach (Assembly assembly in all)
            {
                string name = "?";
                try
                {
                    name = assembly.FullName;
                }
                catch (Exception)
                {
                }
                string mark = string.Empty;
                if (object.ReferenceEquals(assembly, own))
                {
                    mark = "   <- this script";
                    copies++;
                }
                else
                {
                    bool other = false;
                    try
                    {
                        other = (object)assembly.GetType("BetterCAS.MainClass") != null;
                    }
                    catch (Exception)
                    {
                    }
                    if (other)
                    {
                        mark = "   <- ANOTHER COPY OF BetterCAS";
                        copies++;
                    }
                }
                text.Append("  ").Append(name).Append(mark).Append(NewLine);
            }
            text.Append("  Scripts: ").Append(all.Length).Append(". Copies of BetterCAS: ").Append(copies).Append(".").Append(NewLine);
        }

        private static void AppendClasses(StringBuilder text, Assembly own)
        {
            foreach (string name in WatchedClasses)
            {
                Type type = own.GetType(name);
                text.Append("  ").Append(name).Append(": ").Append((object)type != null ? "yes" : "NO");
                if ((object)type != null && name == "BetterCAS.BetterCASFacePanels")
                {
                    text.Append(" (eyebrows code: ")
                        .Append((object)type.GetMethod("FillEyebrows", AnyStatic) != null ? "yes" : "NO").Append(")");
                }
                text.Append(NewLine);
            }
        }

        private static void AppendPatcher(StringBuilder text, Assembly own)
        {
            text.Append("  Methods replaced, all mods: ").Append(MonoPatcher.ReplacementCount).Append(NewLine);

            string finished;
            try
            {
                finished = PatchingFinished(own);
            }
            catch (Exception error)
            {
                finished = "unknown (" + error.Message + ")";
            }
            text.Append("  Patching of this script finished: ").Append(finished).Append(NewLine);
            text.Append("  Error from MonoPatcher.PatchAll: ").Append(PatchError != null ? PatchError : "none").Append(NewLine);
            text.Append("  Who patches: ").Append(Try(delegate { return PluginMode(own); })).Append(NewLine);
            text.Append("  Scripts MonoPatcher holds as patched: ").Append(Try(delegate { return PatchedScripts(); })).Append(NewLine);
            text.Append("  Stack probe: ").Append(Try(delegate { return StackProbe(); })).Append(NewLine);
            text.Append("  Reading this script as MonoPatcher does: ").Append(Try(delegate { return PatchWalk(own); })).Append(NewLine);
        }

        // For each patch class: the methods that have the name of a method of the EA
        // class, and whether MonoPatcher's log says it replaced a method of that name.
        // text: null for the counts alone.
        private static void AppendPatchClasses(StringBuilder text, Assembly own, string log, out int complete, out int total)
        {
            complete = 0;
            total = 0;
            Type[] types = own.GetTypes();
            int classes = 0;
            foreach (Type type in types)
            {
                object[] attributes = type.GetCustomAttributes(typeof(TypePatchAttribute), false);
                if (attributes == null || attributes.Length == 0)
                {
                    continue;
                }
                classes++;
                Type target = null;
                try
                {
                    FieldInfo targetField = attributes[0].GetType().GetField("Type", AnyInstance);
                    target = (object)targetField != null ? targetField.GetValue(attributes[0]) as Type : null;
                }
                catch (Exception)
                {
                }

                // The methods MonoPatcher would replace: same name AND same parameter types
                // as a method of the EA class (Utility.FindEquivalentMethod). A helper of the
                // patch class that only shares a name with an EA method is not a patch.
                MethodInfo[] targetMethods = (object)target != null ? target.GetMethods(AnyMember) : null;

                int wanted = 0;
                int found = 0;
                string missing = string.Empty;
                Dictionary<string, bool> seen = new Dictionary<string, bool>();
                foreach (MethodInfo method in type.GetMethods(AnyMember))
                {
                    if ((object)method.DeclaringType != (object)type || !HasEquivalent(targetMethods, method)
                        || seen.ContainsKey(method.Name))
                    {
                        continue;
                    }
                    seen[method.Name] = true;
                    wanted++;
                    if (InLog(log, method.Name))
                    {
                        found++;
                    }
                    else
                    {
                        missing += (missing.Length > 0 ? ", " : string.Empty) + method.Name;
                    }
                }

                total++;
                if (found == wanted)
                {
                    complete++;
                }
                if (text == null)
                {
                    continue;
                }
                text.Append("  ").Append(found == wanted ? "[ok]      " : "[MISSING] ")
                    .Append(type.Name).Append(" -> ").Append((object)target != null ? target.Name : "?")
                    .Append(": ").Append(found).Append(" of ").Append(wanted).Append(" in the log");
                if (missing.Length > 0)
                {
                    text.Append(". Not replaced: ").Append(missing);
                }
                text.Append(NewLine);
            }
            if (text != null)
            {
                text.Append("  Patch classes: ").Append(classes).Append(".").Append(NewLine);
            }
        }

        // MonoPatcher's own test (Utility.FindEquivalentMethod): name and parameter types.
        private static bool HasEquivalent(MethodInfo[] targets, MethodInfo method)
        {
            if (targets == null)
            {
                return false;
            }
            ParameterInfo[] own = method.GetParameters();
            foreach (MethodInfo target in targets)
            {
                if (target.Name != method.Name)
                {
                    continue;
                }
                ParameterInfo[] theirs = target.GetParameters();
                if (theirs.Length != own.Length)
                {
                    continue;
                }
                bool same = true;
                for (int i = 0; i < own.Length; i++)
                {
                    if ((object)own[i].ParameterType != (object)theirs[i].ParameterType)
                    {
                        same = false;
                        break;
                    }
                }
                if (same)
                {
                    return true;
                }
            }
            return false;
        }

        // ---- why "patching finished" can say NO while every patch is in the log

        // [Plugin] or [Plugin(false)] on MainClass: who asks for the patches.
        private static string PluginMode(Assembly own)
        {
            Type main = own.GetType("BetterCAS.MainClass");
            if ((object)main == null)
            {
                return "MainClass not found";
            }
            object[] attributes = main.GetCustomAttributes(typeof(PluginAttribute), false);
            if (attributes == null || attributes.Length == 0)
            {
                return "no [Plugin] on MainClass";
            }
            FieldInfo auto = attributes[0].GetType().GetField("ApplyPatchesAutomatically", AnyInstance);
            if ((object)auto == null)
            {
                return "unknown";
            }
            return (bool)auto.GetValue(attributes[0])
                ? "MonoPatcher patches after MainClass is made ([Plugin])"
                : "MainClass asks for its patches itself ([Plugin(false)])";
        }

        // The scripts MonoPatcher holds as fully patched.
        private static string PatchedScripts()
        {
            FieldInfo field = typeof(MonoPatcher).GetField("AlreadyPatchedAssemblies", AnyStatic);
            System.Collections.IEnumerable list = (object)field != null ? field.GetValue(null) as System.Collections.IEnumerable : null;
            if (list == null)
            {
                return "unknown";
            }
            int count = 0;
            string names = string.Empty;
            foreach (object entry in list)
            {
                Assembly assembly = entry as Assembly;
                count++;
                if (count <= 40)
                {
                    names += (names.Length > 0 ? ", " : string.Empty)
                        + ((object)assembly != null ? assembly.GetName().Name : "?");
                }
            }
            return count + (names.Length > 0 ? " (" + names + ")" : string.Empty);
        }

        // MonoPatcher.PatchAll() finds the script to patch from the caller's stack frame
        // (new StackTrace().GetFrame(1)). The same question, asked here.
        private static string StackProbe()
        {
            return StackProbeInner();
        }

        private static string StackProbeInner()
        {
            System.Diagnostics.StackTrace trace = new System.Diagnostics.StackTrace();
            string result = "frames " + trace.FrameCount;
            for (int i = 0; i < trace.FrameCount && i < 3; i++)
            {
                MethodBase method = trace.GetFrame(i).GetMethod();
                Type owner = (object)method != null ? method.ReflectedType : null;
                result += "; [" + i + "] " + ((object)method != null ? method.Name : "?")
                    + " in " + ((object)owner != null ? owner.Assembly.GetName().Name : "?");
            }
            return result;
        }

        // What MonoPatcher.PatchAll reads on every type of this script, without replacing
        // anything: the first types on which one of these reads fails are named.
        private static string PatchWalk(Assembly own)
        {
            Type[] types = own.GetTypes();
            int failed = 0;
            string errors = string.Empty;
            foreach (Type type in types)
            {
                try
                {
                    object[] patches = type.GetCustomAttributes(typeof(TypePatchAttribute), false);
                    foreach (object patch in patches)
                    {
                        FieldInfo targetField = patch.GetType().GetField("Type", AnyInstance);
                        Type target = (object)targetField != null ? targetField.GetValue(patch) as Type : null;
                        if ((object)target != null)
                        {
                            target.GetMethods(AnyMember);
                            target.GetProperties(AnyMember);
                        }
                    }
                    foreach (MethodInfo method in type.GetMethods(AnyMember))
                    {
                        method.GetCustomAttributes(typeof(ReplaceMethodAttribute), false);
                        method.GetParameters();
                    }
                    foreach (PropertyInfo property in type.GetProperties(AnyMember))
                    {
                        property.GetCustomAttributes(typeof(ReplacePropertyAttribute), false);
                    }
                }
                catch (Exception error)
                {
                    failed++;
                    if (failed <= 5)
                    {
                        errors += NewLine + "      " + type.FullName + ": " + error.GetType().Name + ": " + Short(error.Message, 200);
                    }
                }
            }
            return types.Length + " types, " + (failed == 0 ? "no error" : failed + " with an error:" + errors);
        }

        // ================================================================ the file

        // The game reads a zero-ended character array: the text goes in pieces. The file is
        // written whole at once, then closed (it was left open, one more each time the
        // command was typed).
        private static bool WriteFile(string text)
        {
            uint handle = 0U;
            try
            {
                Simulator.CreateExportFile(ref handle, FilePrefix);
                if (handle == 0U)
                {
                    return false;
                }
                const int chunkSize = 400;
                char[] chunk = new char[chunkSize + 1];
                int position = 0;
                while (position < text.Length)
                {
                    int count = Math.Min(chunkSize, text.Length - position);
                    text.CopyTo(position, chunk, 0, count);
                    chunk[count] = (char)0;
                    if (!Simulator.AppendToScriptErrorFile(handle, chunk))
                    {
                        return false;
                    }
                    position += count;
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                try
                {
                    if (handle != 0U)
                    {
                        Simulator.CloseScriptErrorFile(handle);
                    }
                }
                catch (Exception)
                {
                }
            }
        }
    }
}
