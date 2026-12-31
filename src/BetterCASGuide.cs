// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * BetterCAS guide.
     *
     * The guide uses EA's own lessons window: the game's "TutorialetteDialog" layout,
     * with one "TutorialetteEntry" row per topic. Both layouts come from the game, not
     * from the BetterCAS package, so interface mods that restyle EA's lessons window
     * restyle the guide too. Only the content belongs to BetterCAS: the topics below.
     *
     * Left: the topics. Right: the pages of the selected topic, with EA's arrows and
     * page number. The pages are text only: EA's picture frame is hidden and the text
     * uses the whole right side.
     *
     * Texts: STBL keys "BetterCAS/Guide:<Key>Title" and "BetterCAS/Guide:<Key>1", "2"...
     * The English text below is used when the player's language has no translation.
     *
     * Opened from the BetterCAS menu ("BetterCAS guide") and from the "?" button of
     * Hidden items (on the Hidden items topic). If EA's window cannot load, the topic is
     * shown in a plain message instead.
     */
    public static class BetterCASGuide
    {
        public const int TopicWelcome = 0;

        // The "Hidden items" topic, wherever it is in the list.
        public static int TopicHiddenItems
        {
            get
            {
                for (int i = 0; i < sTopics.Length; i++)
                {
                    if (sTopics[i].Key == "Hidden")
                    {
                        return i;
                    }
                }
                return TopicWelcome;
            }
        }

        private const string KeyPrefix = "BetterCAS/Guide:";

        private static bool sOpen;

        // The window is modal: call this from a task, or from inside another modal
        // dialog, never directly inside a click of the CAS screen.
        public static void Show(int topic)
        {
            if (sOpen)
            {
                return;
            }
            if (topic < 0 || topic >= TopicCount)
            {
                topic = TopicWelcome;
            }
            sOpen = true;
            try
            {
                if (!BetterCASGuideDialog.Run(topic))
                {
                    ShowPlain(topic);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASGuide.Show", bcError);
            }
            finally
            {
                sOpen = false;
            }
        }

        // Fallback: the whole topic in one plain message.
        private static void ShowPlain(int topic)
        {
            string body = string.Empty;
            int count = PageCount(topic);
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    body += "\n\n";
                }
                body += Page(topic, i);
            }
            SimpleMessageDialog.Show(Title(topic), body);
        }

        // ---------------------------------------------------------------- topics

        internal static int TopicCount
        {
            get { return sTopics.Length; }
        }

        internal static string Title(int topic)
        {
            GuideTopic t = sTopics[topic];
            return BetterCASText.Get(KeyPrefix + t.Key + "Title", t.Title);
        }

        internal static int PageCount(int topic)
        {
            return sTopics[topic].Pages.Length;
        }

        internal static string Page(int topic, int page)
        {
            GuideTopic t = sTopics[topic];
            return BetterCASText.Get(KeyPrefix + t.Key + (page + 1), t.Pages[page]);
        }

        private sealed class GuideTopic
        {
            public readonly string Key;
            public readonly string Title;
            public readonly string[] Pages;

            public GuideTopic(string key, string title, string[] pages)
            {
                Key = key;
                Title = title;
                Pages = pages;
            }
        }

        // English texts (the translations are in the package's STBL tables).
        private static readonly GuideTopic[] sTopics = new GuideTopic[]
        {
            new GuideTopic("Welcome", "Welcome to BetterCAS", new string[]
            {
                "BetterCAS makes Create-a-Sim faster, smoother and easier to use.\n\nPick a topic on the left " +
                    "to see what BetterCAS adds and where to find it. The arrows turn the pages of a topic.\n\nTo " +
                    "open this guide again: click the round BetterCAS button in the bottom-right corner of the " +
                    "screen, then BetterCAS guide.",
                "Why pages?\n\nThe game builds a picture for every item it shows. With a lot of custom content, " +
                    "showing a whole catalog at once means building hundreds of pictures, and the game " +
                    "freezes.\n\nBetterCAS shows each catalog one page at a time: the game only builds what you " +
                    "actually see.",
                "Why is it smoother?\n\n- When you change pages in Hair, Clothing and Makeup, the tiles already " +
                    "on screen are reused: only their picture changes, with a short fade.\n- If you spin the mouse " +
                    "wheel fast, the pages you skip are never built.\n- While you look at a page, the game already " +
                    "draws the pictures of the next pages.\n- While the CAS loading screen is up, BetterCAS gets " +
                    "the hairstyles and the first clothing pages ready, so the tabs open without a freeze. That " +
                    "loading screen can take a little longer the first time."
            }),
            new GuideTopic("Basics", "Name, Age and Gender", new string[]
            {
                "Pronouns\n\nChoose He, She or They for your Sim. The game texts about this Sim then use the " +
                    "matching form: He uses the masculine texts, She the feminine texts. The game has no neutral " +
                    "texts, so with They it keeps the form of the Sim's gender.\n\nOnly the texts change: the Sim's " +
                    "gender, clothes, animations and pregnancy stay the same.\n\nAttraction appears for Teens and " +
                    "older, Pronouns and Pregnancy for Young Adults and older.",
                "Attraction\n\nMen, Women or Both: choose who your Sim is attracted to.\n\nWithout BetterCAS, " +
                    "the game slowly changes a Sim's attraction after each romantic interaction. With a choice made " +
                    "here, it stays the way you set it.\n\nTeens choose which other teens they have crushes on. " +
                    "With \"Still figuring it out\", nothing is decided: the game follows their romances.",
                "Pregnancy\n\nThe Options button asks two questions, like in The Sims 4: can this Sim get " +
                    "pregnant, and can this Sim get other Sims pregnant? Rest the mouse on the button to see the " +
                    "current answers.\n\nA \"No\" prevents any baby: Try for Baby is gone, and WooHoo no longer " +
                    "leads to a pregnancy.",
                "Skin tones\n\nThe skin tone list shows EA tones first, then custom tones, each from light to " +
                    "dark.\n\nThe All, EA and CC buttons at the top of the list show only the tones you want."
            }),
            new GuideTopic("Babyborn", "Babyborn", new string[]
            {
                "The Babyborn button, in the age row before Toddler, makes your Sim a baby.\n\nThe baby lies on a cushion, moves a little, and the camera frames it. The cushion only exists in Create-a-Sim.\n\n- The baby wears the game's swaddle. Baby bodies from your custom content are in Clothing.\n- A baby's hair and face cannot be changed."
            }),
            new GuideTopic("Supernatural", "Supernatural types", new string[]
            {
                "The supernatural types of Name, Age and Gender have three more choices, if you have their expansion pack:\n\n- Mermaid (teens and older): Scales chooses the colors of the scales and of the tail. The tail shows in the water, not in Create-a-Sim.\n- Alien: alien skin, face and voice, and 100% alien DNA.\n- PlantSim (toddlers and older): green skin, leafy hair and the game's PlantSim needs.",
                "Good to know\n\n- Skin, face, hair and voice can still be changed afterwards.\n- Another choice gives back the look your Sim had before, as long as you have not quit the game.\n- With Edit Sim, the new type replaces the old one when you are back in the game and time is running.",
                "Scales on land\n\nThe game puts scales on the legs of mermaids on land. You can hide them: only the tail shows, in the water.\n\nTo switch it on or off: open the BetterCAS menu (the round button at the bottom right), choose CAS options, check Mermaids: scales on the legs on land, then confirm.\n\n- It counts for every mermaid in town.\n- The change comes when you are back in the game and time is running."
            }),
            new GuideTopic("Pages", "Changing pages", new string[]
            {
                "Under each catalog, the < and > arrows go to the previous and next page, and the \u00AB and " +
                    "\u00BB arrows go to the first and last page. The number between them shows the page you are " +
                    "on.\n\nYou can also use the mouse wheel over the catalog: one notch turns one page. Spin it " +
                    "fast to jump several pages at once."
            }),
            new GuideTopic("Size", "Catalog size", new string[]
            {
                "In Hair, Clothing and Makeup, you choose the size of the catalog.\n\n- The arrow button at the " +
                    "top right adds items to each row.\n- The arrow button at the bottom left, beside the page " +
                    "numbers, adds rows.\n\nEach click adds one. After the largest size, the next click goes back " +
                    "to the smallest.\n\nThe largest size depends on your screen. Your choice is kept for all " +
                    "your games.",
                "Small screens\n\nOn a screen too short for 4 rows, the Clothing, Hair and Makeup catalogs show 3 or 2 rows, so nothing goes under the bottom bar. Your own choice comes back on a taller screen.\n\nThe \"Name, age and gender\" panel gets a little smaller when it does not fit."
            }),
            new GuideTopic("Compact", "Compact mode", new string[]
            {
                "Clothing\n\nEA's view shows each garment on its own row, with all its colors and variants. " +
                    "Compact mode puts several garments in each row, one tile per garment, so you see many more " +
                    "garments on each page.\n\nThe compact mode button is at the top right of the Clothing catalog. " +
                    "Click it again to go back to EA's view.\n\nHats\n\nIn the hats of the Hair screen, compact " +
                    "mode shows one hat per model instead of all its variants."
            }),
            new GuideTopic("CustomFirst", "Custom content first", new string[]
            {
                "Custom content first puts your custom content at the start of the Hair, Clothing and Makeup " +
                    "lists, before EA's items.\n\nTo switch it on or off: open the BetterCAS menu (the round button " +
                    "at the bottom right), choose CAS options, check Custom content first, then " +
                    "confirm.\n\nIf the lists do not change right away, go to another CAS category and back.",
                "Custom content only\n\nIn Beard and Body Hair, the star at the top of the panel shows only your custom content. Click it again to see everything."
            }),
            new GuideTopic("QuickRemove", "Quick Remove", new string[]
            {
                "Right-click a piece of clothing, an accessory or the hair directly on your Sim to take it " +
                    "off.\n\n- Accessories and hair are removed.\n- A top, a bottom or a full outfit is replaced by " +
                    "EA's basic underwear.\n- Shoes are replaced by bare feet.\n\nIn Create a Pet, it works on " +
                    "collars, bridles, saddles and blankets.\n\nFor babies, toddlers and children, only accessories " +
                    "and hair can be removed this way."
            }),
            new GuideTopic("Camera", "Camera", new string[]
            {
                "The camera comes closer to your Sim, and the mouse wheel zooms in finer steps.\n\nHold the right mouse button and drag to move the camera up, down and sideways. The left button still turns your Sim.\n\nA right-click without moving the mouse is still Quick Remove."
            }),
            new GuideTopic("Hidden", "Hidden items", new string[]
            {
                "Hide an item\n\nIn Hair, Clothing, Makeup or Tattoos, right-click an item in the catalog: it " +
                    "leaves the catalog right away and goes to Hidden items.\n\nNothing is deleted from your game.",
                "Bring items back\n\nOpen the BetterCAS menu (the round button at the bottom right) and choose Hidden items. The list on the left shows one category at a time: All, Hair, Clothing, Makeup, Tattoos.\n\nClick the items to bring back (a check mark shows each choice), then click Restore and answer Yes. Select all picks every item of the category.",
                "Find a custom content file\n\nIn the Hidden items window, the XML button saves a file that " +
                    "lists your hidden items: name, pack and resource key. It tells you which custom content file " +
                    "an item comes from.\n\nClick it, then click it again to confirm: a message shows where the " +
                    "file was saved (usually Documents\\Electronic Arts\\The Sims 3, named " +
                    "BetterCAS_HiddenItems...).",
                "Your own folders\n\nIn the Hidden items window, select items and click Move to put them in a folder. \"+ New folder\" makes one. Your folders are in the list on the left."
            }),
            new GuideTopic("Packs", "Hide by pack", new string[]
            {
                "Hide everything from a pack at once: the base game, an expansion, a stuff pack, the Store, or " +
                    "your custom content.\n\nOpen the BetterCAS menu (the round button at the bottom right) and " +
                    "choose Hide by pack. Each row is a pack, with its state. Check the packs to switch (hidden or " +
                    "shown), then confirm.\n\nItems hidden this way do not go to Hidden items: come back to this " +
                    "window to show them again."
            }),
            new GuideTopic("AllAges", "Clothes of all ages", new string[]
            {
                "Teens, Young Adults, Adults and Elders can wear the clothes made for the other three ages: a Teen can wear Adult clothes, an Adult can wear Teen clothes...\n\nTo switch it on or off: open the BetterCAS menu (the round button at the bottom right), choose CAS options, check Clothes of all ages, then confirm.\n\nIt adds tops, bottoms, outfits and shoes to the Clothing catalog. Some clothes may not fit another body perfectly.",
                "Good to know\n\n- Gender and outfit category still count: a male Sim does not get female clothes.\n- The clothes stay on the Sim when you change outfit category or leave Create-a-Sim.\n- When the Sim ages up, the game gives it clothes of its new age, as it always does."
            }),
            new GuideTopic("AllClothes", "All clothes in every category", new string[]
            {
                "An outfit category normally lists only its own clothes. With this option, every category lists all the clothes and accessories: your Sim can swim in jeans or sleep in formal wear.\n\nTo switch it on or off: open the BetterCAS menu (the round button at the bottom right), choose CAS options, check All clothes in every category, then confirm.\n\n- Age and gender still count.\n- The clothes stay on the Sim, even if you switch the option off later."
            }),
            new GuideTopic("MultiAccessory", "Multiple accessories", new string[]
            {
                "Your Sim can wear several accessories of the same type: several necklaces, rings, bracelets, " +
                    "earrings...\n\n- Click an accessory that is not worn: it is added, and the others stay.\n- " +
                    "Click an accessory that is worn: only that one is removed.\n- Click another color of a worn " +
                    "accessory: only that accessory changes color.\n\nUp to 5 accessories of the same type, and 15 " +
                    "in all.",
                "Worn accessories\n\nIn Clothing, under the Outfits window, a panel shows the accessories your " +
                    "Sim wears in this outfit.\n\n- Click one to select it. Two buttons show beside it: x takes it " +
                    "off, the brush opens Create a Style on that accessory.\n- With many accessories, use the mouse " +
                    "wheel or the arrows to see the others.\n\nThe panel only shows when your Sim wears " +
                    "accessories.",
                "Create a Style\n\nIn Create a Style, click an accessory or a piece of clothing directly on " +
                    "your Sim to style that one: no need to go back to the catalog.\n\nIn the Accessories catalog, " +
                    "the Create a Style button opens the accessory you clicked last, not the first one worn."
            }),
            new GuideTopic("MultiMakeup", "Multiple makeup", new string[]
            {
                "Your Sim can wear several makeups of the same type: two eyeshadows, two lipsticks, several " +
                    "costume makeups...\n\n- Click a makeup that is not worn: it is added on top of the others and " +
                    "becomes the active one. The colors and the opacity slider change the active makeup.\n- Click a " +
                    "worn makeup to make it the active one.\n- Click the active makeup again to remove only that " +
                    "one.\n\nNone and Remove all makeup still remove everything. In costume makeup, click a colored " +
                    "tile to take that costume off.",
                "Worn makeup\n\nOn the right of the Makeup panel, a panel shows the makeup your Sim wears in " +
                    "this outfit. Rest the mouse on one to see its name.\n\n- Click one to select it, then the x " +
                    "button beside it to take off only that makeup.\n- If that makeup belongs to the tab on screen, " +
                    "it also becomes the active makeup.\n- With many makeups, use the mouse wheel or the arrows to " +
                    "see the others.\n\nThe panel only shows when your Sim wears makeup.",
                "Face paint colors\n\nIn Costume makeup, the Change color button, on the row of the page arrows, opens Create a Style on the face paint your Sim wears. It lights up when your Sim wears one.",
                "Drag a color\n\nIn the makeup colors window, drag a color and drop it on another makeup of the worn makeup panel: it becomes the first color of that makeup.\n\nDo it before you change a color in that window: after a change, the drop is refused until the window is closed."
            }),
            new GuideTopic("RemoveMakeup", "Remove all makeup", new string[]
            {
                "The Remove all makeup button, under the Makeup catalog, takes off all the makeup your Sim is " +
                    "wearing in one click.\n\nRest the mouse on the buttons under the catalog to see their names."
            }),
            new GuideTopic("HairOutfit", "Hairstyle for each outfit", new string[]
            {
                "On the right of the Hair panel, the Category window shows the outfit categories, one round " +
                    "button each. The lit one is the outfit you are editing. Click another one to switch to that " +
                    "outfit and give it its own hairstyle, without going back to Clothing.\n\nWhen that category " +
                    "has several outfits (three formal outfits, for example), the Outfits window under it shows " +
                    "their numbers: click a number to give that outfit its own hairstyle.\n\nWhen EA's padlock is " +
                    "locked, the same hairstyle goes on every outfit.",
                "Hair color for each outfit\n\nIn the game, a Sim has one hair color for all outfits. In Hair, the button to the left of the padlock gives each outfit its own: the color you choose then goes only to the outfit on screen.\n\nIt is off at first, and your choice is kept for all your games. If you switch it off again, the color on screen goes back on every outfit."
            }),
            new GuideTopic("MakeupOutfit", "Makeup for each outfit", new string[]
            {
                "On the right of the Makeup panel, the Category window shows the outfit categories, one round " +
                    "button each, as in Hair. The lit one is the outfit you are editing. Click another one to " +
                    "switch to that outfit and give it its own makeup, without going back to Clothing.\n\nWhen that " +
                    "category has several outfits, the Outfits window under it shows their numbers: click a number " +
                    "to give that outfit its own makeup.\n\nWhen EA's padlock is locked, the same makeup goes on " +
                    "every outfit."
            }),
            new GuideTopic("Outfits", "Outfits window", new string[]
            {
                "On the right of the Clothing panel, the Outfits window keeps up to five outfits for the " +
                    "category you are editing (Everyday, for example), like a dresser does.\n\n- A numbered button " +
                    "puts that outfit on your Sim.\n- The + button adds a new outfit, which starts as a copy of the " +
                    "one on screen.\n- The - button deletes the outfit on screen (never the last " +
                    "one).\n\nGreyed-out numbers are outfits that do not exist yet."
            }),
            new GuideTopic("Copy", "Copy to other outfits", new string[]
            {
                "Put what your Sim is wearing on other outfits in one go: the accessories (Accessories " +
                    "catalog), the hairstyle (Hair) or the makeup (Makeup).\n\nClick the copy button in the icon " +
                    "bar at the bottom of the panel. A small list opens on the right: check the outfit categories, " +
                    "then click Apply.\n\nEvery outfit of the checked categories gets a copy, with its colors, and " +
                    "what it had there is replaced. The outfit you are editing does not change.",
                "Good to know\n\n- Makeup: the eyeshadow, eyeliner, blush, lipstick and costume makeup are " +
                    "copied. In Costume makeup, the copy button is at the right end of the page arrows.\n- Hair: " +
                    "when EA's padlock is locked, the hairstyle is already on every outfit, so the list asks you to " +
                    "unlock it first.",
                "Choose what to copy\n\nFor accessories and makeup, the list shows what your Sim wears, all lit. Click a picture to leave it out, click it again to copy it.\n\n- Everything lit: the copy replaces all the accessories or all the makeup of the other outfits.\n- Some left out: only the lit ones are copied, and they only replace items of the same kind.\n\nIn the Hair and Makeup lists, the small padlock at the bottom left opens and closes EA's padlock."
            }),
            new GuideTopic("Swatches", "Color swatches", new string[]
            {
                "In compact mode, each garment has one tile. Rest the mouse on a garment: a small box shows one swatch for each of its designs.\n\n- Click a swatch to put that design on your Sim.\n- The + square saves the design your Sim is wearing as a new swatch.\n\nTo switch the swatches on or off: open the BetterCAS menu (the round button at the bottom right), choose CAS options, check Color swatches, then confirm.",
                "Selected garment only\n\nIf the boxes open too often while you move the mouse over the catalog, check \"Color swatches: selected garment only\" in CAS options. The box then only opens for the garment your Sim wears:\n\n- Click a garment: your Sim puts it on and its box opens.\n- Rest the mouse on the garment your Sim already wears to open its box again.\n- Other garments never open a box."
            }),
            new GuideTopic("StylePreview", "Create a Style preview", new string[]
            {
                "In Create a Style, rest the mouse on a pattern: your Sim wears it right away. Move the mouse away and the real pattern comes back. Click the pattern to keep it.\n\nIt works for clothing, accessories and shoes."
            }),
            new GuideTopic("FacePanels", "Face and eyebrow presets", new string[]
            {
                "Head and ears, Eyes, Nose, Mouth, Eyebrows and Beard show their presets one page at a time, like Hair.\n\n- The arrows under the presets turn the pages. The mouse wheel does too.\n- The arrow button at the top right, next to the X, adds presets to each row.\n- The arrow button at the bottom left, beside the page numbers, adds rows.\n\nThe largest size depends on your screen. Your choice is kept for all your games and is the same for these six panels.",
                "The sliders view\n\nIn Head and ears, Eyes, Nose and Mouth, the second button under the title shows the sliders. When your screen has the room, the list of sliders is taller: you see more sliders without scrolling."
            }),
            new GuideTopic("Sliders", "Face sliders", new string[]
            {
                "Every slider works\n\nThe game only handles 25 sliders in each face panel (Eyes, Nose, Mouth, " +
                    "Jaw, Head and Ears). With custom sliders, the ones past that number are shown but do nothing " +
                    "when you move them.\n\nWith BetterCAS, all of them work.",
                "Going further\n\nRight-click a face slider to change how far all the face sliders go: twice, " +
                    "three times or four times as far, then back to the usual range. A message tells you the new " +
                    "range.\n\nA face that already goes further than the range is kept: that slider gets the room " +
                    "it needs.",
                "Order\n\nIn the sliders view, the button at the top right, next to the X, changes the order of the sliders: the game's order, A to Z, or custom content first. Rest the mouse on it to see the order in use.\n\nYour choice is saved with your game.",
                "Names\n\nGive a slider the name you want: right-click the name of the slider, type the new name, then confirm. Type - to give the slider its own name back.\n\nOnly the name on screen changes: the slider file is not touched. Your names are saved with your game.",
                "Body sliders\n\nIn Name, Age and Gender, right-click the Thin / Heavy, Muscle or Breast size slider to change how far these three sliders go: twice, three times or four times as far, then back to the usual range.",
                "Search\n\nIn the sliders view, type in the search field above the list. Two letters or more list the sliders of the whole face whose name has them, each with its part of the face.\n\nThe x in the field, or leaving the sliders view, gives the usual lists back."
            }),
            new GuideTopic("EditSim", "Edit a Sim", new string[]
            {
                "Change a Sim of your town in Create-a-Sim at any time: click the Sim, choose BetterCAS, then Edit Sim.\n\n- The Sim must wear a standard outfit (everyday, formal, sleepwear, swimwear, athletic or outerwear).\n- The Sim keeps the days already lived in its age.\n- If you change the Sim's age in Create-a-Sim, that new age starts from its first day.",
                "Work and maternity clothes\n\nClick a Sim and choose BetterCAS:\n\n- Edit uniform (a Sim with a job) opens the outfit the Sim wears at work.\n- Maternity clothes (a Sim whose pregnancy shows) opens the clothes she wears while pregnant. The Clothing catalog then shows only the clothes made for a pregnant body.",
                "Edit a household\n\nClick a Sim and choose BetterCAS, then Edit family:\n\n- Whole family: Create-a-Sim opens on the first Sim. Each time it closes, a message offers the next one.\n- A Sim's name: only that Sim opens.\n\nSims who are at work or at school are not in the list."
            }),
            new GuideTopic("SimIdentity", "Sim Identity", new string[]
            {
                "In the game, click a Sim, choose BetterCAS, then Sim Identity. A window shows its portrait, life stage, type, pronouns, attraction, pregnancy, traits, zodiac sign, lifetime wish and favorites.\n\nThe window only reads the Sim: nothing is changed. Edit in CAS opens the Sim in Create-a-Sim.\n\nIt works for every human Sim, not for pets."
            }),
            new GuideTopic("Favorites", "Favorites", new string[]
            {
                "Mark a favorite\n\nOpen the BetterCAS menu (the round button at the bottom right), choose Favorites, click Options and switch on \"Show a heart on each picture of the catalogs\".\n\nIn Clothing, Hair and Makeup, every picture then has a small heart. Click it: the heart fills and the item is a favorite. Click it again to take the item out.",
                "The Favorites window\n\nIt shows the pictures of your favorites. Click pictures to select them, then a button:\n\n- Wear puts them on your Sim.\n- Move puts them in a folder.\n- Name gives a favorite a name, shown under its picture.\n- Remove takes them out of the favorites.\n\nType in Search to find a favorite by its name.",
                "Folders and options\n\nThe list on the left holds your folders. \"+ New folder\" makes one; click a folder to open it. Rename, Move up and Delete appear under the open folder. A new favorite goes into the open folder.\n\nOptions:\n- Favorites first puts your favorites at the start of the catalogs.\n- Favorites only makes the catalogs show only the favorites of the open folder. A catalog with none of them still shows everything.\n\nYour favorites are saved with your game."
            }),
            new GuideTopic("Options", "CAS options", new string[]
            {
                "Open the BetterCAS menu (the round button at the bottom right) and choose CAS options. Check the options to switch, then confirm. Your choices are kept for all your games.\n\nSome options have their own topic here. The others:\n\n- Show custom content: when it is off, all your custom content leaves the catalogs.\n- Pack icons on the pictures: the small icon of the pack an item comes from.\n- Face slider values next to their names: the number after the name of each slider."
            })
        };
    }

    // EA's lessons window with the BetterCAS topics.
    internal sealed class BetterCASGuideDialog : ModalDialog
    {
        // Control IDs of EA's TutorialetteDialog and TutorialetteEntry layouts.
        private const uint CloseButtonId = 0x00000002U;
        private const uint TitleTextId = 0x00000003U;
        private const uint PageNumberTextId = 0x00000004U;
        private const uint NextButtonId = 0x00000005U;
        private const uint PreviousButtonId = 0x00000006U;
        private const uint PagerId = 0x00000007U;
        private const uint PictureId = 0x00000008U;
        private const uint BodyTextId = 0x00000009U;
        private const uint TopicGridId = 0x00000010U;
        private const uint EntryNameId = 0xC0000011U;
        private const uint EntryStripeId = 0xC0000012U;

        // BetterCAS text of the pages (BetterCASGuideText LAYO): EA's body text is centered,
        // made for one or two lines under a picture; the guide's pages read better left and
        // top aligned. Same font as EA's text; its color is copied from EA's text at runtime.
        private const string GuideTextLayout = "BetterCASGuideText";
        private const uint GuideTextId = 0x0BCA2601U;

        private Text mTitle;
        private Text mBody;          // EA's body text (used only if the BetterCAS text is missing)
        private Text mText;          // BetterCAS text
        private WindowBase mTextRoot;
        private Text mPageNumber;
        private Button mNext;
        private Button mPrevious;
        private Button mClose;
        private WindowBase mPager;
        private Window mPicture;
        private WindowBase mPictureFrame;
        private WindowBase mTextFrame;
        private ItemGrid mGrid;
        private bool mReady;

        private int mTopic;
        private int mPage;

        // Windows placed for the text-only pages, and their places.
        private WindowBase[] mMoved;
        private Rect[] mTextAreas;

        private BetterCASGuideDialog(int topic)
            : base("TutorialetteDialog", 2, true, ModalDialog.PauseMode.PauseSimulator, "Tutorialette", true, UICategory.Dialogs)
        {
            mTopic = topic;
            try
            {
                Build();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASGuide.GuideTopic", bcError);
                mReady = false;
            }
        }

        // mReady stays false if anything is missing: Run then disposes the window.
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
            mPageNumber = mModalDialogWindow.GetChildByID(PageNumberTextId, true) as Text;
            mNext = mModalDialogWindow.GetChildByID(NextButtonId, true) as Button;
            mPrevious = mModalDialogWindow.GetChildByID(PreviousButtonId, true) as Button;
            mClose = mModalDialogWindow.GetChildByID(CloseButtonId, true) as Button;
            mPager = mModalDialogWindow.GetChildByID(PagerId, true);
            mPicture = mModalDialogWindow.GetChildByID(PictureId, true) as Window;
            mGrid = mModalDialogWindow.GetChildByID(TopicGridId, true) as ItemGrid;
            if (mTitle == null || mBody == null || mGrid == null)
            {
                return;
            }
            mPictureFrame = mPicture != null ? mPicture.Parent : null;
            mTextFrame = FindTextFrame();
            LoadGuideText();
            PrepareAreas();

            if (!FillTopics())
            {
                return;
            }

            if (mNext != null)
            {
                mNext.Click += OnNextClick;
            }
            if (mPrevious != null)
            {
                mPrevious.Click += OnPreviousClick;
            }
            if (mClose != null)
            {
                mClose.Click += OnCloseClick;
            }
            mGrid.ItemClicked += OnTopicClicked;
            // EA's layout places some windows again once the window opens: the areas
            // are checked on every frame while the guide is open (a few comparisons).
            mModalDialogWindow.Tick += OnDialogTick;

            UpdatePage();
            OkayID = CloseButtonId;
            SelectedID = CloseButtonId;
            mModalDialogWindow.Visible = true;
            mReady = true;
        }

        // True when the window was shown; false when it could not load.
        internal static bool Run(int topic)
        {
            if (!ModalDialog.EnableModalDialogs)
            {
                return true;
            }
            BetterCASGuideDialog dialog = null;
            try
            {
                dialog = new BetterCASGuideDialog(topic);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASGuide.Run", bcError);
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
                        BetterCASLog.Error("BetterCASGuide.Run", bcError);
                    }
                }
                return false;
            }
            dialog.StartModal();
            return true;
        }

        // The BetterCAS text replaces EA's body text. If its LAYO is missing, EA's text
        // stays (centered).
        private void LoadGuideText()
        {
            try
            {
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(GuideTextLayout, 0U));
                WindowBase root = layout != null ? layout.GetWindowByExportID(1) : null;
                Text text = root != null ? root.GetChildByID(GuideTextId, true) as Text : null;
                if (text == null)
                {
                    return;
                }
                mModalDialogWindow.AddChild(root);
                text.TextColor = mBody.TextColor;
                mTextRoot = root;
                mText = text;
                mBody.Visible = false;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASGuide.LoadGuideText", bcError);
                mTextRoot = null;
                mText = null;
            }
        }

        // One EA row per topic; the row's tag is the topic number.
        private bool FillTopics()
        {
            ResourceKey entryKey = ResourceKey.CreateUILayoutKey("TutorialetteEntry", 0U);
            for (int i = 0; i < BetterCASGuide.TopicCount; i++)
            {
                Layout layout = UIManager.LoadLayout(entryKey);
                WindowBase entry = layout != null ? layout.GetWindowByExportID(1) : null;
                if (entry == null)
                {
                    return false;
                }
                Text name = entry.GetChildByID(EntryNameId, true) as Text;
                if (name != null)
                {
                    name.Caption = BetterCASGuide.Title(i);
                }
                // EA's alternate row stripes.
                if (i % 2 == 0)
                {
                    WindowBase stripe = entry.GetChildByID(EntryStripeId, true);
                    if (stripe != null)
                    {
                        stripe.Visible = false;
                    }
                }
                mGrid.AddItem(new ItemGridCellItem(entry, i));
            }
            mGrid.SelectedItem = mTopic;
            mGrid.ShowSelectedItem(true);
            return true;
        }

        private void UpdatePage()
        {
            int count = BetterCASGuide.PageCount(mTopic);
            if (mPage >= count)
            {
                mPage = count - 1;
            }
            if (mPage < 0)
            {
                mPage = 0;
            }

            ApplyAreas();
            mTitle.Caption = BetterCASGuide.Title(mTopic);
            Text body = mText != null ? mText : mBody;
            body.Caption = BetterCASGuide.Page(mTopic, mPage);

            if (mPager != null)
            {
                mPager.Visible = count > 1;
            }
            if (mPageNumber != null)
            {
                mPageNumber.Caption = (mPage + 1) + "/" + count;
            }
            if (mNext != null)
            {
                mNext.Visible = mPage < count - 1;
            }
            if (mPrevious != null)
            {
                mPrevious.Visible = mPage > 0;
            }
        }

        // ---------------------------------------------------------------- layout
        //
        // Areas of the dialog's own windows are in the dialog's coordinates. A window that
        // EA anchors to the dialog's edges (SimpleLayout, like the body text) keeps its right
        // and bottom edges as distances from the dialog's right and bottom edges: negative
        // values, for example "301,331,-88,-55". DialogArea gives the real rectangle and
        // StoredArea turns a real rectangle back into what such a window expects.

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

        // EA's text box (a plain window without an ID) is the one under the body text.
        private WindowBase FindTextFrame()
        {
            Vector2 center = DialogArea(mBody).Center();
            for (uint i = 0; i < 64U; i++)
            {
                WindowBase child = null;
                try
                {
                    child = mModalDialogWindow.GetChildByIndex(i);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASGuide.FindTextFrame", bcError);
                    break;
                }
                if (child == null)
                {
                    break;
                }
                if (child.ID != 0U || child == mBody || child == mPictureFrame)
                {
                    continue;
                }
                if (DialogArea(child).Contains(center))
                {
                    return child;
                }
            }
            return null;
        }

        // The pages are text only: the text box takes the place of EA's picture frame
        // (hidden) and the space under it, the arrows go on one row under the text box
        // (same left and right edges as the picture frame). EA's page number is
        // right-aligned: it ends just left of ">".
        private void PrepareAreas()
        {
            if (mPictureFrame == null || mTextFrame == null || mPager == null
                || mPrevious == null || mNext == null || mPageNumber == null)
            {
                if (mText != null)
                {
                    // Nothing can move: the BetterCAS text simply takes EA's body text place.
                    Rect place = DialogArea(mBody);
                    mTextRoot.Area = place;
                    mText.Area = Local(place);
                }
                return;
            }
            Rect frame = DialogArea(mPictureFrame);
            Rect box = DialogArea(mTextFrame);
            Rect previous = mPrevious.Area;
            Rect next = mNext.Area;
            Rect number = mPageNumber.Area;
            Vector2 pager = mPager.Area.TopLeft;   // the pager's children are placed relative to it

            float left = frame.TopLeft.x;
            float right = frame.BottomRight.x;
            float top = frame.TopLeft.y;
            float buttonHeight = previous.Height;
            float gap = (float)Math.Round(buttonHeight / 4f);
            float rowBottom = box.BottomRight.y;
            float rowTop = rowBottom - buttonHeight;
            float middleY = (rowTop + rowBottom) / 2f;
            float numberRight = right - next.Width - gap;
            Rect textBox = new Rect(left, top, right, rowTop - gap);

            Rect previousRow = new Rect(left - pager.x, rowTop - pager.y,
                left + previous.Width - pager.x, rowBottom - pager.y);
            Rect nextRow = new Rect(right - next.Width - pager.x, rowTop - pager.y,
                right - pager.x, rowBottom - pager.y);
            Rect numberRow = new Rect(numberRight - number.Width - pager.x, middleY - number.Height / 2f - pager.y,
                numberRight - pager.x, middleY + number.Height / 2f - pager.y);

            if (mText != null)
            {
                Rect fullText = Inset(textBox, gap * 2f, gap * 2f);
                mMoved = new WindowBase[] { mTextFrame, mTextRoot, mText, mPrevious, mNext, mPageNumber };
                mTextAreas = new Rect[] { StoredArea(textBox, mTextFrame.Area), fullText, Local(fullText),
                    previousRow, nextRow, numberRow };
            }
            else
            {
                Rect body = mBody.Area;
                mMoved = new WindowBase[] { mTextFrame, mBody, mPrevious, mNext, mPageNumber };
                mTextAreas = new Rect[] { StoredArea(textBox, mTextFrame.Area), StoredArea(Inset(textBox, gap, gap), body),
                    previousRow, nextRow, numberRow };
            }
        }

        private void ApplyAreas()
        {
            if (mPictureFrame != null && mPictureFrame.Visible)
            {
                mPictureFrame.Visible = false;
            }
            if (mMoved == null)
            {
                return;
            }
            for (int i = 0; i < mMoved.Length; i++)
            {
                if (mMoved[i].Area != mTextAreas[i])
                {
                    mMoved[i].Area = mTextAreas[i];
                }
            }
        }

        // ---------------------------------------------------------------- events

        private void OnDialogTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                ApplyAreas();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASGuide.OnDialogTick", bcError);
            }
        }

        private void OnTopicClicked(ItemGrid sender, ItemGridCellClickEvent args)
        {
            if (!(args.mTag is int))
            {
                return;
            }
            Audio.StartSound("ui_tertiary_button");
            mTopic = (int)args.mTag;
            mPage = 0;
            UpdatePage();
        }

        private void OnNextClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            mPage++;
            UpdatePage();
            args.Handled = true;
        }

        private void OnPreviousClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            mPage--;
            UpdatePage();
            args.Handled = true;
        }

        private void OnCloseClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            EndDialog(args.ButtonID);
        }

        protected override bool OnEnd(uint endID)
        {
            Unbind();
            return true;
        }

        private void Unbind()
        {
            if (mNext != null)
            {
                mNext.Click -= OnNextClick;
            }
            if (mPrevious != null)
            {
                mPrevious.Click -= OnPreviousClick;
            }
            if (mClose != null)
            {
                mClose.Click -= OnCloseClick;
            }
            if (mGrid != null)
            {
                mGrid.ItemClicked -= OnTopicClicked;
            }
            if (mModalDialogWindow != null)
            {
                mModalDialogWindow.Tick -= OnDialogTick;
            }
        }
    }
}
