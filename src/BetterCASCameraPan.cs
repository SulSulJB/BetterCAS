// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using System.Text;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Create-a-Sim: the right mouse button held down moves the camera up, down and sideways
     * (the Sim follows the mouse, as when a picture is dragged). The left button still turns
     * the Sim; a right click that does not move is still Quick Remove (QuickRemove.cs).
     *
     * Create-a-Sim's camera is not the world's camera (moving that one did nothing, seen in
     * game): its views (the camera settings files) are taken from a point the game sets when
     * Create-a-Sim opens (CASLogic.SetPosition: CASUtils.SetCameraOffset at the room where the
     * Sim stands). The drag moves that point: the camera keeps that shift through zooms and
     * other views. The game sets the point back when Create-a-Sim opens again.
     *
     * Seen in game:
     *   - the camera takes the moved point only when the game places it again: moved alone,
     *     the point was followed while the wheel's zoom ran on, not after (the drag worked
     *     one time in two, and a turn of the wheel brought the camera to the point at once);
     *   - asked again at a zoom of its own (the zoom the game last told, at once or with the
     *     game's smooth move, or as the wheel asks it with a turn of nothing), the view fought
     *     the zoom the game keeps, between the farthest and the closest zoom: it zoomed out
     *     while moved and back in when let go, or in and out each frame;
     *   - the wheel's own turns never did: the game adds them to the zoom it keeps.
     * So each frame of a move, the point is moved and the game is given a turn of the wheel
     * too small to see (CASController.ZoomCamera, KickZoom), one way then the other: the
     * camera is placed again from the moved point, at the zoom the game keeps, the two turns
     * cancelling out. At the closest or the farthest zoom, a turn towards it is taken in by
     * the game's limit (the zoom it tells does not change, seen in the camera log): then only
     * such turns are given, and the zoom does not move at all (given there one way then the
     * other, the view shook a little at the closest zoom, seen in game). The move is smooth by
     * Better CAS's own easing, one step per frame.
     *
     * The world camera's place and aim read nothing in Create-a-Sim (zero, seen in the camera
     * log): the room's limits are fixed ones.
     *
     * Only while Create-a-Sim is open: its logic (CASLogic.Instance) is made anew for each
     * Create-a-Sim and is gone once it has closed. Quick Remove also attaches at the main
     * menu and once a world has loaded: then nothing is attached. When Create-a-Sim closes
     * (EA's ClosingDown, where the game takes its own camera handlers off the same scene),
     * the handlers are taken off and the shift is forgotten; a new Create-a-Sim starts with
     * none. Create-a-Sim's logic is never made here (CASLogic.GetSingleton makes one when
     * there is none: a right click in the live game left one there).
     *
     * Test builds: what the camera does during a move is written in a file of the game's
     * user folder ("BetterCAS_Camera...", BetterCASCameraLog), for the bug reports.
     */
    internal static class BetterCASCameraPan
    {
        private const float StartMove = 4f;        // pixels before a right press becomes a drag
        private const float FarPerPixel = 0.0025f; // metres per pixel, camera far (whole Sim)
        private const float NearPerPixel = 0.0006f; // and at the closest zoom (the face)
        // The room of Create-a-Sim is a small 3D set: the camera stays in it, so far from
        // where the game puts it, sideways and up or down (the views are about a metre above
        // the floor, the face's about two).
        private const float MaxSideways = 0.7f;    // metres
        private const float MaxUpDown = 0.9f;

        // The turn of the wheel given with each step of a move: a wheel notch is 0.048 of
        // the zoom (120 x CASController.kCASCameraZoomSensitivity 0.0004); this is 1/480 of
        // it. (1/48 worked, but at the closest zoom, the view narrowest, its in and out
        // showed, and the zoom crept in by 0.001 to 0.008 a move, seen in the camera log.)
        private const float KickZoom = 0.0001f;

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo PositionField = typeof(CASLogic).GetField("mPosition", InstanceFlags);
        private static readonly FieldInfo ZoomLevelField = typeof(CASLogic).GetField("mZoomLevel", InstanceFlags);
        // A view asked and not yet placed by the game: it keeps one, the last asked (a turn
        // asked on top of it would take its place, a wheel notch of the player's included).
        private static readonly FieldInfo PendingField = typeof(CASLogic).GetField("mToLerpCamera", InstanceFlags);
        // The Sim being made: none for a moment while Create-a-Sim changes Sims or closes (the
        // camera then cannot be placed: the game reads the Sim's species to place it; seen in
        // game, an error from CASLogic.get_Species).
        private static readonly FieldInfo BuilderField = typeof(CASLogic).GetField("mBuilder", InstanceFlags);

        // Errors in a row before the camera's move is left off for the game session (one
        // alone, at a bad moment, no longer turns it off).
        private const int MostFailures = 30;
        private static int sFailures;

        private static SceneMgrWindow sScene;
        private static CASLogic sSession;          // the Create-a-Sim the offset belongs to

        private static bool sDown;                 // right button held on the scene
        private static bool sDragging;
        private static Vector2 sDownAt;
        private static Vector2 sLastAt;

        private static float sOffsetX;             // the shift of the camera's point given (metres)
        private static float sOffsetY;
        private static float sTargetX;             // where the mouse wants it
        private static float sTargetY;
        // Each frame the camera goes this share of the way left to where the mouse wants it:
        // one move per frame, eased (the mouse's moves come in uneven bursts: applied as they
        // came, the camera jerked, seen in game).
        private const float Follow = 0.4f;
        private const float Settled = 0.0003f;     // metres: close enough, the camera stops there
        private static float sKickGiven;           // the turn given and not yet given back
        private static bool sKickCheck;            // whether the game's limit took it in: read once placed
        private static float sZoomBeforeKick;
        private static bool sBroken;

        // Whether the right button is (or was, until its release) dragging the camera:
        // Quick Remove then leaves the click alone.
        internal static bool Dragging
        {
            get { return sDragging; }
        }

        internal static void Attach(SceneMgrWindow scene)
        {
            if (sBroken || scene == null)
            {
                return;
            }
            try
            {
                CASLogic session = CASLogic.Instance;
                if (session == null)
                {
                    Release();   // not in Create-a-Sim: nothing to move
                    return;
                }
                if (!ReferenceEquals(session, sSession))
                {
                    Release();   // a new Create-a-Sim: the game set its point again
                    sSession = session;
                    session.ClosingDown += OnClosingDown;
                }
                if (sScene != null && !(sScene == scene))
                {
                    Detach(sScene);
                }
                sScene = scene;
                Detach(scene);
                scene.MouseDown += OnMouseDown;
                scene.MouseMove += OnMouseMove;
                scene.MouseUp += OnMouseUp;
                scene.MouseWheel += OnMouseWheel;
                scene.Tick += OnTick;
            }
            catch (Exception bcError)
            {
                sBroken = true;
                BetterCASLog.Error("BetterCASCameraPan.Attach", bcError);
            }
        }

        private static void Detach(SceneMgrWindow scene)
        {
            scene.MouseDown -= OnMouseDown;
            scene.MouseMove -= OnMouseMove;
            scene.MouseUp -= OnMouseUp;
            scene.MouseWheel -= OnMouseWheel;
            scene.Tick -= OnTick;
        }

        // Create-a-Sim is closing: its scene's handlers off, its shift forgotten.
        private static void OnClosingDown()
        {
            Release();
        }

        private static void Release()
        {
            try
            {
                if (sSession != null)
                {
                    sSession.ClosingDown -= OnClosingDown;
                }
                if (sScene != null)
                {
                    Detach(sScene);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASCameraPan.Release", bcError);
            }
            sSession = null;
            sScene = null;
            sOffsetX = 0f;
            sOffsetY = 0f;
            sTargetX = 0f;
            sTargetY = 0f;
            sDown = false;
            sDragging = false;
            sKickGiven = 0f;
            sKickCheck = false;
        }

        // Create-a-Sim's logic while it is open (the one attached to), else none.
        private static CASLogic Logic()
        {
            CASLogic logic = CASLogic.Instance;
            return logic != null && ReferenceEquals(logic, sSession) ? logic : null;
        }

        private static void OnMouseDown(WindowBase sender, UIMouseEventArgs args)
        {
            if (args == null || args.MouseKey != MouseKeys.kMouseRight || Logic() == null)
            {
                return;
            }
            sDown = true;
            sDragging = false;
            sDownAt = UIManager.GetCursorPosition();
            sLastAt = sDownAt;
            BetterCASCameraLog.Event("right down");
        }

        private static void OnMouseMove(WindowBase sender, UIMouseEventArgs args)
        {
            if (!sDown || sBroken)
            {
                return;
            }
            try
            {
                Vector2 at = UIManager.GetCursorPosition();
                if (!sDragging)
                {
                    if (Math.Abs(at.x - sDownAt.x) < StartMove && Math.Abs(at.y - sDownAt.y) < StartMove)
                    {
                        return;
                    }
                    sDragging = true;
                }
                float dx = at.x - sLastAt.x;
                float dy = at.y - sLastAt.y;
                sLastAt = at;
                Move(dx, dy);
            }
            catch (Exception bcError)
            {
                sBroken = true;
                BetterCASLog.Error("BetterCASCameraPan.OnMouseMove", bcError);
            }
        }

        private static void OnMouseUp(WindowBase sender, UIMouseEventArgs args)
        {
            if (args == null || args.MouseKey != MouseKeys.kMouseRight)
            {
                return;
            }
            sDown = false;
            BetterCASCameraLog.Event("right up");
            // (sDragging stays true until the next press: Quick Remove reads it at this release)
        }

        private static void OnMouseWheel(WindowBase sender, UIMouseEventArgs args)
        {
            BetterCASCameraLog.Event("wheel " + (args != null ? args.MouseWheelDelta.ToString() : "?"));
        }

        // The Sim follows the mouse: the camera's point goes the other way. Create-a-Sim's
        // camera looks along the room's depth, the screen's right being the room's x. Only
        // where the camera should go is noted here; it goes there frame by frame (OnTick).
        private static void Move(float dx, float dy)
        {
            CASLogic logic = Logic();
            if (logic == null)
            {
                return;
            }
            float zoom = ZoomLevelField != null ? (float)ZoomLevelField.GetValue(logic) : 0f;
            zoom = zoom < 0f ? 0f : (zoom > 1f ? 1f : zoom);   // (for the speed only)
            float step = FarPerPixel + (NearPerPixel - FarPerPixel) * zoom;
            sTargetX = Limit(sTargetX - dx * step, MaxSideways);
            sTargetY = Limit(sTargetY + dy * step, MaxUpDown);
        }

        // Each frame, while the camera is not where the mouse wants it: one step, eased.
        private static void OnTick(WindowBase sender, UIEventArgs args)
        {
            if (sBroken)
            {
                return;
            }
            try
            {
                BetterCASCameraLog.Frame(sDown, sOffsetX, sOffsetY, sTargetX, sTargetY, sKickGiven);

                float leftX = sTargetX - sOffsetX;
                float leftY = sTargetY - sOffsetY;
                if (leftX == 0f && leftY == 0f)
                {
                    // The move is over: the last turn of the wheel given is given back (unless
                    // the game's limit took it in).
                    if (sKickGiven != 0f)
                    {
                        Kick(false);
                    }
                    return;
                }
                if (Math.Abs(leftX) < Settled && Math.Abs(leftY) < Settled)
                {
                    sOffsetX = sTargetX;
                    sOffsetY = sTargetY;
                }
                else
                {
                    sOffsetX += leftX * Follow;
                    sOffsetY += leftY * Follow;
                }
                Give();
            }
            catch (Exception bcError)
            {
                Failed("BetterCASCameraPan.OnTick", bcError);
            }
        }

        // The camera's point at the shift given, and the camera placed again from it.
        private static void Give()
        {
            try
            {
                CASLogic logic = Logic();
                if (!Ready(logic) || PositionField == null)
                {
                    return;   // no Sim for a moment: the next frame tries again
                }
                Vector3 origin = (Vector3)PositionField.GetValue(logic);
                CASUtils.SetCameraOffset(origin.x + sOffsetX, origin.y + sOffsetY, origin.z);
                Kick(true);
                sFailures = 0;
            }
            catch (Exception bcError)
            {
                Failed("BetterCASCameraPan.Give", bcError);
            }
        }

        // Whether Create-a-Sim has a Sim to place the camera on.
        private static bool Ready(CASLogic logic)
        {
            return logic != null && ReferenceEquals(logic, CASLogic.Instance)
                && (BuilderField == null || BuilderField.GetValue(logic) != null);
        }

        private static void Failed(string where, Exception error)
        {
            BetterCASLog.Error(where, error);
            if (++sFailures >= MostFailures)
            {
                sBroken = true;
            }
        }

        // A turn of the wheel too small to see: the game places its camera again (from the
        // moved point), at the zoom it keeps. One way, then back the next time; towards the
        // nearer end of the zoom first, and if the game's limit took it in (the zoom it tells
        // did not change: at the closest or farthest zoom), nothing to give back: the next
        // turn goes the same way, the zoom never moves. 'moving': a step of the move (a turn
        // is given); else only a turn given is given back. None while the game has a view
        // asked and not yet placed: it would take its place (the turn back lost, or the
        // player's wheel notch); the point moved meanwhile is placed with that view.
        private static void Kick(bool moving)
        {
            CASController cas = CASController.Singleton;
            CASLogic logic = Logic();
            if (cas == null || logic == null)
            {
                sKickGiven = 0f;
                return;
            }
            if (!Ready(logic))
            {
                return;   // no Sim for a moment: the turn is given back once there is one
            }
            if (PendingField != null && (bool)PendingField.GetValue(logic))
            {
                return;
            }
            float zoom = ZoomLevelField != null ? (float)ZoomLevelField.GetValue(logic) : 0f;
            if (sKickCheck)
            {
                sKickCheck = false;
                if (Math.Abs(zoom - sZoomBeforeKick) < KickZoom * 0.1f)
                {
                    sKickGiven = 0f;   // taken in by the game's limit: nothing to give back
                }
            }
            float turn;
            if (sKickGiven != 0f)
            {
                turn = -sKickGiven;
                sKickGiven = 0f;
            }
            else if (moving)
            {
                turn = zoom >= 0.5f ? KickZoom : -KickZoom;
                sKickGiven = turn;
                sKickCheck = true;
                sZoomBeforeKick = zoom;
            }
            else
            {
                return;
            }
            cas.ZoomCamera(turn);
        }

        private static float Limit(float value, float most)
        {
            return value > most ? most : (value < -most ? -most : value);
        }
    }

    /*
     * Test builds: what Create-a-Sim's camera does during a move, a line per frame while the
     * right button is held and a little after (and after a turn of the wheel), in a file of
     * the game's user folder ("BetterCAS_Camera..."). Read from the game: the zoom it last
     * told (CASLogic.mZoomLevel), the interface's zoom (CASController.mZoom, mZoomDelta), a
     * view asked and not yet placed (CASLogic.mToLerpCamera), the camera's place, aim and zoom
     * (CameraController). Off for the public release (Enabled).
     */
    internal static class BetterCASCameraLog
    {
        internal static readonly bool Enabled = false;

        private const int FramesAfter = 90;        // frames written after a release or a wheel turn
        private const int MostLines = 6000;
        private const int LinesPerWrite = 30;
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo ZoomLevelField = typeof(CASLogic).GetField("mZoomLevel", InstanceFlags);
        private static readonly FieldInfo PendingField = typeof(CASLogic).GetField("mToLerpCamera", InstanceFlags);
        private static readonly FieldInfo LerpField = typeof(CASLogic).GetField("mLerp", InstanceFlags);
        private static readonly FieldInfo UiZoomField = typeof(CASController).GetField("mZoom", InstanceFlags);
        private static readonly FieldInfo UiZoomDeltaField = typeof(CASController).GetField("mZoomDelta", InstanceFlags);

        private static uint sHandle;
        private static bool sFailed;
        private static int sLines;
        private static int sFrame;
        private static int sAfter;
        private static readonly StringBuilder sText = new StringBuilder();
        private static int sWaiting;

        internal static void Event(string what)
        {
            if (!Enabled || sFailed)
            {
                return;
            }
            sAfter = FramesAfter;
            Line("frame " + sFrame + ": " + what);
            Write();
        }

        internal static void Frame(bool down, float offsetX, float offsetY, float targetX, float targetY, float kick)
        {
            if (!Enabled || sFailed)
            {
                return;
            }
            sFrame++;
            if (!down)
            {
                if (sAfter <= 0)
                {
                    return;
                }
                sAfter--;
            }
            try
            {
                StringBuilder line = new StringBuilder();
                line.Append(sFrame).Append(down ? " held" : " free");
                line.Append(" shift ").Append(F(offsetX)).Append(',').Append(F(offsetY));
                line.Append(" wanted ").Append(F(targetX)).Append(',').Append(F(targetY));
                line.Append(" turn ").Append(F(kick));
                CASLogic logic = CASController.Singleton != null && Responder.Instance != null
                    ? Responder.Instance.CASModel as CASLogic : null;
                if (logic != null)
                {
                    line.Append(" | zoom ").Append(Value(ZoomLevelField, logic));
                    line.Append(" asked ").Append(Value(PendingField, logic));
                    line.Append(" lerp ").Append(Value(LerpField, logic));
                }
                CASController cas = CASController.Singleton;
                if (cas != null)
                {
                    line.Append(" | ui zoom ").Append(Value(UiZoomField, cas));
                    line.Append(" ui delta ").Append(Value(UiZoomDeltaField, cas));
                }
                try
                {
                    Vector3 position = CameraController.GetPosition();
                    Vector3 target = CameraController.GetTarget();
                    line.Append(" | camera ").Append(F(position.x)).Append(',').Append(F(position.y)).Append(',').Append(F(position.z));
                    line.Append(" aim ").Append(F(target.x)).Append(',').Append(F(target.y)).Append(',').Append(F(target.z));
                    line.Append(" camzoom ").Append(F(CameraController.GetZoom()));
                }
                catch (Exception)
                {
                    line.Append(" | camera ?");
                }
                Line(line.ToString());
                if (sWaiting >= LinesPerWrite || (!down && sAfter == 0))
                {
                    Write();
                }
            }
            catch (Exception)
            {
                sFailed = true;
            }
        }

        private static string Value(FieldInfo field, object owner)
        {
            if (field == null)
            {
                return "-";
            }
            object value = field.GetValue(owner);
            return value is float ? F((float)value) : (value != null ? value.ToString() : "null");
        }

        private static string F(float value)
        {
            return value.ToString("0.0000");
        }

        private static void Line(string text)
        {
            if (sLines >= MostLines)
            {
                return;
            }
            sLines++;
            sText.Append(text).Append("\r\n");
            sWaiting++;
        }

        private static void Write()
        {
            if (sText.Length == 0 || sFailed)
            {
                return;
            }
            try
            {
                if (sHandle == 0)
                {
                    Simulator.CreateExportFile(ref sHandle, "BetterCAS_Camera");
                    if (sHandle == 0)
                    {
                        sFailed = true;
                        return;
                    }
                    sText.Insert(0, "BetterCAS camera log, build " + BetterCASReport.BuildStamp + "\r\n");
                }
                string text = sText.ToString();
                sText.Length = 0;
                sWaiting = 0;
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
                        sFailed = true;
                        return;
                    }
                    position += count;
                }
            }
            catch (Exception)
            {
                sFailed = true;
            }
        }
    }
}
