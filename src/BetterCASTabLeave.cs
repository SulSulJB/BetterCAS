// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * A widened catalog is left for another screen of the same panel: the white panel
     * behind and EA's X get their usual place back at once.
     *
     * Hair shares EA's Physical panel with Eyebrows, Beard and Body hair; Makeup shares
     * EA's Facial details panel with the face screens and Tattoos. When Hair or Makeup is
     * widened, that shared panel is widened too and its X moves right. Each of the two
     * already gives the panel back once it is gone, but it only looks every 15 frames:
     * until then the X stayed out in the open, right of the next screen.
     *
     * Here the buttons that lead away from Hair (Eyebrows, Beard, Body hair) and away
     * from Makeup (Head, Eyes, Nose, Mouth, Tattoos...) are listened to. EA handles the
     * click first and leaves the screen in that same click; then Hair or Makeup is told,
     * and gives the panel back right away when it is gone, or looks again on each of the
     * next frames. The Hair and Makeup buttons themselves are left alone: they open the
     * screen, which is not shown yet when the click is handled.
     *
     * Eyebrows and Beard have their own, older code for this in BetterCASFacePanels
     * (they give the panel back before EA starts the switch, because Hair reads its size).
     *
     * The whole category left (Clothing, Sim info... pressed) is another matter: EA hides
     * the screen in front AND its shared panel in the same call, and the two fade out
     * together for a moment before EA unloads them. The panel must keep its size until
     * then: given back at once, it was seen getting small behind a catalog still wide
     * (reported in game from Eyebrows; Hair, Beard, Makeup and the face screens did the
     * same). SharedPanel below tells the two cases apart.
     *
     * Kept in its own file. Called by BetterCASHairSize and BetterCASMakeupSize when they
     * widen their panel, and by BetterCASFacePanels.
     */
    internal static class BetterCASTabLeave
    {
        // EA: the buttons of the Physical panel that lead away from Hair. The Hair button
        // itself is not listened to: it opens Hair, and at that click Hair is not on screen
        // yet (it would be taken for "gone" and lose the panel it has just been given).
        private static readonly uint[] PhysicalTabs = new uint[]
        {
            0x05DB9C09U,   // Eyebrows
            0x05DB9C0AU,   // Beard
            0x05DB9C0CU    // Body hair
        };

        // EA: the buttons of the Facial details panel that lead away from Makeup
        // (CASFacialDetails.OnPhysicalNavigationButtonClick reads these: head and ears,
        // eyes, mouth, nose, jaw, moles, tattoos, in their two sets of numbers). The two
        // Makeup buttons (0x05DB9C0A, 0x05DB9C0B) are not listened to, for the same reason
        // as the Hair button above.
        private static readonly uint[] FacialTabs = new uint[]
        {
            0x05DB9C02U, 0x05DB9C04U, 0x05DB9C05U, 0x05DB9C06U, 0x05DB9C08U, 0x05DB9C09U,
            0x0B985CE0U, 0x0B985D00U, 0x0B985D20U, 0x0B985D30U, 0x0B985D40U, 0x092FA960U
        };

        // One of EA's two shared white panels.
        internal sealed class SharedPanel
        {
            // A panel hidden longer than this and still there is not fading out: it gets
            // its usual size back, as when a screen is left for another of the same panel.
            private const int LongestFadeMs = 3000;

            private readonly FieldInfo mSingleton;
            private WindowBase mHidden;
            private int mHiddenTick;

            public SharedPanel(Type type)
            {
                mSingleton = type.GetField("gSingleton",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            }

            // EA has unloaded it (it forgets it first, and does not always mark its windows
            // as disposed): there is nothing left to give a size to.
            public bool Gone(WindowBase panel)
            {
                if (panel == null || panel.Disposed)
                {
                    return true;
                }
                if (mSingleton == null)
                {
                    return false;
                }
                WindowBase current = mSingleton.GetValue(null) as WindowBase;
                return current == null || !(current == panel);
            }

            // Hidden by EA, still there: it is fading out with the screen in front of it.
            public bool FadingOut(WindowBase panel)
            {
                if (Gone(panel) || panel.Visible)
                {
                    mHidden = null;
                    return false;
                }
                int now = Environment.TickCount;
                if (mHidden == null || !(mHidden == panel))
                {
                    mHidden = panel;
                    mHiddenTick = now;
                }
                return unchecked(now - mHiddenTick) < LongestFadeMs;
            }
        }

        // Hair, Eyebrows, Beard, Body hair.
        internal static readonly SharedPanel Physical = new SharedPanel(typeof(CASPhysical));
        // The face screens, Makeup, Tattoos.
        internal static readonly SharedPanel Facial = new SharedPanel(typeof(CASFacialDetails));

        private static WindowBase sPhysical;
        private static WindowBase sFacial;

        // physical: EA's Physical window (the one Hair widens).
        internal static void WatchPhysical(WindowBase physical)
        {
            try
            {
                if (physical == null || physical.Disposed || (sPhysical != null && !sPhysical.Disposed && sPhysical == physical))
                {
                    return;
                }
                sPhysical = physical;
                Hook(physical, PhysicalTabs, OnPhysicalTabClick);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASTabLeave.WatchPhysical", bcError);
            }
        }

        // facial: EA's Facial details window (the one Makeup widens).
        internal static void WatchFacial(WindowBase facial)
        {
            try
            {
                if (facial == null || facial.Disposed || (sFacial != null && !sFacial.Disposed && sFacial == facial))
                {
                    return;
                }
                sFacial = facial;
                Hook(facial, FacialTabs, OnFacialTabClick);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASTabLeave.WatchFacial", bcError);
            }
        }

        private static void Hook(WindowBase panel, uint[] ids, UIEventHandler<UIButtonClickEventArgs> handler)
        {
            foreach (uint id in ids)
            {
                Button tab = panel.GetChildByID(id, true) as Button;
                if (tab != null)
                {
                    tab.Click -= handler;
                    tab.Click += handler;
                }
            }
        }

        // After EA's own handler (it was added first). The click is left as it is.
        private static void OnPhysicalTabClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            BetterCASHairSize.TabClicked();
        }

        private static void OnFacialTabClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            BetterCASMakeupSize.TabClicked();
        }
    }
}
