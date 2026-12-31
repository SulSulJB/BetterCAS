// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using MonoPatcherLib;
using Sims3.Gameplay;
using Sims3.SimIFace;
using Sims3.SimIFace.CustomContent;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * "Pack icons on the pictures" (CAS options): the small icon that tells which pack
     * an item comes from can be switched off in Create-a-Sim.
     *
     * The icon is the game's own. One element, CustomContentIcon, sits on every catalog
     * tile of the game (Create-a-Sim, Buy, Build...). Each time a tile gets an item, it
     * hides its marks, then shows the custom content mark and calls
     * ShowEPContentWindow, which shows the icon of the item's pack. That one small method
     * is replaced here by the same steps (read in UI.dll of game 1.67), with one
     * question first: is the option off, in Create-a-Sim? Then the pack icon stays
     * hidden. Everywhere else in the game, and while the option is on (the default),
     * the method does what EA's does.
     *
     *   - Only the pack icon. The custom content and Store marks are not touched.
     *   - All the catalogs of Create-a-Sim at once (clothes, hair, makeup, tattoos...):
     *     they all use this element.
     *   - Switching the option redraws the marks of the tiles on screen at once
     *     (EA's own UpdateAllWindows, on each CustomContentIcon found).
     *
     * In Create-a-Sim the element is usually a light one (BetterCASLightIcons: one window
     * for the pack icon instead of one per pack): the same method then sets the picture
     * of that window, with the same option.
     *
     * A mod that replaces the layout of this element (some take the pack icons out of it)
     * leaves nothing to show: the option then has no visible effect.
     * Saved with the game, like the other CAS options.
     */
    internal static class BetterCASPackBadges
    {
        [PersistableStatic]
        private static bool sHidden;

        internal static bool Shown
        {
            get { return !sHidden; }
        }

        internal static void Toggle()
        {
            sHidden = !sHidden;
            RefreshAll();
        }

        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private const uint EaControlKey = 108303616U;   // CustomContentIcon.kControlKey
        private const int EaEp5Type = 16;               // the pack EA can treat as base content

        private static readonly MethodInfo UpdateAllWindowsMethod = typeof(CustomContentIcon).GetMethod("UpdateAllWindows",
            AnyInstance, null, Type.EmptyTypes, null);

        private static bool sLogged;

        // EA's CustomContentIcon.ShowEPContentWindow, step for step, after the option.
        internal static void ShowGameBadge(CustomContentIcon icon, WindowBase sizeWindow)
        {
            try
            {
                if (icon == null || sizeWindow == null)
                {
                    return;
                }
                bool hidePack = sHidden && InCreateASim();
                // A light element of BetterCAS (BetterCASLightIcons): its two windows get
                // the pictures of this item. Otherwise: the game's own windows, below.
                if (BetterCASLightIcons.ShowMarks(icon, sizeWindow, hidePack))
                {
                    return;
                }
                if (hidePack)
                {
                    return;
                }
                ResourceKeyContentCategory pack = UIUtils.ExtractEPContentType(icon.ContentType);
                if ((int)pack == EaEp5Type && BetterCASLightIcons.TreatsEp5AsBase(icon))
                {
                    return;
                }
                WindowBase badge = sizeWindow.GetChildByID(EaControlKey | (uint)pack, false);
                if (badge != null)
                {
                    badge.Visible = true;
                }
            }
            catch (Exception bcError)
            {
                // A missing pack icon, never a broken catalog.
                if (!sLogged)
                {
                    sLogged = true;
                    BetterCASLog.Error("BetterCASPackBadges.ShowGameBadge", bcError);
                }
            }
        }

        // Create-a-Sim and its relatives (dresser, mirror, stylist...), in a world or from
        // the main menu. Buy, Build and the other catalogs of the game are never touched.
        internal static bool InCreateASim()
        {
            try
            {
                if (GameStates.IsCasState)
                {
                    return true;
                }
                if (GameStates.IsLiveState || GameStates.IsBuildBuyLikeState || GameStates.IsEditTownState)
                {
                    return false;
                }
                // Not in a world: Create-a-Sim opened from the main menu.
                CASController controller = CASController.Singleton;
                return controller != null && controller.CurrentState.mTopState != CASTopState.None;
            }
            catch (Exception)
            {
                return false;   // unknown: the game's own behaviour
            }
        }

        // The option changed: every CustomContentIcon on screen redraws its marks.
        internal static void RefreshAll()
        {
            try
            {
                if ((object)UpdateAllWindowsMethod == null)
                {
                    return;
                }
                object controller = CASController.Singleton;
                WindowBase root = controller as WindowBase;
                if (root == null)
                {
                    root = UIManager.GetUITopWindow();
                }
                if (root == null)
                {
                    root = UIManager.GetMainWindow();
                }
                for (int i = 0; root != null && i < 64; i++)
                {
                    WindowBase parent = root.Parent;
                    if (parent == null)
                    {
                        break;
                    }
                    root = parent;
                }
                int left = 80000;   // windows looked at, at the most
                Walk(root, 0, ref left);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASPackBadges.RefreshAll", bcError);
            }
        }

        private static void Walk(WindowBase window, int depth, ref int left)
        {
            if (window == null || depth > 80 || left-- <= 0)
            {
                return;
            }
            CustomContentIcon icon = window as CustomContentIcon;
            if (icon != null)
            {
                BetterCASCall.Invoke(UpdateAllWindowsMethod, icon, null);
                return;
            }
            for (uint i = 0U; i < 4000U; i++)
            {
                WindowBase child = window.GetChildByIndex(i);
                if (child == null)
                {
                    break;
                }
                Walk(child, depth + 1, ref left);
            }
        }
    }

    // Replaces EA's CustomContentIcon.ShowEPContentWindow (private, one parameter).
    [TypePatch(typeof(CustomContentIcon))]
    public class CustomContentIconPackIconPatch
    {
        private void ShowEPContentWindow(WindowBase window)
        {
            BetterCASPackBadges.ShowGameBadge((CustomContentIcon)(object)this, window);
        }
    }
}
