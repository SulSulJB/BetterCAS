// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.SimIFace.CustomContent;
using Sims3.SimIFace.Enums;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * "Name, age and gender" screen (CASBasics).
     *
     *  1. New order: Name / [Gender | Pronouns] / Attraction / Age / Supernatural type
     *     [| Pregnancy] / Skin tone / Body. Pronouns (He / She / They), Attraction
     *     (Men / Women / Both) and Pregnancy start at Young Adult; for younger Sims
     *     they disappear and the panel gets shorter.
     *  2. Skin tone popup sorted: EA tones then CC tones, each from light to dark,
     *     with an All / EA / CC filter at the top of the popup.
     *  3. The "Supernatural type" popup opened to the right of the panel no longer
     *     closes by itself.
     *  4. Screens under 900 px high: compact mode (tighter sections and sliders),
     *     and the skin tone popup shows as many rows as fit on screen. On a screen
     *     where the panel would still go past the bottom, the sections and the
     *     sliders are brought closer until it fits (BCFit).
     *  5. Pregnancy: one button under the title opens two Yes / No questions (like the
     *     Sims 4 CAS) instead of two toggles.
     *
     * Needs the BetterCAS CASBasics LAYO (buttons 0x0BCA5101..., moved sections).
     * Without it, the EA layout is left as it is.
     * The choices are saved with the game (BetterCASPronouns, BetterCASAttraction,
     * BetterCASFertility); their in-game effects are in BetterCASIdentityGameplay.cs.
     */

    // ==================================================================== saved choices

    public static class BetterCASPronouns
    {
        public const byte Default = 0;   // nothing chosen: the pronoun follows the gender
        public const byte He = 1;
        public const byte She = 2;
        public const byte They = 3;

        // Saved with the game (SimDescriptionId -> pronoun). Only choices different
        // from the gender's default are stored.
        [PersistableStatic]
        private static Dictionary<ulong, byte> sChosen = new Dictionary<ulong, byte>();

        private static Dictionary<ulong, byte> Chosen
        {
            get
            {
                if (sChosen == null)
                {
                    sChosen = new Dictionary<ulong, byte>();
                }
                return sChosen;
            }
        }

        public static byte GetDefault(CASAgeGenderFlags gender)
        {
            return (gender & CASAgeGenderFlags.Female) != CASAgeGenderFlags.None ? She : He;
        }

        // The Sim's pronoun: the saved choice, otherwise the gender's.
        public static byte Get(ulong simDescriptionId, CASAgeGenderFlags gender)
        {
            byte value;
            if (simDescriptionId != 0 && Chosen.TryGetValue(simDescriptionId, out value) && value != Default)
            {
                return value;
            }
            return GetDefault(gender);
        }

        public static byte Get(SimDescription sim)
        {
            return sim == null ? He : Get(BetterCASIdentityIds.Resolve(sim), sim.Gender);
        }

        // The gender's own pronoun is stored too (as Default, "follows the gender"): a Sim
        // that got a new id then keeps it instead of taking its old id's choice again
        // (BetterCASIdentityIds).
        public static void Set(ulong simDescriptionId, CASAgeGenderFlags gender, byte pronoun)
        {
            if (simDescriptionId == 0)
            {
                return;
            }
            Chosen[simDescriptionId] = (pronoun == GetDefault(gender)) ? Default : pronoun;
        }

        internal static bool Peek(ulong id, out byte value)
        {
            return Chosen.TryGetValue(id, out value);
        }

        internal static void Restore(ulong id, bool had, byte value)
        {
            if (had)
            {
                Chosen[id] = value;
            }
            else
            {
                Chosen.Remove(id);
            }
        }

        internal static void Adopt(ulong id, ulong oldId)
        {
            byte value;
            if (!Chosen.ContainsKey(id) && Chosen.TryGetValue(oldId, out value))
            {
                Chosen[id] = value;
            }
        }
    }

    public static class BetterCASAttraction
    {
        public const byte Men = 1;
        public const byte Women = 2;
        public const byte Both = 3;      // the normal Sims 3 behavior
        public const byte Neither = 4;   // only read from the game's counters (another mod set them), never a choice
        public const byte Default = Both;

        // Saved with the game (SimDescriptionId -> the player's choice, "Both" included).
        // No entry: the player chose nothing and EA's orientation is kept.
        [PersistableStatic]
        private static Dictionary<ulong, byte> sChosen = new Dictionary<ulong, byte>();

        private static Dictionary<ulong, byte> Chosen
        {
            get
            {
                if (sChosen == null)
                {
                    sChosen = new Dictionary<ulong, byte>();
                }
                return sChosen;
            }
        }

        public static bool TryGetChoice(ulong simDescriptionId, out byte value)
        {
            value = 0;
            return simDescriptionId != 0 && Chosen.TryGetValue(simDescriptionId, out value) && value != 0;
        }

        public static void Set(ulong simDescriptionId, byte attraction)
        {
            if (simDescriptionId == 0)
            {
                return;
            }
            Chosen[simDescriptionId] = attraction;   // 0 kept: see BetterCASPronouns.Set
        }

        internal static bool Peek(ulong id, out byte value)
        {
            return Chosen.TryGetValue(id, out value);
        }

        internal static void Restore(ulong id, bool had, byte value)
        {
            if (had)
            {
                Chosen[id] = value;
            }
            else
            {
                Chosen.Remove(id);
            }
        }

        internal static void Adopt(ulong id, ulong oldId)
        {
            byte value;
            if (!Chosen.ContainsKey(id) && Chosen.TryGetValue(oldId, out value))
            {
                Chosen[id] = value;
            }
        }
    }

    // "Can get pregnant" and "Can get others pregnant": Yes / No.
    // Default (nothing chosen): woman = can get pregnant, man = can get others pregnant, like EA.
    public static class BetterCASFertility
    {
        public const byte No = 1;
        public const byte Yes = 2;

        [PersistableStatic]
        private static Dictionary<ulong, byte> sCarry = new Dictionary<ulong, byte>();
        [PersistableStatic]
        private static Dictionary<ulong, byte> sSire = new Dictionary<ulong, byte>();

        private static Dictionary<ulong, byte> Carry
        {
            get
            {
                if (sCarry == null)
                {
                    sCarry = new Dictionary<ulong, byte>();
                }
                return sCarry;
            }
        }

        private static Dictionary<ulong, byte> Sire
        {
            get
            {
                if (sSire == null)
                {
                    sSire = new Dictionary<ulong, byte>();
                }
                return sSire;
            }
        }

        private static bool IsFemale(CASAgeGenderFlags gender)
        {
            return (gender & CASAgeGenderFlags.Female) != CASAgeGenderFlags.None;
        }

        // Value shown in CAS (the player's choice, otherwise the gender's).
        public static bool CanCarry(ulong id, CASAgeGenderFlags gender)
        {
            byte v;
            return id != 0 && Carry.TryGetValue(id, out v) ? v == Yes : IsFemale(gender);
        }

        public static bool CanSire(ulong id, CASAgeGenderFlags gender)
        {
            byte v;
            return id != 0 && Sire.TryGetValue(id, out v) ? v == Yes : !IsFemale(gender);
        }

        public static void SetCarry(ulong id, bool value)
        {
            if (id != 0)
            {
                Carry[id] = value ? Yes : No;
                if (!value)
                {
                    BetterCASPregnancyGuard.Ensure();
                }
            }
        }

        public static void SetSire(ulong id, bool value)
        {
            if (id != 0)
            {
                Sire[id] = value ? Yes : No;
                if (!value)
                {
                    BetterCASPregnancyGuard.Ensure();
                }
            }
        }

        // Is there a "No" for any Sim of this saved game?
        internal static bool AnyNo()
        {
            return Carry.ContainsValue(No) || Sire.ContainsValue(No);
        }

        // In game, only a "No" chosen by the player blocks. Without a choice, EA decides
        // (alien pregnancies of men, for example, stay possible).
        public static bool CarryBlocked(SimDescription sim)
        {
            byte v;
            return sim != null && Carry.TryGetValue(BetterCASIdentityIds.Resolve(sim), out v) && v == No;
        }

        public static bool SireBlocked(SimDescription sim)
        {
            byte v;
            return sim != null && Sire.TryGetValue(BetterCASIdentityIds.Resolve(sim), out v) && v == No;
        }

        internal static bool PeekCarry(ulong id, out byte value)
        {
            return Carry.TryGetValue(id, out value);
        }

        internal static bool PeekSire(ulong id, out byte value)
        {
            return Sire.TryGetValue(id, out value);
        }

        internal static void RestoreCarry(ulong id, bool had, byte value)
        {
            Put(Carry, id, had, value);
        }

        internal static void RestoreSire(ulong id, bool had, byte value)
        {
            Put(Sire, id, had, value);
        }

        internal static void Adopt(ulong id, ulong oldId)
        {
            byte value;
            if (!Carry.ContainsKey(id) && Carry.TryGetValue(oldId, out value))
            {
                Carry[id] = value;
            }
            if (!Sire.ContainsKey(id) && Sire.TryGetValue(oldId, out value))
            {
                Sire[id] = value;
            }
        }

        private static void Put(Dictionary<ulong, byte> map, ulong id, bool had, byte value)
        {
            if (had)
            {
                map[id] = value;
            }
            else
            {
                map.Remove(id);
            }
        }
    }

    public delegate void BetterCASFertilityDone();

    // The "Pregnancy" button opens this: the two questions of the Sims 4 CAS, asked one
    // after the other ("Can this Sim get pregnant?" then "...get other Sims pregnant?").
    // Each answer is applied right away. An answer equal to what the panel already
    // showed is not stored, so the gender's default keeps following gender changes.
    public static class BetterCASFertilityOptions
    {
        private const string Prefix = "BetterCAS/Basics:";
        private const string YesKey = "BetterCAS/Caption/Basics:Yes";   // already translated
        private const string NoKey = "BetterCAS/Caption/Basics:No";

        private static bool sQueued;
        private static bool sOpen;

        public static string ButtonCaption
        {
            get { return BetterCASText.Get(Prefix + "PregnancyOptions", "Options"); }
        }

        // The tooltip of the button: both answers at a glance.
        public static string Summary(ulong id, CASAgeGenderFlags gender)
        {
            return CarryQuestion + " " + YesNo(BetterCASFertility.CanCarry(id, gender))
                + "\n" + SireQuestion + " " + YesNo(BetterCASFertility.CanSire(id, gender));
        }

        private static string CarryQuestion
        {
            get { return BetterCASText.Get(Prefix + "CarryQuestion", "Can this Sim get pregnant?"); }
        }

        private static string SireQuestion
        {
            get { return BetterCASText.Get(Prefix + "SireQuestion", "Can this Sim get other Sims pregnant?"); }
        }

        private static string YesNo(bool value)
        {
            return value ? BetterCASText.Get(YesKey, "Yes") : BetterCASText.Get(NoKey, "No");
        }

        // Called by the button. The dialogs are modal: never open them inside the click.
        public static void RequestOpen(ulong id, CASAgeGenderFlags gender, BetterCASFertilityDone done)
        {
            if (id == 0 || sQueued || sOpen)
            {
                return;
            }
            sQueued = true;
            try
            {
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    sQueued = false;
                    Ask(id, gender, done);
                }));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.RequestOpen", bcError);
                sQueued = false;
            }
        }

        private static void Ask(ulong id, CASAgeGenderFlags gender, BetterCASFertilityDone done)
        {
            if (sOpen)
            {
                return;
            }
            sOpen = true;
            try
            {
                string yes = BetterCASText.Get(YesKey, "Yes");
                string no = BetterCASText.Get(NoKey, "No");

                bool carry = BetterCASFertility.CanCarry(id, gender);
                bool answer = TwoButtonDialog.Show(Question(CarryQuestion, carry), yes, no);
                if (answer != carry)
                {
                    BetterCASFertility.SetCarry(id, answer);
                }

                bool sire = BetterCASFertility.CanSire(id, gender);
                answer = TwoButtonDialog.Show(Question(SireQuestion, sire), yes, no);
                if (answer != sire)
                {
                    BetterCASFertility.SetSire(id, answer);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.Ask", bcError);
            }
            finally
            {
                sOpen = false;
            }
            try
            {
                if (done != null)
                {
                    done();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.Ask", bcError);
            }
        }

        // "Can this Sim get pregnant?" + what it is now.
        private static string Question(string question, bool current)
        {
            return question + "\n\n" + BetterCASText.Format(Prefix + "Currently", "Currently: [0]", YesNo(current));
        }
    }

    // ==================================================================== CASBasics patch

    [TypePatch(typeof(CASBasics))]
    public class BetterCASBasicsPatch
    {
        // Vertical layout (y of section titles in the "Human" window). In normal mode,
        // BCPlaceSections gives back exactly the BetterCAS LAYO positions
        // (Attraction 229, Age 304, Supernatural type 379, Skin tone 476, Body 547).
        // Every choice row (EA's toggle buttons, 42 px high) sits at 19..61 under its
        // title, so the button sections (Gender / Pronouns, Attraction, Age) have the
        // same height.
        private static float GenderTitleY { get { return BCScale.S(154f); } }
        private static float GenderSectionHeight { get { return BCScale.S(61f); } }        // title -> bottom of gender / pronoun buttons
        // Teens: two rows of two buttons, for the fourth one ("Still figuring it out").
        private static float AttractionSectionHeight { get { return BCScale.S(sTeenAttraction ? 103f : 61f); } }
        private static float AgeSectionHeight { get { return BCScale.S(61f); } }
        private static float SupernaturalSectionHeight { get { return BCScale.S(83f); } }
        private static float SkinSectionHeight { get { return BCScale.S(57f); } }
        private static float EABodyTitleY { get { return BCScale.S(376f); } }              // EA's "Body modifiers" title

        private static float SectionGap { get { return BCScale.S(14f); } }                 // EA
        private static float CompactSectionGap { get { return BCScale.S(6f); } }
        private static float SliderStep { get { return BCScale.S(50f); } }                 // EA
        private static float CompactSliderStep { get { return BCScale.S(44f); } }
        private static float CompactScreenHeight { get { return BCScale.S(900f); } }       // below: compact mode

        // Divider under "Gender" and under "Supernatural type": half width next to the
        // right-hand column (the width of the "First name" field), full width when that
        // column is hidden.
        private static float DividerHalfRight { get { return BCScale.S(146f); } }
        private static float DividerFullRight { get { return BCScale.S(301f); } }

        private const uint SkinTonePopupID = 0x05DB9717;
        private const uint SkinToneGridID = 0x05DB9718;
        private const int SkinRowsMax = 7;
        private const int SkinRowsMin = 3;
        private const float SkinPopupFilterHeight = 42f;   // the All / EA / CC buttons row above the grid
        private const float SkinPopupBottomPad = 12f;      // room under the last row (EA's 8 left the last row on the frame)
        private const float SkinPopupWidth = 270f;         // popup and grid as the layout has them
        private const float SkinGridWidth = 254f;
        private const float SkinBarRoom = 36f;             // the grid's own scroll bar (24 px), right of the cells; the popup's frame ends 10 px before its edge
        private const float SkinBarGap = 3f;               // from the cells' area (the game puts the bar 2 px inside it)
        private const float SkinBarWidth = 24f;
        private const float SkinBarTop = 2f;               // from the cells' top and bottom: inside the popup's frame
        private const float SkinBarBottom = 5f;
        private const float SkinBarArrow = 21f;
        private const string SkinBarOffLayout = "BetterCASScrollBarOff";   // the pale bar, made of the game's pictures
        private const uint SkinBarOffID = 0x0BCA5170U;     // + 1 up arrow, + 2 track, + 3 down arrow
        private const int SkinColumns = 6;

        private const uint PronounHeButtonID = 0x0BCA5101;
        private const uint PronounSheButtonID = 0x0BCA5102;
        private const uint PronounTheyButtonID = 0x0BCA5103;
        private const uint PronounsTitleID = 0x0BCA5130;
        private const uint GenderDividerID = 0x0BCA5131;
        private const uint SupernaturalTitleID = 0x0DBB8CD0;
        private const uint SupernaturalDividerID = 0x0BCA5141;
        private const uint AttractionLabelID = 0x0BCA5120;
        private const uint AttractionMenButtonID = 0x0BCA5121;
        private const uint AttractionWomenButtonID = 0x0BCA5122;
        private const uint AttractionBothButtonID = 0x0BCA5123;
        private const uint AttractionSearchingButtonID = 0x0BCA5125;   // teens only (0x0BCA5124 is the buttons' group)
        private const uint SkinFilterAllButtonID = 0x0BCA5111;
        private const uint SkinFilterEAButtonID = 0x0BCA5112;
        private const uint SkinFilterCCButtonID = 0x0BCA5113;
        private const uint SkinToneTitleID = 0x0DA402F0;
        private const uint CarryTitleID = 0x0BCA5160;        // "Pregnancy" section
        private const uint CarryYesButtonID = 0x0BCA5162;
        private const uint SireYesButtonID = 0x0BCA5167;
        private const uint PregnancyTextID = 0x0BCA5168;      // text right of the square button
        private const uint PregnancyIconID = 0x0BCA5169;      // moodlet icon inside it
        private const uint BodyTitleID = 0x05DB971B;

        private const int SkinFilterAll = 0;
        private const int SkinFilterEA = 1;
        private const int SkinFilterCC = 2;

        // Skin ramps EA also hides in the popup (same values as CASBasics.PopulateGrid).
        private const ulong HiddenRampA = 5388694181538607522UL;
        private const ulong HiddenRampB = 3067435768076268991UL;

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly FieldInfo SkinToneGridField = typeof(CASBasics).GetField("mSkinToneGrid", InstanceFlags);
        private static readonly FieldInfo ThinHeavyHolderField = typeof(CASBasics).GetField("mThinHeavyHolder", InstanceFlags);
        private static readonly FieldInfo MuscleHolderField = typeof(CASBasics).GetField("mMuscleHolder", InstanceFlags);
        private static readonly FieldInfo MuscleDefinitionHolderField = typeof(CASBasics).GetField("mMuscleDefinitionHolder", InstanceFlags);
        private static readonly FieldInfo BreastSizeHolderField = typeof(CASBasics).GetField("mBreastSizeHolder", InstanceFlags);
        private static readonly FieldInfo GhostDeathTypeWindowField = typeof(CASBasics).GetField("mGhostDeathTypeSelectionWindow", InstanceFlags);
        private static readonly FieldInfo AgeToddlerButtonField = typeof(CASBasics).GetField("mAgeToddlerButton", InstanceFlags);
        private static readonly FieldInfo SupernaturalPopupField = typeof(CASBasics).GetField("mSupernaturalTypePopup", InstanceFlags);
        private static readonly FieldInfo SupernaturalButtonField = typeof(CASBasics).GetField("mSupernaturalTypeButton", InstanceFlags);
        private static readonly FieldInfo SupernaturalNameField = typeof(CASBasics).GetField("mSupernaturalTypeName", InstanceFlags);
        private static readonly FieldInfo BasicsSingletonField = typeof(CASBasics).GetField("gSingleton",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        // Skin filter (kept during the game) and the panel whose buttons are wired.
        private static int sSkinFilter = SkinFilterAll;
        private static CASBasics sSkinFilterPanel;

        // Every tone listed by the last fill, whatever the filter: the popup keeps one width.
        private static bool sSkinBarOffFailed;       // no pale bar in this package: nothing is shown instead

        private static readonly MethodInfo UpdateScrollbarMethod = typeof(ItemGrid).GetMethod("UpdateScrollbar", InstanceFlags);

        // The filter buttons' own places, and the panel they were read from.

        // Panels whose Pronoun / Attraction / Pregnancy buttons are wired.
        private static CASBasics sWiredPanel;
        private static CASBasics sWiredAttractionPanel;
        private static CASBasics sWiredFertilityPanel;
        private static bool sFertilityShown;

        // ================================================================ EA replacements

        // EA: panel height = 438 + 50 per visible slider, sliders stacked from y = 30.
        // BetterCAS: same, plus the identity rows when shown.
        public void SetupWindowHeightFromVisibleSliderCount()
        {
            CASBasics self = (CASBasics)(object)this;
            if (self != null)
            {
                BCApplySliderHeight(self);
            }
        }

        // EA: fixed height of 588 when the ghost death type picker is open.
        // BetterCAS: plus the identity rows when shown.
        public void SetupWindowHeight()
        {
            CASBasics self = (CASBasics)(object)this;
            if (self == null)
            {
                return;
            }

            ICASModel model = Responder.Instance.CASModel;
            Window ghostWindow = BCGetWindow(GhostDeathTypeWindowField, self);
            if (ghostWindow != null && ghostWindow.Visible && model.CurrentOccultType == Sims3.UI.Hud.OccultTypes.Ghost)
            {
                BetterCASPanelScale.Restore(self);
                float extra = 0f;
                try
                {
                    extra = BCPlaceSections(self, BCRefreshIdentityRows(self)) - EABodyTitleY;
                }
                catch (Exception e)
                {
                    BCReport(self, "Pronouns", e);
                }
                Rect area = self.Area;
                area.Set(area.TopLeft.x, area.TopLeft.y, area.BottomRight.x, BCScale.S(588f) + extra);
                self.Area = area;
                BCScaleToScreen(self);
                return;
            }

            BCApplySliderHeight(self);
        }

        // EA closes the "Supernatural type" popup when the cursor is not in it, but compares
        // the cursor position IN the popup with the popup area IN its parent: it only works
        // when the popup is at (0, 0). BetterCAS opens it to the right of the panel: compare in
        // the right space, and let a click on the "Supernatural type" button open / close it.
        public void OnSupernaturalTypePopupFocusLost(WindowBase sender, UIEventArgs eventArgs)
        {
            CASBasics self = (CASBasics)(object)this;
            Window popup = self != null ? BCGetWindow(SupernaturalPopupField, self) : null;
            if (popup == null || !popup.Visible)
            {
                return;
            }

            BetterCASOccultExtras.Refresh();
            Vector2 cursor = UIManager.GetCursorPosition();
            if (BCCursorInside(popup, cursor))
            {
                return;
            }
            WindowBase button = SupernaturalButtonField != null ? SupernaturalButtonField.GetValue(self) as WindowBase : null;
            if (button != null && BCCursorInside(button, cursor))
            {
                return;
            }
            popup.Visible = false;
        }

        // EA: the type's EP07 text under the "Supernatural type" button (nothing for a
        // mermaid, "Human" for an alien). BetterCAS: their names too; the popup's Mermaid and
        // Alien buttons are wired here, the first time (EA calls this in its Init, once the
        // popup is found).
        public void SetSupernaturalTypeNameCaption()
        {
            CASBasics self = (CASBasics)(object)this;
            if (self == null)
            {
                return;
            }
            BetterCASOccultExtras.Wire(self);
            Text name = SupernaturalNameField != null ? SupernaturalNameField.GetValue(self) as Text : null;
            if (name != null)
            {
                name.Caption = BetterCASOccultExtras.Caption(Responder.Instance.CASModel);
            }
            BetterCASOccultExtras.UpdateScalesButton();
        }

        // EA: the picture "Select_" and the type on the "Supernatural type" button. BetterCAS:
        // a mermaid's and an alien's pictures too (EA's would be missing, or human).
        public void DynamicUpdateCurrentSimThumbnail()
        {
            CASBasics self = (CASBasics)(object)this;
            if (self == null || BasicsSingletonField == null || BasicsSingletonField.GetValue(null) == null)
            {
                return;
            }
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                Button button = SupernaturalButtonField != null ? SupernaturalButtonField.GetValue(self) as Button : null;
                if (button == null || model.CurrentSimDescription == null)
                {
                    return;
                }
                BetterCASOccultExtras.ShowPicture(button, model);
                BetterCASOccultExtras.UpdateScalesButton();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("CASBasics supernatural picture", bcError);   // written once
            }
        }

        // EA fills the skin tone popup in load order. BetterCAS: EA then CC, each light to dark.
        public void PopulateGrid()
        {
            CASBasics self = (CASBasics)(object)this;
            if (self != null)
            {
                BCFillSkinGrid(self);

                // EA calls this at the end of Init, just before it gives the sliders the
                // Sim's values: the body sliders get their range now (BetterCASBodySliders.cs).
                try
                {
                    BetterCASBodySliders.Attach(self);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASBasics.PopulateGrid", bcError);
                }
                try
                {
                    BetterCASBabyAge.Attach(self);   // newborn life stage, phase 2 (BetterCASBabyAge.cs)
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASBasics.PopulateGrid", bcError);
                }
                BetterCASThemeText.Apply(self);   // the theme's colours before the first frame
                BetterCASNameFields.Color(self);
            }
        }

        // ================================================================ skin tones

        // Fills the popup with the current filter (from PopulateGrid and the filter buttons).
        // Each tone is first read (its colour, EA or CC) without a cell; a cell (a layout
        // loaded from the game's files, handed to the grid) is only made for the tones the
        // filter shows: a cell made for a tone left out was never shown nor given back.
        private static void BCFillSkinGrid(CASBasics self)
        {
            ItemGrid grid = SkinToneGridField.GetValue(self) as ItemGrid;
            if (grid == null)
            {
                return;
            }

            IUIManager uiManager = (IUIManager)AppDomain.CurrentDomain.GetData("UIManager");
            List<ResourceKey> ramps = Responder.Instance.CASModel.GetSkinToneRamps();
            grid.Clear();
            if (ramps == null)
            {
                return;
            }

            ResourceKey presetLayoutKey = ResourceKey.CreateUILayoutKey("CASSkinTonePreset", 0);
            List<BCSkinToneEntry> entries = new List<BCSkinToneEntry>();
            int order = 0;

            foreach (ResourceKey ramp in ramps)
            {
                if (ramp.InstanceId == HiddenRampA || ramp.InstanceId == HiddenRampB)
                {
                    continue;
                }
                ResourceKey swatchKey = CASUtils.GetSkinToneRampKey(ramp);
                if (swatchKey == ResourceKey.kInvalidResourceKey)
                {
                    continue;
                }
                swatchKey.TypeId = 0x2F7D0004;   // image (same value as EA: 796721156)

                Color color = uiManager.PickPixel(swatchKey, 0.5f, 0.5f);
                ResourceKeyContentCategory category = UIUtils.GetCustomContentType(ramp);

                BCSkinToneEntry entry = new BCSkinToneEntry();
                entry.Color = color;
                entry.Category = category;
                entry.Ramp = ramp;
                entry.IsCustomContent = BCIsCustomContent(category) || BCIsDownloadedContent(ramp);
                entry.Lightness = 0.299f * color.Red + 0.587f * color.Green + 0.114f * color.Blue;
                entry.Order = order++;
                entries.Add(entry);
            }

            try
            {
                entries.Sort(new BCSkinToneComparer());
            }
            catch (Exception e)
            {
                BCReport(self, "Skin tone sort", e);   // EA order is kept
            }

            int ccCount = 0;
            foreach (BCSkinToneEntry counted in entries)
            {
                if (counted.IsCustomContent)
                {
                    ccCount++;
                }
            }

            int filter = sSkinFilter;
            try
            {
                filter = BCRefreshSkinFilter(self, entries.Count - ccCount, ccCount);
            }
            catch (Exception e)
            {
                BCReport(self, "Skin tone filter", e);
            }

            foreach (BCSkinToneEntry entry in entries)
            {
                if ((filter == SkinFilterEA && entry.IsCustomContent) || (filter == SkinFilterCC && !entry.IsCustomContent))
                {
                    continue;
                }
                Window cell = BCMakeSkinCell(presetLayoutKey, entry);
                if (cell != null)
                {
                    grid.AddItem(new ItemGridCellItem(cell, entry.Ramp));
                }
            }
            BCUpdateSkinBar(grid);   // each AddItem let the game hide the bar
        }

        // One cell of the popup, as EA makes it (CASBasics.PopulateGrid): the tone's colour
        // and its content mark. A layout without the cell is shut down (nothing holds it).
        private static Window BCMakeSkinCell(ResourceKey presetLayoutKey, BCSkinToneEntry entry)
        {
            Layout layout = UIManager.LoadLayout(presetLayoutKey);
            Window cell = layout != null ? layout.GetWindowByExportID(1) as Window : null;
            if (cell == null)
            {
                if (layout != null)
                {
                    layout.Shutdown();
                }
                return null;
            }
            Window swatch = cell.GetChildByID(2, true) as Window;
            if (swatch != null)
            {
                swatch.ShadeColor = entry.Color;
            }
            CustomContentIcon ccIcon = cell.GetChildByID(3, true) as CustomContentIcon;
            if (ccIcon != null)
            {
                ccIcon.ContentType = entry.Category;
            }
            return cell;
        }

        // Wires the three filter buttons and lights the current one. Returns the filter to
        // apply (All if the LAYO has no filter buttons).
        private static int BCRefreshSkinFilter(CASBasics self, int eaCount, int ccCount)
        {
            Button all = self.GetChildByID(SkinFilterAllButtonID, true) as Button;
            Button ea = self.GetChildByID(SkinFilterEAButtonID, true) as Button;
            Button cc = self.GetChildByID(SkinFilterCCButtonID, true) as Button;
            if (all == null || ea == null || cc == null)
            {
                return SkinFilterAll;
            }

            sSkinFilterPanel = self;
            BCWire(all, BCOnSkinFilterClick);
            BCWire(ea, BCOnSkinFilterClick);
            BCWire(cc, BCOnSkinFilterClick);

            all.Selected = sSkinFilter == SkinFilterAll;
            ea.Selected = sSkinFilter == SkinFilterEA;
            cc.Selected = sSkinFilter == SkinFilterCC;

            // Count in each button: "All (14)", "EA (9)", "CC (5)".
            all.Caption = BetterCASText.Get("BetterCAS/Caption/Basics:SkinFilterAll", "All") + " (" + (eaCount + ccCount) + ")";
            ea.Caption = BetterCASText.Get("BetterCAS/Caption/Basics:SkinFilterEA", "EA") + " (" + eaCount + ")";
            cc.Caption = BetterCASText.Get("BetterCAS/Caption/Basics:SkinFilterCC", "CC") + " (" + ccCount + ")";
            return sSkinFilter;
        }

        private static void BCOnSkinFilterClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            if (sender == null)
            {
                return;
            }

            int filter;
            switch (sender.ID)
            {
                case SkinFilterAllButtonID: filter = SkinFilterAll; break;
                case SkinFilterEAButtonID: filter = SkinFilterEA; break;
                case SkinFilterCCButtonID: filter = SkinFilterCC; break;
                default: return;
            }

            Audio.StartSound("ui_tertiary_button");
            CASBasics panel = sSkinFilterPanel;
            if (filter == sSkinFilter || panel == null)
            {
                return;
            }
            sSkinFilter = filter;

            // Refill the popup, then select the Sim's tone again if it is still listed.
            try
            {
                ItemGrid grid = SkinToneGridField.GetValue(panel) as ItemGrid;
                object current = grid != null && grid.SelectedItem >= 0 && grid.SelectedItem < grid.Items.Count
                    ? grid.Items[grid.SelectedItem].mTag : null;

                BCFillSkinGrid(panel);

                if (grid != null)
                {
                    int index = -1;
                    if (current is ResourceKey)
                    {
                        for (int i = 0; i < grid.Items.Count; i++)
                        {
                            object tag = grid.Items[i].mTag;
                            if (tag is ResourceKey && (ResourceKey)tag == (ResourceKey)current)
                            {
                                index = i;
                                break;
                            }
                        }
                    }
                    grid.SelectedItem = index;
                }
            }
            catch (Exception e)
            {
                BCReport(panel, "Skin tone filter", e);
            }
        }

        // The popup shows as many rows (3 to 7) as fit above the bottom of the screen. It is
        // wider than the cells for the grid's own scroll bar: the game draws it right of them,
        // where the popup had no room, and only the mouse wheel reached the other tones.
        // The All / EA / CC buttons stay where the layout has them, centred over the cells.
        private static void BCFitSkinTonePopup(CASBasics self)
        {
            Window popup = self.GetChildByID(SkinTonePopupID, true) as Window;
            ItemGrid grid = SkinToneGridField.GetValue(self) as ItemGrid;
            if (popup == null || grid == null || self.GetChildByID(SkinFilterAllButtonID, true) == null)
            {
                return;   // not the BetterCAS LAYO: EA's popup is kept
            }

            float top = popup.WindowToScreen(new Vector2(0f, 0f)).y;
            // 8 px kept free under the popup, at the bottom of the screen.
            int rows = (int)((BCScreenHeight() - top - BCScale.S(8f + SkinPopupFilterHeight + SkinPopupBottomPad)) / BCScale.S(42f));
            rows = Math.Max(SkinRowsMin, Math.Min(SkinRowsMax, rows));

            // 42 px per row: the whole last row is inside the grid (it used to be 4 px short).
            float gridHeight = BCScale.S(rows * 42f);
            float barRoom = BCScale.S(SkinBarRoom);
            Rect gridArea = grid.Area;
            gridArea.Set(gridArea.TopLeft.x, BCScale.S(SkinPopupFilterHeight),
                gridArea.TopLeft.x + BCScale.S(SkinGridWidth) + barRoom, BCScale.S(SkinPopupFilterHeight) + gridHeight);
            grid.Area = gridArea;
            grid.VisibleRows = (uint)rows;
            // The cells' own area again (ItemGrid.UpdateGridSize): the bar goes at its right edge.
            grid.GridPadding = grid.GridPadding;

            Rect popupArea = popup.Area;
            Vector2 popupTopLeft = popupArea.TopLeft;
            popupArea.Set(popupTopLeft.x, popupTopLeft.y,
                popupTopLeft.x + BCScale.S(SkinPopupWidth) + barRoom, popupTopLeft.y + BCScale.S(SkinPopupFilterHeight + SkinPopupBottomPad) + gridHeight);
            popup.Area = popupArea;

            BCPlaceSkinBarOff(popup, gridArea);
            BCUpdateSkinBar(grid);
            popup.VisibilityChange -= BCOnSkinPopupShown;
            popup.VisibilityChange += BCOnSkinPopupShown;
        }

        // A bar is always there: the game's own when there are more tones than the popup shows,
        // else a pale one that does nothing. The pale one is a copy (the game's pictures, more
        // transparent): the game's own bar, disabled with nothing to scroll, was not drawn at
        // all (seen in game). Asked again when the tones or the popup's size change and when
        // the popup opens.
        private static void BCUpdateSkinBar(ItemGrid grid)
        {
            if (grid == null || UpdateScrollbarMethod == null)
            {
                return;
            }
            UpdateScrollbarMethod.Invoke(grid, null);

            WindowBase bar = grid.VScrollbar;
            if (bar == null || BCSkinPopupIsEA(grid))
            {
                return;
            }
            // Room on both sides. Placed from the cells' area each time: the bar follows that
            // area's right edge when the grid's size changes.
            WindowBase cells = bar.Parent;
            if (cells != null)
            {
                float left = cells.Area.Width + BCScale.S(SkinBarGap);
                bar.Area = new Rect(left, BCScale.S(SkinBarTop), left + BCScale.S(SkinBarWidth), cells.Area.Height - BCScale.S(SkinBarBottom));
            }
            bool more = grid.Count > (int)grid.VisibleRows * SkinColumns;
            bar.Visible = more;
            WindowBase off = grid.Parent.GetChildByID(SkinBarOffID, true);
            if (off != null)
            {
                off.Visible = !more;
            }
        }

        // The pale bar, where the game's own bar goes, at full size.
        private static void BCPlaceSkinBarOff(Window popup, Rect gridArea)
        {
            WindowBase off = popup.GetChildByID(SkinBarOffID, true);
            if (off == null && !sSkinBarOffFailed)
            {
                try
                {
                    UIManager.LoadLayoutAndAddToWindow(ResourceKey.CreateUILayoutKey(SkinBarOffLayout, 0U), popup);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASBasics.BCPlaceSkinBarOff", bcError);
                }
                off = popup.GetChildByID(SkinBarOffID, true);
                sSkinBarOffFailed = off == null;
            }
            if (off == null)
            {
                return;
            }
            float width = BCScale.S(SkinBarWidth);
            float arrow = BCScale.S(SkinBarArrow);
            float left = gridArea.TopLeft.x + BCScale.S(SkinColumns * 42f + 4f + SkinBarGap);   // 4: the grid's padding
            float top = gridArea.TopLeft.y + BCScale.S(SkinBarTop);
            float height = gridArea.Height - BCScale.S(SkinBarTop + SkinBarBottom);
            off.Area = new Rect(left, top, left + width, top + height);
            BCPlaceSkinBarPart(off, 1U, new Rect(0f, 0f, width, arrow));
            BCPlaceSkinBarPart(off, 2U, new Rect(BCScale.S(2f), arrow, width - BCScale.S(2f), height - arrow));
            BCPlaceSkinBarPart(off, 3U, new Rect(0f, height - arrow, width, height));
        }

        private static void BCPlaceSkinBarPart(WindowBase off, uint part, Rect area)
        {
            WindowBase window = off.GetChildByID(SkinBarOffID + part, true);
            if (window != null)
            {
                window.Area = area;
            }
        }

        // EA's own popup (a mod's layout without the filter buttons) has no room for the bar.
        private static bool BCSkinPopupIsEA(ItemGrid grid)
        {
            WindowBase popup = grid.Parent;
            return popup == null || popup.GetChildByID(SkinFilterAllButtonID, true) == null;
        }

        private static void BCOnSkinPopupShown(WindowBase sender, UIVisibilityChangeEventArgs eventArgs)
        {
            try
            {
                if (sender != null)
                {
                    BCUpdateSkinBar(sender.GetChildByID(SkinToneGridID, true) as ItemGrid);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.BCOnSkinPopupShown", bcError);
            }
        }

        // ================================================================ panel height + sections

        // EA's height (SetupWindowHeightFromVisibleSliderCount) + the identity rows when shown.
        // Each part is protected: a BetterCAS error must never block the CAS.
        internal static void BCApplySliderHeight(CASBasics self)
        {
            // The layout below is written in full-size pixels: a panel reduced for a
            // small screen is put back first, and reduced again at the end.
            BetterCASPanelScale.Restore(self);
            float extra = 0f;
            try
            {
                extra = BCPlaceSections(self, BCRefreshIdentityRows(self)) - EABodyTitleY;
            }
            catch (Exception e)
            {
                BCReport(self, "Pronouns", e);
                try
                {
                    extra = BCPlaceSections(self, true) - EABodyTitleY;
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASBasics.BCApplySliderHeight", bcError);
                }
            }

            try
            {
                BCLayoutSliders(self, extra, sFitStep > 0f ? sFitStep : (BCIsCompact() ? CompactSliderStep : SliderStep));
            }
            catch (Exception e)
            {
                BCReport(self, "Panel height", e);
            }

            try
            {
                BCFitSkinTonePopup(self);
            }
            catch (Exception e)
            {
                BCReport(self, "Skin tone popup", e);
            }

            // The mermaid's "Scales" button beside the type's name, at full size like the
            // rest (the sections may have moved).
            BetterCASOccultExtras.PlaceScalesAgain(self);

            BCScaleToScreen(self);
        }

        // What is still too tall after the sections and the sliders were brought closer
        // (BCFit) is taken off by making the whole panel a little smaller, the way
        // Better Build reduces Create-a-Style (BetterCASPanelScale). Nothing is done on a
        // screen where the panel fits.
        private static void BCScaleToScreen(CASBasics self)
        {
            try
            {
                float screen = BCScreenHeight();
                float top = self.WindowToScreen(new Vector2(0f, 0f)).y;
                float height = self.Area.Height;
                if (top < 0f || top >= screen * 0.5f || height <= 0f)
                {
                    return;   // a panel not placed yet gives no usable answer
                }
                float room = screen - BCScale.S(FitBottomMargin) - top;
                if (height > room)
                {
                    BetterCASPanelScale.Fit(self, room / height);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.BCScaleToScreen", bcError);
            }
        }

        // The "Scales" button placed at full size (BetterCASOccultExtras.UpdateScalesButton,
        // after BetterCASPanelScale.Restore): the panel reduced again, as after a layout.
        internal static void BCScaleAgain(CASBasics self)
        {
            if (self != null)
            {
                BCScaleToScreen(self);
            }
        }

        // A click that changes the identity rows outside a full layout: same rule, the
        // rows are written at full size, then the panel is reduced again.
        private static void BCRefreshRowsAtFullSize(CASBasics panel)
        {
            BetterCASPanelScale.Restore(panel);
            try
            {
                BCRefreshIdentityRows(panel);
            }
            finally
            {
                BCScaleToScreen(panel);
            }
        }

        // Game screen height (main UI window, otherwise the current resolution).
        private static float BCScreenHeight()
        {
            try
            {
                Window main = UIManager.GetMainWindow();
                if (main != null && main.Area.Height > 0f)
                {
                    return main.Area.Height;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.BCScreenHeight", bcError);
            }
            try
            {
                bool windowed;
                Resolution resolution = DeviceConfig.GetCurrentResolution(out windowed);
                if (resolution.mHeight > 0)
                {
                    return resolution.mHeight;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.BCScreenHeight", bcError);
            }
            return 1080f;
        }

        private static bool BCIsCompact()
        {
            return BCScreenHeight() < CompactScreenHeight;
        }

        // Places the section titles (Attraction, Age, Supernatural type, Skin tone, Body)
        // for the screen and the age, and returns the y of the "Body modifiers" title.
        // Without the BetterCAS LAYO (no pronoun buttons), touches nothing and returns EA's value.
        private static float BCPlaceSections(CASBasics self, bool identityVisible)
        {
            if (self.GetChildByID(PronounHeButtonID, true) == null)
            {
                return EABodyTitleY;
            }

            BCFit(self, identityVisible);
            float gap = sFitGap;
            float y = GenderTitleY + GenderSectionHeight + gap;

            BCMoveTo(self.GetChildByID(AttractionLabelID, true), y);
            if (identityVisible)
            {
                y += AttractionSectionHeight + gap;
            }

            Button toddler = AgeToddlerButtonField.GetValue(self) as Button;
            BCMoveTo(toddler != null ? toddler.Parent : null, y);
            y += AgeSectionHeight + gap;

            BCMoveTo(self.GetChildByID(SupernaturalTitleID, true), y);
            BCMoveTo(self.GetChildByID(CarryTitleID, true), y);
            y += SupernaturalSectionHeight + gap;

            BCMoveTo(self.GetChildByID(SkinToneTitleID, true), y);
            y += SkinSectionHeight + gap;

            BCMoveTo(self.GetChildByID(BodyTitleID, true), y);
            return y;
        }

        // ---------------------------------------------------------------- fit to the screen

        // The panel is longer than EA's (Pronouns, Attraction, Pregnancy). Its height is
        // the fixed parts (titles, buttons) plus two things that can give: the gap
        // between the sections and the step between the body sliders. They start at EA's
        // values (the compact ones under 900 px), and when the panel would still go past
        // the bottom of the screen they are made smaller, the gaps first, then the
        // sliders, down to the smallest values that still read well; what is then still
        // too tall is taken off by BCScaleToScreen. Worked out from the real screen
        // height and the real place of the panel, at each layout.
        private const float FitBottomMargin = 105f;  // CAS's bottom bar (seen in game: the last slider went under it with 40)
        private const float FitSmallestGap = 4f;
        private const float FitSmallestStep = 42f;

        private static float sFitGap;
        private static float sFitStep;

        private static List<Window> BCVisibleSliders(CASBasics self)
        {
            List<Window> holders = new List<Window>();
            BCAddIfVisible(holders, BCGetWindow(ThinHeavyHolderField, self));
            BCAddIfVisible(holders, BCGetWindow(MuscleHolderField, self));
            BCAddIfVisible(holders, BCGetWindow(MuscleDefinitionHolderField, self));
            BCAddIfVisible(holders, BCGetWindow(BreastSizeHolderField, self));
            return holders;
        }

        private static void BCFit(CASBasics self, bool identityVisible)
        {
            bool compact = BCIsCompact();
            float gap = compact ? CompactSectionGap : SectionGap;
            float step = compact ? CompactSliderStep : SliderStep;
            try
            {
                int gaps = identityVisible ? 5 : 4;
                int sliders = BCVisibleSliders(self).Count;
                // What does not give: EA's 438 and the sections above "Body modifiers".
                float fixedHeight = BCScale.S(438f) - EABodyTitleY + GenderTitleY + GenderSectionHeight
                    + (identityVisible ? AttractionSectionHeight : 0f)
                    + AgeSectionHeight + SupernaturalSectionHeight + SkinSectionHeight;
                float screen = BCScreenHeight();
                float top = self.WindowToScreen(new Vector2(0f, 0f)).y;
                // A panel not placed yet (hidden, sliding in) gives no usable answer: EA's values.
                if (top >= 0f && top < screen * 0.5f)
                {
                    float room = screen - BCScale.S(FitBottomMargin) - top - fixedHeight;
                    if (gaps * gap + sliders * step > room)
                    {
                        float smallestGap = BCScale.S(FitSmallestGap);
                        gap = Math.Max(smallestGap, Math.Min(gap, (room - sliders * step) / gaps));
                        if (sliders > 0 && gaps * gap + sliders * step > room)
                        {
                            float smallestStep = BCScale.S(FitSmallestStep);
                            step = Math.Max(smallestStep, Math.Min(step, (room - gaps * gap) / sliders));
                        }
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.BCFit", bcError);
            }
            sFitGap = gap;
            sFitStep = step;
        }

        private static void BCLayoutSliders(CASBasics self, float extra, float step)
        {
            List<Window> holders = BCVisibleSliders(self);

            Rect area = self.Area;
            area.Set(area.TopLeft.x, area.TopLeft.y, area.BottomRight.x, BCScale.S(438f) + holders.Count * step + extra);
            self.Area = area;

            float y = BCScale.S(30f);
            foreach (Window holder in holders)
            {
                Rect holderArea = holder.Area;
                float height = holderArea.Height;
                holderArea.Set(holderArea.TopLeft.x, y, holderArea.BottomRight.x, y + height);
                holder.Area = holderArea;
                y += step;
            }
        }

        // ================================================================ pronouns / attraction / pregnancy

        // Wires the buttons, shows or hides the identity rows and the right-hand column.
        // Returns true if the Attraction row is shown (Teen and older; the other rows are for
        // Young Adult and older).
        private static bool BCRefreshIdentityRows(CASBasics self)
        {
            // Draws the first clothing pages in advance.
            CASClothingCategoryPatch.WarmupClothing(self);

            Button he = self.GetChildByID(PronounHeButtonID, true) as Button;
            Button she = self.GetChildByID(PronounSheButtonID, true) as Button;
            Button they = self.GetChildByID(PronounTheyButtonID, true) as Button;
            if (he == null || she == null || they == null)
            {
                return false;   // EA layout without the rows: nothing to move
            }

            sWiredPanel = self;
            BCWire(he, BCOnPronounClick);
            BCWire(she, BCOnPronounClick);
            BCWire(they, BCOnPronounClick);

            ICASModel model = Responder.Instance.CASModel;
            bool show = BCIdentityAllowed(model.Age);
            he.Visible = show;
            she.Visible = show;
            they.Visible = show;
            BCSetVisible(self.GetChildByID(PronounsTitleID, true), show);

            // Without the Pronouns column, the divider under "Gender" takes the full width.
            BCSetDividerHalf(self, GenderDividerID, show);

            Button men = self.GetChildByID(AttractionMenButtonID, true) as Button;
            Button women = self.GetChildByID(AttractionWomenButtonID, true) as Button;
            Button both = self.GetChildByID(AttractionBothButtonID, true) as Button;
            Button searching = self.GetChildByID(AttractionSearchingButtonID, true) as Button;
            bool hasAttraction = men != null && women != null && both != null;
            bool teen = hasAttraction && searching != null && model.Age == CASAgeGenderFlags.Teen;
            bool showAttraction = show || teen;
            if (hasAttraction)
            {
                sWiredAttractionPanel = self;
                BCWire(men, BCOnAttractionClick);
                BCWire(women, BCOnAttractionClick);
                BCWire(both, BCOnAttractionClick);
                men.Visible = showAttraction;
                women.Visible = showAttraction;
                both.Visible = showAttraction;
                if (searching != null)
                {
                    BCWire(searching, BCOnAttractionClick);
                    searching.Visible = teen;
                }
                BCPlaceAttraction(self, men, women, both, searching, teen);
                BetterCASOwnIcons.Caption(men);   // captions in the theme's colour (a button's own cannot change)
                BetterCASOwnIcons.Caption(women);
                BetterCASOwnIcons.Caption(both);
                BetterCASOwnIcons.Caption(searching);
            }
            BetterCASOwnIcons.Caption(he);
            BetterCASOwnIcons.Caption(she);
            BetterCASOwnIcons.Caption(they);
            BCSetVisible(self.GetChildByID(AttractionLabelID, true), showAttraction);

            if (show)
            {
                ulong simId = BCCurrentSimId(model);
                byte pronoun = BetterCASPronouns.Get(simId, model.Gender);
                he.Selected = pronoun == BetterCASPronouns.He;
                she.Selected = pronoun == BetterCASPronouns.She;
                they.Selected = pronoun == BetterCASPronouns.They;
            }
            if (hasAttraction && showAttraction)
            {
                SimDescription owner = BetterCASIdentitySession.SimFor(model);
                // A teen with no choice is still figuring it out (0), whatever the romances so far.
                byte attraction = teen ? BetterCASIdentity.GetChoice(owner) : BetterCASIdentity.GetShown(owner);
                men.Selected = attraction == BetterCASAttraction.Men;
                women.Selected = attraction == BetterCASAttraction.Women;
                both.Selected = attraction == BetterCASAttraction.Both;
                if (searching != null)
                {
                    searching.Selected = teen && attraction == 0;
                }
            }

            try
            {
                BCRefreshFertility(self, show);
            }
            catch (Exception e)
            {
                BCReport(self, "Pregnancy", e);
            }

            // Right-hand column next to "Supernatural type": Pregnancy, or nothing
            // (then the supernatural divider takes the full width, like EA).
            BCSetDividerHalf(self, SupernaturalDividerID, sFertilityShown);

            return showAttraction;
        }

        private static bool sTeenAttraction;           // the row as last placed
        private static WindowBase sAttractionPlacedOn;

        // Young Adult and older: the three buttons of the BetterCAS layout, on one row. Teen:
        // two rows of two, with the fourth button and the words for their age.
        private static void BCPlaceAttraction(CASBasics self, Button men, Button women, Button both, Button searching, bool teen)
        {
            bool samePanel = sAttractionPlacedOn != null && !sAttractionPlacedOn.Disposed && sAttractionPlacedOn == self;
            if (samePanel ? teen == sTeenAttraction : !teen)
            {
                sAttractionPlacedOn = self;
                sTeenAttraction = teen;
                return;   // already so (a new panel has the layout's own row)
            }
            sAttractionPlacedOn = self;
            sTeenAttraction = teen;
            if (teen)
            {
                BCPlaceButton(men, -3f, 19f, 152f);
                BCPlaceButton(women, 150f, 19f, 305f);
                BCPlaceButton(both, -3f, 61f, 152f);
                BCPlaceButton(searching, 150f, 61f, 305f);
                men.Caption = BetterCASText.Get("BetterCAS/Caption/Basics:AttractionBoys", "Boys");
                women.Caption = BetterCASText.Get("BetterCAS/Caption/Basics:AttractionGirls", "Girls");
            }
            else
            {
                BCPlaceButton(men, -3f, 19f, 100.333f);
                BCPlaceButton(women, 99.333f, 19f, 202.667f);
                BCPlaceButton(both, 201.667f, 19f, 305f);
                men.Caption = BetterCASText.Get("BetterCAS/Caption/Basics:AttractionMen", "Men");
                women.Caption = BetterCASText.Get("BetterCAS/Caption/Basics:AttractionWomen", "Women");
            }
        }

        private static void BCPlaceButton(Button button, float left, float top, float right)
        {
            button.Area = new Rect(BCScale.S(left), BCScale.S(top), BCScale.S(right), BCScale.S(top + 42f));
        }

        // "Pregnancy" section (right of "Supernatural type"): one button that opens the
        // two questions "Can get pregnant?" and "Can get other Sims pregnant?".
        private static void BCRefreshFertility(CASBasics self, bool show)
        {
            sFertilityShown = false;
            WindowBase title = self.GetChildByID(CarryTitleID, true);
            if (title == null)
            {
                return;
            }
            title.Visible = show;
            sWiredFertilityPanel = self;

            // One square button, like the supernatural type portrait, with EA's pregnancy
            // moodlet icon and its text ("Options") on its right. It opens the questions.
            // The second layout button stays hidden.
            Button carryButton = self.GetChildByID(CarryYesButtonID, true) as Button;
            Button sireButton = self.GetChildByID(SireYesButtonID, true) as Button;
            Text label = carryButton != null ? carryButton.GetChildByID(PregnancyTextID, true) as Text : null;
            BCWire(carryButton, BCOnFertilityClick);
            if (sireButton != null)
            {
                sireButton.Visible = false;
            }
            if (carryButton != null && sireButton != null && label == null)
            {
                // Older LAYO (wide "Options" button): it spans the place of both buttons.
                Rect carryArea = carryButton.Area;
                Rect sireArea = sireButton.Area;
                if (carryArea.BottomRight.x != sireArea.BottomRight.x)
                {
                    carryArea.Set(carryArea.TopLeft.x, carryArea.TopLeft.y, sireArea.BottomRight.x, carryArea.BottomRight.y);
                    carryButton.Area = carryArea;
                }
            }
            if (!show)
            {
                return;
            }
            sFertilityShown = true;

            ICASModel model = Responder.Instance.CASModel;
            ulong id = BCCurrentSimId(model);
            if (carryButton != null)
            {
                if (label != null)
                {
                    label.Caption = BetterCASFertilityOptions.ButtonCaption;
                    BCSetPregnancyIcon(carryButton);
                }
                else
                {
                    carryButton.Caption = BetterCASFertilityOptions.ButtonCaption;
                }
                carryButton.TooltipText = BetterCASFertilityOptions.Summary(id, model.Gender);
                carryButton.Selected = false;
            }
        }

        // EA's "Pregnant" moodlet icon, as the game's own moodlet shows it (the buff's
        // thumbnail key). If the buff list is not available, the same icon by its name.
        private static void BCSetPregnancyIcon(WindowBase button)
        {
            Window icon = button.GetChildByID(PregnancyIconID, true) as Window;
            ImageDrawable drawable = icon != null ? icon.Drawable as ImageDrawable : null;
            if (drawable == null)
            {
                return;
            }
            ResourceKey key = ResourceKey.CreatePNGKey("moodlet_pregnant", 0U);
            try
            {
                Sims3.Gameplay.ActorSystems.BuffInstance buff;
                if (Sims3.Gameplay.ActorSystems.BuffManager.BuffDictionary != null
                    && Sims3.Gameplay.ActorSystems.BuffManager.BuffDictionary.TryGetValue(
                        (ulong)Sims3.Gameplay.ActorSystems.BuffNames.Pregnant, out buff)
                    && buff != null)
                {
                    key = buff.ThumbKey;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.BCSetPregnancyIcon", bcError);
            }
            drawable.Image = UIManager.LoadUIImage(key);
            icon.Invalidate();
        }

        private static void BCOnFertilityClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            if (sender == null)
            {
                return;
            }
            if (sender.ID != CarryYesButtonID)
            {
                return;
            }
            ICASModel model = Responder.Instance.CASModel;
            Audio.StartSound("ui_tertiary_button");
            BetterCASIdentityUndo.Remember(BetterCASIdentitySession.SimFor(model));   // a discarded Create-a-Sim gives it back
            BetterCASFertilityOptions.RequestOpen(BCCurrentSimId(model), model.Gender, BCRefreshAfterFertilityOptions);
        }

        // After the questions: the tooltip shows the new answers.
        private static void BCRefreshAfterFertilityOptions()
        {
            try
            {
                if (sWiredFertilityPanel != null)
                {
                    BCRefreshRowsAtFullSize(sWiredFertilityPanel);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.BCRefreshAfterFertilityOptions", bcError);
            }
        }

        private static void BCOnPronounClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            if (sender == null)
            {
                return;
            }

            byte pronoun;
            switch (sender.ID)
            {
                case PronounHeButtonID: pronoun = BetterCASPronouns.He; break;
                case PronounSheButtonID: pronoun = BetterCASPronouns.She; break;
                case PronounTheyButtonID: pronoun = BetterCASPronouns.They; break;
                default: return;
            }

            ICASModel model = Responder.Instance.CASModel;
            BetterCASIdentityUndo.Remember(BetterCASIdentitySession.SimFor(model));   // a discarded Create-a-Sim gives it back
            BetterCASPronouns.Set(BCCurrentSimId(model), model.Gender, pronoun);
            Audio.StartSound("ui_tertiary_button");
            if (sWiredPanel != null)
            {
                BCRefreshRowsAtFullSize(sWiredPanel);
            }
        }

        private static void BCOnAttractionClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            if (sender == null)
            {
                return;
            }

            byte attraction;
            switch (sender.ID)
            {
                case AttractionMenButtonID: attraction = BetterCASAttraction.Men; break;
                case AttractionWomenButtonID: attraction = BetterCASAttraction.Women; break;
                case AttractionBothButtonID: attraction = BetterCASAttraction.Both; break;
                case AttractionSearchingButtonID: attraction = 0; break;   // no choice
                default: return;
            }

            ICASModel model = Responder.Instance.CASModel;
            try
            {
                // Saves the choice and sets the Sim's EA orientation right away
                // (see BetterCASIdentityGameplay.cs), on the Sim the choice belongs to: for
                // a Sim of the world, that Sim and not Create-a-Sim's copy of it
                // (BetterCASIdentitySession.cs).
                SimDescription owner = BetterCASIdentitySession.SimFor(model);
                BetterCASIdentityUndo.Remember(owner);   // a discarded Create-a-Sim gives it back
                if (attraction != 0)
                {
                    BetterCASIdentity.SetChoice(owner, attraction);
                }
                else
                {
                    BetterCASIdentity.ClearChoice(owner);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.BCOnAttractionClick", bcError);
            }
            Audio.StartSound("ui_tertiary_button");
            if (sWiredAttractionPanel != null)
            {
                BCRefreshRowsAtFullSize(sWiredAttractionPanel);
            }
        }

        // Pronouns and pregnancy: Young Adult and older only. Attraction: also Teen, who already
        // have romances with other teens in the game (BCRefreshIdentityRows).
        private static bool BCIdentityAllowed(CASAgeGenderFlags age)
        {
            return (age & (CASAgeGenderFlags.YoungAdult | CASAgeGenderFlags.Adult | CASAgeGenderFlags.Elder)) != CASAgeGenderFlags.None;
        }

        // The id the choices of the Sim on screen are stored under: for a Sim of the world,
        // its own id and not the new id of Create-a-Sim's copy (BetterCASIdentitySession.cs).
        private static ulong BCCurrentSimId(ICASModel model)
        {
            return BetterCASIdentitySession.IdFor(model);
        }

        // ================================================================ helpers

        private static bool sErrorShown;

        // A BetterCAS error never blocks anything: it is written once per game in the
        // tooltip of the "Supernatural type" title, so a tester can report it.
        private static void BCReport(CASBasics self, string where, Exception e)
        {
            if (sErrorShown || self == null)
            {
                return;
            }
            sErrorShown = true;
            try
            {
                WindowBase title = self.GetChildByID(SupernaturalTitleID, true);
                if (title != null)
                {
                    title.TooltipText = "BetterCAS error (" + where + "): " + e;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.BCReport", bcError);
            }
        }

        // The game compares windows by handle, and handles are reused when the panel is
        // rebuilt: never trust "already wired". Remove, then add.
        private static void BCWire(Button button, UIEventHandler<UIButtonClickEventArgs> handler)
        {
            if (button != null)
            {
                button.Click -= handler;
                button.Click += handler;
            }
        }

        private static void BCSetDividerHalf(CASBasics self, uint dividerId, bool half)
        {
            WindowBase divider = self.GetChildByID(dividerId, true);
            if (divider == null)
            {
                return;
            }
            Rect area = divider.Area;
            float right = half ? DividerHalfRight : DividerFullRight;
            if (area.BottomRight.x != right)
            {
                area.Set(area.TopLeft.x, area.TopLeft.y, right, area.BottomRight.y);
                divider.Area = area;
            }
        }

        private static void BCSetVisible(WindowBase window, bool visible)
        {
            if (window != null)
            {
                window.Visible = visible;
            }
        }

        private static Window BCGetWindow(FieldInfo field, CASBasics self)
        {
            return field != null ? field.GetValue(self) as Window : null;
        }

        private static void BCAddIfVisible(List<Window> list, Window window)
        {
            if (window != null && window.Visible)
            {
                list.Add(window);
            }
        }

        private static bool BCCursorInside(WindowBase window, Vector2 screenPosition)
        {
            Vector2 local = window.ScreenToWindow(screenPosition);
            Rect area = window.Area;
            return local.x >= 0f && local.y >= 0f && local.x <= area.Width && local.y <= area.Height;
        }

        private static void BCMoveTo(WindowBase window, float y)
        {
            if (window != null && window.Position.y != y)
            {
                window.Position = new Vector2(window.Position.x, y);
            }
        }

        private static bool BCIsCustomContent(ResourceKeyContentCategory category)
        {
            ResourceKeyContentCategory kind = category & ResourceKeyContentCategory.kResourceKeyContentCategoryMask;
            return kind == ResourceKeyContentCategory.kUserCreated || kind == ResourceKeyContentCategory.kLocalUserCreated;
        }

        // The game's second opinion (downloaded content); must never break the popup.
        private static bool BCIsDownloadedContent(ResourceKey ramp)
        {
            try
            {
                return DownloadContent.IsCustomContent(ramp);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASBasics.BCIsDownloadedContent", bcError);
                return false;
            }
        }

        private class BCSkinToneEntry
        {
            public Color Color;
            public ResourceKeyContentCategory Category;
            public ResourceKey Ramp;
            public bool IsCustomContent;
            public float Lightness;
            public int Order;
        }

        // EA before CC, then light to dark, then original order (stable sort).
        private class BCSkinToneComparer : IComparer<BCSkinToneEntry>
        {
            public int Compare(BCSkinToneEntry a, BCSkinToneEntry b)
            {
                if (a.IsCustomContent != b.IsCustomContent)
                {
                    return a.IsCustomContent ? 1 : -1;
                }
                int byLightness = b.Lightness.CompareTo(a.Lightness);
                return byLightness != 0 ? byLightness : a.Order.CompareTo(b.Order);
            }
        }
    }
}
