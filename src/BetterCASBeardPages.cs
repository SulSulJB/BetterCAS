// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * Beard: the beards in pages, with the pager and the two size buttons, like Eyebrows.
     *
     * This is the Beard part of BetterCASFacePanels (same class, in its own file): the
     * pager, the sizes, the white panel behind (EA's Physical panel, shared with Hair
     * and Eyebrows) and the leaving of the panel are the ones of Eyebrows, in
     * BetterCASFacePanels.cs. Only what is the Beard panel's own is here.
     *
     *   - EA's CASBeard.PopulateTypesGrid is replaced by the same steps, for one page, run
     *     just after the panel's Init (see FillBeard): the "no beard" tile first, then the
     *     beards. Each tile is still made by EA's own
     *     AddBeardTypeGridItem. The page of the beard the Sim wears is the one shown first.
     *   - The star of the panel (custom content only). EA's star only filters the colors;
     *     BetterCAS made it filter the beards too (CASBeardBodyHairCustomFilterBridge), by
     *     taking tiles out of the grid. With pages that would only filter the page on
     *     screen: here the star filters the list before it is cut in pages. The "no beard"
     *     tile always stays.
     *   - EA's CASBeard.OnUndoRedo looked for the worn beard among the tiles of the grid:
     *     with pages it may be on another page. It is replaced by the same steps, and the
     *     page of the worn beard is shown.
     *   - EA puts the star just over the top right corner of the grid. The "items per row"
     *     arrow of BetterCAS, left of the X, came 3 pixels over it. The star is moved to
     *     the same row: star, arrow, X. It follows the X, so also a wider grid.
     *
     * The pager row and the "items per row" arrow are in BetterCAS's CASBeard layout, as in
     * CASEyebrows. A CASBeard layout without them (another skin) gets the pager from the
     * small layout "BetterCASFacePager".
     *
     * An error in here never stops the panel: EA's full list is shown instead.
     */
    internal static partial class BetterCASFacePanels
    {
        private const BodyTypes BeardType = (BodyTypes)16;   // EA: beard
        private const int BeardPageKey = -2;                 // its page in sPages
        private const uint PhysicalEyebrowsTabId = 0x05DB9C09U;
        private const uint BeardStarId = 0x05DBB90FU;        // EA: the custom content star of the Beard panel

        private static readonly FieldInfo BeardGridField = typeof(CASBeard).GetField("mBeardTypesGrid", InstanceFlags);
        private static readonly FieldInfo BeardPartsField = typeof(CASBeard).GetField("mPartsList", InstanceFlags);
        private static readonly FieldInfo BeardInvalidField = typeof(CASBeard).GetField("mInvalidCASPart", InstanceFlags);
        private static readonly FieldInfo BeardStarField = typeof(CASBeard).GetField("mSortButton", InstanceFlags);
        private static readonly FieldInfo BeardAdvancedField = typeof(CASBeard).GetField("mAdvancedButton", InstanceFlags);
        private static readonly FieldInfo BeardUseHairColorField = typeof(CASBeard).GetField("mUseHairColorButton", InstanceFlags);
        private static readonly MethodInfo BeardAddItemMethod = typeof(CASBeard).GetMethod("AddBeardTypeGridItem", InstanceFlags);

        private sealed partial class Context
        {
            public bool Beard;               // the Beard panel (Brows is set too: a panel of Physical)
            public CASBeard BeardPanel;
            public List<CASPart> BeardList;  // "no beard" first, then the beards
            public WindowBase BeardStar;     // EA's custom content star of the panel
        }

        // ================================================================ EA's loop

        // Replaces EA's CASBeard.PopulateTypesGrid. EA calls it in the middle of the panel's
        // Init, before the panel has its place and before the panel behind is the right
        // one: the list is made just after, the way EA itself lists the eyebrows
        // (CASEyebrows.PopulateOneShot).
        internal static void FillBeard(CASBeard panel)
        {
            try
            {
                Simulator.AddObject(new OneShotFunctionTask(delegate
                {
                    try
                    {
                        if (panel != null && !panel.Disposed)
                        {
                            FillBeardNow(panel);
                        }
                    }
                    catch (Exception bcError)
                    {
                        BetterCASLog.Error("BetterCASFacePanels.FillBeard (task)", bcError);
                    }
                }));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.FillBeard", bcError);
                FillBeardNow(panel);
            }
        }

        private static void FillBeardNow(CASBeard panel)
        {
            ICASModel model = Responder.Instance.CASModel;
            ItemGrid grid = (object)BeardGridField != null ? BeardGridField.GetValue(panel) as ItemGrid : null;
            if (model == null || grid == null)
            {
                return;
            }
            grid.Clear();

            CASPart invalid = InvalidBeard(panel);
            CASPart worn = WornBeard(model, invalid);

            bool paged = false;
            try
            {
                paged = Enabled && (object)BeardAddItemMethod != null && !BetterCASPetCatalog.IsPetSession();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.FillBeard", bcError);
            }

            int wornIndex;
            List<CASPart> list;
            try
            {
                list = BeardEntries(panel, model, invalid, worn, paged && BeardStarOn(panel), out wornIndex);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.FillBeard (list)", bcError);
                return;
            }

            if (paged)
            {
                try
                {
                    Context context = Bind(panel, grid, null, null, true);
                    if (context != null)
                    {
                        if (!context.Beard)
                        {
                            context.Beard = true;
                            BindBeardExtras(context, panel);   // before anything is resized
                        }
                        context.BeardPanel = panel;
                        context.BeardList = list;
                        if (wornIndex >= 0)
                        {
                            context.JumpTo = wornIndex;   // open on the page of the beard in use
                        }
                        else
                        {
                            sPages[BeardPageKey] = 0;     // the worn beard is filtered out: first page
                        }
                        ShowPage(context);
                        SetBeardAdvanced(panel, worn.Key != invalid.Key);
                        return;
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASFacePanels.FillBeard", bcError);
                }
            }

            // EA's full list.
            try
            {
                grid.Clear();
                AddBeards(panel, grid, list, 0, list.Count);
                if (wornIndex >= 0)
                {
                    grid.SelectedItem = wornIndex;
                }
                SetBeardAdvanced(panel, worn.Key != invalid.Key);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.FillBeard (full list)", bcError);
            }
        }

        // EA keeps an "invalid" part in the panel: it stands for "no beard".
        private static CASPart InvalidBeard(CASBeard panel)
        {
            object boxed = (object)BeardInvalidField != null ? BeardInvalidField.GetValue(panel) : null;
            return boxed is CASPart ? (CASPart)boxed : default(CASPart);
        }

        // EA's CASBeard.GetWornPart.
        private static CASPart WornBeard(ICASModel model, CASPart invalid)
        {
            List<CASPart> worn = model.GetWornParts(BeardType);
            return worn != null && worn.Count > 0 ? worn[0] : invalid;
        }

        // The list EA goes through: "no beard", then the beards of the panel (EA loaded
        // them in mPartsList). customOnly: the star is on. wornIndex: the place of the worn
        // beard in the list (-1: not listed).
        private static List<CASPart> BeardEntries(CASBeard panel, ICASModel model, CASPart invalid, CASPart worn,
            bool customOnly, out int wornIndex)
        {
            wornIndex = -1;
            List<CASPart> list = new List<CASPart>();
            list.Add(invalid);
            if (worn.Key == invalid.Key)
            {
                wornIndex = 0;
            }
            ArrayList parts = (object)BeardPartsField != null ? BeardPartsField.GetValue(panel) as ArrayList : null;
            if (parts == null)
            {
                parts = model.GetVisibleCASParts(BeardType);
            }
            if (parts == null)
            {
                return list;
            }
            foreach (object boxed in parts)
            {
                CASPart part = (CASPart)boxed;
                if (customOnly && !IsCustomBeard(part))
                {
                    continue;
                }
                list.Add(part);
                if (part.Key == worn.Key)
                {
                    wornIndex = list.Count - 1;
                }
            }
            return list;
        }

        // What EA's tile shows with its custom content mark (same two calls as
        // AddBeardTypeGridItem), judged the way EA's star judges the colors.
        private static bool IsCustomBeard(CASPart part)
        {
            try
            {
                uint presetId = CASUtils.PartDataGetPresetId(part.Key, 0U);
                return UIUtils.IsCustomFiltered(UIUtils.GetCASCustomContentType(part.Key, presetId));
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool BeardStarOn(CASBeard panel)
        {
            Button star = (object)BeardStarField != null ? BeardStarField.GetValue(panel) as Button : null;
            return star != null && star.Selected;
        }

        // EA's last step of PopulateTypesGrid: the color button is usable with a beard on.
        private static void SetBeardAdvanced(CASBeard panel, bool hasBeard)
        {
            Button advanced = (object)BeardAdvancedField != null ? BeardAdvancedField.GetValue(panel) as Button : null;
            if (advanced != null)
            {
                advanced.Enabled = hasBeard;
            }
        }

        // The tiles from..to of the list, each made by EA's own CASBeard.AddBeardTypeGridItem.
        private static void AddBeards(CASBeard panel, ItemGrid grid, List<CASPart> list, int from, int to)
        {
            if ((object)BeardAddItemMethod == null || list == null)
            {
                return;
            }
            ResourceKey layoutKey = ResourceKey.CreateUILayoutKey("GenericCasItem", 0U);
            for (int i = from; i < to; i++)
            {
                BetterCASCall.Invoke(BeardAddItemMethod, panel, new object[] { grid, layoutKey, list[i] });
            }
        }

        // The beard in use: highlighted when it is on the page shown.
        private static void SelectCurrentBeard(Context context)
        {
            ICASModel model = Responder.Instance.CASModel;
            if (model == null)
            {
                return;
            }
            CASPart worn = WornBeard(model, InvalidBeard(context.BeardPanel));
            int found = -1;
            int index = 0;
            foreach (ItemGridCellItem item in context.Grid.Items)
            {
                if (item.mTag is CASPart && ((CASPart)item.mTag).Key == worn.Key)
                {
                    found = index;
                    break;
                }
                index++;
            }
            context.Grid.SelectedItem = found;
        }

        // Place in the list of the beard in use (-1: not in the list).
        private static int CurrentBeardIndex(Context context)
        {
            ICASModel model = Responder.Instance.CASModel;
            if (model == null || context.BeardList == null)
            {
                return -1;
            }
            CASPart worn = WornBeard(model, InvalidBeard(context.BeardPanel));
            for (int i = 0; i < context.BeardList.Count; i++)
            {
                if (context.BeardList[i].Key == worn.Key)
                {
                    return i;
                }
            }
            return -1;
        }

        // What the Beard panel has that Eyebrows has not: the custom content star. Called
        // once, when the panel is first seen.
        private static void BindBeardExtras(Context context, CASBeard panel)
        {
            try
            {
                context.BeardStar = context.Root.GetChildByID(BeardStarId, true);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.BindBeardExtras", bcError);
            }
        }

        // The star of the Beard panel: on the row of the X, left of the "items per row"
        // arrow (star, arrow, X), centered on the X's height. Placed from the X itself, so
        // it is right whether the arrow is shown or not, and follows the X when the panel
        // gets wider or takes EA's size back. Called by ApplyGeometry for every panel:
        // does nothing for the others.
        private static void PlaceBeardStar(Context context)
        {
            try
            {
                WindowBase star = context.BeardStar;
                if (!context.Beard || star == null || star.Disposed)
                {
                    return;
                }
                WindowBase host = HostOf(SharedOf(context));
                WindowBase done = host != null ? host.GetChildByID(DoneButtonId, true) : null;
                if (done == null || done.Disposed)
                {
                    return;
                }
                Button arrow = context.ColumnsButton;
                float arrowWidth = arrow != null && !arrow.Disposed ? arrow.Area.Width : star.Area.Width;
                float gap = BCScale.S(ArrowGapDesign);
                Vector2 doneCorner = done.WindowToScreen(new Vector2(0f, 0f));
                Vector2 wanted = new Vector2(
                    (float)Math.Round(doneCorner.x - gap - arrowWidth - gap - star.Area.Width),
                    (float)Math.Round(doneCorner.y + (done.Area.Height - star.Area.Height) * 0.5f));
                Vector2 now = star.WindowToScreen(new Vector2(0f, 0f));
                if (Math.Abs(now.x - wanted.x) > 0.5f || Math.Abs(now.y - wanted.y) > 0.5f)
                {
                    Vector2 position = star.Position;
                    star.Position = new Vector2(position.x + wanted.x - now.x, position.y + wanted.y - now.y);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.PlaceBeardStar", bcError);
            }
        }

        // ================================================================ the star

        // The star of the Beard panel was clicked (called by the custom content bridge,
        // after EA's own click filtered the colors). true: the beards are in pages and were
        // listed again here; false: the caller filters the grid itself, as before.
        internal static bool BeardStarClicked(ItemGrid grid)
        {
            try
            {
                Context context = grid != null ? Find(grid) : null;
                if (context == null || !context.Beard || context.BeardPanel == null)
                {
                    return false;
                }
                FillBeardNow(context.BeardPanel);
                return true;
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.BeardStarClicked", bcError);
                return false;
            }
        }

        // ================================================================ undo / redo

        // Replaces EA's CASBeard.OnUndoRedo: the same steps; the worn beard is looked for in
        // the whole list, not only among the tiles on screen.
        internal static void BeardUndoRedo(CASBeard panel)
        {
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                if (model == null)
                {
                    return;
                }
                Button useHairColor = (object)BeardUseHairColorField != null
                    ? BeardUseHairColorField.GetValue(panel) as Button : null;
                if (useHairColor != null)
                {
                    useHairColor.Selected = model.BeardUsesHairColor;
                    useHairColor.Invalidate();
                }
                CASPart invalid = InvalidBeard(panel);
                CASPart worn = WornBeard(model, invalid);
                SetBeardAdvanced(panel, worn.Key != invalid.Key);

                ItemGrid grid = (object)BeardGridField != null ? BeardGridField.GetValue(panel) as ItemGrid : null;
                if (grid == null)
                {
                    return;
                }
                Context context = Find(grid);
                if (context != null && context.Beard)
                {
                    int index = CurrentBeardIndex(context);
                    int perPage = Math.Max(1, context.ShownColumns * context.ShownRows);
                    if (index >= 0 && index / perPage != PageOf(context))
                    {
                        context.JumpTo = index;
                        ShowPage(context);
                    }
                    else
                    {
                        SelectCurrentBeard(context);
                    }
                    return;
                }

                // EA's loop.
                int place = 0;
                foreach (ItemGridCellItem item in grid.Items)
                {
                    if (item.mTag is CASPart && ((CASPart)item.mTag).Key == worn.Key)
                    {
                        grid.SelectedItem = place;
                        break;
                    }
                    place++;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASFacePanels.BeardUndoRedo", bcError);
            }
        }
    }

    /*
     * Only these two methods: any other method in this class with the name and parameters
     * of an EA CASBeard method would replace it too.
     */
    [TypePatch(typeof(CASBeard))]
    public class CASBeardTypesPatch
    {
        // Replaces EA CASBeard.PopulateTypesGrid.
        private void PopulateTypesGrid()
        {
            BetterCASFacePanels.FillBeard((CASBeard)(object)this);
        }

        // Replaces EA CASBeard.OnUndoRedo.
        private void OnUndoRedo()
        {
            BetterCASFacePanels.BeardUndoRedo((CASBeard)(object)this);
        }
    }
}
