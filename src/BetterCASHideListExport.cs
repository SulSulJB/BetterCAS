// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;

namespace BetterCAS
{
    /*
     * HideList export: writes the list of hidden items to an XML file so the player
     * can find out WHICH custom content file an item comes from.
     *
     * One <Item> per hidden item, in the order they were hidden (the last one is the
     * most recent). Each item has its resource key (type / group / instance), the
     * internal name of the part, the pack it belongs to and, when known, its CAS
     * details (body type, ages, genders, species, outfit categories).
     *
     * The details come from the CASPart, which is only available while the CAS
     * catalogs list their items (see BetterCASHideListData.ObserveCatalogPart). An item
     * hidden in an earlier session is written with its key and name only.
     *
     * The file is created with the game's own export functions (the game does not let a
     * script open files itself): Simulator.CreateExportFile gives a file handle and the
     * path of a NEW file each time, and the text is appended in pieces ended by a zero
     * character (the way the game's own exports do it). So:
     *   - a file is made only when the player asks for it (the "XML" button of the
     *     HideList window, two clicks) and each request makes a new file;
     *   - the text is pure ASCII (other characters are written as &#x..; references),
     *     whatever encoding the game uses to write the file.
     *
     * Nothing here may ever stop the game or the hiding: everything is protected.
     */
    internal static class BetterCASHideListExport
    {
        private const string FilePrefix = "BetterCAS_HiddenItems";
        private const int ChunkSize = 8000;   // the game's own exports use an 8192-char buffer

        private static readonly OutfitCategories[] sCategories = new OutfitCategories[]
        {
            OutfitCategories.Naked,
            OutfitCategories.Everyday,
            OutfitCategories.Formalwear,
            OutfitCategories.Sleepwear,
            OutfitCategories.Swimwear,
            OutfitCategories.Athletic,
            OutfitCategories.Singed,
            OutfitCategories.MartialArts,
            OutfitCategories.Career,
            OutfitCategories.AuxCareer,
            OutfitCategories.Makeover,
            OutfitCategories.SkinnyDippingTowel,
            OutfitCategories.Racing,
            OutfitCategories.Jumping,
            OutfitCategories.Bridle,
            OutfitCategories.Massage,
            OutfitCategories.ChildImagination,
            OutfitCategories.Special,
            OutfitCategories.Outerwear,
            OutfitCategories.Supernatural
        };

        private static readonly OutfitCategoriesExtended[] sExtended = new OutfitCategoriesExtended[]
        {
            OutfitCategoriesExtended.ValidForMaternity,
            OutfitCategoriesExtended.ValidForRandom,
            OutfitCategoriesExtended.IsHat,
            OutfitCategoriesExtended.IsRevealing,
            OutfitCategoriesExtended.IsHiddenInCAS
        };

        // ================================================================ the button

        // The "XML" button asks with two clicks, and answers with a notification: no dialog is
        // opened from inside the HideList window (it is itself a modal window).
        //   1st click: a notification asks "generate a file?" and the button shows "XML ?";
        //   2nd click (within 15 seconds): the file is made, a notification tells where.
        private const int ConfirmMs = 15000;
        private static int sArmedAt;   // tick of the first click; 0 = not waiting

        internal static bool Armed
        {
            get
            {
                return sArmedAt != 0 && unchecked(System.Environment.TickCount - sArmedAt) < ConfirmMs;
            }
        }

        // The caption of the "XML" button: "XML ?" while it waits for the second click.
        internal static string Caption
        {
            get { return Armed ? "XML ?" : "XML"; }
        }

        // Called when a window with the button opens: a first click made in a window
        // closed since then must not count as the confirmation in this one.
        internal static void Disarm()
        {
            sArmedAt = 0;
        }

        // Called by the "XML" button. Nothing here may raise an error.
        internal static void OnButton()
        {
            try
            {
                if (!Armed)
                {
                    sArmedAt = System.Environment.TickCount;
                    if (sArmedAt == 0)
                    {
                        sArmedAt = 1;
                    }
                    Notify(BetterCASText.Get("BetterCAS/HideListExport:Ask",
                        "Generate a file listing your hidden items? Click XML again to confirm."));
                    return;
                }

                sArmedAt = 0;
                string path;
                if (!Save(out path))
                {
                    Notify(BetterCASText.Get("BetterCAS/HideListExport:Failed",
                        "The file could not be created."));
                }
                else if (path.Length > 0)
                {
                    Notify(BetterCASText.Format("BetterCAS/HideListExport:Saved",
                        "Hidden items list saved to: [0]", path));
                }
                else
                {
                    Notify(BetterCASText.Get("BetterCAS/HideListExport:SavedNoPath",
                        "Hidden items list saved. Look in Documents\\Electronic Arts\\The Sims 3 (BetterCAS_HiddenItems...)."));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListExport.OnButton", bcError);
            }
        }

        private static void Notify(string text)
        {
            try
            {
                StyledNotification.Show(new StyledNotification.Format(text,
                    StyledNotification.NotificationStyle.kGameMessagePositive));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListExport.Notify", bcError);
            }
        }

        // ================================================================ the file

        // Saves the list now. True if a file was written; path = where (may be empty if the
        // game did not tell). Never throws.
        internal static bool Save(out string path)
        {
            path = string.Empty;
            try
            {
                string text = Build();
                uint handle = 0;
                string where = Simulator.CreateExportFile(ref handle, FilePrefix);
                if (handle == 0)
                {
                    return false;
                }
                // The file is closed once written, as the game's own XML exports do
                // (CustomXmlWriter.WriteEndDocument): an open handle would keep the file
                // locked and unfinished on disk until the game quits.
                try
                {
                    if (!Append(handle, text))
                    {
                        return false;
                    }
                }
                finally
                {
                    try
                    {
                        Simulator.CloseScriptErrorFile(handle);
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("BetterCASHideListExport.Save close", bcError);
                    }
                }
                path = where != null ? where : string.Empty;
                return true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListExport.Save", bcError);
                return false;
            }
        }

        // The game reads a zero-ended character array: the text goes in pieces, each ended by '\0'.
        private static bool Append(uint handle, string text)
        {
            char[] chunk = new char[ChunkSize + 1];
            int position = 0;
            while (position < text.Length)
            {
                int count = Math.Min(ChunkSize, text.Length - position);
                text.CopyTo(position, chunk, 0, count);
                chunk[count] = (char)0;
                if (!Simulator.AppendToScriptErrorFile(handle, chunk))
                {
                    return false;
                }
                position += count;
            }
            return true;
        }

        private static string Build()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            List<ResourceKey> keys = BetterCASHideListData.HiddenKeys;
            List<int> packs = BetterCASHideListData.HiddenPacks;

            sb.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n");
            sb.Append("<!-- BetterCAS: items hidden with the HideList. The last Item is the most recently hidden one. -->\r\n");
            sb.Append("<!-- Name = internal name of the CAS part. Details (bodyType, ages...) appear once the matching CAS catalog has been opened. -->\r\n");
            sb.Append("<BetterCASHiddenItems count=\"" + keys.Count + "\">\r\n");

            for (int i = 0; i < keys.Count; i++)
            {
                AppendItem(sb, i + 1, keys[i]);
            }
            foreach (int pack in packs)
            {
                sb.Append("  <HiddenPack id=\"" + pack + "\" code=\"" + Escape(PackCode(pack)) + "\" />\r\n");
            }

            sb.Append("</BetterCASHiddenItems>\r\n");
            return sb.ToString();
        }

        private static void AppendItem(System.Text.StringBuilder sb, int index, ResourceKey key)
        {
            sb.Append("  <Item index=\"" + index + "\"");
            AddAttribute(sb, "name", NameOf(key));
            AddAttribute(sb, "instance", "0x" + key.InstanceId.ToString("X16"));
            AddAttribute(sb, "group", "0x" + key.GroupId.ToString("X8"));
            AddAttribute(sb, "type", "0x" + key.TypeId.ToString("X8"));
            AddAttribute(sb, "pack", PackCode(BetterCASHideListData.PackOf(key)));

            CASPart part;
            if (BetterCASHideListData.TryGetCachedPart(key, out part))
            {
                AddAttribute(sb, "tab", TabName(BetterCASHideListData.TabOf(part.BodyType)));
                AddAttribute(sb, "bodyType", part.BodyType.ToString());
                AddAttribute(sb, "ages", AgesOf(part.Age));
                AddAttribute(sb, "genders", GendersOf(part.Gender));
                AddAttribute(sb, "species", SpeciesOf(part.Species));
                AddAttribute(sb, "categories", CategoriesOf(part.CategoryFlags));
                AddAttribute(sb, "extended", ExtendedOf(part.CategoryFlags));
                AddAttribute(sb, "botPart", IsBot(part) ? "True" : "False");
            }
            sb.Append(" />\r\n");
        }

        // ================================================================ values

        private static string NameOf(ResourceKey key)
        {
            try
            {
                string name = CASUtils.PartDataGetName(key);
                return name != null ? name : string.Empty;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListExport.NameOf", bcError);
                return string.Empty;
            }
        }

        private static bool IsBot(CASPart part)
        {
            try
            {
                return Sims3.Gameplay.CAS.OutfitUtils.IsBotPart(part);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListExport.IsBot", bcError);
                return false;
            }
        }

        // Neutral codes (not translated), the same ones the game uses internally.
        private static string PackCode(int pack)
        {
            if (pack == BetterCASHideListData.PackStore)
            {
                return "Store";
            }
            if (pack == BetterCASHideListData.PackCustom)
            {
                return "Custom";
            }
            if (pack < 0)
            {
                return "Unknown";
            }
            try
            {
                return ((ProductVersion)pack).ToString();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASHideListExport.PackCode", bcError);
                return pack.ToString();
            }
        }

        private static string TabName(int tab)
        {
            switch (tab)
            {
                case BetterCASHideListData.TabHair:
                    return "Hair";
                case BetterCASHideListData.TabMakeup:
                    return "Makeup";
                case BetterCASHideListData.TabTattoo:
                    return "Tattoo";
                default:
                    return "Clothing";
            }
        }

        private static string AgesOf(CASAgeGenderFlags flags)
        {
            List<string> names = new List<string>();
            AddIf(names, flags, CASAgeGenderFlags.Baby, "Baby");
            AddIf(names, flags, CASAgeGenderFlags.Toddler, "Toddler");
            AddIf(names, flags, CASAgeGenderFlags.Child, "Child");
            AddIf(names, flags, CASAgeGenderFlags.Teen, "Teen");
            AddIf(names, flags, CASAgeGenderFlags.YoungAdult, "YoungAdult");
            AddIf(names, flags, CASAgeGenderFlags.Adult, "Adult");
            AddIf(names, flags, CASAgeGenderFlags.Elder, "Elder");
            return string.Join(", ", names.ToArray());
        }

        private static string GendersOf(CASAgeGenderFlags flags)
        {
            List<string> names = new List<string>();
            AddIf(names, flags, CASAgeGenderFlags.Male, "Male");
            AddIf(names, flags, CASAgeGenderFlags.Female, "Female");
            return string.Join(", ", names.ToArray());
        }

        private static void AddIf(List<string> names, CASAgeGenderFlags flags, CASAgeGenderFlags bit, string name)
        {
            if ((flags & bit) != CASAgeGenderFlags.None)
            {
                names.Add(name);
            }
        }

        // Species are values, not single bits: compare the whole value.
        private static string SpeciesOf(CASAgeGenderFlags species)
        {
            return species.ToString();
        }

        private static string CategoriesOf(uint flags)
        {
            List<string> names = new List<string>();
            foreach (OutfitCategories category in sCategories)
            {
                if ((flags & (uint)category) != 0)
                {
                    names.Add(category.ToString());
                }
            }
            return string.Join(", ", names.ToArray());
        }

        private static string ExtendedOf(uint flags)
        {
            List<string> names = new List<string>();
            foreach (OutfitCategoriesExtended extended in sExtended)
            {
                if ((flags & (uint)extended) != 0)
                {
                    names.Add(extended.ToString());
                }
            }
            return string.Join(", ", names.ToArray());
        }

        // ================================================================ XML text

        private static void AddAttribute(System.Text.StringBuilder sb, string name, string value)
        {
            sb.Append(" " + name + "=\"" + Escape(value) + "\"");
        }

        // Pure ASCII: anything else becomes a character reference.
        private static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            System.Text.StringBuilder sb = new System.Text.StringBuilder(text.Length + 8);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                switch (c)
                {
                    case '&':
                        sb.Append("&amp;");
                        break;
                    case '<':
                        sb.Append("&lt;");
                        break;
                    case '>':
                        sb.Append("&gt;");
                        break;
                    case '"':
                        sb.Append("&quot;");
                        break;
                    case '\'':
                        sb.Append("&apos;");
                        break;
                    default:
                        if (c >= ' ' && c < (char)127)
                        {
                            sb.Append(c);
                        }
                        else if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                        {
                            sb.Append("&#x" + char.ConvertToUtf32(c, text[i + 1]).ToString("X") + ";");
                            i++;
                        }
                        else if (c >= (char)160 && !char.IsSurrogate(c) && c != (char)0xFFFE && c != (char)0xFFFF)
                        {
                            sb.Append("&#x" + ((int)c).ToString("X") + ";");
                        }
                        // else: control characters and lone surrogates are not allowed in XML
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
