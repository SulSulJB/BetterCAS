// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Babyborn: the body the Baby wears in Create-a-Sim.
     *   - Default (the player's choice, 2026-12-14): EA's own swaddle ("burrito"), the look of
     *     every newborn of the game. On a Babyborn click the game may put on a body picked at
     *     random (a CC body flagged for random outfits, for example): the swaddle of the baby's
     *     gender is put back once. Everything else stays in the catalogue and is the player's
     *     choice: the CC baby bodies installed in Mods are shown and kept (the swaddle is never
     *     forced back). A baby opened with "Edit Sim" keeps what it wears (the default only
     *     follows a Babyborn click). BetterCAS ships no baby body of its own.
     *   - Watch: tells the scene whether the current body is EA's swaddle (cushion seat and pose).
     *
     * API (IL, 2026-12-02): new CASPart(ResourceKey) as BetterCASFavorites.TryGetPart,
     * ICASModel.RequestAddCASPart(part, false); a FullBody part replaces Upper/Lower by itself and
     * is one undo step; AddCASPartOperation refuses a part of the wrong age or gender.
     *
     * Leaving the Baby age does not cancel the default of a Babyborn click: right after the
     * click the model's age is still the old one for a moment, and the scene's watch takes that
     * for "left Baby" and comes back a frame later. The default only runs while a Baby is shown
     * (Tick) and is dropped 5 s after the click (sDefaultUntil).
     */
    internal static class BetterCASBabyOutfit
    {
        private const uint CaspType = 0x034AEECB;
        private const ulong EaSwaddleFemale = 0x1617262C64BB1CF9UL;   // bfBody
        private const ulong EaSwaddleMale = 0xE0B82EBB58D2052EUL;     // buBody

        private static bool sDefaultDone;
        private static int sDefaultAt;
        private static int sDefaultUntil;   // the default of a Babyborn click is dropped after this
        private static bool sDefaultWaitLogged;
        private static int sDefaultTries;
        private static bool sSwaddled = true;
        private static int sCheckedAt;
        private static string sBody = "?";

        internal static void OnBabySelected()
        {
            sDefaultDone = false;
            sDefaultTries = 0;
            sDefaultAt = System.Environment.TickCount + 600;   // after EA's own age step has put a body on
            sDefaultUntil = sDefaultAt + 5000;
            sDefaultWaitLogged = false;
            sCheckedAt = 0;
            BetterCASBabyLog.Step("CASP", "default body will be checked in 0.6 s");
        }

        internal static void OnPartChanged(CASPart part, bool added)
        {
            try
            {
                BetterCASBabyLog.Step("OUTFIT", (added ? "part added " : "part removed ") + part.BodyType + " 0x" + part.Key.InstanceId.ToString("X16"));
            }
            catch (Exception)
            {
            }
            sCheckedAt = 0;   // check the body again on the next tick
        }

        internal static bool IsSwaddled()
        {
            Check();
            return sSwaddled;
        }

        internal static string Describe()
        {
            return sBody + (sSwaddled ? " (EA swaddle)" : string.Empty) + (sDefaultDone ? ", default applied" : string.Empty);
        }

        internal static void Tick()
        {
            Check();
            if (sDefaultDone || sDefaultAt == 0)
            {
                return;
            }
            int now = System.Environment.TickCount;
            if (now - sDefaultUntil >= 0)
            {
                sDefaultDone = true;
                BetterCASBabyLog.Step("CASP", "default body dropped: no Baby shown within 5 s of the Babyborn click");
                return;
            }
            if (now - sDefaultAt >= 0)
            {
                ApplyDefault();
            }
        }

        private static void Check()
        {
            int now = System.Environment.TickCount;
            if (sCheckedAt != 0 && now - sCheckedAt < 250)
            {
                return;
            }
            sCheckedAt = now;
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                List<CASPart> worn = model.GetWornParts(BodyTypes.FullBody);
                bool swaddled = false;
                string body = "none";
                if (worn != null && worn.Count > 0)
                {
                    body = "0x" + worn[0].Key.InstanceId.ToString("X16");
                    foreach (CASPart part in worn)
                    {
                        ulong instance = part.Key.InstanceId;
                        if (part.Key.TypeId == CaspType && (instance == EaSwaddleFemale || instance == EaSwaddleMale))
                        {
                            swaddled = true;
                        }
                    }
                }
                if (swaddled != sSwaddled || body != sBody)
                {
                    BetterCASBabyLog.Step("OUTFIT", "full body now " + body + (swaddled ? " = EA swaddle" : " = free body"));
                    if (swaddled != sSwaddled)
                    {
                        BetterCASBabyLog.Step("SEAT", "seat should now be " + (swaddled ? "swaddled" : "free legs"));
                    }
                }
                sSwaddled = swaddled;
                sBody = body;
            }
            catch (Exception error)
            {
                BetterCASBabyLog.Fail("OUTFIT", "read worn full body", error);
            }
        }

        private static void ApplyDefault()
        {
            sDefaultTries++;
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                if (model.Age != CASAgeGenderFlags.Baby)
                {
                    if (!sDefaultWaitLogged)
                    {
                        sDefaultWaitLogged = true;
                        BetterCASBabyLog.Step("CASP", "age not Baby yet, default body waits");
                    }
                    sDefaultAt = System.Environment.TickCount + 300;
                    return;
                }
                sCheckedAt = 0;
                Check();
                if (sBody == "none" && sDefaultTries < 10)
                {
                    BetterCASBabyLog.Step("CASP", "no full body on yet, default body waits");
                    sDefaultAt = System.Environment.TickCount + 300;   // the body is not on yet
                    return;
                }
                sDefaultDone = true;
                if (sSwaddled)
                {
                    BetterCASBabyLog.Step("CASP", "already in EA's swaddle, default kept as is");
                    return;
                }
                bool male = (model.Gender & CASAgeGenderFlags.Male) != 0;
                ulong instance = male ? EaSwaddleMale : EaSwaddleFemale;
                ResourceKey key = new ResourceKey(instance, CaspType, 0u);
                CASPart part = new CASPart(key);
                if (part.Key != key || (part.AgeGenderSpecies & CASAgeGenderFlags.Baby) == 0)
                {
                    BetterCASBabyLog.Step("CASP", "EA's swaddle could not be loaded: the current body stays");
                    return;
                }
                model.RequestAddCASPart(part, false);
                BetterCASBabyLog.Step("CASP", "EA swaddle put on over " + sBody + (male ? " (boy)" : " (girl)"));
            }
            catch (Exception error)
            {
                sDefaultDone = true;
                BetterCASBabyLog.Fail("CASP", "apply default body", error);
            }
        }
    }
}
