// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.DreamsAndPromises;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.SimIFace.Enums;
using Sims3.UI;
using Sims3.UI.CAS;
using Sims3.UI.Hud;

namespace BetterCAS
{
    /*
     * "BetterCAS > Sim identity": a read-only summary of a Sim, in Live mode.
     *
     * The window is EA's lessons window (the game's "TutorialetteDialog" layout, as the
     * BetterCAS guide), so every interface mod that restyles the game's dialogs restyles
     * it too. Every piece in it comes from the game's own layouts:
     *   - left: three EA lesson rows (General / Identity / Personality), and under them
     *     the Sim's portrait in EA's picture frame;
     *   - right: EA's text box with the selected part; the traits are EA's own trait rows
     *     of the Simology panel ("HUDSimologyPanelEntry": icon and name) with EA's own
     *     trait tooltip (CASTraitsTooltip);
     *   - bottom right: two buttons taken from EA's OK / Cancel dialog (BetterCASBorrow):
     *     "Edit in CAS" (closes the window, then does what "BetterCAS > Edit Sim" does)
     *     and "Close". EA's X closes too.
     * The texts use the font of EA's lesson text (BetterCASGuideText layout) and the colour
     * of EA's body text of this very window: the theme's colour.
     *
     * Data: read when the window opens, from the Sim itself (BetterCASSimProfileData),
     * nothing is written. The names come from the game's own texts wherever the game has
     * them (life stage, supernatural types, traits, zodiac sign, lifetime wish, favorites);
     * pronouns, attraction and pregnancy use the texts of BetterCAS's "Name, age and
     * gender" screen. A value the game does not have is shown as "None" / "Not available",
     * never guessed.
     *
     * Costs: nothing runs before the window opens. While it is open, the window's places are
     * checked on its frames only until they stay put (EA's layout moves some windows once,
     * after opening: see the guide), then that stops. When it closes, its events are
     * removed and the copies of the game's layouts it used are shut down. The game is paused
     * while it is open (EA's modal dialog) and runs again as before when it closes.
     */
    public sealed class BetterCASSimProfile : ImmediateInteraction<Sim, Sim>
    {
        public static readonly InteractionDefinition Singleton = new Definition();

        protected override bool Run()
        {
            Sim target = Target;
            if (!BetterCASSimProfileDialog.Show(target))
            {
                return true;
            }
            // "Edit in CAS": the same as "BetterCAS > Edit Sim", once the window is closed.
            if (target != null && target.SimDescription != null && BetterCASEditSim.Offered(target))
            {
                return BetterCASEditSim.Open(target);
            }
            return true;
        }

        [DoesntRequireTuning]
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, BetterCASSimProfile>, IOverridesAgeTests
        {
            // As "Edit Sim": none of EA's special age tests (a baby clicking itself sees the menu).
            public SpecialCaseAgeTests GetSpecialCaseAgeTests()
            {
                return SpecialCaseAgeTests.None;
            }

            public override string[] GetPath(bool isFemale)
            {
                return new string[] { "BetterCAS" };
            }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair interaction)
            {
                return BetterCASText.Get("BetterCAS/Profile:Name", "Sim Identity");
            }

            protected override bool Test(Sim actor, Sim target, bool autonomous, ref GreyedOutTooltipCallback callback)
            {
                // Run for every menu: kept to a few checks.
                return !autonomous && target != null && target.SimDescription != null && target.IsHuman;
            }
        }
    }

    // ==================================================================== data

    // What the window shows, read once when it opens. Read only: nothing of the Sim, of
    // the game or of BetterCAS's saved choices is changed here.
    internal sealed class BetterCASSimProfileData
    {
        internal const int SectionGeneral = 0;
        internal const int SectionIdentity = 1;
        internal const int SectionPersonality = 2;
        internal const int SectionCount = 3;

        internal string FullName = string.Empty;
        internal readonly string[] Texts = new string[SectionCount];
        internal readonly List<ITraitEntryInfo> Traits = new List<ITraitEntryInfo>();
        internal bool Female;
        internal bool HasPortrait;
        internal ThumbnailKey Portrait;

        private const string Prefix = "BetterCAS/Profile:";

        // EA's own texts.
        private const string EANone = "Ui/Caption/HUD/KnownInfoDialog:None";          // "None" (sign, wish, name)
        private const string EAFavoriteNone = "Ui/Caption/CAS/Favorites:None";        // "None" (favorites)
        private const string EAZodiacPrefix = "Ui/Caption/HUD/KnownInfoDialog:";      // + Aries, Taurus...
        private const string EAFirstName = "Ui/Dialog/NewSimNameDialog:FirstName";
        private const string EALastName = "Ui/Dialog/NewSimNameDialog:LastName";
        private const string EAFavoriteColor = "Ui/Caption/CAS/Favorites:Color";
        private const string EAFavoriteFood = "Ui/Caption/CAS/Favorites:Food";
        private const string EAFavoriteMusic = "Ui/Caption/CAS/Favorites:Music";
        private const string EATypePrefix = "UI/Controllers/CasBasicsEP07:";           // + Human, Vampire...
        internal const string EATraits = "Ui/Caption/CAS/Character:Traits";

        // BetterCAS's texts of "Name, age and gender".
        private const string PronounsKey = "BetterCAS/Tooltip/Basics:Pronouns";
        private const string AttractionKey = "BetterCAS/Caption/Basics:Attraction";
        private const string AlienKey = "BetterCAS/Occult:Alien";

        internal static BetterCASSimProfileData Read(SimDescription sim)
        {
            BetterCASSimProfileData data = new BetterCASSimProfileData();
            data.Female = sim.IsFemale;
            data.FullName = Safe(sim.FullName);
            try
            {
                data.Portrait = sim.GetThumbnailKey(ThumbnailSize.Large, 0);
                data.HasPortrait = true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.Portrait", bcError);
                data.HasPortrait = false;
            }
            data.Texts[SectionGeneral] = General(sim);
            data.Texts[SectionIdentity] = Identity(sim);
            data.Texts[SectionPersonality] = Personality(sim, data);
            return data;
        }

        // ------------------------------------------------------------ texts

        internal static string Text(string key, string fallback)
        {
            return BetterCASText.Get(key, fallback);
        }

        // Some of the game's labels end with a space (the French favorites end with a
        // non-breaking one): trimmed, so the line's own " : " is not doubled.
        private static string Line(string label, string value)
        {
            return BetterCASText.Format(Prefix + "Line", "[0]: [1]",
                (label ?? string.Empty).Trim(), (value ?? string.Empty).Trim());
        }

        private static void Add(List<string> lines, string label, string value)
        {
            lines.Add(Line(label, value));
        }

        private static string Join(List<string> lines)
        {
            return string.Join("\n", lines.ToArray());
        }

        internal static string Unknown
        {
            get { return Text(Prefix + "Unknown", "Not available"); }
        }

        private static string None
        {
            get { return Text(EANone, "None"); }
        }

        private static string Safe(string text)
        {
            return text ?? string.Empty;
        }

        // A text of the game is usable when it is there: for a text it does not have, the
        // game gives back nothing, or the key itself ("Group/Name:Entry", without spaces).
        private static bool Usable(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            bool key = text.IndexOf('/') >= 0 && text.IndexOf(':') > 0 && text.IndexOf(' ') < 0;
            return !key;
        }

        private static bool AtLeast(SimDescription sim, CASAgeGenderFlags age)
        {
            return (uint)(sim.Age & CASAgeGenderFlags.AgeMask) >= (uint)age;
        }

        // ------------------------------------------------------------ General

        private static string General(SimDescription sim)
        {
            List<string> lines = new List<string>();
            try
            {
                Add(lines, Text(EAFirstName, "First Name"), !string.IsNullOrEmpty(sim.FirstName) ? sim.FirstName : None);
                Add(lines, Text(EALastName, "Last Name"), !string.IsNullOrEmpty(sim.LastName) ? sim.LastName : None);
                Add(lines, Text(Prefix + "LifeStage", "Life stage"), LifeStage(sim));
                Add(lines, Text(Prefix + "SimType", "Sim type"), SimType(sim));
                float dna = AlienDna(sim);
                if (dna > 0f)
                {
                    int percent = (int)Math.Round(dna * 100f);
                    if (percent < 1)
                    {
                        percent = 1;   // some alien DNA: never shown as 0 %
                    }
                    Add(lines, Text(Prefix + "AlienDna", "Alien DNA"),
                        BetterCASText.Format(Prefix + "Percent", "[0]%", percent));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.General", bcError);
                lines.Add(Unknown);
            }
            return Join(lines);
        }

        // EA's text of the age, as the Simology panel writes it (SimologyPanel.AgeToText, not
        // public: the same texts, feminine form for a woman).
        private static string LifeStage(SimDescription sim)
        {
            try
            {
                string key;
                switch (sim.Age & CASAgeGenderFlags.AgeMask)
                {
                    case CASAgeGenderFlags.Baby:
                        key = "Baby";
                        break;
                    case CASAgeGenderFlags.Toddler:
                        key = "Toddler";
                        break;
                    case CASAgeGenderFlags.Child:
                        key = "Child";
                        break;
                    case CASAgeGenderFlags.Teen:
                        key = "Teen";
                        break;
                    case CASAgeGenderFlags.YoungAdult:
                        key = "YoungAdult";
                        break;
                    case CASAgeGenderFlags.Adult:
                        key = "Adult";
                        break;
                    case CASAgeGenderFlags.Elder:
                        key = "Elder";
                        break;
                    default:
                        return Unknown;
                }
                string text = Localization.LocalizeString(sim.IsFemale, "UI/Feedback/CAS:" + key, new object[0]);
                return Usable(text) ? text : Unknown;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.LifeStage", bcError);
                return Unknown;
            }
        }

        // The Sim's real state, never its look: every supernatural type the game gives it
        // (a hybrid has several), a ghost (also a dead Sim shown as a ghost), a Plumbot, an
        // alien (the game's own test: enough alien DNA). Nothing of that: human.
        private static string SimType(SimDescription sim)
        {
            List<string> names = new List<string>();
            try
            {
                OccultManager occult = sim.OccultManager;
                Sims3.UI.Hud.OccultTypes current = occult != null ? occult.CurrentOccultTypes : Sims3.UI.Hud.OccultTypes.None;
                bool ghost = sim.IsGhost;
                // The type just chosen in Create-a-Sim shows at once, even while paused.
                Sims3.UI.Hud.OccultTypes chosen;
                bool chosenGhost;
                if (BetterCASOccultWorld.Coming(sim, out chosen, out chosenGhost))
                {
                    current = chosen;
                    ghost = chosenGhost;
                }
                else if (current == Sims3.UI.Hud.OccultTypes.None)
                {
                    current = ComingType(sim, occult);
                }
                foreach (Sims3.UI.Hud.OccultTypes type in Enum.GetValues(typeof(Sims3.UI.Hud.OccultTypes)))
                {
                    if (type != Sims3.UI.Hud.OccultTypes.None && (current & type) == type)
                    {
                        AddOnce(names, OccultName(type.ToString()));
                    }
                }
                if (ghost)
                {
                    AddOnce(names, OccultName(Sims3.UI.Hud.OccultTypes.Ghost.ToString()));
                }
                if (sim.IsEP11Bot)
                {
                    AddOnce(names, OccultName(Sims3.UI.Hud.OccultTypes.Robot.ToString()));
                }
                if (IsAlien(sim))
                {
                    AddOnce(names, Text(AlienKey, "Alien"));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.SimType", bcError);
                return Unknown;
            }
            if (names.Count == 0)
            {
                names.Add(HumanName());
            }
            return string.Join(Text(Prefix + "ListSeparator", ", "), names.ToArray());
        }

        // The game's own test (SimDescription.IsAlien), with the alien DNA just chosen in
        // Create-a-Sim when it waits for the game's clock.
        private static bool IsAlien(SimDescription sim)
        {
            float percent = BetterCASOccultExtras.AlienDnaOf(sim);
            if (percent == sim.AlienDNAPercentage)
            {
                return sim.IsAlien;
            }
            return GameUtils.IsInstalled(ProductVersion.EP8) && percent >= SimDescription.kMinAlienDNAPercentToBeAlien;
        }

        // A type chosen in Create-a-Sim and not given yet: Create-a-Sim only gives the type's
        // hidden trait, and the game makes the Sim a vampire, a genie, a mermaid... from it a
        // moment later, once its clock runs (OccultManager.RestoreOccults: not while paused).
        // The same test as the game's, without the Sims it refuses (OccultBaseClass.CanAdd).
        private static Sims3.UI.Hud.OccultTypes ComingType(SimDescription sim, OccultManager occult)
        {
            Sims3.UI.Hud.OccultTypes coming = Sims3.UI.Hud.OccultTypes.None;
            if (occult == null || sim.TraitManager == null || IsAlien(sim)
                || (sim.AssignedRole != null && sim.AssignedRole.Type == Sims3.Gameplay.Roles.Role.RoleType.Proprietor))
            {
                return coming;
            }
            foreach (Sims3.UI.Hud.OccultTypes type in Enum.GetValues(typeof(Sims3.UI.Hud.OccultTypes)))
            {
                if (type != Sims3.UI.Hud.OccultTypes.None && occult.HasOccultTrait(type))
                {
                    coming |= type;
                }
            }
            return coming;
        }

        private static void AddOnce(List<string> names, string name)
        {
            if (!string.IsNullOrEmpty(name) && !names.Contains(name))
            {
                names.Add(name);
            }
        }

        // EA's name of a supernatural type: the game's own singular name, otherwise the name
        // of its Create-a-Sim button (Supernatural), otherwise the game's type name.
        private static string OccultName(string type)
        {
            try
            {
                OccultTypesAll all = (OccultTypesAll)Enum.Parse(typeof(OccultTypesAll), type);
                string name = OccultManager.GetSingularOccultName(all);
                if (Usable(name))
                {
                    return name;
                }
            }
            catch (Exception)
            {
                // A type this game's list does not have: the next texts are tried.
            }
            string button = Text(EATypePrefix + type, null);
            return Usable(button) ? button : type;
        }

        private static string HumanName()
        {
            string name = Text(EATypePrefix + "Human", null);
            return Usable(name) ? name : Text(Prefix + "Human", "Human");
        }

        private static float AlienDna(SimDescription sim)
        {
            try
            {
                float dna = sim.AlienDNAPercentage;
                return dna > 0f ? Math.Min(dna, 1f) : 0f;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.AlienDna", bcError);
                return 0f;
            }
        }

        // ------------------------------------------------------------ Identity

        private const int StorePronoun = 0;
        private const int StoreAttraction = 1;
        private const int StoreFertility = 2;

        private static string Identity(SimDescription sim)
        {
            List<string> lines = new List<string>();
            try
            {
                Add(lines, Text(PronounsKey, "Pronouns"), PronounName(Pronoun(sim)));
                // As in "Name, age and gender": attraction from Teen on, pregnancy from Young Adult on.
                if (AtLeast(sim, CASAgeGenderFlags.YoungAdult))
                {
                    byte attraction = BetterCASIdentity.PeekShown(sim, ChoiceId(sim, StoreAttraction));
                    Add(lines, Text(AttractionKey, "Attracted to"), AttractionName(attraction));
                    lines.Add(BetterCASFertilityOptions.Summary(ChoiceId(sim, StoreFertility), sim.Gender));
                }
                else if (AtLeast(sim, CASAgeGenderFlags.Teen))
                {
                    byte attraction = BetterCASIdentity.PeekChoice(sim, ChoiceId(sim, StoreAttraction));
                    Add(lines, Text(AttractionKey, "Attracted to"), TeenAttractionName(attraction));
                    lines.Add(Text(Prefix + "PregnancyAdultsOnly", "Pregnancy choices start at Young Adult."));
                }
                else
                {
                    lines.Add(Text(Prefix + "AdultsOnly", "Attraction choices start at Teen, pregnancy choices at Young Adult."));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.Identity", bcError);
                lines.Add(Unknown);
            }
            return Join(lines);
        }

        // The id a choice is saved under. When the game gave the Sim a new id, BetterCAS
        // takes the choice of its old id the first time it looks (BetterCASIdentityIds,
        // which writes it under the new id): the same choice is read here, without writing.
        private static ulong ChoiceId(SimDescription sim, int store)
        {
            ulong id = sim.SimDescriptionId;
            if (id != 0UL && Has(store, id))
            {
                return id;
            }
            ulong old = 0UL;
            try
            {
                old = sim.OldSimDescriptionId;
            }
            catch (Exception)
            {
                old = 0UL;
            }
            if (old != 0UL && old != id && Has(store, old))
            {
                return old;
            }
            return id;
        }

        private static bool Has(int store, ulong id)
        {
            byte value;
            switch (store)
            {
                case StorePronoun:
                    return BetterCASPronouns.Peek(id, out value);
                case StoreAttraction:
                    return BetterCASAttraction.Peek(id, out value);
                default:
                    return BetterCASFertility.PeekCarry(id, out value) || BetterCASFertility.PeekSire(id, out value);
            }
        }

        private static byte Pronoun(SimDescription sim)
        {
            ulong id = ChoiceId(sim, StorePronoun);
            byte value;
            if (id != 0UL && BetterCASPronouns.Peek(id, out value) && value != BetterCASPronouns.Default)
            {
                return value;
            }
            return BetterCASPronouns.GetDefault(sim.Gender);
        }

        private static string PronounName(byte pronoun)
        {
            switch (pronoun)
            {
                case BetterCASPronouns.She:
                    return Text("BetterCAS/Caption/Basics:PronounShe", "She");
                case BetterCASPronouns.They:
                    return Text("BetterCAS/Caption/Basics:PronounThey", "They");
                default:
                    return Text("BetterCAS/Caption/Basics:PronounHe", "He");
            }
        }

        private static string TeenAttractionName(byte attraction)
        {
            switch (attraction)
            {
                case BetterCASAttraction.Men:
                    return Text("BetterCAS/Caption/Basics:AttractionBoys", "Boys");
                case BetterCASAttraction.Women:
                    return Text("BetterCAS/Caption/Basics:AttractionGirls", "Girls");
                case 0:
                    return Text("BetterCAS/Caption/Basics:AttractionSearching", "Still figuring it out");
                default:
                    return AttractionName(attraction);
            }
        }

        private static string AttractionName(byte attraction)
        {
            switch (attraction)
            {
                case BetterCASAttraction.Men:
                    return Text("BetterCAS/Caption/Basics:AttractionMen", "Men");
                case BetterCASAttraction.Women:
                    return Text("BetterCAS/Caption/Basics:AttractionWomen", "Women");
                case BetterCASAttraction.Neither:
                    return FavoriteNone;   // the game's own "None"
                default:
                    return Text("BetterCAS/Caption/Basics:AttractionBoth", "Both");
            }
        }

        // ------------------------------------------------------------ Personality

        private static string Personality(SimDescription sim, BetterCASSimProfileData data)
        {
            List<string> lines = new List<string>();
            try
            {
                ReadTraits(sim, data.Traits);
                Add(lines, Text(Prefix + "Zodiac", "Zodiac sign"), ZodiacName(sim));
                uint wish = sim.LifetimeWish;
                // A lifetime wish is chosen from Teen on: a younger Sim shows it only if it has one.
                if (wish != 0U || AtLeast(sim, CASAgeGenderFlags.Teen))
                {
                    Add(lines, Text(Prefix + "LifetimeWish", "Lifetime wish"), WishName(sim, wish));
                }
                // Babies and toddlers: a favorite they do not have is not listed.
                bool young = !AtLeast(sim, CASAgeGenderFlags.Child);
                string color = FavoriteColor(sim);
                string food = FavoriteFood(sim);
                string music = FavoriteMusic(sim);
                if (color != null || !young)
                {
                    Add(lines, Text(EAFavoriteColor, "Favorite Color"), color ?? FavoriteNone);
                }
                if (food != null || !young)
                {
                    Add(lines, Text(EAFavoriteFood, "Favorite Food"), food ?? FavoriteNone);
                }
                if (music != null || !young)
                {
                    Add(lines, Text(EAFavoriteMusic, "Favorite Music"), music ?? FavoriteNone);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.Personality", bcError);
                lines.Add(Unknown);
            }
            return Join(lines);
        }

        // The traits EA's Simology panel lists: the visible ones, not the lifetime rewards.
        private static void ReadTraits(SimDescription sim, List<ITraitEntryInfo> traits)
        {
            TraitManager manager = sim.TraitManager;
            if (manager == null)
            {
                return;
            }
            foreach (Trait trait in manager.List)
            {
                if (trait != null && trait.IsVisible && !trait.IsReward)
                {
                    traits.Add(trait);
                }
            }
        }

        // EA's name of the sign (the one of the Sim's "known info").
        private static string ZodiacName(SimDescription sim)
        {
            Zodiac sign = sim.Zodiac;
            if ((uint)sign > (uint)Zodiac.Pisces)
            {
                return None;   // Unset
            }
            string name = Text(EAZodiacPrefix + sign.ToString(), null);
            return Usable(name) ? name : Unknown;
        }

        // EA's name of the lifetime wish (DreamNodeInstance.GetMajorWishName, as the game's
        // wish dialogs): works for every Sim, active household or not.
        private static string WishName(SimDescription sim, uint wish)
        {
            if (wish == 0U)
            {
                return None;
            }
            Dictionary<uint, DreamNodeInstance> wishes = DreamsAndPromisesManager.sMajorWishes;
            DreamNodeInstance node;
            if (wishes != null && wishes.TryGetValue(wish, out node) && node != null)
            {
                string name = node.GetMajorWishName(sim);
                if (Usable(name))
                {
                    return name;
                }
            }
            return Unknown;   // a wish of a pack that is not installed any more
        }

        private static string FavoriteNone
        {
            get { return Text(EAFavoriteNone, "None"); }
        }

        // EA's names (CASCharacter, as the HUD writes them). Null: the Sim has none.
        private static string FavoriteColor(SimDescription sim)
        {
            Color color = sim.FavoriteColor;
            if (color.ARGB == 0U)
            {
                return null;
            }
            string name = CASCharacter.GetFavoriteColor(color);
            return Usable(name) ? name : Unknown;
        }

        private static string FavoriteFood(SimDescription sim)
        {
            FavoriteFoodType food = sim.FavoriteFood;
            if (food == FavoriteFoodType.None)
            {
                return null;
            }
            string name = CASCharacter.GetFavoriteFood(food);
            return Usable(name) ? name : Unknown;
        }

        private static string FavoriteMusic(SimDescription sim)
        {
            FavoriteMusicType music = sim.FavoriteMusic;
            if (music == FavoriteMusicType.None)
            {
                return null;
            }
            string name = CASCharacter.GetFavoriteMusic(music);
            return Usable(name) ? name : Unknown;
        }

        // Every part in one plain text (the message shown if EA's window cannot open).
        internal string Plain()
        {
            List<string> parts = new List<string>();
            for (int i = 0; i < SectionCount; i++)
            {
                if (i == SectionPersonality)
                {
                    parts.Add(Line(Text(EATraits, "Traits"), TraitNames()));
                }
                parts.Add(Texts[i]);
            }
            return string.Join("\n\n", parts.ToArray());
        }

        private string TraitNames()
        {
            if (Traits.Count == 0)
            {
                return Text(Prefix + "NoTraits", "No traits");
            }
            List<string> names = new List<string>();
            foreach (ITraitEntryInfo trait in Traits)
            {
                names.Add(TraitName(trait));
            }
            return string.Join(Text(Prefix + "ListSeparator", ", "), names.ToArray());
        }

        internal string TraitName(ITraitEntryInfo trait)
        {
            Trait gameplay = trait as Trait;
            string name = gameplay != null ? gameplay.TraitName(Female) : null;
            return Usable(name) ? name : Unknown;
        }
    }

    // ==================================================================== window

    internal sealed class BetterCASSimProfileDialog : ModalDialog
    {
        // Control IDs of EA's TutorialetteDialog and TutorialetteEntry layouts (as the guide).
        private const uint CloseButtonId = 0x00000002U;
        private const uint TitleTextId = 0x00000003U;
        private const uint PreviousButtonId = 0x00000006U;
        private const uint PagerId = 0x00000007U;
        private const uint PictureId = 0x00000008U;
        private const uint BodyTextId = 0x00000009U;
        private const uint SectionGridId = 0x00000010U;
        private const uint EntryNameId = 0xC0000011U;
        private const uint EntryStripeId = 0xC0000012U;

        // EA's trait row of the Simology panel: name, and icon button (MultiDrawable, icon 1).
        private const string TraitEntryLayout = "HUDSimologyPanelEntry";
        private const uint TraitNameId = 0x00000002U;
        private const uint TraitIconId = 0x00000003U;

        // The text of the guide (EA's lesson text font, left and top aligned).
        private const string TextLayout = "BetterCASGuideText";
        private const uint TextId = 0x0BCA2601U;

        private const string Prefix = "BetterCAS/Profile:";

        private readonly BetterCASSimProfileData mData;
        private readonly List<Layout> mLayouts = new List<Layout>();

        private Text mTitle;
        private Text mBody;
        private Button mClose;
        private WindowBase mPager;
        private Window mPicture;
        private WindowBase mPictureFrame;
        private WindowBase mTextFrame;
        private WindowBase mListFrame;
        private ItemGrid mGrid;
        private Text mText;
        private WindowBase mTextRoot;
        private Text mHeader;
        private WindowBase mHeaderRoot;
        private Button mEditButton;
        private Button mCloseButton;
        private Vector2 mButtonSize;
        private string mEditCaption;
        private string mCloseCaption;
        private readonly List<WindowBase> mTraitEntries = new List<WindowBase>();
        private Vector2 mTraitEntrySize;
        private float mTraitIconWidth;
        private float mTraitIconOverhang;

        private Rect mColumn;           // the right side: EA's picture frame and text box
        private Rect mTextFrameArea;    // the text box's own area (its anchors)
        private float mGap;
        private float mPad;
        private float mInsetLeft;       // EA's picture inside its frame
        private float mInsetTop;
        private float mInsetRight;
        private float mInsetBottom;

        // Places given to windows, checked on the window's frames until they stay put.
        private readonly List<WindowBase> mPlaced = new List<WindowBase>();
        private readonly List<Rect> mPlacedAreas = new List<Rect>();
        private int mStableTicks;
        private bool mTicking;
        private const int StableTicksNeeded = 30;

        private bool mReady;
        private bool mPortraitShown;
        private bool mEdit;
        private readonly bool mCanEdit;

        private BetterCASSimProfileDialog(BetterCASSimProfileData data, bool canEdit)
            : base("TutorialetteDialog", 2, true, ModalDialog.PauseMode.PauseSimulator, "Tutorialette", true, UICategory.Dialogs)
        {
            mData = data;
            mCanEdit = canEdit;
            try
            {
                Build();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.Build", bcError);
                mReady = false;
            }
        }

        // True when the player chose "Edit in CAS". The window is modal: called from the
        // interaction, never inside a click.
        internal static bool Show(Sim target)
        {
            if (target == null || target.SimDescription == null)
            {
                return false;
            }
            BetterCASSimProfileData data;
            try
            {
                data = BetterCASSimProfileData.Read(target.SimDescription);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.Read", bcError);
                SimpleMessageDialog.Show("BetterCAS", BetterCASSimProfileData.Text(Prefix + "Error",
                    "This Sim's identity cannot be shown right now."));
                return false;
            }
            bool canEdit = false;
            try
            {
                canEdit = BetterCASEditSim.Offered(target);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.CanEdit", bcError);
            }
            if (!ModalDialog.EnableModalDialogs)
            {
                return false;
            }

            BetterCASSimProfileDialog dialog = null;
            try
            {
                dialog = new BetterCASSimProfileDialog(data, canEdit);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.Show", bcError);
                dialog = null;
            }
            if (dialog == null || !dialog.mReady)
            {
                if (dialog != null)
                {
                    try
                    {
                        dialog.Unbind();
                        dialog.Dispose();
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("BetterCASSimProfile.Show", bcError);
                    }
                    dialog.DropLayouts();
                }
                return ShowPlain(data, canEdit);
            }
            bool edit = false;
            try
            {
                dialog.StartModal();
                edit = dialog.mEdit;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.Show", bcError);
            }
            finally
            {
                // The window is gone: the copies of the game's layouts it used go too.
                dialog.DropLayouts();
            }
            return edit;
        }

        // EA's window could not open: everything in one of the game's plain dialogs.
        private static bool ShowPlain(BetterCASSimProfileData data, bool canEdit)
        {
            try
            {
                string text = data.FullName + "\n\n" + data.Plain();
                if (canEdit)
                {
                    return TwoButtonDialog.Show(text, EditCaption(), CloseCaption());
                }
                SimpleMessageDialog.Show(data.FullName, data.Plain());
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.ShowPlain", bcError);
            }
            return false;
        }

        private static string EditCaption()
        {
            return BetterCASText.Get(Prefix + "EditInCAS", "Edit in CAS");
        }

        private static string CloseCaption()
        {
            return BetterCASText.Get(Prefix + "Close", "Close");
        }

        // mReady stays false if anything is missing: Show then gives the plain message.
        private void Build()
        {
            if (mModalDialogWindow == null)
            {
                return;
            }
            mEnableBackgroundDarkening = true;
            mModalDialogWindow.CenterInParent();

            mTitle = mModalDialogWindow.GetChildByID(TitleTextId, true) as Text;
            mBody = mModalDialogWindow.GetChildByID(BodyTextId, true) as Text;
            mClose = mModalDialogWindow.GetChildByID(CloseButtonId, true) as Button;
            mPager = mModalDialogWindow.GetChildByID(PagerId, true);
            mPicture = mModalDialogWindow.GetChildByID(PictureId, true) as Window;
            mGrid = mModalDialogWindow.GetChildByID(SectionGridId, true) as ItemGrid;
            if (mTitle == null || mBody == null || mGrid == null || mPicture == null)
            {
                return;
            }
            mPictureFrame = mPicture.Parent;
            mTextFrame = FindFrameAround(DialogArea(mBody).Center(), mPictureFrame);
            if (mPictureFrame == null || mTextFrame == null)
            {
                return;
            }
            Rect gridArea = DialogArea(mGrid);
            mListFrame = FindFrameAround(new Vector2(gridArea.TopLeft.x + 4f, gridArea.TopLeft.y + 4f), mTextFrame);

            Rect frame = DialogArea(mPictureFrame);
            mTextFrameArea = mTextFrame.Area;
            Rect box = DialogArea(mTextFrame);
            mColumn = new Rect(frame.TopLeft.x, frame.TopLeft.y, frame.BottomRight.x, box.BottomRight.y);
            Button previous = mModalDialogWindow.GetChildByID(PreviousButtonId, true) as Button;
            mGap = previous != null ? Math.Max(2f, (float)Math.Round(previous.Area.Height / 4f)) : BCScale.S(8f);
            mPad = mGap * 2f;
            Rect picture = mPicture.Area;
            mInsetLeft = Math.Max(0f, picture.TopLeft.x);
            mInsetTop = Math.Max(0f, picture.TopLeft.y);
            mInsetRight = Math.Max(0f, frame.Width - picture.BottomRight.x);
            mInsetBottom = Math.Max(0f, frame.Height - picture.BottomRight.y);

            mText = LoadText(out mTextRoot);
            mHeader = LoadText(out mHeaderRoot);
            if (mText == null || mHeader == null)
            {
                return;
            }
            mBody.Visible = false;
            if (mPager != null)
            {
                mPager.Visible = false;
            }
            mTitle.Caption = mData.FullName;

            if (!FillSections() || !BorrowButtons())
            {
                return;
            }
            LoadTraits();
            ShowPortrait();
            BringToFront();

            if (mClose != null)
            {
                mClose.Click += OnCloseClick;
            }
            mCloseButton.Click += OnCloseClick;
            mEditButton.Click += OnEditClick;
            mGrid.ItemClicked += OnSectionClicked;

            ShowSection(BetterCASSimProfileData.SectionGeneral);
            OkayID = CloseButtonId;
            SelectedID = CloseButtonId;
            mModalDialogWindow.Visible = true;
            mReady = true;
        }

        // ---------------------------------------------------------------- pieces

        // A window added or moved last is not drawn in front by itself: EA's frames (the
        // rows' box, the text box) could cover it (the portrait under the rows was hidden
        // by the rows' box). The pieces put over EA's frames are brought in front, as EA
        // does (MoveToFront), the portrait first and the buttons last.
        private void BringToFront()
        {
            List<WindowBase> front = new List<WindowBase>();
            if (mPortraitShown)
            {
                front.Add(mPictureFrame);
            }
            front.Add(mHeaderRoot);
            front.Add(mTextRoot);
            front.AddRange(mTraitEntries);
            front.Add(mEditButton);
            front.Add(mCloseButton);
            foreach (WindowBase window in front)
            {
                try
                {
                    if (window != null)
                    {
                        window.MoveToFront();
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASSimProfile.BringToFront", bcError);
                }
            }
        }

        private void Keep(Layout layout)
        {
            if (layout != null)
            {
                mLayouts.Add(layout);
            }
        }

        // Shuts down the copies of the game's layouts used by the window (BetterCASBorrow.Drop),
        // once the window is closed.
        private void DropLayouts()
        {
            foreach (Layout layout in mLayouts)
            {
                BetterCASBorrow.Drop(layout);
            }
            mLayouts.Clear();
            mTraitEntries.Clear();
            mPlaced.Clear();
            mPlacedAreas.Clear();
        }

        private Text LoadText(out WindowBase root)
        {
            root = null;
            Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(TextLayout, 0U));
            WindowBase window = layout != null ? layout.GetWindowByExportID(1) : null;
            Text text = window != null ? window.GetChildByID(TextId, true) as Text : null;
            if (text == null)
            {
                BetterCASBorrow.Drop(layout);
                return null;
            }
            Keep(layout);
            mModalDialogWindow.AddChild(window);
            text.TextColor = mBody.TextColor;   // the theme's colour of this window's text
            text.Caption = string.Empty;
            root = window;
            return text;
        }

        // One EA lesson row per part; the row's tag is the part's number.
        private bool FillSections()
        {
            string[] names = new string[]
            {
                BetterCASText.Get(Prefix + "General", "General"),
                BetterCASText.Get(Prefix + "Identity", "Identity"),
                BetterCASText.Get(Prefix + "Personality", "Personality")
            };
            ResourceKey key = ResourceKey.CreateUILayoutKey("TutorialetteEntry", 0U);
            for (int i = 0; i < names.Length; i++)
            {
                Layout layout = UIManager.LoadLayout(key);
                WindowBase entry = layout != null ? layout.GetWindowByExportID(1) : null;
                if (entry == null)
                {
                    BetterCASBorrow.Drop(layout);
                    return false;
                }
                Keep(layout);
                Text name = entry.GetChildByID(EntryNameId, true) as Text;
                if (name != null)
                {
                    name.Caption = names[i];
                }
                if (i % 2 == 0)
                {
                    WindowBase stripe = entry.GetChildByID(EntryStripeId, true);
                    if (stripe != null)
                    {
                        stripe.Visible = false;   // EA's alternate row stripes
                    }
                }
                mGrid.AddItem(new ItemGridCellItem(entry, i));
            }
            return true;
        }

        private bool BorrowButtons()
        {
            Vector2 size;
            mEditButton = BetterCASBorrow.Button(mModalDialogWindow, mLayouts, out size);
            mButtonSize = size;
            mCloseButton = BetterCASBorrow.Button(mModalDialogWindow, mLayouts, out size);
            if (mEditButton == null || mCloseButton == null)
            {
                return false;
            }
            mEditCaption = EditCaption();
            mCloseCaption = CloseCaption();
            mEditButton.Caption = mEditCaption;
            mCloseButton.Caption = mCloseCaption;
            mEditButton.Enabled = mCanEdit;
            mEditButton.TooltipText = mCanEdit
                ? BetterCASText.Get("BetterCAS/Tooltip/Profile:EditInCAS", "Closes this panel and opens this Sim in CAS.")
                : BetterCASText.Get("BetterCAS/EditSim:CannotEdit", "This Sim cannot be edited right now.");
            return true;
        }

        // EA's trait rows of the Simology panel, with EA's trait tooltip.
        private void LoadTraits()
        {
            ResourceKey key = ResourceKey.CreateUILayoutKey(TraitEntryLayout, 0U);
            Color color = mBody.TextColor;
            foreach (ITraitEntryInfo trait in mData.Traits)
            {
                try
                {
                    Layout layout = UIManager.LoadLayout(key);
                    WindowBase entry = layout != null ? layout.GetWindowByExportID(1) : null;
                    if (entry == null)
                    {
                        BetterCASBorrow.Drop(layout);
                        return;   // no EA trait row in this game: the traits stay in the text
                    }
                    Keep(layout);
                    Text name = entry.GetChildByID(TraitNameId, true) as Text;
                    if (name != null)
                    {
                        name.Caption = mData.TraitName(trait);
                        name.TextColor = color;
                    }
                    Button icon = entry.GetChildByID(TraitIconId, true) as Button;
                    if (icon != null)
                    {
                        MultiDrawable drawables = icon.Drawable as MultiDrawable;
                        IconDrawable picture = drawables != null ? drawables[1U] as IconDrawable : null;
                        if (picture != null)
                        {
                            picture.Image = UIManager.LoadUIImage(trait.PieMenuKey);
                            icon.Invalidate();
                        }
                        icon.Enabled = false;   // as EA's panel: a picture, not a button
                        if (mTraitIconWidth <= 0f)
                        {
                            Rect iconArea = icon.Area;
                            mTraitIconWidth = iconArea.Width;
                            mTraitIconOverhang = Math.Max(0f, -iconArea.TopLeft.y);
                        }
                    }
                    entry.Tag = trait;
                    entry.CreateTooltipCallbackFunction = OnTraitTooltip;
                    entry.Visible = false;
                    mModalDialogWindow.AddChild(entry);
                    if (mTraitEntrySize.y <= 0f)
                    {
                        mTraitEntrySize = new Vector2(entry.Area.Width, entry.Area.Height);
                    }
                    mTraitEntries.Add(entry);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASSimProfile.LoadTraits", bcError);
                }
            }
            if (mTraitIconWidth <= 0f)
            {
                mTraitIconWidth = mTraitEntrySize.y;
            }
        }

        // The portrait: EA's picture frame, square, under the three rows.
        private void ShowPortrait()
        {
            if (!mData.HasPortrait)
            {
                mPictureFrame.Visible = false;
                return;
            }
            try
            {
                ImageDrawable drawable = mPicture.Drawable as ImageDrawable;
                if (drawable == null)
                {
                    mPictureFrame.Visible = false;
                    return;
                }
                drawable.Image = UIManager.GetThumbnailImage(mData.Portrait);
                mPicture.Invalidate();
                mPortraitShown = true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.ShowPortrait", bcError);
                mPictureFrame.Visible = false;
            }
        }

        // ---------------------------------------------------------------- places

        private void ShowSection(int section)
        {
            if (section < 0 || section >= BetterCASSimProfileData.SectionCount)
            {
                section = BetterCASSimProfileData.SectionGeneral;
            }
            mPlaced.Clear();
            mPlacedAreas.Clear();

            float buttonsTop = PlaceButtons();
            PlacePortraitFrame();

            // The text box starts level with the rows' frame (EA's picture frame starts a little higher).
            float boxTop = mColumn.TopLeft.y;
            if (mListFrame != null)
            {
                boxTop = Math.Max(boxTop, DialogArea(mListFrame).TopLeft.y);
            }
            Rect box = new Rect(mColumn.TopLeft.x, boxTop, mColumn.BottomRight.x, buttonsTop - mGap);
            Place(mTextFrame, StoredArea(box, mTextFrameArea));
            Rect inner = Inset(box, mPad, mPad);

            bool traits = section == BetterCASSimProfileData.SectionPersonality;
            float top = inner.TopLeft.y;
            if (traits)
            {
                top = PlaceTraits(inner);
            }
            else
            {
                mHeaderRoot.Visible = false;
                foreach (WindowBase entry in mTraitEntries)
                {
                    entry.Visible = false;
                }
            }
            mText.Caption = mData.Texts[section];
            Rect textArea = new Rect(inner.TopLeft.x, top, inner.BottomRight.x, Math.Max(top + 1f, inner.BottomRight.y));
            Place(mTextRoot, textArea);
            Place(mText, Local(textArea));

            mGrid.SelectedItem = section;
            StartTicking();
        }

        // Two of EA's dialog buttons at the bottom right: "Edit in CAS" then "Close".
        private float PlaceButtons()
        {
            float height = mButtonSize.y > 0f ? mButtonSize.y : BCScale.S(35f);
            float bottom = mColumn.BottomRight.y;
            float top = bottom - height;
            float right = mColumn.BottomRight.x;
            float room = mColumn.Width;
            float padding = BCScale.S(36f);
            float least = mButtonSize.x > 0f ? mButtonSize.x / 2f : BCScale.S(100f);
            float close = Math.Max(TextWidth(mCloseCaption) + padding, least);
            float edit = Math.Max(TextWidth(mEditCaption) + padding, least);
            if (close + edit + mGap > room)
            {
                float k = (room - mGap) / (close + edit);
                close *= k;
                edit *= k;
            }
            PlaceBorrowed(mCloseButton, new Rect(right - close, top, right, bottom));
            PlaceBorrowed(mEditButton, new Rect(right - close - mGap - edit, top, right - close - mGap, bottom));
            return top;
        }

        // Under the three rows, in the middle of the rows' column: the picture square inside
        // EA's frame (the frame keeps its own border sizes).
        private void PlacePortraitFrame()
        {
            if (!mPortraitShown)
            {
                mPictureFrame.Visible = false;
                return;
            }
            Rect grid = DialogArea(mGrid);
            Rect list = mListFrame != null ? DialogArea(mListFrame) : grid;
            float rows = BetterCASSimProfileData.SectionCount;
            float cell = BCScale.S(42f);
            try
            {
                Vector2 area = mGrid.CellArea;
                if (area.y > 0f)
                {
                    cell = area.y;
                }
            }
            catch (Exception)
            {
                // older UI: EA's cell height of this layout
            }
            float top = grid.TopLeft.y + rows * cell + mPad;
            float width = list.Width - mGap * 2f - mInsetLeft - mInsetRight;
            float height = list.BottomRight.y - mPad - top - mInsetTop - mInsetBottom;
            float side = (float)Math.Floor(Math.Min(Math.Min(width, height), BCScale.S(200f)));
            if (side < BCScale.S(48f))
            {
                mPictureFrame.Visible = false;
                return;
            }
            float frameWidth = side + mInsetLeft + mInsetRight;
            float left = (float)Math.Round((list.TopLeft.x + list.BottomRight.x - frameWidth) / 2f);
            mPictureFrame.Visible = true;
            mPicture.Visible = true;
            Place(mPictureFrame, new Rect(left, top, left + frameWidth, top + side + mInsetTop + mInsetBottom));
            Place(mPicture, new Rect(mInsetLeft, mInsetTop, mInsetLeft + side, mInsetTop + side));
        }

        // Personality: "Traits" (EA's text), the trait rows in two columns, and the rest under
        // them. Returns where the rest starts. With many traits (mods), only the icons show,
        // as many in a row as fit (the names stay in their tooltips).
        private float PlaceTraits(Rect inner)
        {
            string header = BetterCASSimProfileData.Text(BetterCASSimProfileData.EATraits, "Traits");
            if (mTraitEntries.Count == 0)
            {
                header += "\n" + (mData.Traits.Count == 0
                    ? BetterCASSimProfileData.Text(Prefix + "NoTraits", "No traits")
                    : BetterCASSimProfileData.Text(Prefix + "Unknown", "Not available"));
            }
            float width = inner.Width;
            float headerHeight = Measure(mHeader, header, width);
            mHeaderRoot.Visible = true;
            Rect headerArea = new Rect(inner.TopLeft.x, inner.TopLeft.y, inner.BottomRight.x, inner.TopLeft.y + headerHeight);
            Place(mHeaderRoot, headerArea);
            Place(mHeader, Local(headerArea));
            float y = headerArea.BottomRight.y + mGap;
            int count = mTraitEntries.Count;
            if (count == 0)
            {
                return y;
            }

            float textHeight = Measure(mText, mData.Texts[BetterCASSimProfileData.SectionPersonality], width);
            float entryHeight = mTraitEntrySize.y > 0f ? mTraitEntrySize.y : BCScale.S(30f);
            float rowHeight = entryHeight + mTraitIconOverhang + mGap;
            int columns = 2;
            bool names = true;
            int rows = (count + columns - 1) / columns;
            if (y + rows * rowHeight + textHeight > inner.BottomRight.y)
            {
                names = false;
                columns = Math.Max(1, (int)Math.Floor((width + mGap) / (mTraitIconWidth + mGap)));
                rows = (count + columns - 1) / columns;
            }
            float column = names ? width / columns : mTraitIconWidth + mGap;
            for (int i = 0; i < count; i++)
            {
                WindowBase entry = mTraitEntries[i];
                float x = inner.TopLeft.x + (i % columns) * column;
                float top = y + (i / columns) * rowHeight + mTraitIconOverhang;
                float right = names ? x + column - mGap : x + mTraitIconWidth;
                entry.Visible = true;
                Place(entry, new Rect(x, top, right, top + entryHeight));
                Text name = entry.GetChildByID(TraitNameId, true) as Text;
                if (name != null)
                {
                    name.Visible = names;
                }
            }
            return y + rows * rowHeight + mGap;
        }

        // How high a text is drawn in 'width' (EA's Text.AutoSize, as EA's own panels do).
        private float Measure(Text text, string caption, float width)
        {
            try
            {
                text.Caption = caption;
                text.Area = new Rect(0f, 0f, width, BCScale.S(20f));
                text.AutoSize(true);
                float height = text.Area.Height;
                if (height > 0f)
                {
                    return (float)Math.Ceiling(height);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.Measure", bcError);
            }
            int lines = 1;
            foreach (char c in caption)
            {
                if (c == '\n')
                {
                    lines++;
                }
            }
            return BCScale.S(18f) * lines;
        }

        // About how wide a text is drawn (as the favorites window): wide letters count for almost two.
        private static float TextWidth(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }
            float letters = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                letters += text[i] >= 0x2E80 ? 1.8f : 1f;
            }
            return BCScale.S(letters * 7.2f);
        }

        private void Place(WindowBase window, Rect area)
        {
            if (window.Area != area)
            {
                window.Area = area;
            }
            Remember(window);
        }

        private void PlaceBorrowed(WindowBase window, Rect area)
        {
            BetterCASBorrow.Put(window, area);
            Remember(window);
        }

        private void Remember(WindowBase window)
        {
            mPlaced.Add(window);
            mPlacedAreas.Add(window.Area);
        }

        private void StartTicking()
        {
            mStableTicks = 0;
            if (!mTicking)
            {
                mModalDialogWindow.Tick += OnDialogTick;
                mTicking = true;
            }
        }

        private void StopTicking()
        {
            if (mTicking && mModalDialogWindow != null)
            {
                mModalDialogWindow.Tick -= OnDialogTick;
            }
            mTicking = false;
        }

        // ---------------------------------------------------------------- areas (as the guide)

        // EA anchors some windows to the dialog's right and bottom edges: their right and
        // bottom values are then distances from those edges (negative).
        private Rect DialogArea(WindowBase window)
        {
            Rect area = window.Area;
            Rect dialog = mModalDialogWindow.Area;
            float right = area.BottomRight.x;
            float bottom = area.BottomRight.y;
            if (right <= area.TopLeft.x)
            {
                right += dialog.Width;
            }
            if (bottom <= area.TopLeft.y)
            {
                bottom += dialog.Height;
            }
            return new Rect(area.TopLeft.x, area.TopLeft.y, right, bottom);
        }

        private Rect StoredArea(Rect wanted, Rect original)
        {
            Rect dialog = mModalDialogWindow.Area;
            float right = wanted.BottomRight.x;
            float bottom = wanted.BottomRight.y;
            if (original.BottomRight.x <= original.TopLeft.x)
            {
                right -= dialog.Width;
            }
            if (original.BottomRight.y <= original.TopLeft.y)
            {
                bottom -= dialog.Height;
            }
            return new Rect(wanted.TopLeft.x, wanted.TopLeft.y, right, bottom);
        }

        private static Rect Inset(Rect area, float x, float y)
        {
            return new Rect(area.TopLeft.x + x, area.TopLeft.y + y, area.BottomRight.x - x, area.BottomRight.y - y);
        }

        private static Rect Local(Rect area)
        {
            return new Rect(0f, 0f, area.Width, area.Height);
        }

        // EA's plain frames (windows without an ID) of this layout: the smallest one around
        // 'point', other than 'not'.
        private WindowBase FindFrameAround(Vector2 point, WindowBase not)
        {
            WindowBase best = null;
            float bestSize = float.MaxValue;
            for (uint i = 0; i < 64U; i++)
            {
                WindowBase child = null;
                try
                {
                    child = mModalDialogWindow.GetChildByIndex(i);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASSimProfile.FindFrameAround", bcError);
                    break;
                }
                if (child == null)
                {
                    break;
                }
                if (child.ID != 0U || child == not || child == mPictureFrame || child is Text || child is ItemGrid)
                {
                    continue;
                }
                Rect area = DialogArea(child);
                if (!area.Contains(point))
                {
                    continue;
                }
                float size = area.Width * area.Height;
                if (size < bestSize)
                {
                    best = child;
                    bestSize = size;
                }
            }
            return best;
        }

        // ---------------------------------------------------------------- events

        // EA's layout moves some windows once after the window opens: the places are given
        // back until they stayed put for a while, then this stops.
        private void OnDialogTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                bool moved = false;
                for (int i = 0; i < mPlaced.Count; i++)
                {
                    WindowBase window = mPlaced[i];
                    if (window != null && !window.Disposed && window.Area != mPlacedAreas[i])
                    {
                        window.Area = mPlacedAreas[i];
                        moved = true;
                    }
                }
                mStableTicks = moved ? 0 : mStableTicks + 1;
                if (mStableTicks >= StableTicksNeeded)
                {
                    StopTicking();
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.OnDialogTick", bcError);
                StopTicking();
            }
        }

        // EA's own trait tooltip (as the Simology panel), above the row, kept on screen.
        private Tooltip OnTraitTooltip(Vector2 mousePosition, WindowBase parent, ref Vector2 tooltipPosition)
        {
            try
            {
                ITraitEntryInfo trait = parent != null ? parent.Tag as ITraitEntryInfo : null;
                if (trait == null)
                {
                    return null;
                }
                Tooltip tooltip = new CASTraitsTooltip(trait, mData.Traits, mData.Female);
                WindowBase holder = parent.Parent;
                Rect area = parent.Area;
                Vector2 topRight = holder != null ? holder.WindowToScreen(new Vector2(area.BottomRight.x, area.TopLeft.y)) : mousePosition;
                Vector2 bottomLeft = holder != null ? holder.WindowToScreen(new Vector2(area.TopLeft.x, area.BottomRight.y)) : mousePosition;
                Rect tip = tooltip.TooltipWindow.Area;
                float x = topRight.x - tip.Width;
                float y = topRight.y - tip.Height;
                if (y < 0f)
                {
                    y = bottomLeft.y;
                }
                if (x < 0f)
                {
                    x = bottomLeft.x;
                }
                Window screen = UIManager.GetUITopWindow();
                if (screen != null)
                {
                    Rect room = screen.Area;
                    x = Math.Max(0f, Math.Min(x, room.Width - tip.Width));
                    y = Math.Max(0f, Math.Min(y, room.Height - tip.Height));
                }
                tooltipPosition = new Vector2(x, y);
                return tooltip;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.OnTraitTooltip", bcError);
                return null;
            }
        }

        private void OnSectionClicked(ItemGrid sender, ItemGridCellClickEvent args)
        {
            if (!(args.mTag is int))
            {
                return;
            }
            Audio.StartSound("ui_tertiary_button");
            try
            {
                ShowSection((int)args.mTag);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASSimProfile.OnSectionClicked", bcError);
            }
        }

        private void OnEditClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            if (!mCanEdit)
            {
                return;
            }
            mEdit = true;
            EndDialog(CloseButtonId);
        }

        private void OnCloseClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            EndDialog(CloseButtonId);
        }

        protected override bool OnEnd(uint endID)
        {
            Unbind();
            return true;
        }

        private void Unbind()
        {
            StopTicking();
            if (mClose != null)
            {
                mClose.Click -= OnCloseClick;
            }
            if (mCloseButton != null)
            {
                mCloseButton.Click -= OnCloseClick;
            }
            if (mEditButton != null)
            {
                mEditButton.Click -= OnEditClick;
            }
            if (mGrid != null)
            {
                mGrid.ItemClicked -= OnSectionClicked;
            }
            foreach (WindowBase entry in mTraitEntries)
            {
                try
                {
                    if (!entry.Disposed)
                    {
                        entry.CreateTooltipCallbackFunction = null;
                        entry.Tag = null;
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASSimProfile.Unbind", bcError);
                }
            }
        }
    }
}
