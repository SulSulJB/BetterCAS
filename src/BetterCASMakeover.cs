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
     * The stylist's makeover (Ambitions) and the dresser ("Plan Outfit").
     *
     * These Create-a-Sim modes do not show the Clothing screen of the full
     * Create-a-Sim. The panel behind the Clothing catalog (EA's white panel, with the
     * X) is NOT a parent of the catalog window: EA keeps it in a static field, and
     * which one depends on the mode:
     *  - the full Create-a-Sim uses CASClothing (category tabs on its left);
     *  - the dresser uses CASDresserClothing, a twin panel of the same size with the
     *    outfit buttons instead of the tabs. The makeover shows the dresser's Clothing
     *    screen too; its Hair and Makeup screens are the full Create-a-Sim's.
     * The Clothing catalog asks here for the panel to widen and lengthen, so the white
     * panel follows the catalog in every mode.
     *
     * Kept in its own file: the full Create-a-Sim panel is looked up first, exactly as
     * before; the dresser's panel is only an answer when the first one is not there.
     */
    internal static class BetterCASMakeover
    {
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo FullCasPanelField = typeof(CASClothing).GetField("gSingleton", StaticFlags);
        private static readonly FieldInfo DresserPanelField = typeof(CASDresserClothing).GetField("gSingleton", StaticFlags);

        // The Clothing panel of the CAS mode on screen, or null.
        internal static WindowBase ClothingPanel()
        {
            WindowBase full = Read(FullCasPanelField);
            if (full != null)
            {
                return full;
            }
            return Read(DresserPanelField);
        }

        private static WindowBase Read(FieldInfo field)
        {
            try
            {
                WindowBase panel = field != null ? field.GetValue(null) as WindowBase : null;
                return panel != null && !panel.Disposed ? panel : null;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMakeover.Read", bcError);
                return null;
            }
        }
    }
}
