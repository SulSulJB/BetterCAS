// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.SimIFace.Enums;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * "Supernatural type" popup of the "Name, age and gender" screen: three more choices
     * besides EA's seven.
     *
     *  - Mermaid (Island Paradise). The game's Create-a-Sim knows mermaids (it edits one
     *    through a mirror: CASSupernaturalData.Create makes CASMermaidData), only the popup
     *    had no button for it. The button carries the mermaid type as its Tag and goes
     *    through EA's own handler of the popup's buttons (CASBasics.OnOccultTypeSelected),
     *    as the other seven do. The tail: one model per age and gender in the game, its
     *    colours the scales' (chosen with the "Scales" button, else the game's), said in
     *    the tooltip.
     *    Teens and older (the game has no tail for children). Create-a-Sim makes a Sim a
     *    supernatural for the world by a hidden trait (CASSim.AddRemoveOccultTraits, for
     *    EA's six types only: without it the Sim was human in the world, seen in game): the
     *    mermaid's (TraitNames.MermaidHiddenTrait, from which the game makes the mermaid
     *    when the Sim is set up in the world, OccultManager.RestoreOccultIfNecessary) is
     *    given here, and taken away with another choice.
     *
     *  - Alien (Seasons). Not a supernatural type for the game: a human whose alien DNA
     *    is high enough (SimDescription.IsAlien). The button makes the Sim human (EA's
     *    path, as the Human button) and then gives it what the game gives the aliens it
     *    makes (Genetics.MakeAlien): the alien skin, the alien face (32 face blends: the
     *    big eyes, the pointed ears...), an alien voice (pitch 1.2 to 1.6, one of the
     *    three voices, drawn as the game draws them) and 100 % alien DNA. The skin, face
     *    and voice go through Create-a-Sim's own requests (undo and redo work on them,
     *    everything can be changed afterwards). The alien DNA does not: Create-a-Sim has
     *    no request for it, it is set on the Sim itself, so an undo brings the human look
     *    back but the Sim stays an alien by her DNA until another choice of the popup is
     *    made. Nor does the game copy it back to a Sim of the world edited here (only her
     *    look and voice, SimDescriptionCore.Set): once back in the world, that Sim is given
     *    the DNA her copy ended with, if Create-a-Sim was accepted (see "Back in the
     *    world"). The Sim's skin, face and voice from before are kept (for this game
     *    session, under the id BetterCASIdentitySession gives the Sim on screen):
     *    another choice of the popup takes the alien DNA away and gives them back (seen in
     *    game: back to human, the Sim stayed alien-looking). An alien made before (no look
     *    kept) loses the alien face and gets the game's first skin tone.
     *    The steps of the change are several requests over several frames: clicks are held
     *    off meanwhile (the game's input blocker), and each step is only asked while the
     *    same Sim is on screen.
     *
     *  - PlantSim (University Life). The game makes PlantSims in the world only
     *    (OccultManager.AddOccultType, OccultPlantSim); its Create-a-Sim knows the type
     *    (CASSupernaturalData.Create makes CASPlantSimData) but changes nothing of the look.
     *    The button carries the PlantSim type as its Tag and goes through EA's handler, as
     *    the mermaid's does (Create-a-Sim records the type), then gives the Sim the
     *    PlantSim's look at once with Create-a-Sim's own requests, as a player would make it
     *    (each one can be undone): the game's green skin, the leafy hair, beard and birthmark
     *    of one of the game's plant outfits (the game takes them from it onto every outfit;
     *    here the hairstyle goes on every outfit by the Hair panel's padlock, closed as the
     *    game does), and one green on the hair, the beard, eyebrows and body hair following
     *    it. The hidden PlantSim trait is given, and the look from before is kept (this game
     *    session under the Sim's id, as the alien's look, and in CASPlantSimData, where the
     *    game reads it in the world). The game's own transformation is NOT run in
     *    Create-a-Sim: it rewrites the Sim's stored outfits with builders of the world, and
     *    in test 27 the Sim went invisible (only its hair showed, even once given its skin
     *    back) and the game crashed at the next PlantSim. No plant outfit is made here: the
     *    game makes it again when it needs one (OccultPlantSim.ReApplyOutfit). Toddlers and
     *    older (the game gives a baby no plant look), and never for a Sim that already holds
     *    another supernatural (a vampire of the world...).
     *    Another choice gives the look from before back the same way: skin, hairstyle (for
     *    the age and gender it was worn with; the leafy one stays otherwise, never a bald
     *    Sim), the Sim's own beard and birthmark instead of the leafy ones, hair colours, the
     *    settings, and the trait taken away.
     *    The PlantSim itself is added in the world (below): the trait and the data make the
     *    game's own restore path add it with the look made here. A PlantSim of the world
     *    edited here keeps the game's way: its PlantSim is the Sim of the world's, out of
     *    reach here, and is neither made again nor taken away.

     * Back in the world (MakeOccultsInWorld): the game only makes a supernatural from its
     * hidden trait when the Sim has none at all and is set up in the world
     * (OccultManager.RestoreOccultIfNecessary); a Sim edited here is not set up again. So once
     * Create-a-Sim has closed (EA's ClosingDown), a game alarm waits for the live mode (every
     * Sim minute: a task started in Create-a-Sim itself was seen not to do it, a mermaid made
     * with "Edit Sim" still swam with her legs) and then gives the mermaid or the PlantSim to
     * each Sim of the world, and to each Sim seen here as one, that should be one and is not.
     * One line in the error log says so for each Sim (a bug report then shows that it ran).
     * A Sim of the world edited here also gets its copy's alien DNA.
     *
     * The buttons are only shown with their pack; one alone takes the eighth place (the
     * second row's last), two or three make a third row. Each new panel hides them (and the
     * "Scales" button) before anything else, and an error hides them again: a button that
     * cannot work is never left on screen (the layout shows them). Their pictures: the game
     * has none (no "select_mermaid" / "select_alien" / "select_plantsim" beside its seven,
     * seen in game for the first two); Better CAS's are illustrations in the style of the
     * game's, given by the mod's author. Plain pictures: nothing is made or loaded before the
     * popup shows them.
     * A mermaid's scales: under the type's name, a "Scales" button opens the game's own
     * "Scale Colors" panel, the Sim in swimwear with the scales on her legs, as the
     * mirror shows them (BetterCASMermaidScales). The tail itself is not shown: the game's
     * Create-a-Sim does not draw it (tried: held, the Sim went invisible; the mirror does
     * not show it either).
     *
     * The name and the picture of the "Supernatural type" button follow (EA would show
     * a mermaid's or a PlantSim's name and picture as missing, and an alien as human).
     */
    internal static class BetterCASOccultExtras
    {
        internal const uint MermaidButtonID = 0x0BCA5150;
        internal const uint AlienButtonID = 0x0BCA5151;
        internal const uint ScalesButtonID = 0x0BCA5153;
        internal const uint PlantSimButtonID = 0x0BCA5154;
        private const uint BackdropID = 0x0BCA5152;
        private const uint HumanButtonID = 0x0D5F48C0;
        private const uint WerewolfButtonID = 0x0D5F1DF0;
        private const uint FairyButtonID = 0x0D5F1E10;
        private const uint WitchButtonID = 0x0D5F1E20;
        private const uint VampireButtonID = 0x0D672540;
        private static readonly uint[] EAButtonIDs = new uint[]
        {
            0x0D5F48C0, 0x0D5F1DF0, 0x0D5F1E10, 0x0D5F1E20, 0x0D672540, 0x0D65E050, 0x0D65D490
        };

        private const string MermaidIcon = "select_mermaid";
        private const string AlienIcon = "select_alien";
        private const string PlantSimIcon = "select_plantsim";
        private const string OwnMermaidIcon = "BetterCAS_SelectMermaid";
        private const string OwnAlienIcon = "BetterCAS_SelectAlien";
        private const string OwnPlantSimIcon = "BetterCAS_SelectPlantSim";

        private const string AlienKey = "BetterCAS/Occult:Alien";
        private const string AlienTipKey = "BetterCAS/Occult:AlienTip";
        private const string MermaidTipKey = "BetterCAS/Occult:MermaidTip";
        private const string PlantSimTipKey = "BetterCAS/Occult:PlantSimTip";
        private const string ScalesKey = "BetterCAS/Occult:Scales";
        private const string ScalesTipKey = "BetterCAS/Occult:ScalesTip";

        private const Sims3.UI.Hud.OccultTypes PlantSimType = Sims3.UI.Hud.OccultTypes.PlantSim;
        private const Sims3.UI.Hud.OccultTypes MermaidType = Sims3.UI.Hud.OccultTypes.Mermaid;
        // EA (OccultMermaid): the special outfit of a mermaid's tail.
        private const string TailOutfitName = "MermaidTail";

        // Genetics.MakeAlien: the alien skin and its place on it.
        private const ulong AlienSkinInstance = 0x93FF0DAF49FC1CB4UL;
        private const uint SkinToneType = 0x0354796A;
        private const float AlienSkinAmount = 1f;
        private const uint FacialBlendType = 0x0358B08A;
        // The face blends MakeAlien sets, each from Genetics.kAlien<name> (female, male).
        private static readonly string[] AlienBlends = new string[]
        {
            "HeadWide", "JawChinSquare", "NoseScaleDown", "NoseDown", "NoseThin", "NoseBridgeRotate",
            "NoseBridgeOut", "NoseBridgeScaleUp", "NoseNostrilsUp", "NoseNostrilScale", "NoseTipScaleDown",
            "EyesBrowCurve", "EyesBrowRotate", "MouthLipUpperDefinition", "MouthCurveDown", "MouthIn",
            "TranslateMouthDown", "MouthThin", "EyeAlienCorrector", "EyeAlien", "JawChinDown",
            "JawChinScaleDown", "JawThin", "JawCheeksIn", "JawCheekSharpness", "EarsRotateY", "EarPoint",
            "HeadProfileOut", "EyesLashesThin", "JawCheeksBoneDown", "JawChinRound", "NoseTipDepthIn"
        };
        private const float AlienPitchLow = BetterCASAlienVoice.PitchLow;
        private const float AlienPitchHigh = BetterCASAlienVoice.PitchHigh;
        private const int WaitSteps = 600;          // the game's own steps waited at most

        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo PopupField = typeof(CASBasics).GetField("mSupernaturalTypePopup", InstanceFlags);
        private static readonly FieldInfo TypeNameField = typeof(CASBasics).GetField("mSupernaturalTypeName", InstanceFlags);
        private static readonly FieldInfo TypeButtonField = typeof(CASBasics).GetField("mSupernaturalTypeButton", InstanceFlags);
        private static readonly MethodInfo EASelectMethod = typeof(CASBasics).GetMethod("OnOccultTypeSelected", InstanceFlags,
            null, new Type[] { typeof(WindowBase), typeof(UIHandledEventArgs) }, null);
        private static readonly MethodInfo LocalizeEP07Method = typeof(CASBasics).GetMethod("LocalizeEP07String", StaticFlags,
            null, new Type[] { typeof(string), typeof(object[]) }, null);
        private static readonly MethodInfo UpdateFromModelMethod = typeof(CASBasics).GetMethod("UpdateFromModel", InstanceFlags,
            null, Type.EmptyTypes, null);
        private static readonly MethodInfo HidePopupMethod = typeof(CASBasics).GetMethod("HidePopup", InstanceFlags,
            null, Type.EmptyTypes, null);
        // Create-a-Sim's own step of a change of outfit (CASLogic.ExecuteSetOutfitIndex): the
        // outfit on screen written to the Sim, with what spreads to its other outfits (the
        // hairstyle given back to a PlantSim, before its padlock opens again).
        private static readonly MethodInfo CommitBuilderMethod = typeof(CASLogic).GetMethod("CommitBuilder", InstanceFlags,
            null, new Type[] { typeof(bool), typeof(bool) }, null);
        // EA: the Sim of the world Create-a-Sim was opened on (CASLogic.LoadSim), whose copy
        // is edited. Read here, not through the copy's id: the copy is given an id of its own
        // when it is made (SimDescription(SimDescriptionCore) -> Init -> MakeUniqueId).
        private static readonly FieldInfo ExistingSimField = typeof(CASLogic).GetField("mSimDescEditExisting", InstanceFlags);
        // EA: the name of the PlantSim's plant outfit for an age, a gender and its number.
        private static readonly MethodInfo UniformNameMethod = typeof(OccultPlantSim).GetMethod("CreateUniformName", StaticFlags,
            null, new Type[] { typeof(CASAgeGenderFlags), typeof(CASAgeGenderFlags), typeof(uint) }, null);

        // EA: the hidden traits a Sim keeps when Create-a-Sim changes the others.
        private static readonly FieldInfo KeptTraitsField = typeof(TraitManager).GetField("kOccultTraitsToKeepWhenClearIdentity", StaticFlags);

        private static CASBasics sWired;
        private static Button sScales;

        // The type's name, moved up to make room for the "Scales" button under it while it
        // shows.
        private static Text sScalesCaption;
        private static Rect sScalesCaptionArea;
        private static bool sScalesCaptionMoved;
        // The area given to the name, to know whether it still has it: the panel's layout
        // (or its reduction put back, BetterCASPanelScale.Restore) may give it another.
        private static Rect sScalesCaptionSplit;
        private const float NameShare = 0.5f;      // the name keeps the top half of its place
        private static Button sMermaid;
        private static Button sAlien;
        private static Button sPlantSim;
        private static Button sHuman;
        private static bool sMermaidShown;
        private static bool sAlienShown;
        private static bool sPlantSimShown;
        private static bool sBroken;
        private static bool sAlienBusy;
        private static bool sLookBusy;             // an alien's look being given back
        private static bool sPlantMaking;          // a PlantSim being made
        private static bool sPlantGiving;          // a PlantSim's look being given back
        private static bool sTraitAsked;           // the mermaid's trait asked, not given yet
        private static object sWatchedLogic;       // the Create-a-Sim whose closing is watched
        private const int WorldWaits = 400;        // waits of 30 ticks for the world, at most

        // The world step: the Sims seen here as a mermaid or a PlantSim (the Sim of the world
        // behind a copy), and the alarm that waits for the live mode.
        private static readonly List<SimDescription> sWorldSims = new List<SimDescription>();
        // A Sim of the world edited here and made an alien (or no longer one): the game does not
        // copy the alien DNA back to the Sim of the world (SimDescriptionCore.Set copies the look
        // and the voice, not it). The copies watched, then the DNA each Sim of the world is
        // given once back in the world (only when Create-a-Sim was accepted).
        private sealed class AlienCopy
        {
            internal SimDescription Copy;
            internal SimDescription World;
        }
        private sealed class AlienDna
        {
            internal SimDescription Sim;
            internal float Percent;
        }
        private static readonly List<AlienCopy> sAlienCopies = new List<AlienCopy>();
        private static readonly List<AlienDna> sAlienDna = new List<AlienDna>();
        private static AlarmHandle sWorldAlarm;
        private static bool sHasWorldAlarm;
        private static int sWorldTicks;
        private const int WorldGiveUpTicks = 120;  // Sim minutes outside the live mode and Create-a-Sim

        static BetterCASOccultExtras()
        {
            World.OnWorldQuitEventHandler += OnWorldQuit;
        }

        // The look of a Sim before it was made an alien, by Sim (this game session), under
        // the id BetterCASIdentitySession gives (never 0: a Sim of the world edited in
        // Create-a-Sim is a copy with no id of its own, and every such Sim would share one
        // look).
        private sealed class Look
        {
            internal ResourceKey Skin;
            internal float SkinAmount;
            internal Dictionary<string, float> Blends = new Dictionary<string, float>();
            internal float Pitch;
            internal VoiceVariationType Voice;
            // The Create-a-Sim it was kept in (weak: a closed one is not held in memory).
            internal WeakReference Session;
        }
        private static readonly Dictionary<ulong, Look> sLooks = new Dictionary<ulong, Look>();

        // The look of a Sim before it was made a PlantSim, by Sim (this game session), under
        // the same id as the alien's look (never 0), and the settings the PlantSim changes.
        private sealed class PlantLook
        {
            internal ResourceKey Skin;
            internal float SkinIndex;
            internal bool HasHair;
            internal CASPart Hair;                 // the hairstyle worn, with its design
            internal string HairPreset;
            internal ResourceKey HairKey;          // its part without hat (the game's data keeps it)
            // The beard and birthmark worn, with their designs (the leafy ones replace them).
            internal List<KeyValuePair<CASPart, string>> Own = new List<KeyValuePair<CASPart, string>>();
            internal Color[] HairColors;           // the hair's four colours
            internal CASAgeGenderFlags Age;        // the parts are only given back for this age and gender
            internal CASAgeGenderFlags Gender;
            internal bool BeardUsesHair;
            internal bool EyebrowsUseHair;
            internal bool BodyHairUsesHair;
            internal bool PropagateHair;           // the Hair panel's padlock
        }
        private static readonly Dictionary<ulong, PlantLook> sPlantLooks = new Dictionary<ulong, PlantLook>();

        // ============================================================ the popup's buttons

        // Once per panel: the buttons shown with their pack, placed, named and wired.
        // First of all they are hidden, with the "Scales" button (the layout shows them):
        // without the pack, or after an error, they stay hidden. An error of an earlier
        // panel does not count for this one.
        internal static void Wire(CASBasics self)
        {
            if (self == null || ReferenceEquals(sWired, self))
            {
                return;
            }
            // A Sim of the world edited here: its type before, compared once Create-a-Sim closes.
            BetterCASOccultWorld.Begin();
            WatchClosing();
            KeepTraitsWithOthers();
            sBroken = false;
            sMermaidShown = false;
            sAlienShown = false;
            sPlantSimShown = false;
            sScalesCaption = null;
            sScalesCaptionMoved = false;
            sWired = null;
            sScales = null;
            sMermaid = null;
            sAlien = null;
            sPlantSim = null;
            sHuman = null;
            try
            {
                Button scales = self.GetChildByID(ScalesButtonID, true) as Button;
                Hide(scales);
                Window popup = PopupField != null ? PopupField.GetValue(self) as Window : null;
                if (popup == null)
                {
                    return;   // tried again at the next call
                }
                WindowBase backdrop = popup.GetChildByID(BackdropID, false);
                if (backdrop != null)
                {
                    // The UI delta adds the borrowed frame after the native choices.
                    // Keep the frame behind them and let the choices receive the clicks.
                    backdrop.MoveToBack();
                    BetterCASBorrow.IgnoreMouse(backdrop);
                }
                sWired = self;
                sScales = scales;
                sMermaid = popup.GetChildByID(MermaidButtonID, true) as Button;
                sAlien = popup.GetChildByID(AlienButtonID, true) as Button;
                sPlantSim = popup.GetChildByID(PlantSimButtonID, true) as Button;
                sHuman = popup.GetChildByID(HumanButtonID, true) as Button;
                Hide(sMermaid);
                Hide(sAlien);
                Hide(sPlantSim);
                if (sScales != null)
                {
                    sScales.Caption = BetterCASText.Get(ScalesKey, "Scales");
                    sScales.TooltipText = BetterCASText.Get(ScalesTipKey,
                        "The colors of the scales, on the legs as the mirror shows them. The tail in the water takes them too.");
                    sScales.Click += OnScalesClick;
                }
                if (sMermaid == null || sAlien == null)
                {
                    return;   // another layout of the panel (an older package): nothing to do
                }
                sMermaidShown = GameUtils.IsInstalled(ProductVersion.EP10) && EASelectMethod != null;
                sAlienShown = GameUtils.IsInstalled(ProductVersion.EP8);
                if (sAlienShown)
                {
                    BetterCASAlienVoice.Watch();   // an alien's voice slider in the aliens' range
                }
                // An older layout has no PlantSim button: the other two work as before.
                sPlantSimShown = sPlantSim != null && GameUtils.IsInstalled(ProductVersion.EP9) && EASelectMethod != null;
                Place(popup);

                if (sMermaidShown)
                {
                    sMermaid.Tag = MermaidType;
                    SetPicture(sMermaid, MermaidIcon, OwnMermaidIcon);
                    sMermaid.TooltipText = MermaidName() + "\n" + BetterCASText.Get(MermaidTipKey,
                        "The tail takes the colors of the scales (Scales button).");
                    sMermaid.Click += OnMermaidClick;
                }
                if (sAlienShown)
                {
                    SetPicture(sAlien, AlienIcon, OwnAlienIcon);
                    sAlien.TooltipText = AlienName() + "\n" + BetterCASText.Get(AlienTipKey,
                        "Alien skin, face and voice, and 100% alien DNA. Everything can be changed afterwards.");
                    sAlien.Click += OnAlienClick;
                }
                if (sPlantSimShown)
                {
                    sPlantSim.Tag = PlantSimType;
                    SetPicture(sPlantSim, PlantSimIcon, OwnPlantSimIcon);
                    sPlantSim.TooltipText = PlantSimName() + "\n" + BetterCASText.Get(PlantSimTipKey,
                        "Green skin, leafy hair and the game's PlantSim needs, at once. Another choice gives the skin and hair back.");
                    sPlantSim.Click += OnPlantSimClick;
                }
                // Another choice takes the alien DNA away, and the PlantSim.
                foreach (uint id in EAButtonIDs)
                {
                    Button button = popup.GetChildByID(id, true) as Button;
                    if (button != null)
                    {
                        button.Click += OnOtherChoiceClick;
                    }
                }
                // Everything is in place: shown with their pack.
                sMermaid.Visible = sMermaidShown;
                sAlien.Visible = sAlienShown;
                if (sPlantSim != null)
                {
                    sPlantSim.Visible = sPlantSimShown;
                }
            }
            catch (Exception bcError)
            {
                sWired = self;   // not tried again for this panel
                Broken("BetterCASOccultExtras.Wire", bcError);
            }
        }

        // An error: the buttons can no longer be trusted to work, they are hidden (the
        // type's name back in its whole place) until the next panel.
        private static void Broken(string where, Exception error)
        {
            sBroken = true;
            BetterCASLog.Error(where, error);
            sMermaidShown = false;
            sAlienShown = false;
            sPlantSimShown = false;
            try
            {
                Hide(sMermaid);
                Hide(sAlien);
                Hide(sPlantSim);
                if (sScales != null && sScales.Visible)
                {
                    ShowScales(false);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.Broken", bcError);
            }
            try
            {
                Hide(sScales);   // even if the name could not be put back
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.Broken (Scales)", bcError);
            }
        }

        private static void Hide(WindowBase window)
        {
            if (window != null && window.Visible)
            {
                window.Visible = false;
            }
        }

        // The eighth place is the second row's last (where EA left room); a ninth and a tenth
        // make a third row, under the first two columns: the popup and its backdrop grow by
        // a row. Places read from EA's buttons (the panel may be scaled).
        private static void Place(Window popup)
        {
            WindowBase werewolf = popup.GetChildByID(WerewolfButtonID, true);
            WindowBase fairy = popup.GetChildByID(FairyButtonID, true);
            WindowBase witch = popup.GetChildByID(WitchButtonID, true);
            WindowBase vampire = popup.GetChildByID(VampireButtonID, true);
            WindowBase human = sHuman;
            if (werewolf == null || fairy == null || witch == null || vampire == null || human == null)
            {
                return;
            }
            Rect witchArea = witch.Area;
            Rect vampireArea = vampire.Area;
            Rect werewolfArea = werewolf.Area;
            float rowStep = vampireArea.TopLeft.y - human.Area.TopLeft.y;
            Rect[] places = new Rect[]
            {
                new Rect(witchArea.TopLeft.x, vampireArea.TopLeft.y, witchArea.BottomRight.x, vampireArea.BottomRight.y),
                new Rect(vampireArea.TopLeft.x, vampireArea.TopLeft.y + rowStep,
                    vampireArea.BottomRight.x, vampireArea.BottomRight.y + rowStep),
                new Rect(werewolfArea.TopLeft.x, vampireArea.TopLeft.y + rowStep,
                    werewolfArea.BottomRight.x, vampireArea.BottomRight.y + rowStep)
            };
            List<Button> shown = new List<Button>();
            if (sMermaidShown)
            {
                shown.Add(sMermaid);
            }
            if (sAlienShown)
            {
                shown.Add(sAlien);
            }
            if (sPlantSimShown)
            {
                shown.Add(sPlantSim);
            }
            for (int i = 0; i < shown.Count && i < places.Length; i++)
            {
                shown[i].Area = places[i];
            }
            if (shown.Count > 1)
            {
                WindowBase backdrop = popup.GetChildByID(BackdropID, true);
                if (backdrop != null)
                {
                    Rect area = backdrop.Area;
                    backdrop.Area = new Rect(area.TopLeft.x, area.TopLeft.y, area.BottomRight.x, area.BottomRight.y + rowStep);
                }
                Rect popupArea = popup.Area;
                popup.Area = new Rect(popupArea.TopLeft.x, popupArea.TopLeft.y, popupArea.BottomRight.x,
                    popupArea.BottomRight.y + rowStep);
            }
        }

        // The mermaid's, the alien's or the PlantSim's picture on a button: the game's own if
        // it has one, else Better CAS's.
        private static void SetPicture(Button button, string gameName, string ownName)
        {
            ImageDrawable image = IconOf(button);
            if (image == null)
            {
                return;
            }
            image.Image = UIManager.LoadUIImage(PictureKey(gameName, ownName));
            button.Invalidate();
        }

        private static void ShowFile(ImageDrawable image, ResourceKey key)
        {
            image.Image = UIManager.LoadUIImage(key);
        }

        private static ResourceKey PictureKey(string gameName, string ownName)
        {
            ResourceKey game = ResourceKey.CreatePNGKey(gameName, 0);
            try
            {
                if (World.ResourceExists(game))
                {
                    return game;
                }
            }
            catch (Exception)
            {
            }
            return ResourceKey.CreatePNGKey(ownName, 0);
        }

        private static ImageDrawable IconOf(Button button)
        {
            MultiDrawable drawables = button != null ? button.Drawable as MultiDrawable : null;
            return drawables != null ? drawables[1u] as ImageDrawable : null;
        }

        // Each frame the popup is up (its tick): the buttons' state. The mermaid is for teens
        // and older, the PlantSim for toddlers and older and not for a Sim that already holds
        // another supernatural; the button of the Sim's choice is the lit one (EA lights Human
        // for an alien).
        internal static void Refresh()
        {
            if (sBroken || sWired == null || sMermaid == null || sAlien == null)
            {
                return;
            }
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                Sims3.UI.Hud.OccultTypes occult = model.CurrentOccultType;
                bool alien = IsAlien(model);
                if (sMermaidShown)
                {
                    bool teen = (model.Age & (CASAgeGenderFlags.Teen | CASAgeGenderFlags.YoungAdult
                        | CASAgeGenderFlags.Adult | CASAgeGenderFlags.Elder)) != CASAgeGenderFlags.None;
                    if (sMermaid.Enabled != teen)
                    {
                        sMermaid.Enabled = teen;
                    }
                    SetLit(sMermaid, occult == MermaidType);
                }
                if (sPlantSimShown && sPlantSim != null)
                {
                    SimDescription desc = model.CurrentSimDescription as SimDescription;
                    bool can = desc != null && OldEnoughForPlant(model) && !HasOtherOccult(model, desc);
                    if (sPlantSim.Enabled != can)
                    {
                        sPlantSim.Enabled = can;
                    }
                    SetLit(sPlantSim, occult == PlantSimType);
                }
                if (sAlienShown)
                {
                    SetLit(sAlien, alien && occult == Sims3.UI.Hud.OccultTypes.None);
                    if (alien && occult == Sims3.UI.Hud.OccultTypes.None && sHuman != null)
                    {
                        SetLit(sHuman, false);
                    }
                }
            }
            catch (Exception bcError)
            {
                Broken("BetterCASOccultExtras.Refresh", bcError);
            }
        }

        // The "Scales" button: for a mermaid, teen or older (the mermaids made here).
        // When it comes or goes, the name and the button are placed in the panel's
        // full-size pixels, as the rest of its layout (BetterCASBasicsPatch.BCApplySliderHeight):
        // a panel reduced for a small screen is put back first and reduced again after, so
        // that its reduction always holds the places given here (placed while reduced,
        // the next layout put back older places: the button ended up away from the name).
        internal static void UpdateScalesButton()
        {
            if (sBroken)
            {
                return;
            }
            try
            {
                // A PlantSim on screen: made one in the world too once Create-a-Sim closes,
                // if it is not one there (a Sim of the world edited here, or a change that
                // failed here).
                ICASModel model = Responder.Instance.CASModel;
                if (sPlantSimShown && model != null && model.CurrentOccultType == PlantSimType)
                {
                    WatchWorld(model);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.UpdateScalesButton (PlantSim)", bcError);
            }
            if (sScales == null)
            {
                return;
            }
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                bool show = sMermaidShown && model != null
                    && model.CurrentOccultType == Sims3.UI.Hud.OccultTypes.Mermaid
                    && (model.Age & (CASAgeGenderFlags.Teen | CASAgeGenderFlags.YoungAdult | CASAgeGenderFlags.Adult
                    | CASAgeGenderFlags.Elder)) != CASAgeGenderFlags.None;
                if (sScales.Visible != show)
                {
                    ShowScales(show);
                }
                if (model != null && model.CurrentOccultType == Sims3.UI.Hud.OccultTypes.Mermaid)
                {
                    EnsureMermaid(model);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.UpdateScalesButton", bcError);
            }
        }

        private static void ShowScales(bool show)
        {
            BetterCASPanelScale.Restore(sWired);
            try
            {
                PlaceScalesButton(show);
                sScales.Visible = show;
            }
            finally
            {
                BetterCASBasicsPatch.BCScaleAgain(sWired);
            }
        }

        // The panel was laid out again (at full size, before it is reduced for a small
        // screen): the button placed again beside the name, which may have moved
        // (BetterCASBasicsPatch.BCApplySliderHeight).
        internal static void PlaceScalesAgain(CASBasics panel)
        {
            if (sBroken || sScales == null || panel == null || !ReferenceEquals(panel, sWired) || !sScales.Visible)
            {
                return;
            }
            try
            {
                PlaceScalesButton(true);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.PlaceScalesAgain", bcError);
            }
        }

        // Shown: the name in the top half of its place, the button in the bottom half (the
        // button laid out in the layout's own units ended up lower, over the next section,
        // seen in game: the panel is scaled). Hidden: the name back where it was.
        private static void PlaceScalesButton(bool show)
        {
            Text name = sWired != null && TypeNameField != null ? TypeNameField.GetValue(sWired) as Text : null;
            if (name == null || sScales == null)
            {
                return;
            }
            // By handle: the game may hand another wrapper of the same window.
            if (!(name == sScalesCaption))
            {
                sScalesCaption = name;
                sScalesCaptionMoved = false;
            }
            // The name no longer has the area given to it (the panel's layout gave it its
            // own again): that one is its place now.
            if (sScalesCaptionMoved && !SameArea(name.Area, sScalesCaptionSplit))
            {
                sScalesCaptionMoved = false;
            }
            if (show)
            {
                if (!sScalesCaptionMoved)
                {
                    sScalesCaptionArea = name.Area;
                    sScalesCaptionMoved = true;
                }
                Rect area = sScalesCaptionArea;
                float top = area.TopLeft.y;
                float split = top + (area.BottomRight.y - top) * NameShare;
                name.Area = new Rect(area.TopLeft.x, top, area.BottomRight.x, split);
                sScalesCaptionSplit = name.Area;
                // In the name's own parent: the button is laid out beside it.
                Vector2 a = sScales.Parent != null && name.Parent != null
                    ? sScales.Parent.ScreenToWindow(name.Parent.WindowToScreen(new Vector2(area.TopLeft.x - 2f, split)))
                    : new Vector2(area.TopLeft.x - 2f, split);
                Vector2 b = sScales.Parent != null && name.Parent != null
                    ? sScales.Parent.ScreenToWindow(name.Parent.WindowToScreen(new Vector2(area.BottomRight.x + 4f, area.BottomRight.y + 2f)))
                    : new Vector2(area.BottomRight.x + 4f, area.BottomRight.y + 2f);
                sScales.Area = new Rect(a.x, a.y, b.x, b.y);
            }
            else if (sScalesCaptionMoved)
            {
                name.Area = sScalesCaptionArea;
                sScalesCaptionMoved = false;
            }
        }

        // Within half a pixel (an area read back may not be exactly the one written).
        private static bool SameArea(Rect a, Rect b)
        {
            return Math.Abs(a.TopLeft.x - b.TopLeft.x) < 0.5f && Math.Abs(a.TopLeft.y - b.TopLeft.y) < 0.5f
                && Math.Abs(a.BottomRight.x - b.BottomRight.x) < 0.5f && Math.Abs(a.BottomRight.y - b.BottomRight.y) < 0.5f;
        }

        private static void OnScalesClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                BetterCASMermaidScales.Toggle(sWired);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.OnScalesClick", bcError);
            }
            args.Handled = true;
        }

        // Create-a-Sim's logic while it is open, else none: never CASLogic.GetSingleton,
        // which makes one when there is none (a task that runs once Create-a-Sim has
        // closed would leave one in the live game).
        private static CASLogic Logic()
        {
            return CASLogic.Instance;
        }

        private static void SetLit(Button button, bool lit)
        {
            if (button.Selected != lit)
            {
                button.Selected = lit;
            }
        }

        // ============================================================ choices

        // The mermaid: EA's handler of the popup's buttons, with the mermaid type as Tag.
        private static void OnMermaidClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                LeaveAlien(sender);
                LeavePlantSim(sender);
                BetterCASCall.Invoke(EASelectMethod, sWired, new object[] { sender, args });
                // Once the game is done with the type: the mermaid's hidden trait.
                Simulator.AddObject(new OneShotFunctionWithParams(GiveMermaidTrait, null));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.OnMermaidClick", bcError);
            }
        }

        // One of EA's choices: the alien DNA goes, the look from before comes back; a PlantSim
        // gets its skin and hair from before back.
        private static void OnOtherChoiceClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                LeaveMermaid();
                LeaveAlien(sender);
                LeavePlantSim(sender);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.OnOtherChoiceClick", bcError);
            }
        }

        // A mermaid shown in Create-a-Sim: the game's hidden trait if she lacks it (made a
        // mermaid before Better CAS gave it, or some other way), and once Create-a-Sim closes,
        // the mermaid made in the world (MakeMermaidsInWorld).
        private static void EnsureMermaid(ICASModel model)
        {
            SimDescription desc = model.CurrentSimDescription as SimDescription;
            if (desc == null)
            {
                return;
            }
            if (!sTraitAsked && desc.TraitManager != null && !desc.TraitManager.HasElement(TraitNames.MermaidHiddenTrait))
            {
                sTraitAsked = true;
                Simulator.AddObject(new OneShotFunctionWithParams(GiveMermaidTrait, null));
            }
            WatchWorld(model);
        }

        // ============================================================ back in the world

        // A mermaid or a PlantSim on screen: Create-a-Sim's closing is watched, and the Sim it
        // belongs to is looked at in the world afterwards (for a Sim of the world edited here,
        // that Sim and not Create-a-Sim's copy).
        private static void WatchWorld(ICASModel model)
        {
            WatchClosing();
            SimDescription sim = WorldSimOf(model);
            if (sim != null && !sWorldSims.Contains(sim))
            {
                sWorldSims.Add(sim);
            }
        }

        // Once per Create-a-Sim.
        private static void WatchClosing()
        {
            CASLogic logic = Logic();
            if (logic != null && !ReferenceEquals(logic, sWatchedLogic))
            {
                logic.ClosingDown += OnCASClosingDown;
                logic.OccultTypeSelected += OnTypeSet;
                sWatchedLogic = logic;
            }
        }

        // The Sim of the world the Sim on screen is a copy of, else the Sim on screen itself.
        internal static SimDescription WorldSimOf(ICASModel model)
        {
            SimDescription shown = model != null ? model.CurrentSimDescription as SimDescription : null;
            CASLogic logic = model as CASLogic;
            SimDescription existing = logic != null && ExistingSimField != null
                ? ExistingSimField.GetValue(logic) as SimDescription : null;
            return existing != null ? existing : shown;
        }

        // The alien DNA of a copy changed (made an alien, or another choice): the copy is
        // watched, its DNA given to the Sim of the world once back there. A Sim being made
        // keeps its own (it is the one that goes into the world).
        private static void WatchAlien(ICASModel model, SimDescription shown)
        {
            SimDescription world = WorldSimOf(model);
            if (shown == null || world == null || ReferenceEquals(world, shown))
            {
                return;
            }
            WatchClosing();
            foreach (AlienCopy one in sAlienCopies)
            {
                if (ReferenceEquals(one.Copy, shown))
                {
                    return;
                }
            }
            AlienCopy copy = new AlienCopy();
            copy.Copy = shown;
            copy.World = world;
            sAlienCopies.Add(copy);
        }

        private static void OnCASClosingDown()
        {
            try
            {
                CASLogic logic = sWatchedLogic as CASLogic;
                if (logic != null)
                {
                    logic.ClosingDown -= OnCASClosingDown;
                    logic.OccultTypeSelected -= OnTypeSet;
                }
            }
            catch (Exception)
            {
            }
            sWatchedLogic = null;
            KeepScales();
            KeepAlienDna();
            BetterCASOccultWorld.Keep();
            if (sWorldSims.Count > 0 || sAlienDna.Count > 0 || BetterCASOccultWorld.Waiting)
            {
                BetterCASLog.Info("BetterCASOccultExtras: world step", "Create-a-Sim closed: " + sWorldSims.Count
                    + " Sim(s) to look at back in the world, " + sAlienDna.Count + " alien DNA to give");
                StartWorldWatch();
            }
        }

        // The colours chosen with the "Scales" button: for the world, or put back.
        private static void KeepScales()
        {
            try
            {
                CASChangeReporter reporter = CASChangeReporter.Instance;
                BetterCASMermaidOutfits.Closing(reporter != null && reporter.CasCancelled);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.KeepScales", bcError);
            }
        }

        // For the Sim identity panel: the alien DNA chosen in Create-a-Sim, while it waits for
        // the game's clock (else the Sim's own).
        internal static float AlienDnaOf(SimDescription sim)
        {
            foreach (AlienDna one in sAlienDna)
            {
                if (ReferenceEquals(one.Sim, sim))
                {
                    return one.Percent;
                }
            }
            return sim.AlienDNAPercentage;
        }

        // Create-a-Sim closing: the copies' alien DNA, when it was accepted (the game's own
        // flag for a Create-a-Sim left with its X, read the same way by its stylist after
        // Create-a-Sim) and it differs from the Sim of the world's. The copy is still
        // Create-a-Sim's Sim now (its outfits are let go just after).
        private static void KeepAlienDna()
        {
            try
            {
                CASChangeReporter reporter = CASChangeReporter.Instance;
                if (reporter != null && reporter.CasCancelled)
                {
                    return;
                }
                foreach (AlienCopy one in sAlienCopies)
                {
                    float percent = one.Copy.AlienDNAPercentage;
                    if (percent != one.World.AlienDNAPercentage)
                    {
                        AlienDna dna = new AlienDna();
                        dna.Sim = one.World;
                        dna.Percent = percent;
                        sAlienDna.Add(dna);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.KeepAlienDna", bcError);
            }
            finally
            {
                sAlienCopies.Clear();
            }
        }

        // A game alarm, every Sim minute, until the live mode is back (it only rings while
        // the game's clock runs: not in Create-a-Sim, Edit Town or Build mode). NEVER a repeat
        // length in TimeUnit.Seconds (see BetterCASEditSimAge.Begin: the game froze). One
        // alarm at a time: Sims seen in a later Create-a-Sim join the ones waiting. If the
        // alarm cannot be made, the task of before waits for the live mode instead.
        private static void StartWorldWatch()
        {
            if (sHasWorldAlarm)
            {
                return;
            }
            try
            {
                sWorldTicks = 0;
                sWorldAlarm = AlarmManager.Global.AddAlarmRepeating(1f, TimeUnit.Minutes, new AlarmTimerCallback(OnWorldTick),
                    1f, TimeUnit.Minutes, "BetterCAS occult in world", AlarmType.NeverPersisted, null);
                sHasWorldAlarm = true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.StartWorldWatch", bcError);
                try
                {
                    Simulator.AddObject(new OneShotFunctionWithParams(WaitForWorld, TakeWorld()));
                }
                catch (Exception bcError2)
                {
                    BetterCASLog.Error("BetterCASOccultExtras.StartWorldWatch (task)", bcError2);
                }
            }
        }

        // The CAS option about the mermaids' scales was changed: they are looked at once back in
        // the live mode (the alarm waits there while Create-a-Sim is open).
        internal static void LookAgain()
        {
            StartWorldWatch();
        }

        // A Sim is in the world (the world just loaded, or a family just moved in): a mermaid or
        // a PlantSim made in Create-a-Sim and played later than that Create-a-Sim's own world
        // step (kept in the library, another session). Only a mermaid still without her tail or
        // her scales, or a type not given yet, starts the step: a look at a few values for any
        // other Sim.
        internal static void SimInWorld(Sim sim)
        {
            SimDescription desc = sim != null ? sim.SimDescription : null;
            if (desc == null || !desc.IsHuman || desc.OccultManager == null || desc.TraitManager == null || sHasWorldAlarm)
            {
                return;
            }
            bool mermaid = desc.OccultManager.HasOccultType(MermaidType);
            if ((GameUtils.IsInstalled(ProductVersion.EP10)
                && (mermaid ? desc.TeenOrAbove && BetterCASMermaidOutfits.HasWork(desc)
                    : desc.TraitManager.HasElement(TraitNames.MermaidHiddenTrait)))
                || (GameUtils.IsInstalled(ProductVersion.EP9) && desc.ToddlerOrAbove
                && desc.OccultManager.CurrentOccultTypes == Sims3.UI.Hud.OccultTypes.None
                && desc.TraitManager.HasElement(TraitNames.PlantSim)))
            {
                StartWorldWatch();
            }
        }

        // The live mode is back: the Sims are looked at by a task (the game's mermaid makes
        // her outfits over several frames: never inside an alarm, which would hold all of
        // the game's alarms meanwhile).
        private static void OnWorldTick()
        {
            try
            {
                if (GameStates.IsCasState)
                {
                    return;   // a Create-a-Sim again: its closing comes first
                }
                if (!GameStates.IsLiveState)
                {
                    sWorldTicks++;
                    if (sWorldTicks > WorldGiveUpTicks)
                    {
                        StopWorldWatch();
                        TakeWorld();
                        BetterCASOccultWorld.Clear();
                        BetterCASMermaidOutfits.Clear();
                    }
                    return;
                }
                StopWorldWatch();
                BetterCASLog.Info("BetterCASOccultExtras: world step running", "back in live mode: the Sims are looked at");
                Simulator.AddObject(new OneShotFunctionWithParams(MakeOccultsInWorld, TakeWorld()));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.OnWorldTick", bcError);
            }
        }

        // What waits for the world, handed to the task (and forgotten here).
        private static object[] TakeWorld()
        {
            List<SimDescription> sims = new List<SimDescription>(sWorldSims);
            List<AlienDna> dna = new List<AlienDna>(sAlienDna);
            sWorldSims.Clear();
            sAlienDna.Clear();
            return new object[] { sims, dna };
        }

        private static void StopWorldWatch()
        {
            try
            {
                if (sHasWorldAlarm)
                {
                    sHasWorldAlarm = false;
                    AlarmManager.Global.RemoveAlarm(sWorldAlarm);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.StopWorldWatch", bcError);
            }
        }

        // The world is quitting: its alarms go with it (one of this world taken off in the
        // next one could be one of the game's there), and its Sims too.
        private static void OnWorldQuit(object sender, EventArgs args)
        {
            sHasWorldAlarm = false;
            sWorldSims.Clear();
            sAlienCopies.Clear();
            sAlienDna.Clear();
            sWatchedLogic = null;
            BetterCASOccultWorld.Clear();
            BetterCASMermaidOutfits.Clear();
        }

        // The way of before, when no alarm could be made: a task that waits for the live mode.
        private static void WaitForWorld(object param)
        {
            try
            {
                for (int i = 0; i < WorldWaits && !GameStates.IsLiveState; i++)
                {
                    Simulator.Sleep(30);
                }
                if (GameStates.IsLiveState)
                {
                    MakeOccultsInWorld(param);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.WaitForWorld", bcError);
            }
        }

        // Back in the world: the alien DNA of the Sims of the world edited here first (a
        // PlantSim cannot be added to an alien). Then each Sim that should be a mermaid or a
        // PlantSim and is not is made one (OccultManager.AddOccultType, as NRaas
        // MasterController does). Should be: every Sim of the world with the game's hidden
        // trait of it, and a Sim seen here as one whose type's data (CASMermaidData /
        // CASPlantSimData) reached it (only those: a data left on a Sim of a save by something
        // else is not trusted).
        private static void MakeOccultsInWorld(object param)
        {
            try
            {
                Simulator.Sleep(30);   // the game's own restoring first
                object[] waiting = param as object[];
                List<SimDescription> watched = waiting != null && waiting.Length > 0 ? waiting[0] as List<SimDescription> : null;
                List<AlienDna> dna = waiting != null && waiting.Length > 1 ? waiting[1] as List<AlienDna> : null;
                if (dna != null)
                {
                    foreach (AlienDna one in dna)
                    {
                        GiveAlienDna(one);
                    }
                }
                // Then the types changed (the old one away: a mermaid or a PlantSim below
                // needs a Sim with no other).
                BetterCASOccultWorld.ApplyAll();
                Dictionary<SimDescription, bool> seen = new Dictionary<SimDescription, bool>();
                if (watched != null)
                {
                    foreach (SimDescription desc in watched)
                    {
                        if (desc != null && !seen.ContainsKey(desc))
                        {
                            seen[desc] = true;
                            MakeInWorld(desc, true);
                        }
                    }
                }
                List<Sim> sims = new List<Sim>(LotManager.Actors);
                foreach (Sim sim in sims)
                {
                    SimDescription desc = sim != null ? sim.SimDescription : null;
                    if (desc != null && !seen.ContainsKey(desc))
                    {
                        seen[desc] = true;
                        MakeInWorld(desc, false);
                    }
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.MakeOccultsInWorld", bcError);
            }
        }

        private static void MakeInWorld(SimDescription desc, bool watched)
        {
            try
            {
                if (desc.TraitManager == null || desc.OccultManager == null)
                {
                    return;
                }
                // A mermaid without her tail and the scales of her legs: the game's restore
                // (OccultManager.RestoreOccultsOneShot, when a Sim with the hidden trait and no
                // supernatural is loaded) adds her without her outfits (AddOccultType(..., false,
                // ..., true)): she swam with her legs, which were bare on land. Or one who has
                // them, in other colours than those just chosen in Create-a-Sim.
                if (desc.CreatedSim != null && GameUtils.IsInstalled(ProductVersion.EP10) && desc.TeenOrAbove
                    && desc.OccultManager.HasOccultType(MermaidType) && BetterCASMermaidOutfits.Make(desc, NameOf(desc)))
                {
                    return;
                }
                // The mermaid: a Sim in the world (her outfits are given their scales and she
                // is switched into them). Only a teen or older from her data alone (the game
                // has no tail for children; her children may carry her data).
                if (desc.CreatedSim != null && GameUtils.IsInstalled(ProductVersion.EP10)
                    && !desc.OccultManager.HasOccultType(MermaidType)
                    && (desc.TraitManager.HasElement(TraitNames.MermaidHiddenTrait)
                    || (watched && desc.TeenOrAbove && desc.SupernaturalData is CASMermaidData)))
                {
                    desc.OccultManager.AddOccultType(MermaidType, true, false, false);
                    bool mermaid = desc.OccultManager.HasOccultType(MermaidType);
                    Said("mermaid", desc, mermaid);
                    if (mermaid)
                    {
                        BetterCASMermaidOutfits.Done(desc);   // made just now, in the colours chosen
                        if (!BetterCASMermaidOutfits.LegScales && BetterCASMermaidOutfits.HasWork(desc))
                        {
                            BetterCASMermaidOutfits.Make(desc, NameOf(desc));   // no scales on land
                        }
                        // The tail is a special outfit the game makes from her swimwear
                        // (OccultMermaid.CreateTailOutfit): whether it was made.
                        if (!desc.HasSpecialOutfit(TailOutfitName))
                        {
                            BetterCASLog.Note("BetterCASOccultExtras: mermaid tail, " + NameOf(desc),
                                "no tail outfit (the game could not make it)");
                        }
                    }
                    return;
                }
                // The PlantSim: only a Sim with no supernatural at all (the game's own rule).
                // A Sim of a household not in the world yet has no Sim: the PlantSim is added
                // all the same (the game makes it without one) and is set up with the Sim.
                bool plantTrait = desc.TraitManager.HasElement(TraitNames.PlantSim);
                CASPlantSimData data = desc.SupernaturalData as CASPlantSimData;
                if (GameUtils.IsInstalled(ProductVersion.EP9) && desc.ToddlerOrAbove
                    && desc.OccultManager.CurrentOccultTypes == Sims3.UI.Hud.OccultTypes.None
                    && (plantTrait || (watched && data != null))
                    && (desc.CreatedSim != null || desc.Household != null))
                {
                    // Its look made here (the game's transformation gave the trait and kept the
                    // plant outfit's key in the data): the game's restore path, which reads the
                    // look kept in the data and leaves the outfits as they are. Else the game's
                    // whole transformation, here in the world.
                    bool made = plantTrait || (data != null && IsKey(data.PlantSimOutfitKey));
                    if (made)
                    {
                        desc.OccultManager.AddOccultType(PlantSimType, false, false, true);
                    }
                    else
                    {
                        desc.OccultManager.AddOccultType(PlantSimType, true, false, false);
                    }
                    Said("PlantSim", desc, desc.OccultManager.HasOccultType(PlantSimType));
                    return;
                }
                if (watched)
                {
                    // A Sim seen here as a mermaid or a PlantSim, left as it is: why.
                    BetterCASLog.Info("BetterCASOccultExtras: not changed in the world, " + NameOf(desc),
                        "supernaturals " + desc.OccultManager.CurrentOccultTypes
                        + ", mermaid trait " + desc.TraitManager.HasElement(TraitNames.MermaidHiddenTrait)
                        + ", PlantSim trait " + plantTrait
                        + ", type data " + (desc.SupernaturalData != null ? desc.SupernaturalData.GetType().Name : "none")
                        + ", in the world " + (desc.CreatedSim != null) + ", age " + desc.Age);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.MakeInWorld", bcError);
            }
        }

        private static void GiveAlienDna(AlienDna dna)
        {
            try
            {
                if (dna == null || dna.Sim == null || dna.Sim.AlienDNAPercentage == dna.Percent)
                {
                    return;
                }
                dna.Sim.SetAlienDNAPercentage(dna.Percent);
                BetterCASLog.Info("BetterCASOccultExtras: alien DNA in the world, " + NameOf(dna.Sim),
                    "alien DNA " + Math.Round(dna.Percent * 100f) + "% given to the Sim of the world after Create-a-Sim");
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.GiveAlienDna", bcError);
            }
        }

        // One line in the error log for each Sim made a mermaid or a PlantSim in the world
        // (or that the game refused to make one): a bug report says whether this ran.
        private static void Said(string what, SimDescription desc, bool done)
        {
            if (done)
            {
                BetterCASLog.Info("BetterCASOccultExtras: " + what + " in the world, " + NameOf(desc),
                    "made a " + what + " in the world after Create-a-Sim");
            }
            else
            {
                BetterCASLog.Note("BetterCASOccultExtras: " + what + " in the world, " + NameOf(desc),
                    "the game refused to make it a " + what + " in the world");
            }
        }

        private static string NameOf(SimDescription desc)
        {
            try
            {
                return desc.FullName;
            }
            catch (Exception)
            {
                return "?";
            }
        }

        // The mermaid's hidden trait: what makes her a mermaid in the world.
        private static void GiveMermaidTrait(object unused)
        {
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                for (int i = 0; i < 10; i++)
                {
                    Simulator.Sleep(0);
                }
                for (int i = 0; i < WaitSteps; i++)
                {
                    if (model.CurrentOccultType == Sims3.UI.Hud.OccultTypes.Mermaid && !model.IsProcessing())
                    {
                        break;
                    }
                    Simulator.Sleep(0);
                }
                CASLogic logic = Logic();
                SimDescription desc = model.CurrentSimDescription as SimDescription;
                if (logic != null && desc != null && model.CurrentOccultType == Sims3.UI.Hud.OccultTypes.Mermaid
                    && !GiveHiddenTrait(logic, desc, TraitNames.MermaidHiddenTrait))
                {
                    BetterCASLog.Note("BetterCASOccultExtras.GiveMermaidTrait", "the hidden mermaid trait could not be given");
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.GiveMermaidTrait", bcError);
            }
            finally
            {
                sTraitAsked = false;
            }
        }

        // A hidden trait of a supernatural on the Sim being edited: through Create-a-Sim
        // (ExecuteAddTrait, which tells its Sim), and when that refuses it (its checks are the
        // ones of the traits a player picks), the way the game itself gives it to its
        // supernaturals (TraitManager.AddHiddenElement, OccultPlantSim.OnAddition).
        private static bool GiveHiddenTrait(CASLogic logic, SimDescription desc, TraitNames trait)
        {
            if (desc.TraitManager == null)
            {
                return false;
            }
            if (!desc.TraitManager.HasElement(trait))
            {
                try
                {
                    logic.ExecuteAddTrait(trait, true);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASOccultExtras.GiveHiddenTrait (Create-a-Sim)", bcError);
                }
            }
            if (!desc.TraitManager.HasElement(trait))
            {
                desc.TraitManager.AddHiddenElement(trait);
            }
            return desc.TraitManager.HasElement(trait);
        }

        // When a Sim's traits are chosen, drawn at random or undone, the game takes every trait
        // away and only gives the supernaturals' hidden ones back from a list of its own
        // (TraitManager.RemoveAllNonOccultTraitsForCAS), without the mermaid's and the PlantSim's:
        // its Create-a-Sim does not offer them. The new family was then saved with the type but
        // not the trait, and both were human in the world. The two join the game's list. They
        // are only ever on a mermaid or a PlantSim: nothing changes for the other Sims.
        private static void KeepTraitsWithOthers()
        {
            try
            {
                TraitNames[] kept = KeptTraitsField != null ? KeptTraitsField.GetValue(null) as TraitNames[] : null;
                if (kept == null)
                {
                    BetterCASLog.Note("BetterCASOccultExtras.KeepTraitsWithOthers", "the game's list of hidden traits was not found");
                    return;
                }
                List<TraitNames> all = new List<TraitNames>(kept);
                foreach (TraitNames trait in new TraitNames[] { TraitNames.MermaidHiddenTrait, TraitNames.PlantSim })
                {
                    if (!all.Contains(trait))
                    {
                        all.Add(trait);
                    }
                }
                if (all.Count != kept.Length)
                {
                    KeptTraitsField.SetValue(null, all.ToArray());
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.KeepTraitsWithOthers", bcError);
            }
        }

        // The type was set in Create-a-Sim, by a click or by an undo or a redo (the clicks have
        // their own steps, which do more: they are left to them). An undone mermaid or PlantSim
        // loses the hidden trait, or it would be one in the world with a human look; a redone
        // one gets it back.
        private static void OnTypeSet(Sims3.UI.Hud.OccultTypes type)
        {
            try
            {
                CASLogic logic = Logic();
                SimDescription desc = logic != null ? logic.CurrentSimDescription as SimDescription : null;
                if (desc == null || desc.TraitManager == null)
                {
                    return;
                }
                FollowType(logic, desc, type, MermaidType, TraitNames.MermaidHiddenTrait);
                if (!sPlantMaking && !sPlantGiving)
                {
                    FollowType(logic, desc, type, PlantSimType, TraitNames.PlantSim);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.OnTypeSet", bcError);
            }
        }

        private static void FollowType(CASLogic logic, SimDescription desc, Sims3.UI.Hud.OccultTypes now,
            Sims3.UI.Hud.OccultTypes type, TraitNames trait)
        {
            bool has = desc.TraitManager.HasElement(trait);
            if (now == type)
            {
                if (!has)
                {
                    GiveHiddenTrait(logic, desc, trait);
                }
                return;
            }
            // The mermaid or PlantSim of the world behind the copy: BetterCASOccultWorld's.
            SimDescription world = WorldSimOf(logic);
            if (!has || (world != null && !ReferenceEquals(world, desc)
                && ((world.TraitManager != null && world.TraitManager.HasElement(trait))
                || (world.OccultManager != null && world.OccultManager.HasOccultType(type)))))
            {
                return;
            }
            logic.ExecuteRemoveTrait(trait);
        }

        // A mermaid given another type (or made an alien): no mermaid trait any more.
        private static void LeaveMermaid()
        {
            ICASModel model = Responder.Instance.CASModel;
            if (model == null || model.CurrentOccultType != Sims3.UI.Hud.OccultTypes.Mermaid)
            {
                return;
            }
            Simulator.AddObject(new OneShotFunctionWithParams(TakeMermaidTrait, null));
        }

        private static void TakeMermaidTrait(object unused)
        {
            try
            {
                CASLogic logic = Logic();
                if (logic != null)
                {
                    logic.ExecuteRemoveTrait(TraitNames.MermaidHiddenTrait);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.TakeMermaidTrait", bcError);
            }
        }

        // An alien given another type: no alien DNA any more, and once the game is done with
        // the new type, the look from before.
        private static void LeaveAlien(WindowBase chosen)
        {
            ICASModel model = Responder.Instance.CASModel;
            SimDescription desc = model != null ? model.CurrentSimDescription as SimDescription : null;
            if (desc == null || !desc.IsAlien)
            {
                return;
            }
            desc.SetAlienDNAPercentage(0f);
            WatchAlien(model, desc);
            object target = chosen != null ? chosen.Tag : null;
            Simulator.AddObject(new OneShotFunctionWithParams(RestoreLook,
                new object[] { sWired, desc, BetterCASIdentitySession.IdFor(model), target }));
            sLookBusy = true;   // a PlantSim made meanwhile waits for it (it keeps the look of after)
        }

        private static void RestoreLook(object param)
        {
            bool blocked = false;
            try
            {
                object[] args = (object[])param;
                CASBasics self = args[0] as CASBasics;
                SimDescription desc = args[1] as SimDescription;
                ulong id = (ulong)args[2];
                object target = args[3];
                ICASModel model = Responder.Instance.CASModel;
                if (model == null || desc == null)
                {
                    return;
                }
                // The game's own change of type first (it was asked just before).
                for (int i = 0; i < 10; i++)
                {
                    Simulator.Sleep(0);
                }
                for (int i = 0; i < WaitSteps; i++)
                {
                    bool typeDone = !(target is Sims3.UI.Hud.OccultTypes)
                        || model.CurrentOccultType == (Sims3.UI.Hud.OccultTypes)target;
                    if (typeDone && !model.IsProcessing())
                    {
                        break;
                    }
                    Simulator.Sleep(0);
                }
                // Only on the Sim the choice was made for, Create-a-Sim still open.
                if (!SameSim(model, desc))
                {
                    return;
                }
                blocked = true;
                Block();

                Look look = null;
                bool kept = id != 0UL && sLooks.TryGetValue(id, out look);
                SkinTonePreset skin = new SkinTonePreset();
                if (kept)
                {
                    skin.skinToneResourceKey = look.Skin;
                    skin.amount = look.SkinAmount;
                }
                else
                {
                    List<ResourceKey> ramps = model.GetSkinToneRamps();
                    if (ramps == null || ramps.Count == 0)
                    {
                        return;
                    }
                    skin.skinToneResourceKey = ramps[0];
                    skin.amount = 0.5f;
                }
                model.RequestSetSkinTonePreset(skin);
                if (!StepDone(model, desc))
                {
                    return;
                }

                Dictionary<FacialBlend, float> blends = new Dictionary<FacialBlend, float>();
                foreach (string name in AlienBlends)
                {
                    float amount = 0f;
                    if (kept)
                    {
                        look.Blends.TryGetValue(name, out amount);
                    }
                    blends[Blend(name)] = amount;
                }
                model.RequestSetBlendAmounts(blends, true);
                if (!StepDone(model, desc))
                {
                    return;
                }

                if (kept)
                {
                    model.VoicePitchModifier = look.Pitch;
                    model.RequestSetVoiceVariation(look.Voice);
                    if (!StepDone(model, desc))
                    {
                        return;
                    }
                    sLooks.Remove(id);
                }
                if (self != null && UpdateFromModelMethod != null)
                {
                    BetterCASCall.Invoke(UpdateFromModelMethod, self, null);
                }
                ShowChoice(self);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.RestoreLook", bcError);
            }
            finally
            {
                sLookBusy = false;
                if (blocked)
                {
                    Unblock();
                }
            }
        }

        // Whether the Sim is still the one on screen, in the same Create-a-Sim.
        private static bool SameSim(ICASModel model, SimDescription desc)
        {
            return Responder.Instance != null && ReferenceEquals(Responder.Instance.CASModel, model)
                && ReferenceEquals(model.CurrentSimDescription, desc);
        }

        // After a request: once the game is done with it, whether the next one may follow
        // (the same Sim still on screen), with clicks held off again (the game's own type
        // change lets them through once it is done, CASPuck.HideInputBlockerWhenReady).
        private static bool StepDone(ICASModel model, SimDescription desc)
        {
            WaitIdle(model);
            if (!SameSim(model, desc))
            {
                return false;
            }
            Block();
            return true;
        }

        // Clicks held off (another Sim chosen between two steps would get the next one):
        // the game's input blocker, as its own changes of a Sim show it.
        private static void Block()
        {
            try
            {
                CASPuck.ShowInputBlocker();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.Block", bcError);
            }
        }

        // Clicks let through again once the game is idle (it also gives the cursor back).
        // Create-a-Sim closed meanwhile: only the cursor (the game's way waits for a
        // Create-a-Sim that is no longer there).
        private static void Unblock()
        {
            try
            {
                if (Responder.Instance == null || Responder.Instance.CASModel == null)
                {
                    UIManager.SetOverrideCursor(0U);
                    return;
                }
                CASPuck.HideInputBlockerWhenReady();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.Unblock", bcError);
            }
        }

        private static FacialBlend Blend(string name)
        {
            return new FacialBlend(new ResourceKey(ResourceUtils.HashString64(name), FacialBlendType, 0));
        }

        // The look of a human Sim about to be made an alien (kept once: a second click on
        // the alien keeps the first look). A look kept in an earlier Create-a-Sim, for a Sim
        // that is human again (that Create-a-Sim was left without keeping the alien), is
        // out of date: the look of now takes its place. No id, no look kept (see sLooks).
        private static void KeepLook(ICASModel model, SimDescription desc)
        {
            ulong id = BetterCASIdentitySession.IdFor(model);
            if (desc.IsAlien || id == 0UL)
            {
                return;
            }
            Look kept;
            if (sLooks.TryGetValue(id, out kept) && kept.Session != null
                && ReferenceEquals(kept.Session.Target, CASLogic.Instance))
            {
                return;
            }
            Look look = new Look();
            look.Skin = model.GetSkinToneKey();
            look.SkinAmount = model.GetSkinTone();
            foreach (string name in AlienBlends)
            {
                look.Blends[name] = model.GetBlendAmount(Blend(name));
            }
            look.Pitch = model.VoicePitchModifier;
            look.Voice = model.VoiceVariation;
            look.Session = new WeakReference(CASLogic.Instance);
            sLooks[id] = look;
        }

        // The alien: human first (EA's path, as the Human button), then the alien's look,
        // once the game is done with the change.
        private static void OnAlienClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (sAlienBusy)
            {
                return;
            }
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                SimDescription desc = model != null ? model.CurrentSimDescription as SimDescription : null;
                if (desc == null)
                {
                    return;
                }
                LeaveMermaid();
                if (model.CurrentOccultType != Sims3.UI.Hud.OccultTypes.None && sHuman != null && EASelectMethod != null)
                {
                    LeavePlantSim(sHuman);
                    BetterCASCall.Invoke(EASelectMethod, sWired, new object[] { sHuman, args });
                }
                else if (HidePopupMethod != null)
                {
                    BetterCASCall.Invoke(HidePopupMethod, sWired, null);
                }
                sAlienBusy = true;
                Simulator.AddObject(new OneShotFunctionWithParams(MakeAlien, new object[] { sWired, desc }));
            }
            catch (Exception bcError)
            {
                sAlienBusy = false;
                BetterCASLog.Error("BetterCASOccultExtras.OnAlienClick", bcError);
            }
        }

        // In the game's own steps (as EA's choice of a type): waits for the Sim to be human,
        // then asks Create-a-Sim for the alien's skin, face and voice, each step only on the
        // Sim the alien was chosen for, clicks held off meanwhile.
        private static void MakeAlien(object param)
        {
            bool blocked = false;
            try
            {
                object[] args = (object[])param;
                CASBasics self = args[0] as CASBasics;
                SimDescription desc = args[1] as SimDescription;
                ICASModel model = Responder.Instance.CASModel;
                if (model == null || desc == null)
                {
                    return;
                }
                // A PlantSim's skin and hair first (the look kept is the one from after).
                for (int i = 0; i < WaitSteps; i++)
                {
                    if (model.CurrentOccultType == Sims3.UI.Hud.OccultTypes.None && !model.IsProcessing() && !sPlantGiving)
                    {
                        break;
                    }
                    Simulator.Sleep(0);
                }
                if (!SameSim(model, desc) || model.CurrentOccultType != Sims3.UI.Hud.OccultTypes.None || sPlantGiving)
                {
                    return;
                }
                blocked = true;
                Block();
                KeepLook(model, desc);

                SkinTonePreset skin = new SkinTonePreset();
                skin.skinToneResourceKey = new ResourceKey(AlienSkinInstance, SkinToneType, 0);
                skin.amount = AlienSkinAmount;
                model.RequestSetSkinTonePreset(skin);
                if (!StepDone(model, desc))
                {
                    return;
                }

                int index = desc.IsFemale ? 0 : 1;
                Dictionary<FacialBlend, float> blends = new Dictionary<FacialBlend, float>();
                foreach (string name in AlienBlends)
                {
                    FieldInfo field = typeof(Genetics).GetField("kAlien" + name, StaticFlags);
                    float[] amounts = field != null ? field.GetValue(null) as float[] : null;
                    if (amounts == null || amounts.Length <= index || amounts[index] == 0f)
                    {
                        continue;
                    }
                    blends[Blend(name)] = amounts[index];
                }
                if (blends.Count > 0)
                {
                    model.RequestSetBlendAmounts(blends, true);
                    if (!StepDone(model, desc))
                    {
                        return;
                    }
                }

                // As Genetics.MakeAlien draws them: the game's random numbers (two
                // System.Random made in the same moment gave the same draw, so the voice
                // followed the pitch), and RandomUtil.GetInt(2) is 0 to 2, the three voices.
                model.VoicePitchModifier = RandomUtil.GetFloat(AlienPitchLow, AlienPitchHigh);
                model.RequestSetVoiceVariation((VoiceVariationType)RandomUtil.GetInt(2));
                if (!StepDone(model, desc))
                {
                    return;
                }

                desc.SetAlienDNAPercentage(1f);
                WatchAlien(model, desc);

                if (self != null && UpdateFromModelMethod != null)
                {
                    BetterCASCall.Invoke(UpdateFromModelMethod, self, null);
                }
                ShowChoice(self);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.MakeAlien", bcError);
            }
            finally
            {
                sAlienBusy = false;
                if (blocked)
                {
                    Unblock();
                }
            }
        }

        private static void WaitIdle(ICASModel model)
        {
            for (int i = 0; i < WaitSteps && model.IsProcessing(); i++)
            {
                Simulator.Sleep(0);
            }
        }

        private static bool IsAlien(ICASModel model)
        {
            SimDescription desc = model != null ? model.CurrentSimDescription as SimDescription : null;
            return desc != null && desc.IsAlien;
        }

        // ============================================================ the PlantSim

        // EA (OccultPlantSim.OnAddition): the PlantSim's skin, the body types it takes from its
        // plant outfit onto every outfit (leafy hair, beard and birthmark), and the green it
        // gives the hair, beard, eyebrows and body hair (no red nor blue, green from 80 to 200).
        private const ulong PlantSkinInstance = 0x262FAAF4DD56EFEDUL;
        // EA: how many plant outfits there are for each age and gender (numbered from 1).
        private static readonly FieldInfo NumUniformsField = typeof(OccultPlantSim).GetField("kNumUniforms", StaticFlags);
        private static readonly BodyTypes[] PlantBodyTypes = new BodyTypes[] { BodyTypes.Hair, BodyTypes.Beard, BodyTypes.BirthMark };
        private const int PlantGreenLow = 80;
        private const int PlantGreenHigh = 200;

        // The PlantSim: EA's handler of the popup's buttons, with the PlantSim type as Tag
        // (Create-a-Sim records the type), then the PlantSim's look once the game is done with
        // the type.
        private static void OnPlantSimClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            if (sPlantMaking)
            {
                return;
            }
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                SimDescription desc = model != null ? model.CurrentSimDescription as SimDescription : null;
                if (desc == null)
                {
                    return;
                }
                LeaveMermaid();
                LeaveAlien(sender);
                BetterCASCall.Invoke(EASelectMethod, sWired, new object[] { sender, args });
                sPlantMaking = true;
                Simulator.AddObject(new OneShotFunctionWithParams(MakePlantSim, new object[] { sWired, desc }));
            }
            catch (Exception bcError)
            {
                sPlantMaking = false;
                BetterCASLog.Error("BetterCASOccultExtras.OnPlantSimClick", bcError);
            }
        }

        // Toddlers and older: the game gives a baby no plant look.
        private static bool OldEnoughForPlant(ICASModel model)
        {
            return (model.Age & (CASAgeGenderFlags.Toddler | CASAgeGenderFlags.Child | CASAgeGenderFlags.Teen
                | CASAgeGenderFlags.YoungAdult | CASAgeGenderFlags.Adult | CASAgeGenderFlags.Elder)) != CASAgeGenderFlags.None;
        }

        // Whether the Sim, or the Sim of the world behind Create-a-Sim's copy, holds a
        // supernatural other than the PlantSim (the game adds a PlantSim to no other).
        private static bool HasOtherOccult(ICASModel model, SimDescription desc)
        {
            if (OtherThanPlant(desc))
            {
                return true;
            }
            SimDescription world = WorldSimOf(model);
            return world != null && !ReferenceEquals(world, desc) && OtherThanPlant(world);
        }

        private static bool OtherThanPlant(SimDescription desc)
        {
            return desc != null && desc.OccultManager != null
                && (desc.OccultManager.CurrentOccultTypes & ~PlantSimType) != Sims3.UI.Hud.OccultTypes.None;
        }

        // Whether the game made this Sim a PlantSim already (in the world): itself, or the Sim
        // of the world behind the copy. Its PlantSim is the game's: neither made nor taken
        // away here.
        private static bool IsWorldPlantSim(ICASModel model, SimDescription desc)
        {
            if (desc.OccultManager != null && desc.OccultManager.HasOccultType(PlantSimType))
            {
                return true;
            }
            SimDescription world = WorldSimOf(model);
            return world != null && !ReferenceEquals(world, desc) && world.OccultManager != null
                && world.OccultManager.HasOccultType(PlantSimType);
        }

        // The game's hidden PlantSim trait: given here with the look, it is what makes the
        // Sim a PlantSim in the world.
        private static bool HasPlantTrait(SimDescription desc)
        {
            return desc.TraitManager != null && desc.TraitManager.HasElement(TraitNames.PlantSim);
        }

        // A PlantSim made here: its trait, or its look from before kept this game session.
        private static bool MadeHere(SimDescription desc, ulong id)
        {
            return HasPlantTrait(desc) || (id != 0UL && sPlantLooks.ContainsKey(id));
        }

        // Once the game is done with the type (and with an alien's look given back): the
        // PlantSim's look, on the Sim the PlantSim was chosen for, clicks held off.
        private static void MakePlantSim(object param)
        {
            bool blocked = false;
            try
            {
                object[] args = (object[])param;
                CASBasics self = args[0] as CASBasics;
                SimDescription desc = args[1] as SimDescription;
                ICASModel model = Responder.Instance.CASModel;
                if (model == null || desc == null)
                {
                    return;
                }
                for (int i = 0; i < 10; i++)
                {
                    Simulator.Sleep(0);
                }
                for (int i = 0; i < WaitSteps; i++)
                {
                    if (model.CurrentOccultType == PlantSimType && !model.IsProcessing() && !sLookBusy && !sPlantGiving)
                    {
                        break;
                    }
                    Simulator.Sleep(0);
                }
                CASLogic logic = model as CASLogic;
                if (logic == null || !SameSim(model, desc) || model.CurrentOccultType != PlantSimType || sLookBusy || sPlantGiving)
                {
                    return;
                }
                if (IsWorldPlantSim(model, desc) || HasPlantTrait(desc) || HasOtherOccult(model, desc)
                    || !OldEnoughForPlant(model))
                {
                    ShowChoice(self);
                    return;
                }
                blocked = true;
                Block();
                Transform(logic, model, desc);
                WaitIdle(model);
                if (self != null && UpdateFromModelMethod != null && SameSim(model, desc))
                {
                    BetterCASCall.Invoke(UpdateFromModelMethod, self, null);
                }
                ShowChoice(self);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.MakePlantSim", bcError);
            }
            finally
            {
                sPlantMaking = false;
                if (blocked)
                {
                    Unblock();
                }
            }
        }

        // The PlantSim's look, with Create-a-Sim's own requests only (as a player would make
        // it: each one can be undone): the green skin, the leafy hair, beard and birthmark of
        // the game's outfit, one green on the hair (beard, eyebrows and body hair following
        // it), the hairstyle on every outfit (the padlock closed, as the game does). The look
        // from before is kept first, and the hidden trait given.
        // The game's own transformation (OccultManager.AddOccultType) is NOT run here: it
        // rewrites the Sim's stored outfits with builders of the world, and Create-a-Sim's Sim
        // was seen to go invisible (only its hair showed), even once given its skin back, and
        // the game to crash at the next PlantSim (test 27). The PlantSim itself is added in
        // the world (MakeOccultsInWorld, or the game's own restore for a Sim being made).
        private static void Transform(CASLogic logic, ICASModel model, SimDescription desc)
        {
            PlantLook look = KeepPlantLook(model, desc);
            ulong id = BetterCASIdentitySession.IdFor(model);
            if (id != 0UL)
            {
                sPlantLooks[id] = look;
            }
            KeepInData(desc, look);
            if (!GiveHiddenTrait(logic, desc, TraitNames.PlantSim))
            {
                BetterCASLog.Note("BetterCASOccultExtras.Transform", "the hidden PlantSim trait could not be given");
            }
            WatchWorld(model);

            SkinTonePreset skin = new SkinTonePreset();
            skin.skinToneResourceKey = new ResourceKey(PlantSkinInstance, SkinToneType, 0);
            float baseIndex = Math.Max(0f, Math.Min(1f, OccultPlantSim.kBaseGreenSkinIndex));
            skin.amount = baseIndex + RandomUtil.GetFloat(1f - baseIndex);
            model.RequestSetSkinTonePreset(skin);
            if (!StepDone(model, desc))
            {
                return;
            }

            model.PropagateHairStyles = true;
            foreach (KeyValuePair<CASPart, string> part in PlantParts(model))
            {
                AddPart(model, part.Key, part.Value);
                if (!StepDone(model, desc))
                {
                    return;
                }
            }

            Color green = new Color(0, RandomUtil.GetInt(PlantGreenLow, PlantGreenHigh), 0);
            model.RequestBeardUsesHairColor(true);
            model.RequestEyebrowsUseHairColor(true);
            model.RequestBodyHairUseHairColor(true);
            if (!StepDone(model, desc))
            {
                return;
            }
            model.RequestSetAllHairColor(BodyTypes.Hair, new List<Color>(new Color[] { green, green, green, green }), true, green, true);
            StepDone(model, desc);
        }

        // The leafy parts of one of the game's plant outfits for the Sim's age and gender (the
        // game takes them from it onto every outfit), those that fit it (the beard is a
        // man's), with their design in that outfit.
        private static List<KeyValuePair<CASPart, string>> PlantParts(ICASModel model)
        {
            List<KeyValuePair<CASPart, string>> parts = new List<KeyValuePair<CASPart, string>>();
            try
            {
                int count = 1;
                object value = NumUniformsField != null ? NumUniformsField.GetValue(null) : null;
                if (value is int && (int)value > 1)
                {
                    count = (int)value;
                }
                uint index = (uint)(RandomUtil.GetInt(count - 1) + 1);
                string name = UniformNameMethod != null ? BetterCASCall.Invoke(UniformNameMethod, null,
                    new object[] { model.Age, model.Gender, index }) as string : null;
                SimOutfit outfit = string.IsNullOrEmpty(name) ? null
                    : new SimOutfit(ResourceKey.CreateOutfitKeyFromProductVersion(name, ProductVersion.EP9));
                if (outfit == null || !outfit.IsValid)
                {
                    BetterCASLog.Note("BetterCASOccultExtras.PlantParts", "the game's plant outfit was not found ("
                        + (name ?? "no name") + "): no leafy hair, beard or birthmark");
                    return parts;
                }
                foreach (CASPart part in outfit.Parts)
                {
                    if (Array.IndexOf(PlantBodyTypes, part.BodyType) < 0 || !Fits(part, model.Age, model.Gender))
                    {
                        continue;
                    }
                    string preset = null;
                    try
                    {
                        preset = outfit.GetPartPreset(part.Key);
                    }
                    catch (Exception)
                    {
                    }
                    parts.Add(new KeyValuePair<CASPart, string>(part, preset));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.PlantParts", bcError);
            }
            return parts;
        }

        // Whether a part is made for this age and gender (a part that says nothing of them
        // is taken as fitting).
        private static bool Fits(CASPart part, CASAgeGenderFlags age, CASAgeGenderFlags gender)
        {
            CASAgeGenderFlags partAge = part.Age;
            CASAgeGenderFlags partGender = part.Gender;
            return (partAge == CASAgeGenderFlags.None || (partAge & age) != CASAgeGenderFlags.None)
                && (partGender == CASAgeGenderFlags.None || (partGender & gender) != CASAgeGenderFlags.None);
        }

        private static void AddPart(ICASModel model, CASPart part, string preset)
        {
            if (string.IsNullOrEmpty(preset))
            {
                model.RequestAddCASPart(part, false);
            }
            else
            {
                model.RequestAddCASPart(part, preset);
            }
        }

        // The look of now, before the PlantSim's: skin, hairstyle, beard and birthmark worn
        // (with their designs), hair colours, and the settings the PlantSim changes.
        private static PlantLook KeepPlantLook(ICASModel model, SimDescription desc)
        {
            PlantLook look = new PlantLook();
            look.Skin = model.GetSkinToneKey();
            look.SkinIndex = model.GetSkinTone();
            look.HairKey = ResourceKey.kInvalidResourceKey;
            List<CASPart> hair = model.GetWornParts(BodyTypes.Hair);
            if (hair != null && hair.Count > 0)
            {
                look.Hair = hair[0];
                look.HasHair = true;
                look.HairPreset = DesignOf(model, hair[0]);
                look.HairKey = OutfitUtils.GetNakedKey(hair[0]);
            }
            foreach (BodyTypes type in new BodyTypes[] { BodyTypes.Beard, BodyTypes.BirthMark })
            {
                List<CASPart> worn = model.GetWornParts(type);
                if (worn == null)
                {
                    continue;
                }
                foreach (CASPart part in worn)
                {
                    look.Own.Add(new KeyValuePair<CASPart, string>(part, DesignOf(model, part)));
                }
            }
            look.HairColors = new Color[4];
            for (int i = 0; i < 4; i++)
            {
                look.HairColors[i] = model.GetHairColor(BodyTypes.Hair, i);
            }
            look.Age = model.Age;
            look.Gender = model.Gender;
            look.BeardUsesHair = model.BeardUsesHairColor;
            look.EyebrowsUseHair = model.EyebrowsUseHairColor;
            look.BodyHairUsesHair = model.BodyHairUseHairColor;
            look.PropagateHair = model.PropagateHairStyles;
            return look;
        }

        private static string DesignOf(ICASModel model, CASPart part)
        {
            try
            {
                return model.GetDesignPreset(part);
            }
            catch (Exception)
            {
                return null;
            }
        }

        // The look from before in the PlantSim's data too: the game reads it when the
        // PlantSim is added in the world (its restore path) and when it is cured there, and
        // Better CAS when no look of this game session is kept. The game's plant outfit is
        // not made here: no key (the game makes it again when it needs it, ReApplyOutfit).
        private static void KeepInData(SimDescription desc, PlantLook look)
        {
            CASPlantSimData data = desc.SupernaturalData as CASPlantSimData;
            if (data == null)
            {
                return;
            }
            data.OriginalSkinToneKey = look.Skin;
            data.OriginalSkinToneIndex = look.SkinIndex;
            if (IsKey(look.HairKey))
            {
                data.OriginalHairStyleKey = look.HairKey;
            }
            data.PlantSimOutfitKey = ResourceKey.kInvalidResourceKey;
            if (look.HairColors != null && data.OriginalHairColor != null)
            {
                for (int i = 0; i < look.HairColors.Length && i < data.OriginalHairColor.Length; i++)
                {
                    data.OriginalHairColor[i] = look.HairColors[i];
                }
            }
        }

        // A PlantSim made here given another type: once the game is done with the new type,
        // the look from before. A PlantSim of the world edited here keeps the game's way.
        private static void LeavePlantSim(WindowBase chosen)
        {
            ICASModel model = Responder.Instance.CASModel;
            SimDescription desc = model != null ? model.CurrentSimDescription as SimDescription : null;
            if (desc == null)
            {
                return;
            }
            object target = chosen != null ? chosen.Tag : null;
            if (target is Sims3.UI.Hud.OccultTypes && (Sims3.UI.Hud.OccultTypes)target == PlantSimType)
            {
                return;
            }
            ulong id = BetterCASIdentitySession.IdFor(model);
            if ((!sPlantMaking && !MadeHere(desc, id)) || IsWorldPlantSim(model, desc))
            {
                return;
            }
            // Read now: EA's handler of the new choice replaces the PlantSim's data before
            // the task runs.
            PlantLook fromData = LookFromData(desc);
            Simulator.AddObject(new OneShotFunctionWithParams(GiveBackPlantLook,
                new object[] { sWired, desc, id, target, fromData }));
            sPlantGiving = true;
        }

        // The look kept in the PlantSim's data (KeepInData; the game's own when it made the
        // PlantSim), or none.
        private static PlantLook LookFromData(SimDescription desc)
        {
            CASPlantSimData data = desc.SupernaturalData as CASPlantSimData;
            if (data == null)
            {
                return null;
            }
            PlantLook look = new PlantLook();
            look.Skin = data.OriginalSkinToneKey;
            look.SkinIndex = data.OriginalSkinToneIndex;
            look.HairKey = data.OriginalHairStyleKey;
            if (IsKey(look.HairKey))
            {
                look.Hair = new CASPart(look.HairKey);
                look.HasHair = true;
            }
            look.Age = desc.Age;
            look.Gender = desc.Gender;
            look.BeardUsesHair = true;
            look.EyebrowsUseHair = true;
            look.BodyHairUsesHair = true;
            look.PropagateHair = true;
            if (data.OriginalHairColor != null)
            {
                bool any = false;
                foreach (Color color in data.OriginalHairColor)
                {
                    any |= color.ARGB != 0;
                }
                look.HairColors = any ? (Color[])data.OriginalHairColor.Clone() : null;
            }
            return look;
        }

        private static void GiveBackPlantLook(object param)
        {
            bool blocked = false;
            try
            {
                object[] args = (object[])param;
                CASBasics self = args[0] as CASBasics;
                SimDescription desc = args[1] as SimDescription;
                ulong id = (ulong)args[2];
                object target = args[3];
                PlantLook fromData = args[4] as PlantLook;
                ICASModel model = Responder.Instance.CASModel;
                if (model == null || desc == null)
                {
                    return;
                }
                // The game's own change of type first (it was asked just before), and a
                // PlantSim still being made.
                for (int i = 0; i < 10; i++)
                {
                    Simulator.Sleep(0);
                }
                for (int i = 0; i < WaitSteps; i++)
                {
                    bool typeDone = !(target is Sims3.UI.Hud.OccultTypes)
                        || model.CurrentOccultType == (Sims3.UI.Hud.OccultTypes)target;
                    if (typeDone && !model.IsProcessing() && !sPlantMaking)
                    {
                        break;
                    }
                    Simulator.Sleep(0);
                }
                CASLogic logic = model as CASLogic;
                string skipped = logic == null ? "no Create-a-Sim"
                    : !SameSim(model, desc) ? "another Sim on screen"
                    : sPlantMaking ? "a PlantSim still being made"
                    : model.CurrentOccultType == PlantSimType ? "a PlantSim again"
                    : !MadeHere(desc, id) ? "no PlantSim made here"
                    : null;
                if (skipped != null)
                {
                    // Another Sim chosen, or the PlantSim chosen again meanwhile: the player's
                    // own steps. Only a PlantSim not found is worth a line.
                    if (logic != null && SameSim(model, desc) && !sPlantMaking && model.CurrentOccultType != PlantSimType)
                    {
                        BetterCASLog.Note("BetterCASOccultExtras.GiveBackPlantLook", "look not given back: " + skipped);
                    }
                    return;
                }
                blocked = true;
                Block();
                PlantLook look;
                if (id == 0UL || !sPlantLooks.TryGetValue(id, out look))
                {
                    look = fromData;
                }
                look = Completed(look, model, desc);
                if (look == null)
                {
                    return;
                }
                GiveBack(logic, model, desc, look);
                if (id != 0UL)
                {
                    sPlantLooks.Remove(id);
                }
                WaitIdle(model);
                if (self != null && UpdateFromModelMethod != null && SameSim(model, desc))
                {
                    BetterCASCall.Invoke(UpdateFromModelMethod, self, null);
                }
                ShowChoice(self);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOccultExtras.GiveBackPlantLook", bcError);
            }
            finally
            {
                sPlantGiving = false;
                if (blocked)
                {
                    Unblock();
                }
            }
        }

        // No skin kept (a PlantSim the game made without one): the game's first skin tone,
        // as for an alien made before.
        private static PlantLook Completed(PlantLook look, ICASModel model, SimDescription desc)
        {
            if (look == null)
            {
                look = new PlantLook();
                look.HairKey = ResourceKey.kInvalidResourceKey;
                look.Age = desc.Age;
                look.Gender = desc.Gender;
                look.BeardUsesHair = true;
                look.EyebrowsUseHair = true;
                look.BodyHairUsesHair = true;
                look.PropagateHair = true;
            }
            if (!IsKey(look.Skin))
            {
                List<ResourceKey> ramps = model.GetSkinToneRamps();
                if (ramps == null || ramps.Count == 0)
                {
                    return null;
                }
                look.Skin = ramps[0];
                look.SkinIndex = 0.5f;
            }
            return look;
        }

        // The look from before, with Create-a-Sim's own requests: the trait taken away, the
        // skin, the hairstyle (only for the age and gender it was worn with; with the
        // padlock closed, it goes on every outfit as the leafy one did), the leafy beard and
        // birthmark taken off and the Sim's own put back, the hair colours and the settings.
        private static void GiveBack(CASLogic logic, ICASModel model, SimDescription desc, PlantLook look)
        {
            logic.ExecuteRemoveTrait(TraitNames.PlantSim);
            if (HasPlantTrait(desc))
            {
                desc.TraitManager.RemoveElement(TraitNames.PlantSim);
            }

            SkinTonePreset skin = new SkinTonePreset();
            skin.skinToneResourceKey = look.Skin;
            skin.amount = look.SkinIndex;
            model.RequestSetSkinTonePreset(skin);
            if (!StepDone(model, desc))
            {
                return;
            }

            bool sameSim = look.Age == model.Age && look.Gender == model.Gender;
            List<ResourceKey> own = new List<ResourceKey>();
            foreach (KeyValuePair<CASPart, string> part in look.Own)
            {
                own.Add(part.Key.Key);
            }
            // The leafy beard and birthmark off: every beard and birthmark worn now but the
            // Sim's own from before (the game's way back takes them all off). The leafy hair is
            // replaced below, or kept when no hairstyle from before fits: never a bald Sim.
            List<CASPart> off = new List<CASPart>();
            foreach (BodyTypes type in new BodyTypes[] { BodyTypes.Beard, BodyTypes.BirthMark })
            {
                List<CASPart> worn = model.GetWornParts(type);
                if (worn == null)
                {
                    continue;
                }
                foreach (CASPart part in worn)
                {
                    if (!own.Contains(part.Key))
                    {
                        off.Add(part);
                    }
                }
            }
            if (off.Count > 0)
            {
                model.RequestRemoveCASParts(off.ToArray());
                if (!StepDone(model, desc))
                {
                    return;
                }
            }

            model.PropagateHairStyles = true;
            if (sameSim && look.HasHair)
            {
                AddPart(model, look.Hair, look.HairPreset);
                if (!StepDone(model, desc))
                {
                    return;
                }
            }
            if (sameSim)
            {
                foreach (KeyValuePair<CASPart, string> part in look.Own)
                {
                    AddPart(model, part.Key, part.Value);
                    if (!StepDone(model, desc))
                    {
                        return;
                    }
                }
            }

            if (look.HairColors != null && look.HairColors.Length >= 4)
            {
                model.RequestSetAllHairColor(BodyTypes.Hair, new List<Color>(look.HairColors), false, look.HairColors[0], true);
                if (!StepDone(model, desc))
                {
                    return;
                }
            }
            model.RequestBeardUsesHairColor(look.BeardUsesHair);
            model.RequestEyebrowsUseHairColor(look.EyebrowsUseHair);
            model.RequestBodyHairUseHairColor(look.BodyHairUsesHair);
            if (!StepDone(model, desc))
            {
                return;
            }

            // The padlock as it was: an open one first lets the hairstyle from before reach
            // every outfit (Create-a-Sim's own step of a change of outfit, which spreads it).
            if (!look.PropagateHair)
            {
                if (CommitBuilderMethod != null)
                {
                    BetterCASCall.Invoke(CommitBuilderMethod, logic, new object[] { true, false });
                }
                model.PropagateHairStyles = false;
            }
        }

        private static bool IsKey(ResourceKey key)
        {
            return key.InstanceId != 0UL && key != ResourceKey.kInvalidResourceKey;
        }

        // ============================================================ the type's name and picture

        private static string MermaidName()
        {
            string name = OccultManager.GetSingularOccultName(OccultTypesAll.Mermaid);
            return string.IsNullOrEmpty(name) ? "Mermaid" : name;
        }

        // The game's own name of the PlantSim (as the mermaid's).
        private static string PlantSimName()
        {
            string name = OccultManager.GetSingularOccultName(OccultTypesAll.PlantSim);
            return string.IsNullOrEmpty(name) ? "PlantSim" : name;
        }

        private static string AlienName()
        {
            return BetterCASText.Get(AlienKey, "Alien");
        }

        // The name under the "Supernatural type" button (EA: its EP07 text of the type, none
        // for a mermaid or a PlantSim; an alien is shown as human).
        internal static string Caption(ICASModel model)
        {
            Sims3.UI.Hud.OccultTypes occult = model.CurrentOccultType;
            if (occult == MermaidType)
            {
                return MermaidName();
            }
            if (occult == PlantSimType)
            {
                return PlantSimName();
            }
            if (occult == Sims3.UI.Hud.OccultTypes.None && IsAlien(model))
            {
                return AlienName();
            }
            string type = occult == Sims3.UI.Hud.OccultTypes.None ? OccultTypesAll.Human.ToString() : occult.ToString();
            return LocalizeEP07Method != null
                ? BetterCASCall.Invoke(LocalizeEP07Method, null, new object[] { type, new object[0] }) as string
                : type;
        }

        // The picture of the "Supernatural type" button (EA: "Select_" and the type).
        internal static void ShowPicture(Button button, ICASModel model)
        {
            ImageDrawable image = IconOf(button);
            if (image == null)
            {
                return;
            }
            Sims3.UI.Hud.OccultTypes occult = model.CurrentOccultType;
            if (occult == MermaidType)
            {
                SetPicture(button, MermaidIcon, OwnMermaidIcon);
                return;
            }
            if (occult == PlantSimType)
            {
                SetPicture(button, PlantSimIcon, OwnPlantSimIcon);
                return;
            }
            if (occult == Sims3.UI.Hud.OccultTypes.None && IsAlien(model))
            {
                SetPicture(button, AlienIcon, OwnAlienIcon);
                return;
            }
            ShowFile(image, ResourceKey.CreatePNGKey(occult == Sims3.UI.Hud.OccultTypes.None
                ? "Select_Human" : "Select_" + occult.ToString(), 0));
            button.Invalidate();
        }

        // The button and its name again (after the alien was made: EA does not know it).
        private static void ShowChoice(CASBasics self)
        {
            if (self == null)
            {
                return;
            }
            ICASModel model = Responder.Instance.CASModel;
            Text name = TypeNameField != null ? TypeNameField.GetValue(self) as Text : null;
            if (name != null)
            {
                name.Caption = Caption(model);
            }
            Button button = TypeButtonField != null ? TypeButtonField.GetValue(self) as Button : null;
            if (button != null)
            {
                ShowPicture(button, model);
            }
        }
    }
}
