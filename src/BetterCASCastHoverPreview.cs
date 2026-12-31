// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Metadata;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Hover preview in Create-a-Style, in the CAS.
     *
     * In Create-a-Style for clothing, accessories or shoes, resting the mouse
     * on a pattern thumbnail shows it on the Sim right away. When the mouse
     * leaves, the real pattern comes back. A real click is handled by the game
     * as usual.
     *
     * - Only handles Sim parts (CASCompositorObject). Objects, walls and floors
     *   are left alone.
     * - If Better Build (also by Jojobou) is installed: its "eye" button
     *   (preview on / off) is respected, its on-demand thumbnails are
     *   recognized, and its color cards (harmonies, saved colors) are also
     *   previewed on the Sim. Without Better Build, everything else still works.
     *
     * How: the game call ICASModel.RequestCommitPresetToPart (the one
     * Create-a-Style uses for a part, and that its Undo uses to put it back),
     * with a TEMPORARY COPY of the preset. Create-a-Style's preset and undo list
     * are never touched. If Create-a-Style closes during a preview, the real
     * pattern is put back on the Sim.
     *
     * Attach() is called each time the CAS activates (see QuickRemove.cs). It
     * listens to the scene window and does nothing while Create-a-Style is closed.
     */
    public static class BetterCASCastHoverPreview
    {
        // The mouse must rest on a thumbnail this long (ms) before the preview.
        private const int DwellMs = 300;

        // Safety: a preview that has not finished after this long (ms) is forgotten.
        private const int BusyTimeoutMs = 8000;

        // A color card reported by Better Build longer ago than this (ms) is ignored.
        private const int ColorReportMaxAgeMs = 300;

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo GridField = typeof(CASCompositorController).GetField("mMaterialsWindowGrid", InstanceFlags);
        private static readonly FieldInfo SkewerWindowsField = typeof(CASCompositorController).GetField("mMaterialsSkewerPatternWindow", InstanceFlags);
        private static readonly FieldInfo PresetField = typeof(CASCompositorController).GetField("mCurrentPreset", InstanceFlags);
        private static readonly FieldInfo DesignObjectField = typeof(CASCompositorController).GetField("mCurrentDesignObject", InstanceFlags);
        private static readonly PropertyInfo SelectedPatternProperty = typeof(CASCompositorController).GetProperty("MaterialSkewerSelectedPattern", InstanceFlags);
        private static readonly PropertyInfo SelectedColorProperty = typeof(CASCompositorController).GetProperty("SelectedColorIndex", InstanceFlags);
        private static readonly FieldInfo SavedColorsField = typeof(CASCompositorController).GetField("mSavedColors", InstanceFlags);
        private static readonly FieldInfo LinkButtonField = typeof(CASCompositorController).GetField("mColorsDragButton", InstanceFlags);

        private static readonly Type CASDesignObjectType = typeof(CASCompositorController).GetNestedType("CASCompositorObject", InstanceFlags);
        private static readonly FieldInfo CASPartField = CASDesignObjectType != null ? CASDesignObjectType.GetField("mCASPart", InstanceFlags) : null;

        // ---------------------------------------------------------------- state

        private static WindowBase sHost;

        private static object sHoverTag;
        private static int sHoverSince;
        private static object sShownTag;
        private static Vector3 sShownColor;
        private static Vector3 sHoverColor;
        private static object sTrackedObject;
        private static bool sBusy;
        private static int sBusySince;

        // What Create-a-Style held when the preview started.
        private static int sRow = -1;
        private static string[] sVars;
        private static Dictionary<string, Complate> sOriginals;
        private static Dictionary<string, Sims3.SimIFace.Color[]> sOriginalColors;

        // To put the real pattern back if Create-a-Style closes during a preview.
        private static CASPart sShownPart;
        private static bool sHasRealPreset;
        private static KeyValuePair<string, Dictionary<string, Complate>> sRealPreset;

        // ---------------------------------------------------------------- attach

        public static void Attach()
        {
            try
            {
                WindowBase scene = UIManager.GetSceneWindow();
                if (scene == null)
                {
                    return;
                }
                if (sHost != null && !ReferenceEquals(sHost, scene))
                {
                    sHost.Tick -= OnTick;
                }
                sHost = scene;
                sHost.Tick -= OnTick;
                sHost.Tick += OnTick;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCastHoverPreview.Attach", bcError);
                // The preview is a bonus: never break the CAS.
            }
        }

        private static void ResetState()
        {
            sHoverTag = null;
            sShownTag = null;
            sBusy = false;
            sRow = -1;
            sVars = null;
            sOriginals = null;
            sOriginalColors = null;
            sHasRealPreset = false;
        }

        // ---------------------------------------------------------------- every frame

        private static void OnTick(WindowBase sender, UIEventArgs eventArgs)
        {
            try
            {
                if (sBusy && System.Environment.TickCount - sBusySince > BusyTimeoutMs)
                {
                    sBusy = false;
                }

                // Create-a-Style closed during a preview: put the real pattern back.
                CASCompositorController controller = CASCompositorController.Instance;
                if (controller == null)
                {
                    PutBackAfterClose();
                    return;
                }

                object designObject = DesignObjectField != null ? DesignObjectField.GetValue(controller) : null;
                FollowDesignObject(designObject);
                if (!IsCasPart(designObject))
                {
                    return;   // object / wall / floor: not ours
                }

                if (!BetterBuildEyeOn() || controller.Dragging)
                {
                    sHoverTag = null;
                    Restore(controller);
                    return;
                }

                object tag = null;
                ItemGrid grid = GridField != null ? GridField.GetValue(controller) as ItemGrid : null;
                if (grid != null && IsShown(grid))
                {
                    Vector2 cursor = UIManager.GetCursorPosition();
                    if (IsInside(UIManager.GetWindowFromPoint(cursor), grid))
                    {
                        ItemGridCellItem cell = new ItemGridCellItem();
                        if (grid.GetItemAtPosition(grid.ScreenToWindow(cursor), ref cell))
                        {
                            tag = cell.mTag;
                        }
                    }
                }

                // Better Build color card (harmony / saved color).
                bool isColor = false;
                if (tag == null)
                {
                    object colorTag;
                    Vector3 colorValue;
                    if (TryGetBetterBuildColorHover(out colorTag, out colorValue))
                    {
                        tag = colorTag;
                        sHoverColor = colorValue;
                        isColor = true;
                    }
                }

                if (tag == null)
                {
                    sHoverTag = null;
                    Restore(controller);
                    return;
                }

                if (BetterBuildIsQuiet())
                {
                    return;   // a card was just clicked: the game is applying the color
                }

                int now = System.Environment.TickCount;
                if (!ReferenceEquals(tag, sHoverTag))
                {
                    sHoverTag = tag;
                    sHoverSince = now;
                    return;
                }
                if (ReferenceEquals(tag, sShownTag) && (!isColor || SameColor(sHoverColor, sShownColor)))
                {
                    return;
                }
                if (now - sHoverSince < DwellMs)
                {
                    return;
                }

                Show(controller, designObject, tag, isColor);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCastHoverPreview.OnTick", bcError);
                sBusy = false;
            }
        }

        // ---------------------------------------------------------------- preview / restore

        private static void Show(CASCompositorController controller, object designObject, object tag, bool isColor)
        {
            if (sBusy || IsProcessing(designObject)
                || SelectedPatternProperty == null || SkewerWindowsField == null || PresetField == null)
            {
                return;
            }

            Complate complate = null;
            if (!isColor)
            {
                complate = Resolve(tag);
                if (complate == null)
                {
                    return;
                }
            }

            int row = (int)SelectedPatternProperty.GetValue(controller, null);
            Window[] windows = SkewerWindowsField.GetValue(controller) as Window[];
            if (row < 0 || windows == null || row >= windows.Length || windows[row] == null)
            {
                return;
            }
            List<string> vars = windows[row].Tag as List<string>;
            if (vars == null || vars.Count == 0)
            {
                return;
            }

            object boxed = PresetField.GetValue(controller);
            if (!(boxed is KeyValuePair<string, Dictionary<string, Complate>>))
            {
                return;
            }
            KeyValuePair<string, Dictionary<string, Complate>> preset = (KeyValuePair<string, Dictionary<string, Complate>>)boxed;
            if (preset.Value == null)
            {
                return;
            }

            // The pattern row changed during a preview: restore first.
            if (sShownTag != null && sRow != row && !PresetChanged(preset.Value))
            {
                Restore(controller);
                return;
            }

            // First preview of a series, or the player clicked in between.
            if (sShownTag == null || PresetChanged(preset.Value))
            {
                sOriginals = new Dictionary<string, Complate>();
                sOriginalColors = new Dictionary<string, Sims3.SimIFace.Color[]>();
                foreach (string name in vars)
                {
                    Complate original;
                    if (preset.Value.TryGetValue(name, out original))
                    {
                        sOriginals[name] = original;
                        sOriginalColors[name] = ColorsOf(original);
                    }
                }
                sVars = vars.ToArray();
                sRow = row;
                sRealPreset = preset;
                sHasRealPreset = true;
            }

            // Temporary copy: Create-a-Style's preset stays untouched.
            Dictionary<string, Complate> temporary = new Dictionary<string, Complate>(preset.Value, preset.Value.Comparer);
            if (isColor)
            {
                if (!BuildColorPreview(controller, preset.Value, vars, sHoverColor, temporary))
                {
                    return;
                }
                sShownColor = sHoverColor;
            }
            else
            {
                foreach (string name in vars)
                {
                    Complate copy = complate.Clone() as Complate;
                    if (copy == null)
                    {
                        return;
                    }
                    temporary[name] = copy;
                }
            }

            Commit(designObject, new KeyValuePair<string, Dictionary<string, Complate>>(preset.Key, temporary), tag);
        }

        private static void Restore(CASCompositorController controller)
        {
            if (sShownTag == null || sBusy || controller == null || PresetField == null)
            {
                return;
            }
            object designObject = DesignObjectField != null ? DesignObjectField.GetValue(controller) : null;
            if (IsProcessing(designObject))
            {
                return;
            }

            object boxed = PresetField.GetValue(controller);
            if (!(boxed is KeyValuePair<string, Dictionary<string, Complate>>))
            {
                sShownTag = null;
                return;
            }
            KeyValuePair<string, Dictionary<string, Complate>> preset = (KeyValuePair<string, Dictionary<string, Complate>>)boxed;

            // The player clicked: keep what the game applied.
            if (preset.Value == null || PresetChanged(preset.Value))
            {
                ResetState();
                return;
            }

            Commit(designObject, preset, null);
        }

        // Create-a-Style closed while a pattern was previewed on the Sim.
        private static void PutBackAfterClose()
        {
            if (sShownTag == null)
            {
                return;
            }
            try
            {
                if (sHasRealPreset && sShownPart.Key != ResourceKey.kInvalidResourceKey
                    && Responder.Instance != null && Responder.Instance.CASModel != null)
                {
                    Responder.Instance.CASModel.RequestCommitPresetToPart(sShownPart, sRealPreset, false);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCastHoverPreview.PutBackAfterClose", bcError);
            }
            ResetState();
            sTrackedObject = null;
        }

        // The game call for a Sim part, run as a game task like Create-a-Style does.
        private static void Commit(object designObject, KeyValuePair<string, Dictionary<string, Complate>> preset, object tag)
        {
            if (!IsCasPart(designObject))
            {
                return;
            }
            CASPart part = (CASPart)CASPartField.GetValue(designObject);
            if (part.Key == ResourceKey.kInvalidResourceKey || Responder.Instance == null || Responder.Instance.CASModel == null)
            {
                return;
            }

            sShownPart = part;
            sShownTag = tag;
            if (tag == null)
            {
                sOriginals = null;
                sOriginalColors = null;
                sHasRealPreset = false;
            }
            sBusy = true;
            sBusySince = System.Environment.TickCount;

            FunctionWithParam work = delegate (object argument)
            {
                try
                {
                    Responder.Instance.CASModel.RequestCommitPresetToPart(part, preset, false);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASCastHoverPreview.Commit", bcError);
                }
                sBusy = false;
            };
            Simulator.AddObject(new OneShotFunctionWithParams(work, null));
        }

        // Same color change as the game, on COPIES of the Complates.
        private static bool BuildColorPreview(CASCompositorController controller, Dictionary<string, Complate> real,
            List<string> vars, Vector3 color, Dictionary<string, Complate> result)
        {
            // "Linked colors" mode (the chain): all colors of the pattern move together.
            Button link = LinkButtonField != null ? LinkButtonField.GetValue(controller) as Button : null;
            bool linked = link != null && link.Selected;

            int colorIndex = -1;
            Vector3[] shifted = null;
            if (linked)
            {
                Vector3[] saved = SavedColorsField != null ? SavedColorsField.GetValue(controller) as Vector3[] : null;
                if (saved == null)
                {
                    return false;
                }
                shifted = CompositorUtil.ColorShifter.HsvShiftColor(saved, color, 0);
                if (shifted == null)
                {
                    return false;
                }
            }
            else
            {
                if (SelectedColorProperty == null)
                {
                    return false;
                }
                colorIndex = (int)SelectedColorProperty.GetValue(controller, null);
                if (colorIndex < 0)
                {
                    return false;   // no color selected: a click would do nothing either
                }
            }

            foreach (string name in vars)
            {
                Complate source;
                if (!real.TryGetValue(name, out source) || source == null)
                {
                    return false;
                }
                Complate copy = source.Clone() as Complate;
                if (copy == null)
                {
                    return false;
                }
                if (shifted == null)
                {
                    CompositorUtil.SetPatternColor(copy, colorIndex, color);
                }
                else
                {
                    Sims3.SimIFace.Color[] colors = CompositorUtil.GetPatternColors(copy);
                    int count = colors != null ? Math.Min(colors.Length, shifted.Length) : 0;
                    for (int c = 0; c < count; c++)
                    {
                        CompositorUtil.SetPatternColor(copy, c, shifted[c]);
                    }
                }
                result[name] = copy;
            }
            return true;
        }

        // ---------------------------------------------------------------- Better Build (optional)

        private static bool sBetterBuildLooked;
        private static FieldInfo sEyeField;
        private static MethodInfo sPollHover;
        private static FieldInfo sColorTagField;
        private static FieldInfo sColorValueField;
        private static FieldInfo sColorStampField;
        private static FieldInfo sQuietUntilField;

        // Looked up once by name, so BetterCAS never needs Better Build to load.
        private static void LookForBetterBuild()
        {
            if (sBetterBuildLooked)
            {
                return;
            }
            sBetterBuildLooked = true;

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type preview = assembly.GetType("BetterBuildByJojobou.BetterCASTPatternHoverPreview", false);
                if (preview == null)
                {
                    continue;
                }
                sEyeField = preview.GetField("sUserEnabled", StaticFlags);
                sColorTagField = preview.GetField("sColorTag", StaticFlags);
                sColorValueField = preview.GetField("sColorValue", StaticFlags);
                sColorStampField = preview.GetField("sColorStamp", StaticFlags);
                sQuietUntilField = preview.GetField("sQuietUntil", StaticFlags);

                Type cards = assembly.GetType("BetterBuildByJojobou.BetterCASTColorCards", false);
                if (cards != null)
                {
                    sPollHover = cards.GetMethod("PollHover", StaticFlags, null, Type.EmptyTypes, null);
                }
                break;
            }
        }

        // Better Build's "eye" button (preview on / off). On when Better Build is absent.
        private static bool BetterBuildEyeOn()
        {
            try
            {
                LookForBetterBuild();
                if (sEyeField == null)
                {
                    return true;
                }
                object value = sEyeField.GetValue(null);
                return !(value is bool) || (bool)value;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCastHoverPreview.BetterBuildEyeOn", bcError);
                return true;
            }
        }

        // The color card under the mouse, as reported by Better Build.
        private static bool TryGetBetterBuildColorHover(out object cardTag, out Vector3 color)
        {
            cardTag = null;
            color = new Vector3(0f, 0f, 0f);
            try
            {
                LookForBetterBuild();
                if (sColorTagField == null || sColorValueField == null || sColorStampField == null)
                {
                    return false;
                }
                if (sPollHover != null)
                {
                    BetterCASCall.Invoke(sPollHover, null, null);   // same frame, same mouse
                }
                object tag = sColorTagField.GetValue(null);
                object stamp = sColorStampField.GetValue(null);
                object value = sColorValueField.GetValue(null);
                if (tag == null || !(stamp is int) || !(value is Vector3)
                    || System.Environment.TickCount - (int)stamp > ColorReportMaxAgeMs)
                {
                    return false;
                }
                cardTag = tag;
                color = (Vector3)value;
                return true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCastHoverPreview.TryGetBetterBuildColorHover", bcError);
                return false;
            }
        }

        // Right after a card click, Better Build lets the game apply the color.
        private static bool BetterBuildIsQuiet()
        {
            try
            {
                LookForBetterBuild();
                object value = sQuietUntilField != null ? sQuietUntilField.GetValue(null) : null;
                if (!(value is int))
                {
                    return false;
                }
                int until = (int)value;
                return until != 0 && until - System.Environment.TickCount > 0;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCastHoverPreview.BetterBuildIsQuiet", bcError);
                return false;
            }
        }

        // ---------------------------------------------------------------- helpers

        private static bool SameColor(Vector3 a, Vector3 b)
        {
            return Math.Abs(a.x - b.x) < 0.004f && Math.Abs(a.y - b.y) < 0.004f && Math.Abs(a.z - b.z) < 0.004f;
        }

        private static bool IsCasPart(object designObject)
        {
            return designObject != null && CASDesignObjectType != null && CASPartField != null
                && CASDesignObjectType.IsInstanceOfType(designObject);
        }

        // Looked up once per kind of design object, not on every frame.
        private static Type sProcessingType;
        private static PropertyInfo sProcessingProperty;

        private static bool IsProcessing(object designObject)
        {
            try
            {
                if (ObjectDesigner.IsProcessing)
                {
                    return true;
                }
                if (designObject == null)
                {
                    return false;
                }
                Type type = designObject.GetType();
                if (!ReferenceEquals(type, sProcessingType))
                {
                    sProcessingType = type;
                    sProcessingProperty = type.GetProperty("Processing", InstanceFlags);
                }
                PropertyInfo processing = sProcessingProperty;
                object value = processing != null ? processing.GetValue(designObject, null) : null;
                return value is bool && (bool)value;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCastHoverPreview.IsProcessing", bcError);
                return false;
            }
        }

        // Another part was selected: the current preview belonged to the previous one.
        private static void FollowDesignObject(object current)
        {
            if (ReferenceEquals(current, sTrackedObject))
            {
                return;
            }
            sTrackedObject = current;
            ResetState();
        }

        // Same rules as the game on click; also recognizes Better Build's on-demand thumbnails.
        private static Complate Resolve(object tag)
        {
            if (tag == null)
            {
                return null;
            }

            Complate result = null;
            if (tag.GetType().Name == "BetterCASTLazyPatternTag")
            {
                object key = null;
                FieldInfo f = tag.GetType().GetField("Key", InstanceFlags);
                if (f != null)
                {
                    key = f.GetValue(tag);
                }
                else
                {
                    PropertyInfo p = tag.GetType().GetProperty("Key", InstanceFlags);
                    if (p != null)
                    {
                        key = p.GetValue(tag, null);
                    }
                }
                if (key is ResourceKey)
                {
                    Complate source = Pattern.GetComplate((ResourceKey)key);
                    if (source != null)
                    {
                        result = source.Clone() as Complate;
                    }
                }
            }
            else if (tag is Complate)
            {
                result = ((Complate)tag).Clone() as Complate;
            }
            else if (tag is ResourceKey)
            {
                ColorInfo colorInfo = ColorInfo.FromResourceKey((ResourceKey)tag);
                if (colorInfo != null)
                {
                    result = CompositorUtil.ColorInfoToComplate(colorInfo);
                }
            }

            return result == null || result.Key == ResourceKey.kInvalidResourceKey ? null : result;
        }

        // Create-a-Style's preset no longer holds what it held when the preview started
        // (pattern click = other Complates; color click = same Complates, other colors).
        private static bool PresetChanged(Dictionary<string, Complate> current)
        {
            if (sOriginals == null || sVars == null)
            {
                return false;
            }
            foreach (string name in sVars)
            {
                Complate original;
                Complate latest;
                if (!sOriginals.TryGetValue(name, out original) || !current.TryGetValue(name, out latest))
                {
                    continue;
                }
                if (!ReferenceEquals(original, latest))
                {
                    return true;
                }
                Sims3.SimIFace.Color[] before;
                if (sOriginalColors != null && sOriginalColors.TryGetValue(name, out before) && ColorsDiffer(before, ColorsOf(latest)))
                {
                    return true;
                }
            }
            return false;
        }

        private static Sims3.SimIFace.Color[] ColorsOf(Complate complate)
        {
            try
            {
                return complate != null ? CompositorUtil.GetPatternColors(complate) : null;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCastHoverPreview.ColorsOf", bcError);
                return null;
            }
        }

        private static bool ColorsDiffer(Sims3.SimIFace.Color[] a, Sims3.SimIFace.Color[] b)
        {
            if (a == null || b == null)
            {
                return false;
            }
            if (a.Length != b.Length)
            {
                return true;
            }
            for (int i = 0; i < a.Length; i++)
            {
                Vector3 x = CompositorUtil.ColorToVector3(a[i]);
                Vector3 y = CompositorUtil.ColorToVector3(b[i]);
                if (Math.Abs(x.x - y.x) >= 0.004f || Math.Abs(x.y - y.y) >= 0.004f || Math.Abs(x.z - y.z) >= 0.004f)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsShown(WindowBase window)
        {
            for (int guard = 0; window != null && guard < 32; guard++)
            {
                if (!window.Visible)
                {
                    return false;
                }
                window = window.Parent;
            }
            return true;
        }

        private static bool IsInside(WindowBase window, WindowBase container)
        {
            for (int guard = 0; window != null && guard < 32; guard++)
            {
                if (ReferenceEquals(window, container))
                {
                    return true;
                }
                window = window.Parent;
            }
            return false;
        }
    }
}
