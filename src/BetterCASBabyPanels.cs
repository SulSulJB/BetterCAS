// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Babyborn: a Babyborn Sim can only change its clothes, so the Hair and Physical
     * Features tabs of the CAS sheet are greyed out while the age is Baby (Jojobou, 2026-12-02).
     *
     * Same mechanism as EA's own werewolf lock (CASCharacterSheet.OnEditWerewolfTransformed,
     * UI.il L603271): Enabled = false on entries of CASSheetWindow.mButtons, whose index is the
     * button ID minus 0x777000 (CASCharacterSheet.SetStateFromID):
     *   0 Basics, 1 Looks (hair tab, CASMidState.Physical), 2 Face (physical features,
     *   CASMidState.FacialDetails), 3 Character (personality), 5 Clothing.
     * EA turns 0-2 back on in OnOccultTypeChosen, so the lock is re-applied on the Baby scene's
     * tick. Only the buttons BetterCAS turned off are turned back on, when the age changes or CAS
     * closes. Basics, Personality and Clothing stay as they are. Nothing is replaced in EA's sheet,
     * so UI mods that restyle it keep working.
     */
    internal static class BetterCASBabyPanels
    {
        private static readonly int[] LockedIndexes = new int[] { 1, 2 };

        private static readonly FieldInfo SheetField =
            typeof(CASCharacterSheet).GetField("gSingleton", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo ButtonsField =
            typeof(CASSheetWindow).GetField("mButtons", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private static readonly List<Button> sLocked = new List<Button>();
        private static bool sReported;

        private static List<Button> SheetButtons()
        {
            if (SheetField == null || ButtonsField == null)
            {
                if (!sReported)
                {
                    sReported = true;
                    BetterCASBabyLog.Step("PANELS", "CAS sheet fields not found (gSingleton " + (SheetField != null)
                        + ", mButtons " + (ButtonsField != null) + "), tabs left as they are");
                }
                return null;
            }
            CASCharacterSheet sheet = SheetField.GetValue(null) as CASCharacterSheet;
            return sheet == null ? null : ButtonsField.GetValue(sheet) as List<Button>;
        }

        // Called on every Baby scene tick: greys the two tabs if EA turned them back on.
        internal static void Tick()
        {
            try
            {
                List<Button> buttons = SheetButtons();
                if (buttons == null)
                {
                    return;
                }
                foreach (int index in LockedIndexes)
                {
                    Button button = index < buttons.Count ? buttons[index] : null;
                    if (button == null || !button.Enabled)
                    {
                        continue;
                    }
                    button.Enabled = false;
                    if (!sLocked.Contains(button))
                    {
                        sLocked.Add(button);
                        BetterCASBabyLog.Step("PANELS", "tab " + index + (index == 1 ? " (hair)" : " (physical features)") + " greyed for Babyborn");
                    }
                }
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("PANELS", "grey tabs", error);
            }
        }

        // The age is not Baby any more, or CAS closes: give back what BetterCAS took.
        internal static void Restore(string why)
        {
            if (sLocked.Count == 0)
            {
                return;
            }
            try
            {
                foreach (Button button in sLocked)
                {
                    if (button != null)
                    {
                        button.Enabled = true;
                    }
                }
                BetterCASBabyLog.Step("PANELS", "hair and physical features tabs back (" + why + ")");
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("PANELS", "restore tabs", error);
            }
            sLocked.Clear();
        }
    }
}
