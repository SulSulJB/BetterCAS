// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterCAS
{
    /*
     * A mermaid's scales in Create-a-Sim, as the game's mirror shows them ("Change scale
     * color", Island Paradise): the tail is not shown there either (seen in game), the scales
     * are, on the legs, with the game's own "Scale Colors" panel.
     *
     * The mirror's Create-a-Sim (CASMode.Mermaid) is a Create-a-Sim of its own: its sheet
     * (CASMermaidSheet), its tabs (CASMermaid: scales, top, done) and the panel (CASScales).
     * Here, from the "Scales" button under the type's name of a mermaid:
     *  - the Sim is shown in swimwear (the mirror only works in swimwear) and given the
     *    game's scales if she has none (the "MermaidLegs" part, a Socks part on the legs,
     *    OccultMermaid.CreateColoredScalesOutfit: the colours she has, else the game's);
     *  - the game's tabs and panel are loaded (CASMermaid.Load, CASScales.Load) and the
     *    panel set to the scales (CASScales.SetState, as the tabs do: it finds the CASMermaid
     *    tabs, it needs them), the "Name, age and gender" panel moved out of sight under
     *    it (moved, not hidden: see sBasicsMoved). The tabs'
     *    buttons answer here (EA's handlers taken off: theirs go to the mirror's own states).
     *  - Create-a-Sim's current node is the panel while it shows (it makes itself so, as
     *    the game's other panels): another step asked anywhere (another tab, another Sim,
     *    done) reaches the panel, which closes and hands the step on (UINodeShutdown); here
     *    it goes on to the panel from before, as if the scales had not been there.
     *  - Closed: the colours chosen are kept in the Sim's mermaid data (CASMermaidData:
     *    ScalesColors, and BraTopColors if her top was coloured), from which the game colours
     *    her scales and her tail in the world (BetterCASMermaidOutfits, as the mirror does on
     *    its way out), the scales given here taken off, the outfit from before put back on.
     *
     * Which Create-a-Sim: CASLogic.Instance, made anew for each Create-a-Sim and gone once
     * it has closed (CASController.Singleton is made once for the whole game: it never
     * told one Create-a-Sim from the next). What is left of a Create-a-Sim closed with the
     * panel up is forgotten, never put back into the next one.
     */
    internal static class BetterCASMermaidScales
    {
        private const uint DoneButtonID = 0x0F503440;      // CASMermaid's buttons
        private const uint ScalesTabID = 0x0F503450;
        private const uint TopTabID = 0x0F503451;
        private const int WaitSteps = 600;                 // the game's own steps waited at most

        private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly MethodInfo PanelLoad = typeof(CASScales).GetMethod("Load", StaticFlags, null, Type.EmptyTypes, null);
        private static readonly MethodInfo PanelUnload = typeof(CASScales).GetMethod("Unload", StaticFlags, null, Type.EmptyTypes, null);
        private static readonly FieldInfo PanelField = typeof(CASScales).GetField("gSingleton", StaticFlags);
        private static readonly FieldInfo PanelColorsField = typeof(CASScales).GetField("mColors", InstanceFlags);
        private static readonly FieldInfo PanelPartField = typeof(CASScales).GetField("mCurrentPart", InstanceFlags);
        private static readonly MethodInfo TabsLoad = typeof(CASMermaid).GetMethod("Load", StaticFlags, null, Type.EmptyTypes, null);
        private static readonly MethodInfo TabsUnload = typeof(CASMermaid).GetMethod("Unload", StaticFlags, null, Type.EmptyTypes, null);
        private static readonly FieldInfo TabsField = typeof(CASMermaid).GetField("gSingleton", StaticFlags);
        private static readonly FieldInfo NodeField = typeof(CASController).GetField("mCurrUINode", InstanceFlags);

        private static bool sOpen;
        private static bool sBusy;
        private static bool sClosingHere;          // closed by its own button: nothing to hand on
        private static bool sBroken;
        private static object sSession;            // the Create-a-Sim it was opened in (its CASLogic)
        private static CASScales sPanel;
        private static object sNodeBefore;        // Create-a-Sim's node before (ICASUINode: the game's own)
        private static WindowBase sBasics;
        // The "Name, age and gender" panel moved out of sight while the panel shows. Never
        // hidden: hidden, it fades out and closes itself, and the step it hands on closes
        // Create-a-Sim (seen in game: back to the world, the scales panel left on screen;
        // CASBasics.OnFadeFinished).
        private static bool sBasicsMoved;
        private static Rect sBasicsArea;
        private const float OutOfSight = 5000f;
        private static SimDescription sDesc;       // the Sim whose scales are shown
        private static SimDescription sWorld;      // the Sim of the world it is a copy of, else itself
        private static bool sOnTop;                // the panel on her top, not her scales

        // What was changed to show the scales, put back once closed.
        private sealed class Changes
        {
            internal object Session;               // the Create-a-Sim they were made in
            internal SimDescription Sim;
            internal bool Switched;
            internal OutfitCategories Category;
            internal int Index;
            internal bool Added;
            internal CASPart AddedPart;
            internal bool Replaced;               // a Socks part she wore (custom content)
            internal CASPart ReplacedPart;
            internal string ReplacedPreset;
        }
        private static Changes sChanges;

        private static Color[] sScalesColors;
        private static Color[] sTopColors;

        // The "Scales" button: the panel opened, or closed if it shows.
        internal static void Toggle(WindowBase basics)
        {
            if (sBroken)
            {
                return;
            }
            if (!ReferenceEquals(sSession, CASLogic.Instance) || (sOpen && (sPanel == null || sPanel.Disposed)))
            {
                Forget();   // another Create-a-Sim, or the panel gone: what was left of it is gone
            }
            if (sBusy)
            {
                return;
            }
            if (sOpen)
            {
                Close();
                return;
            }
            if (PanelLoad == null || PanelUnload == null || PanelField == null || TabsLoad == null
                || TabsUnload == null || TabsField == null || NodeField == null)
            {
                sBroken = true;
                BetterCASLog.Error("BetterCASMermaidScales.Toggle", new MissingMemberException("CASScales / CASMermaid"));
                return;
            }
            sBusy = true;
            sSession = CASLogic.Instance;
            sBasics = basics;
            Simulator.AddObject(new OneShotFunctionWithParams(OpenTask, null));
        }

        private static void Forget()
        {
            sOpen = false;
            sBusy = false;
            sClosingHere = false;
            sPanel = null;
            sNodeBefore = null;
            sBasics = null;
            sBasicsMoved = false;
            sDesc = null;
            sWorld = null;
            sChanges = null;   // made in a Create-a-Sim that is gone: nothing to put back
            sSession = null;
        }

        // In the game's own steps (the outfit and the scales are Create-a-Sim's requests).
        private static void OpenTask(object unused)
        {
            bool blocked = false;
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                CASController cas = CASController.Singleton;
                SimDescription desc = model != null ? model.CurrentSimDescription as SimDescription : null;
                if (model == null || cas == null || desc == null || !ReferenceEquals(model, sSession)
                    || model.CurrentOccultType != Sims3.UI.Hud.OccultTypes.Mermaid)
                {
                    return;
                }
                CASPuck.ShowInputBlocker();
                blocked = true;
                WaitIdle(model);

                sDesc = desc;
                sWorld = BetterCASOccultExtras.WorldSimOf(model);
                sChanges = new Changes();
                sChanges.Session = sSession;
                sChanges.Sim = desc;
                sOnTop = false;
                sScalesColors = null;
                sTopColors = null;

                // In swimwear, as the mirror: the scales are on the legs.
                if (model.OutfitCategory != OutfitCategories.Swimwear)
                {
                    sChanges.Category = model.OutfitCategory;
                    sChanges.Index = model.OutfitIndex;
                    sChanges.Switched = true;
                    model.OutfitCategory = OutfitCategories.Swimwear;
                    WaitIdle(model);
                }

                // The game's scales, unless she wears them.
                CASPart scales;
                string preset;
                if (!GameScales(desc, out scales, out preset))
                {
                    return;
                }
                List<CASPart> worn = model.GetWornParts(BodyTypes.Socks);
                if (!Wears(worn, scales))
                {
                    if (worn != null && worn.Count > 0)
                    {
                        sChanges.ReplacedPart = worn[0];
                        sChanges.ReplacedPreset = model.GetDesignPreset(worn[0]);
                        sChanges.Replaced = true;
                    }
                    model.RequestAddCASPart(scales, preset);
                    sChanges.AddedPart = scales;
                    sChanges.Added = true;
                    for (int i = 0; i < WaitSteps && (model.IsProcessing() || !Wears(model.GetWornParts(BodyTypes.Socks), scales)); i++)
                    {
                        Simulator.Sleep(0);
                    }
                    if (!Wears(model.GetWornParts(BodyTypes.Socks), scales))
                    {
                        return;
                    }
                }
                if (!ReferenceEquals(model.CurrentSimDescription, desc) || !ReferenceEquals(CASLogic.Instance, sSession))
                {
                    return;
                }

                // The game's tabs and panel (afresh: a Create-a-Sim closed with them up leaves
                // the old ones named).
                if (TabsField.GetValue(null) != null)
                {
                    BetterCASCall.Invoke(TabsUnload, null, null);
                }
                BetterCASCall.Invoke(TabsLoad, null, null);
                CASMermaid tabs = TabsField.GetValue(null) as CASMermaid;
                if (tabs == null)
                {
                    return;
                }
                Answer(tabs, DoneButtonID, "OnDoneButtonClick", OnDoneClick);
                Answer(tabs, ScalesTabID, "OnNavigationButtonClick", OnScalesTabClick);
                Answer(tabs, TopTabID, "OnNavigationButtonClick", OnTopTabClick);

                if (PanelField.GetValue(null) != null)
                {
                    BetterCASCall.Invoke(PanelUnload, null, null);
                }
                BetterCASCall.Invoke(PanelLoad, null, null);
                sPanel = PanelField.GetValue(null) as CASScales;
                if (sPanel == null)
                {
                    UnloadTabs();
                    return;
                }
                sPanel.UINodeShutdown += OnPanelShutdown;
                sPanel.Tick += OnPanelTick;
                sNodeBefore = NodeField.GetValue(cas);
                MoveBasics(true);
                sOpen = true;
                sPanel.SetState(PanelState(CASPhysicalState.Tail));
                if (!sOpen)
                {
                    return;   // it closed at once (no scales found): put back already
                }
                tabs.Activate(false);
                sPanel.Activate(false);
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMermaidScales.Open", bcError);
                if (sOpen)
                {
                    Close();
                }
            }
            finally
            {
                sBusy = false;
                if (!sOpen)
                {
                    AskPutBack();   // not opened: what was changed to open it goes back
                }
                if (blocked)
                {
                    try
                    {
                        CASPuck.HideInputBlockerWhenReady();
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        // The scales the game gives a mermaid of her age and gender, in her colours if she
        // has some.
        private static bool GameScales(SimDescription desc, out CASPart scales, out string preset)
        {
            scales = new CASPart();
            preset = null;
            SimOutfit outfit = OccultMermaid.CreateColoredScalesOutfit(desc, desc.Age, desc.Gender);
            if (outfit == null || !outfit.IsValid)
            {
                return false;
            }
            foreach (CASPart part in outfit.Parts)
            {
                if (part.BodyType == BodyTypes.Socks)
                {
                    scales = part;
                    preset = outfit.GetPartPreset(part.Key);
                    return true;
                }
            }
            return false;
        }

        private static bool Wears(List<CASPart> worn, CASPart part)
        {
            if (worn == null)
            {
                return false;
            }
            foreach (CASPart one in worn)
            {
                if (one.Key == part.Key)
                {
                    return true;
                }
            }
            return false;
        }

        // A button of the game's tabs: its handler taken off (a delegate is equal to another of
        // the same object and method), this one put on.
        private static void Answer(CASMermaid tabs, uint id, string eaMethod, UIEventHandler<UIButtonClickEventArgs> handler)
        {
            Button button = tabs.GetChildByID(id, true) as Button;
            if (button == null)
            {
                return;
            }
            MethodInfo method = typeof(CASMermaid).GetMethod(eaMethod, InstanceFlags);
            if (method != null)
            {
                button.Click -= (UIEventHandler<UIButtonClickEventArgs>)Delegate.CreateDelegate(
                    typeof(UIEventHandler<UIButtonClickEventArgs>), tabs, method);
            }
            button.Click += handler;
        }

        private static CASState PanelState(CASPhysicalState shown)
        {
            return new CASState(CASTopState.Mermaid, CASMidState.Mermaid, shown, CASClothingState.None);
        }

        // ============================================================ the tabs

        private static void OnDoneClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            Close();
            args.Handled = true;
        }

        private static void OnScalesTabClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                if (sOpen && sPanel != null && sOnTop)
                {
                    KeepColors();
                    sOnTop = false;
                    sPanel.SetState(PanelState(CASPhysicalState.Tail));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMermaidScales.OnScalesTabClick", bcError);
            }
            args.Handled = true;
        }

        // Her top (the game shows the tab to women only): only with one on (the panel would
        // close itself, as the mirror's, and go back to its own summary).
        private static void OnTopTabClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                List<CASPart> tops = model != null ? model.GetWornParts(BodyTypes.UpperBody) : null;
                if (sOpen && sPanel != null && !sOnTop && tops != null && tops.Count > 0)
                {
                    KeepColors();
                    sOnTop = true;
                    sPanel.SetState(PanelState(CASPhysicalState.Body));
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMermaidScales.OnTopTabClick", bcError);
            }
            args.Handled = true;
        }

        // ============================================================ closing

        // By its own button (or the "Scales" one): the panel closes as on the mirror's
        // summary (camera on the whole Sim), nothing handed on.
        internal static void Close()
        {
            if (!sOpen || sPanel == null)
            {
                return;
            }
            try
            {
                sClosingHere = true;
                sPanel.SetState(new CASState(CASTopState.CreateASim, CASMidState.Basics, CASPhysicalState.None,
                    CASClothingState.None));
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMermaidScales.Close", bcError);
                if (sOpen)
                {
                    OnPanelShutdown(CASState.None);   // the panel failed: everything put back here
                }
            }
            finally
            {
                sClosingHere = false;
            }
        }

        // The panel closing (by its own button or a step asked elsewhere): Create-a-Sim as it
        // was, the step handed on to the panel from before.
        private static void OnPanelShutdown(CASState state)
        {
            if (!sOpen)
            {
                return;
            }
            sOpen = false;
            // The node from before only in the Create-a-Sim it belongs to: put into another
            // one, every step went to a panel that is gone (Create-a-Sim stuck).
            object before = ReferenceEquals(CASLogic.Instance, sSession) ? sNodeBefore : null;
            sNodeBefore = null;
            try
            {
                KeepColors();
                SaveColors();
                CASController cas = CASController.Singleton;
                if (cas != null && before != null)
                {
                    NodeField.SetValue(cas, before);
                }
                MoveBasics(false);
                UnloadTabs();
                if (sPanel != null)
                {
                    sPanel.UINodeShutdown -= OnPanelShutdown;
                    sPanel.Tick -= OnPanelTick;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMermaidScales.OnPanelShutdown", bcError);
            }
            sPanel = null;
            AskPutBack();
            // A step asked elsewhere goes on, as without the scales (not the panel's own way
            // back to the mirror's summary: that one is the mirror's).
            if (!sClosingHere && before != null && state.mTopState != CASTopState.Mermaid)
            {
                try
                {
                    MethodInfo setState = before.GetType().GetMethod("SetState", InstanceFlags, null,
                        new Type[] { typeof(CASState) }, null);
                    if (setState != null)
                    {
                        BetterCASCall.Invoke(setState, before, new object[] { state });
                    }
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASMermaidScales.HandOn", bcError);
                }
            }
        }

        private static void MoveBasics(bool away)
        {
            try
            {
                if (sBasics == null)
                {
                    return;
                }
                if (away && !sBasicsMoved)
                {
                    sBasicsArea = sBasics.Area;
                    sBasics.Area = new Rect(sBasicsArea.TopLeft.x - OutOfSight, sBasicsArea.TopLeft.y,
                        sBasicsArea.BottomRight.x - OutOfSight, sBasicsArea.BottomRight.y);
                    sBasicsMoved = true;
                }
                else if (!away && sBasicsMoved)
                {
                    sBasics.Area = sBasicsArea;
                    sBasicsMoved = false;
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMermaidScales.MoveBasics", bcError);
            }
        }

        // While it shows: if Create-a-Sim is gone without closing it (it should close it
        // first), the panel and the tabs go too (seen in game: left on the world's screen).
        private static void OnPanelTick(WindowBase sender, UIEventArgs args)
        {
            CASLogic logic = CASLogic.Instance;
            if (logic != null && ReferenceEquals(logic, sSession))
            {
                return;
            }
            try
            {
                sOpen = false;
                if (sPanel != null)
                {
                    sPanel.UINodeShutdown -= OnPanelShutdown;
                    sPanel.Tick -= OnPanelTick;
                }
                sPanel = null;
                sChanges = null;
                sBasicsMoved = false;
                if (PanelField.GetValue(null) != null)
                {
                    BetterCASCall.Invoke(PanelUnload, null, null);
                }
                UnloadTabs();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMermaidScales.OnPanelTick", bcError);
            }
            Forget();
        }

        // The colours of what the panel shows (its part's, as it keeps them).
        private static void KeepColors()
        {
            if (sPanel == null || PanelColorsField == null || PanelPartField == null)
            {
                return;
            }
            Color[] colors = PanelColorsField.GetValue(sPanel) as Color[];
            if (colors == null || colors.Length == 0)
            {
                return;
            }
            CASPart part = (CASPart)PanelPartField.GetValue(sPanel);
            if (part.BodyType == BodyTypes.Socks)
            {
                sScalesColors = (Color[])colors.Clone();
            }
            else if (part.BodyType == BodyTypes.UpperBody)
            {
                sTopColors = (Color[])colors.Clone();
            }
        }

        // In her mermaid data: her scales and her tail are made from them in the world.
        private static void SaveColors()
        {
            CASMermaidData data = sDesc != null ? sDesc.SupernaturalData as CASMermaidData : null;
            if (data == null)
            {
                return;
            }
            BetterCASMermaidOutfits.Save(sWorld, data, sScalesColors, sTopColors);
        }

        private static void UnloadTabs()
        {
            if (TabsField != null && TabsField.GetValue(null) != null)
            {
                BetterCASCall.Invoke(TabsUnload, null, null);
            }
        }

        // ============================================================ putting back

        private static void AskPutBack()
        {
            Changes changes = sChanges;
            sChanges = null;   // once
            if (changes != null && (changes.Switched || changes.Added))
            {
                Simulator.AddObject(new OneShotFunctionWithParams(PutBackTask, changes));
            }
        }

        // The scales given taken off (the game gives a mermaid hers in the world), the outfit
        // from before on again. Only on the same Sim, Create-a-Sim still up (another Sim
        // chosen, or Create-a-Sim closed: she keeps them on her swimwear, as a mermaid has).
        private static void PutBackTask(object param)
        {
            Changes changes = param as Changes;
            if (changes == null)
            {
                return;
            }
            try
            {
                ICASModel model = Responder.Instance.CASModel;
                if (model == null || !ReferenceEquals(model, changes.Session))
                {
                    return;
                }
                WaitIdle(model);
                if (!ReferenceEquals(CASLogic.Instance, changes.Session) || !ReferenceEquals(model.CurrentSimDescription, changes.Sim))
                {
                    return;
                }
                if (changes.Added && model.OutfitCategory == OutfitCategories.Swimwear)
                {
                    model.RequestRemoveCASPart(changes.AddedPart);
                    WaitIdle(model);
                    if (changes.Replaced)
                    {
                        model.RequestAddCASPart(changes.ReplacedPart, changes.ReplacedPreset);
                        WaitIdle(model);
                    }
                }
                if (changes.Switched && model.OutfitCategory == OutfitCategories.Swimwear)
                {
                    model.OutfitCategory = changes.Category;
                    WaitIdle(model);
                    model.OutfitIndex = changes.Index;
                    WaitIdle(model);
                }
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASMermaidScales.PutBack", bcError);
            }
        }

        private static void WaitIdle(ICASModel model)
        {
            for (int i = 0; i < WaitSteps && model.IsProcessing(); i++)
            {
                Simulator.Sleep(0);
            }
        }
    }
}
