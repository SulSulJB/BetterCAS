// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    // Pages to move: negative = back, positive = forward (several notches can add up).
    public delegate void BetterCASPageStep(int step);

    /*
     * Mouse wheel paging for the catalogs: wheel up = previous page,
     * wheel down = next page, like the < and > buttons.
     *
     * Usage (one line per catalog, when its pager is bound):
     *     BetterCASWheelPaging.Attach(catalogWindow, MyPageStep);
     *
     * The window AND its children (down to MaxDepth levels) listen to the
     * wheel, so it also works over a thumbnail. Thumbnails are recreated on
     * every page, so call Attach again after each render: a window is never
     * subscribed twice.
     *
     * One notch = one page: events closer than 60 ms are ignored, otherwise
     * some mice turn several pages at once.
     *
     * Smooth scrolling: notches are not applied right away. They are added up and
     * applied once, on the next frame. Spinning the wheel fast during a page
     * build jumps several pages in ONE build instead of building every page.
     */
    public static class BetterCASWheelPaging
    {
        private const int MinTicksBetweenPages = 60;

        // Deep enough to reach the innermost window under the mouse: in Clothing,
        // each row has its own small grid that keeps the wheel for itself.
        private const int MaxDepth = 9;

        // One relay per catalog: every window subscribes to its catalog's relay,
        // so binding a page costs almost nothing, even with hundreds of thumbnails.
        private sealed class Relay
        {
            public BetterCASPageStep Step;
            public UIEventHandler<UIMouseEventArgs> Handler;
            public WindowBase Host;      // a window that stays between pages, for the next-frame flush

            public void OnMouseWheel(WindowBase sender, UIMouseEventArgs args)
            {
                HandleWheel(this, args);
            }
        }

        private static readonly List<Relay> sRelays = new List<Relay>();
        private static int sLastPageTick = int.MinValue;

        // Notches waiting for the next frame.
        private static Relay sPendingRelay;
        private static int sPendingSteps;
        private static WindowBase sFlushHost;

        public static void Attach(WindowBase area, BetterCASPageStep step)
        {
            if (area == null || step == null)
            {
                return;
            }
            try
            {
                Relay relay = GetRelay(step);
                relay.Host = area;
                AttachTree(area, relay.Handler, 0);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASWheelPaging.Attach", bcError);
                // The wheel is a comfort: never break the CAS for it.
            }
        }

        // The area the wheel pages over (the cursor must be over it, see CursorOverCatalog),
        // without walking its windows: for a catalog whose windows already listen (Attach
        // on a window that holds them).
        public static void SetCatalogArea(WindowBase area, BetterCASPageStep step)
        {
            if (area == null || step == null)
            {
                return;
            }
            try
            {
                GetRelay(step).Host = area;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASWheelPaging.SetCatalogArea", bcError);
            }
        }

        // Always the same relay (same delegate) for a catalog, so -= / += never
        // creates a double subscription.
        private static Relay GetRelay(BetterCASPageStep step)
        {
            foreach (Relay existing in sRelays)
            {
                if (existing.Step == step)
                {
                    return existing;
                }
            }
            DropOldRelays(step);
            Relay relay = new Relay();
            relay.Step = step;
            relay.Handler = new UIEventHandler<UIMouseEventArgs>(relay.OnMouseWheel);
            sRelays.Add(relay);
            return relay;
        }

        // A catalog whose page step is a method of an object (the hide list's dialog) gets
        // a new relay for each new object: the list grew by one each time the dialog opened,
        // and each relay kept its closed dialog alive. When a new relay is made, the relays
        // of the same method on another object (the earlier dialogs) and those whose area is
        // gone are dropped. Their windows can still call them: the list is only used to find
        // a catalog's relay again.
        private static void DropOldRelays(BetterCASPageStep step)
        {
            for (int i = sRelays.Count - 1; i >= 0; i--)
            {
                Relay old = sRelays[i];
                // The method compared by its class and name: two delegates of one method do
                // not always give the same MethodInfo object.
                bool earlierObject = old.Step != null && old.Step.Target != null && step.Target != null
                    && !ReferenceEquals(old.Step.Target, step.Target)
                    && old.Step.Method.DeclaringType == step.Method.DeclaringType
                    && old.Step.Method.Name == step.Method.Name;
                if (old.Step == null || earlierObject || (old.Host != null && old.Host.Disposed))
                {
                    if (ReferenceEquals(sPendingRelay, old))
                    {
                        sPendingRelay = null;
                        sPendingSteps = 0;
                    }
                    sRelays.RemoveAt(i);
                }
            }
        }

        private static void AttachTree(WindowBase window, UIEventHandler<UIMouseEventArgs> handler, int depth)
        {
            if (window == null || depth > MaxDepth)
            {
                return;
            }

            window.MouseWheel -= handler;
            window.MouseWheel += handler;

            for (uint i = 0; i < 64; i++)
            {
                WindowBase child = window.GetChildByIndex(i);
                if (child == null)
                {
                    break;
                }
                // Not on buttons (pager, filters): a click stays a click.
                if (!(child is Button))
                {
                    AttachTree(child, handler, depth + 1);
                }
            }
        }

        private static void HandleWheel(Relay relay, UIMouseEventArgs args)
        {
            if (relay == null || relay.Step == null || args == null)
            {
                return;
            }

            // Only over the catalog itself: anywhere else (the Sim, the room) the wheel
            // belongs to EA (camera zoom), even if a catalog window received it.
            if (!CursorOverCatalog(relay.Host))
            {
                return;
            }

            // Only one window handles the notch (otherwise the parent gets it too).
            args.Handled = true;

            int delta = args.MouseWheelDelta;
            if (delta == 0)
            {
                return;
            }

            int now = System.Environment.TickCount;
            if (sLastPageTick != int.MinValue)
            {
                int elapsed = unchecked(now - sLastPageTick);
                if (elapsed >= 0 && elapsed < MinTicksBetweenPages)
                {
                    return;
                }
            }
            sLastPageTick = now;

            // Another catalog: forget what was waiting for the previous one.
            if (!ReferenceEquals(sPendingRelay, relay))
            {
                sPendingRelay = relay;
                sPendingSteps = 0;
            }
            sPendingSteps += delta > 0 ? -1 : 1;
            QueueFlush(relay);
        }

        // The cursor is over the catalog grid (a few pixels of margin). If anything is
        // unknown, the wheel keeps paging as before.
        private const float CatalogMargin = 8f;

        private static bool CursorOverCatalog(WindowBase host)
        {
            try
            {
                if (host == null || host.Disposed)
                {
                    return true;
                }
                Vector2 local = host.ScreenToWindow(UIManager.GetCursorPosition());
                Rect area = host.Area;
                return local.x >= -CatalogMargin && local.y >= -CatalogMargin
                    && local.x <= area.Width + CatalogMargin && local.y <= area.Height + CatalogMargin;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASWheelPaging.CursorOverCatalog", bcError);
                return true;
            }
        }

        // Applies the waiting notches on the next frame (a window Tick: it also runs
        // in paused modal dialogs, where a Simulator task would not).
        private static void QueueFlush(Relay relay)
        {
            WindowBase host = relay.Host;
            if (host == null || host.Disposed)
            {
                Flush();
                return;
            }
            if (ReferenceEquals(sFlushHost, host))
            {
                return;   // already queued
            }
            CancelFlush();
            sFlushHost = host;
            host.Tick += OnFlushTick;
        }

        private static void CancelFlush()
        {
            if (sFlushHost != null)
            {
                try
                {
                    sFlushHost.Tick -= OnFlushTick;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASWheelPaging.CancelFlush", bcError);
                }
                sFlushHost = null;
            }
        }

        private static void OnFlushTick(WindowBase sender, UIEventArgs args)
        {
            CancelFlush();
            Flush();
        }

        private static void Flush()
        {
            Relay relay = sPendingRelay;
            int steps = sPendingSteps;
            sPendingSteps = 0;
            if (relay == null || relay.Step == null || steps == 0)
            {
                return;
            }
            try
            {
                relay.Step(steps);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASWheelPaging.Flush", bcError);
            }
        }
    }
}
