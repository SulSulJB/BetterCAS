// BetterCAS - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

/*
 * Color swatches: the CAS Swatches mod by DuskCat24, inside BetterCAS.
 *
 * The class CASSwatches.Swatches below is the stand-alone mod's class, word for word
 * (same namespace, same name, same code). Only this differs:
 *   - a few spellings the project's compiler does not take ("namespace X;", "object?",
 *     "= default;", Environment / Format / NotificationStyle written in full);
 *   - the lines marked "BetterCAS:": the Hide by pack switch; the box closed when its
 *     tile is reused for another outfit (page turn, right-click hide); the layout's name
 *     ("BetterCASSwatchesPopup"); and any other swatches code stopped (the stand-alone
 *     mod still installed, an older BetterCAS script): this copy, which has the fixes, is
 *     the one that shows the box, so there are never two boxes;
 *   - the box's pixels through BCScale, its outline in the interface theme's colour, the
 *     tile under the mouse looked for again only when needed, its files closed once
 *     written, and the stand-alone mod's unused constants and fields left out.
 * It needs the popup layout in the package: "BetterCASSwatchesPopup", instance
 * B26C5703599247AC.
 *
 * The small BetterCAS class at the end is what the rest of BetterCAS calls: MainClass
 * starts the swatches (the stand-alone mod was started by its own Main class), and
 * "Hide by pack" reads and flips their switch.
 */

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using Sims3.UI.CAS;

namespace CASSwatches
{
	public static class Swatches
	{
		public class Pulse : Task
		{
			public override void Simulate()
			{
				while (true)
				{
					Beat(window: false);
					Simulator.Sleep(0u);
				}
			}
		}

		public const string Name = "CAS Swatches";

		// BetterCAS: the stand-alone mod's constants that its code never read (it writes the
		// values themselves) are left out. The box's sizes, in the layout's pixels: 30 cells
		// of 22 in 5 columns, 3 between them, 7 + 3 around them; three color bands per cell,
		// 2 in from its edges. In code they go through BetterCAS.BCScale, as every pixel of
		// BetterCAS (an interface-scaling mod resizes the layout, not the code's numbers).

		private static readonly Color kOutline = new Color(4284715457u);

		private static readonly Color kOutlineSelected = new Color(4282376255u);

		private static readonly Color kNoColor = new Color(170, 170, 170);

		private static bool sStarted;

		private static bool sBroken;

		// BetterCAS: the "Hide by pack" switch (third row), saved with the game. false = swatches on.
		[PersistableStatic]
		private static bool sSwitchedOff;

		// BetterCAS: "Color swatches: selected garment only" (CAS options), saved with the game.
		// false (default) = the box opens for any garment the mouse rests on, as before;
		// true = only for the garment the Sim wears: clicking a garment puts it on and opens its box.
		[PersistableStatic]
		private static bool sSelectedOnly;

		public static bool SelectedOnly
		{
			get
			{
				return sSelectedOnly;
			}
			set
			{
				sSelectedOnly = value;
				try
				{
					if (sShown)
					{
						Hide();
					}
				}
				catch (Exception)
				{
				}
			}
		}

		public static bool SwitchedOff
		{
			get
			{
				return sSwitchedOff;
			}
			set
			{
				sSwitchedOff = value;
				try
				{
					if (value && sShown)
					{
						Hide();
					}
				}
				catch (Exception)
				{
				}
			}
		}

		// BetterCAS: any other swatches code in the game is stopped: the stand-alone CASSwatches
		// mod when it is still installed, or the swatches of an older BetterCAS script. This
		// copy has the Hide by pack switch and the fixes: it is the one that shows the box.
		public static void StopOtherCopies()
		{
			try
			{
				Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
				foreach (Assembly assembly in assemblies)
				{
					if ((object)assembly == (object)typeof(Swatches).Assembly)
					{
						continue;
					}
					StopOtherCopy(assembly.GetType("CASSwatches.Swatches"));
					StopOtherCopy(assembly.GetType("BetterCAS.BetterCASSwatches"));
				}
			}
			catch (Exception)
			{
			}
		}

		// BetterCAS: one of them: its own "stopped" flag is set and its box closed.
		private static void StopOtherCopy(Type other)
		{
			try
			{
				if ((object)other == null)
				{
					return;
				}
				FieldInfo stopped = other.GetField("sBroken", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if ((object)stopped != null)
				{
					stopped.SetValue(null, true);
				}
				MethodInfo hide = other.GetMethod("Hide", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if ((object)hide != null)
				{
					hide.Invoke(null, null);
				}
			}
			catch (Exception)
			{
			}
		}

		private static string sError;

		private static int sErrors;

		private static int sOpens;

		private static int sApplies;

		private static int sSaves;

		private static ObjectGuid sPulseId;

		private static int sLastStep;

		private static int sTicks;

		private static int sPulses;

		private static int sCatalogSteps;

		private static int sTilesSeen;

		private static string sWhy = "the mouse has not rested on an outfit yet";


		private static FieldInfo sRowWindows;

		private static EventHandler sOnWorld;

		private static CommandHandler sCommand;

		private static UIEventHandler<UIEventArgs> sTick;

		private static UIEventHandler<UIMouseEventArgs> sCellDown;

		private static UIEventHandler<UIMouseEventArgs> sPlusDown;

		private static FieldInfo sSingletonField;

		private static Type sTagType;

		private static FieldInfo sTagData;

		private static FieldInfo sTagIndex;

		private static Layout sLayout;

		private static WindowBase sRoot;

		private static WindowBase sPanel;

		private static WindowBase sPlus;

		private static readonly WindowBase[] sFrames = new WindowBase[2];

		private static readonly WindowBase[] sCellWindows = new WindowBase[30];

		private static readonly WindowBase[][] sBands = new WindowBase[30][];

		private static WindowBase sHover;

		private static WindowBase sShownTile;

		private static int sHoverSince;

		private static int sLeaveAt;

		// BetterCAS: when the box last checked that the Sim still wears its garment.
		private static int sWornCheckAt;

		private static bool sShown;

		private static CASPart sShownPart;

		private static int sShownIndex;

		private static List<CASPartPreset> sShownPresets;

		private static int sShownCount;

		private static FieldInfo sRowItems;

		private static FieldInfo sTagThumb;

		private static CASClothingRow sShownRow;

		private static bool sCompactTile;

		private static int sShownSelected = -1;

		private static FieldInfo sWinHandle;

		private static ResourceKey sPutOnKey;

		private static int sPutOnTick;

		private static Window sThumbWindow;

		private static UIImage[] sThumbImages;

		private static int sHoverCell = -1;

		private static int sThumbTicks;

		private static FieldInfo sGridField;

		// BetterCAS: the tile found under the mouse, where the mouse was and when (TileUnder).
		private static WindowBase sTileFound;

		private static Vector2 sTileCursor;

		private static int sTileLookedAt;

		private static bool sTileKnown;

		private static readonly string[] kPatterns = new string[4] { "Pattern A", "Pattern B", "Pattern C", "Pattern D" };

		public static void Start()
		{
			if (sStarted)
			{
				return;
			}
			sStarted = true;
			try
			{
				sSingletonField = typeof(CASClothingCategory).GetField("gSingleton", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				sTick = OnTick;
				sCellDown = OnCellDown;
				sPlusDown = OnPlusDown;
				sOnWorld = OnWorldLoadFinished;
				World.OnWorldLoadFinishedEventHandler += sOnWorld;
			}
			catch (Exception ex)
			{
				Fail("Start", ex);
			}
		}

		private static void OnWorldLoadFinished(object sender, EventArgs e)
		{
			// BetterCAS: this copy is the only one that shows the box.
			StopOtherCopies();
			try
			{
				WindowBase sceneWindow = (WindowBase)(object)UIManager.GetSceneWindow();
				if (sceneWindow != (WindowBase)null && !sceneWindow.Disposed)
				{
					sceneWindow.Tick -= sTick;
					sceneWindow.Tick += sTick;
				}
			}
			catch (Exception ex)
			{
				Fail("OnWorldLoadFinished", ex);
			}
			try
			{
				if (sPulseId.IsValid && Simulator.GetTask(sPulseId) != null)
				{
					Simulator.DestroyObject(sPulseId);
				}
				sPulseId = Simulator.AddObject((object)new Pulse());
			}
			catch (Exception ex2)
			{
				Fail("Pulse", ex2);
			}
			try
			{
				if (sCommand == null)
				{
					sCommand = OnCommand;
				}
				CommandSystem.UnregisterCommand("casswatches");
				CommandSystem.RegisterCommand("casswatches", "Shows the status of CAS Swatches.", sCommand);
			}
			catch (Exception)
			{
			}
		}

		private static int OnCommand(object[] parameters)
		{
			try
			{
				StyledNotification.Show(new StyledNotification.Format(Status(), (StyledNotification.NotificationStyle)2));
				WriteFile("CASSwatches_Status", Status());
			}
			catch (Exception)
			{
			}
			return 1;
		}

		private static string Status()
		{
			return "CAS Swatches: " + (sBroken ? "stopped after errors" : "running") + (sSelectedOnly ? ", selected garment only" : ", on hover") + ". Errors " + sErrors + ", boxes opened " + sOpens + ", colors picked " + sApplies + ", swatches saved " + sSaves + ".\r\nHeartbeats: window " + sTicks + ", task " + sPulses + "; with the clothing catalog open " + sCatalogSteps + "; outfit tiles under the mouse " + sTilesSeen + ".\r\nLast: " + sWhy + "." + ((sError != null) ? ("\r\n" + sError) : string.Empty);
		}

		private static void WriteFile(string prefix, string text)
		{
			uint num = 0u;
			try
			{
				Simulator.CreateExportFile(ref num, prefix);
				if (num == 0)
				{
					return;
				}
				char[] array = new char[401];
				int num2;
				for (int i = 0; i < text.Length; i += num2)
				{
					num2 = Math.Min(400, text.Length - i);
					text.CopyTo(i, array, 0, num2);
					array[num2] = '\0';
					if (!Simulator.AppendToScriptErrorFile(num, array))
					{
						break;
					}
				}
			}
			catch (Exception)
			{
			}
			finally
			{
				// BetterCAS: the file is written whole at once: closed then (it was left open).
				CloseFile(num);
			}
		}

		// BetterCAS: closes a file made by CreateExportFile (0: none was made).
		private static void CloseFile(uint handle)
		{
			try
			{
				if (handle != 0)
				{
					Simulator.CloseScriptErrorFile(handle);
				}
			}
			catch (Exception)
			{
			}
		}

		private static void Fail(string where, Exception ex)
		{
			sErrors++;
			if (sErrors >= 10)
			{
				sBroken = true;
			}
			try
			{
				Hide();
			}
			catch (Exception)
			{
			}
			if (sError == null)
			{
				string text = (sError = where + ": " + ex.GetType().Name + ": " + ex.Message);
				WriteFile("CASSwatches_Error", "CAS Swatches had an error. Send this file with your report.\r\n" + text + "\r\n" + (ex.StackTrace ?? string.Empty) + "\r\n");
			}
		}

		private static void OnTick(WindowBase sender, UIEventArgs args)
		{
			Beat(window: true);
		}

		private static void Beat(bool window)
		{
			if (window)
			{
				sTicks++;
			}
			else
			{
				sPulses++;
			}
			if (sBroken)
			{
				return;
			}
			// BetterCAS: switched off in "Hide by pack".
			if (sSwitchedOff)
			{
				return;
			}
			try
			{
				int tickCount = System.Environment.TickCount;
				if (tickCount - sLastStep < 0 || tickCount - sLastStep >= 12)
				{
					sLastStep = tickCount;
					Step();
				}
			}
			catch (Exception ex)
			{
				Fail(window ? "Tick" : "Pulse", ex);
			}
		}

		private static CASClothingCategory Category()
		{
			if ((object)sSingletonField == null)
			{
				return null;
			}
			object value = sSingletonField.GetValue(null);
			CASClothingCategory val = (CASClothingCategory)((value is CASClothingCategory) ? value : null);
			if (!((WindowBase)(object)val != (WindowBase)null) || ((WindowBase)val).Disposed || !((WindowBase)val).Visible)
			{
				return null;
			}
			return val;
		}

		private static void Step()
		{
			CASClothingCategory val = Category();
			if ((WindowBase)(object)val == (WindowBase)null)
			{
				if (sShown)
				{
					Hide();
				}
				sHover = null;
				sTileKnown = false;
				return;
			}
			// BetterCAS: the tile of the open box shows another outfit now (see ShownTileStillSame).
			if (sShown && !ShownTileStillSame())
			{
				DropStaleBox();
			}
			int tickCount = System.Environment.TickCount;
			sCatalogSteps++;
			// BetterCAS, selected garment only: the box belongs to the garment the Sim wears. Taken
			// off (a click on a worn accessory, Undo, another top put on): the box closes.
			if (sSelectedOnly && sShown && (tickCount - sWornCheckAt < 0 || tickCount - sWornCheckAt >= 250))
			{
				sWornCheckAt = tickCount;
				CASPart wornNow;
				bool ownPutOn = sPutOnKey == sShownPart.Key && tickCount - sPutOnTick < 4000;
				if (!ownPutOn && !WornSame(sShownPart, out wornNow))
				{
					sWhy = "the outfit of the box is no longer worn";
					Hide();
				}
			}
			// BetterCAS: no status file on its own any more (it was written after 20 seconds in
			// the catalog, in every game). The "casswatches" command still writes one, and
			// errors still get their own file.
			Vector2 cursorPosition = UIManager.GetCursorPosition();
			if (sShown && Inside(sRoot, cursorPosition, BetterCAS.BCScale.S(3f)))
			{
				sLeaveAt = 0;
				int num = CellAt(cursorPosition);
				if (num != sHoverCell)
				{
					sHoverCell = num;
					UpdateThumb();
				}
				else if (num >= 0 && (WindowBase)(object)sThumbWindow != (WindowBase)null && ++sThumbTicks % 12 == 0 && !((WindowBase)sThumbWindow).Disposed)
				{
					((WindowBase)sThumbWindow).Invalidate();
				}
				return;
			}
			if (sHoverCell != -1)
			{
				sHoverCell = -1;
				UpdateThumb();
			}
			WindowBase val2 = TileUnder(val, cursorPosition, tickCount);
			if (val2 != (WindowBase)null)
			{
				if (!Same(val2, sHover))
				{
					sHover = val2;
					sHoverSince = tickCount;
					sTilesSeen++;
				}
				if (sShown && Same(val2, sShownTile))
				{
					sLeaveAt = 0;
					return;
				}
				if (tickCount - sHoverSince >= 250)
				{
					// BetterCAS, selected garment only: no box for a garment the Sim does not wear,
					// so moving the mouse across the catalog opens nothing. A click puts a garment
					// on a few frames later: until then, look again every 100 ms.
					if (sSelectedOnly && !TileWorn(val2))
					{
						sWhy = "the outfit under the mouse is not the one the Sim wears";
						sHoverSince = tickCount - 150;
					}
					else if (Open(val, val2))
					{
						sLeaveAt = 0;
						return;
					}
					else
					{
						sHoverSince = tickCount;
					}
				}
			}
			else
			{
				sHover = null;
			}
			if (sShown)
			{
				if (sLeaveAt == 0)
				{
					sLeaveAt = tickCount;
				}
				else if (tickCount - sLeaveAt >= 300)
				{
					Hide();
				}
			}
		}

		// BetterCAS: the tile under the mouse. Looking for it reads every row of the catalog
		// (EA's ItemGrid.Items makes a new list each time), and this runs every 12 ms. While
		// the mouse does not move, the tile found last is kept, for 48 ms at the most (the
		// catalog can scroll under a still mouse) and while it is still on screen. A mouse
		// that moves is looked at every step, as before: the box opens after the same time.
		private const int kTileKeepMs = 48;

		private static WindowBase TileUnder(CASClothingCategory cat, Vector2 cursor, int now)
		{
			if (sTileKnown && cursor.x == sTileCursor.x && cursor.y == sTileCursor.y
				&& now - sTileLookedAt >= 0 && now - sTileLookedAt < kTileKeepMs
				&& (sTileFound == (WindowBase)null || (!sTileFound.Disposed && sTileFound.Visible)))
			{
				return sTileFound;
			}
			sTileFound = TileAt(cat, cursor);
			sTileCursor = cursor;
			sTileLookedAt = now;
			sTileKnown = true;
			return sTileFound;
		}

		private static bool Same(WindowBase a, WindowBase b)
		{
			if (a == null || b == null)
			{
				return false;
			}
			return a == b;
		}

		private static bool Inside(WindowBase window, Vector2 screen, float margin)
		{
			if (window == (WindowBase)null || window.Disposed)
			{
				return false;
			}
			Vector2 val = window.WindowToScreen(new Vector2(0f, 0f));
			Rect area = window.Area;
			if (screen.x >= val.x - margin && screen.y >= val.y - margin && screen.x <= val.x + area.Width + margin)
			{
				return screen.y <= val.y + area.Height + margin;
			}
			return false;
		}

		private static WindowBase TileAt(CASClothingCategory cat, Vector2 cursor)
		{
			if ((object)sGridField == null)
			{
				sGridField = typeof(CASClothingCategory).GetField("mClothingTypesGrid", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			}
			if ((object)sRowWindows == null)
			{
				sRowWindows = typeof(CASClothingRow).GetField("mGridWindows", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			}
			object obj;
			if ((object)sGridField == null)
			{
				obj = null;
			}
			else
			{
				object value = sGridField.GetValue(cat);
				obj = ((value is ItemGrid) ? value : null);
			}
			ItemGrid val = (ItemGrid)obj;
			if ((WindowBase)(object)val == (WindowBase)null || (object)sRowWindows == null || !Inside((WindowBase)(object)val, cursor, 0f))
			{
				return null;
			}
			foreach (ItemGridCellItem item in val.Items)
			{
				WindowBase mWin = item.mWin;
				CASClothingRow val2 = (CASClothingRow)(object)((mWin is CASClothingRow) ? mWin : null);
				if ((WindowBase)(object)val2 == (WindowBase)null || ((WindowBase)val2).Disposed || !((WindowBase)val2).Visible || !Inside((WindowBase)(object)val2, cursor, 0f) || !(sRowWindows.GetValue(val2) is WindowBase[] array))
				{
					continue;
				}
				WindowBase[] array2 = array;
				foreach (WindowBase val3 in array2)
				{
					if (!(val3 == (WindowBase)null) && !val3.Disposed && val3.Visible && Inside(val3, cursor, 0f))
					{
						object tag = val3.Tag;
						if (tag != null && IsTileTag(tag))
						{
							return val3;
						}
					}
				}
			}
			return null;
		}

		private static bool IsTileTag(object tag)
		{
			Type type = tag.GetType();
			if ((object)sTagType == null)
			{
				if (type.Name != "ClothingThumbnail" || (object)type.DeclaringType != typeof(CASClothingRow))
				{
					return false;
				}
				sTagType = type;
				sTagData = type.GetField("mData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				sTagIndex = type.GetField("mIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			}
			if ((object)type == sTagType && (object)sTagData != null)
			{
				return (object)sTagIndex != null;
			}
			return false;
		}

		private static bool PartOf(WindowBase tile, out CASPart part, out int index)
		{
			part = default(CASPart);
			index = -1;
			object tag = tile.Tag;
			if (tag == null || !IsTileTag(tag))
			{
				return false;
			}
			object value = sTagData.GetValue(tag);
			if (value is CASPartPreset)
			{
				part = ((CASPartPreset)value).mPart;
			}
			else
			{
				if (!(value is CASPart))
				{
					return false;
				}
				part = (CASPart)value;
			}
			index = (int)sTagIndex.GetValue(tag);
			return part.Key.InstanceId != 0;
		}

		// BetterCAS: true when the Sim wears the garment of this tile, in the outfit being edited.
		private static bool TileWorn(WindowBase tile)
		{
			CASPart part;
			int index;
			CASPart worn;
			return PartOf(tile, out part, out index) && WornSame(part, out worn);
		}

		private static bool EnsurePopup()
		{
			if (sRoot != (WindowBase)null && !sRoot.Disposed)
			{
				return true;
			}
			sShown = false;
			// BetterCAS: the layout has its BetterCAS name in the BetterCAS package.
			sLayout = UIManager.LoadLayoutAndAddToWindow(new ResourceKey(ResourceUtils.HashString64("BetterCASSwatchesPopup"), 39622070u, 0u), (UICategory)57857285);
			if (sLayout == null)
			{
				throw new Exception("the popup layout did not load");
			}
			sRoot = sLayout.GetWindowByExportID(1);
			if (sRoot == (WindowBase)null)
			{
				throw new Exception("the popup layout has no root window");
			}
			sRoot.Visible = false;
			BetterCAS.BetterCASThemeText.Apply(sRoot);
			sPanel = sRoot.GetChildByID(212140033u, true);
			sPlus = sRoot.GetChildByID(212152320u, true);
			if (sPanel == (WindowBase)null || sPlus == (WindowBase)null)
			{
				throw new Exception("popup layout is missing a part");
			}
			for (int i = 0; i < 2; i++)
			{
				sFrames[i] = sRoot.GetChildByID((uint)(212140034 + i), true);
				if (sFrames[i] == (WindowBase)null)
				{
					throw new Exception("popup layout is missing the panel art");
				}
				// The panel art: the frame of the game's dialog, in the theme's style
				// (BetterCASBorrow.cs); the game's picture stayed blue under a theme. Kept
				// ('keep'): the box is made once and outlives Create-a-Sim, its frame must not
				// be let go with the windows of a Create-a-Sim.
				WindowBase frame = BetterCAS.BetterCASBorrow.ReplacePanel(sFrames[i], true);
				if (frame != (WindowBase)null)
				{
					// Behind the swatches (a new child is drawn on top: seen in game).
					frame.MoveToBack();
					sFrames[i] = frame;
				}
			}
			sPlus.MouseDown += sPlusDown;
			for (int j = 0; j < 30; j++)
			{
				WindowBase childByID = sRoot.GetChildByID((uint)(212144128 + j), true);
				if (childByID == (WindowBase)null)
				{
					throw new Exception("popup layout is missing cell " + j);
				}
				childByID.Tag = j;
				childByID.MouseDown += sCellDown;
				sCellWindows[j] = childByID;
				sBands[j] = new WindowBase[3];
				for (int k = 0; k < 3; k++)
				{
					sBands[j][k] = childByID.GetChildByID((uint)(212148224 + (j * 4 + k)), false);
					if (sBands[j][k] == (WindowBase)null)
					{
						throw new Exception("popup layout is missing a color band");
					}
				}
			}
			return true;
		}

		private static int CellAt(Vector2 cursor)
		{
			if (sPanel == (WindowBase)null || sPanel.Disposed)
			{
				return -1;
			}
			Vector2 val = sPanel.WindowToScreen(new Vector2(0f, 0f));
			// BetterCAS: the box's pixels through BCScale (see the top of the class).
			float s = BetterCAS.BCScale.Factor;
			float num = cursor.x - val.x - 3f * s - 7f * s;
			float num2 = cursor.y - val.y - 3f * s - 7f * s;
			if (num < 0f || num2 < 0f)
			{
				return -1;
			}
			float num3 = 25f * s;
			int num4 = (int)(num / num3);
			int num5 = (int)(num2 / num3);
			if (num4 >= 5)
			{
				return -1;
			}
			if (num - (float)num4 * num3 > 22f * s || num2 - (float)num5 * num3 > 22f * s)
			{
				return -1;
			}
			int num6 = num5 * 5 + num4;
			if (num6 >= sShownCount)
			{
				return -1;
			}
			return num6;
		}

		private static CASClothingRow RowOf(WindowBase tile)
		{
			WindowBase val = tile;
			int num = 0;
			while (val != (WindowBase)null && num < 6)
			{
				CASClothingRow val2 = (CASClothingRow)(object)((val is CASClothingRow) ? val : null);
				if ((WindowBase)(object)val2 != (WindowBase)null)
				{
					return val2;
				}
				val = val.Parent;
				num++;
			}
			return null;
		}

		private static void BindThumb(WindowBase tile, CASPart part, int count)
		{
			sThumbWindow = null;
			sThumbImages = null;
			sHoverCell = -1;
			sCompactTile = false;
			sShownRow = RowOf(tile);
			if ((WindowBase)(object)sShownRow == (WindowBase)null)
			{
				return;
			}
			if ((object)sRowItems == null)
			{
				sRowItems = typeof(CASClothingRow).GetField("mItems", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			}
			if ((object)sTagThumb == null && (object)sTagType != null)
			{
				sTagThumb = sTagType.GetField("mThumbnail", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			}
			ArrayList arrayList = (((object)sRowItems != null) ? (sRowItems.GetValue(sShownRow) as ArrayList) : null);
			if (arrayList == null || (object)sTagThumb == null)
			{
				return;
			}
			int num = 0;
			foreach (object item in arrayList)
			{
				if (item != null && (object)item.GetType() == sTagType)
				{
					object value = sTagData.GetValue(item);
					if (value is CASPartPreset && ((CASPartPreset)value).mPart.Key == part.Key)
					{
						num++;
					}
					else if (value is CASPart && ((CASPart)value).Key == part.Key)
					{
						num++;
					}
				}
			}
			if (num == 1)
			{
				WindowBase childByID = tile.GetChildByID(33u, false);
				Window val = (Window)(object)((childByID is Window) ? childByID : null);
				object obj;
				if (!((WindowBase)(object)val != (WindowBase)null))
				{
					obj = null;
				}
				else
				{
					DrawableBase drawable = val.Drawable;
					obj = ((drawable is ImageDrawable) ? drawable : null);
				}
				ImageDrawable val2 = (ImageDrawable)obj;
				if (!((DrawableBase)(object)val2 == (DrawableBase)null))
				{
					sCompactTile = true;
					sThumbWindow = val;
					sThumbImages = new UIImage[count];
				}
			}
		}

		private static UIImage ImageFor(int cell)
		{
			if (sThumbImages == null || sShownPresets == null || cell < 0 || cell >= sThumbImages.Length || cell >= sShownPresets.Count)
			{
				return null;
			}
			if (sThumbImages[cell] == (UIImage)null)
			{
				CASPartPreset val = sShownPresets[cell];
				ThumbnailKey val2 = new ThumbnailKey(val.mPart.Key, (val.mPresetId != uint.MaxValue) ? ((int)val.mPresetId) : (-1), (uint)(int)val.mPart.BodyType, (uint)(int)val.mPart.AgeGenderSpecies, (ThumbnailSize)2);
				sThumbImages[cell] = UIManager.GetCASThumbnailImage(val2);
			}
			return sThumbImages[cell];
		}

		private static void UpdateThumb()
		{
			if (!((WindowBase)(object)sThumbWindow == (WindowBase)null) && !((WindowBase)sThumbWindow).Disposed)
			{
				UIImage val = ((sHoverCell >= 0) ? ImageFor(sHoverCell) : null);
				if (val == (UIImage)null)
				{
					// BetterCAS: not the picture kept from when the box opened (the catalog reuses
					// its tiles: that picture may belong to an outfit hidden since), but the
					// picture of the outfit the tile holds now. A picked swatch is already there
					// (OnCellDown writes it in the tile's data).
					val = TileOwnImage();
				}
				DrawableBase drawable = sThumbWindow.Drawable;
				ImageDrawable val2 = (ImageDrawable)(object)((drawable is ImageDrawable) ? drawable : null);
				if (!((DrawableBase)(object)val2 == (DrawableBase)null) && !(val == (UIImage)null))
				{
					val2.Image = val;
					((WindowBase)sThumbWindow).Invalidate();
				}
			}
		}

		// BetterCAS: the picture EA itself gives the tile of the box for the outfit it holds
		// now (CASClothingRow.SetWindowData: the thumbnail kept in the tile's data). null when
		// the tile holds nothing: its picture is then left alone.
		private static UIImage TileOwnImage()
		{
			try
			{
				if (sShownTile == (WindowBase)null || sShownTile.Disposed || (object)sTagThumb == null)
				{
					return null;
				}
				object tag = sShownTile.Tag;
				if (tag == null || !IsTileTag(tag))
				{
					return null;
				}
				return sTagThumb.GetValue(tag) as UIImage;
			}
			catch (Exception)
			{
				return null;
			}
		}

		// BetterCAS: BetterCAS reuses the tiles of the catalog. After a page turn, a right-click
		// hide or a filter, the same window shows another outfit. The open box still belonged
		// to the outfit before: leaving it put that outfit's picture back on the tile (the
		// hidden outfit seemed to stay and its neighbour to go), and a click on a swatch gave
		// the tile the old outfit. True while the tile still shows the outfit of the box.
		private static bool ShownTileStillSame()
		{
			if (sShownTile == (WindowBase)null || sShownTile.Disposed)
			{
				return false;
			}
			CASPart part;
			int index;
			if (!PartOf(sShownTile, out part, out index))
			{
				return false;
			}
			return part.Key == sShownPart.Key;
		}

		// BetterCAS: closes the box of a tile that changed, without touching the tile's picture.
		private static void DropStaleBox()
		{
			sThumbWindow = null;
			sThumbImages = null;
			sHover = null;
			Hide();
		}

		private static void ReleaseThumb()
		{
			// BetterCAS: the tile shows another outfit: its picture is not ours to put back.
			if ((WindowBase)(object)sThumbWindow != (WindowBase)null && sShownTile != (WindowBase)null && !ShownTileStillSame())
			{
				sThumbWindow = null;
			}
			if ((WindowBase)(object)sThumbWindow != (WindowBase)null)
			{
				sHoverCell = -1;
				try
				{
					UpdateThumb();
				}
				catch (Exception)
				{
				}
			}
			sThumbWindow = null;
			sThumbImages = null;
			sShownRow = null;
			sCompactTile = false;
		}

		private static void Hide()
		{
			ReleaseThumb();
			sShown = false;
			sShownTile = null;
			sShownPresets = null;
			sLeaveAt = 0;
			if (sRoot != (WindowBase)null && !sRoot.Disposed)
			{
				sRoot.Visible = false;
			}
		}

		private static List<CASPartPreset> Presets(CASPart part)
		{
			List<CASPartPreset> list = new List<CASPartPreset>();
			ObjectDesigner.SetCASPart(part.Key);
			string text = Simulator.LoadXMLString(new ResourceKey(part.Key.InstanceId, 53690476u, part.Key.GroupId));
			CASPartPreset val = new CASPartPreset(part, text);
			if (val.Valid && ObjectDesigner.DefaultPresetId == uint.MaxValue)
			{
				list.Add(val);
			}
			uint num = CASUtils.PartDataNumPresets(part.Key);
			for (uint num2 = 0u; num2 < num; num2++)
			{
				val = new CASPartPreset(part, CASUtils.PartDataGetPresetId(part.Key, num2), CASUtils.PartDataGetPreset(part.Key, num2));
				if (val.Valid)
				{
					list.Add(val);
				}
			}
			return list;
		}

		// BetterCAS: the compact mode of the Clothing catalog, read from BetterCAS itself. It
		// was looked up by name, "BetterCAS.CASClothingCategoryPatch, BetterCAS", which can
		// find another copy of BetterCAS still loaded (an older script, stopped: its value
		// is not the one in use); the stand-alone mod's own test of the rows, for a game
		// without BetterCAS, was never reached and is left out.
		private static bool CompactCatalog(CASClothingCategory cat)
		{
			return BetterCAS.CASClothingCategoryPatch.CompactCatalog;
		}

		private static bool Open(CASClothingCategory cat, WindowBase tile)
		{
			string text = null;
			if (!PartOf(tile, out var part, out var index))
			{
				text = "the tile under the mouse holds no outfit";
			}
			else if (!CompactCatalog(cat))
			{
				text = "the catalog is not in compact mode (no row holds two different outfits)";
			}
			if (text != null)
			{
				sWhy = text;
				if (sShown)
				{
					Hide();
				}
				return false;
			}
			List<CASPartPreset> list = Presets(part);
			string text2 = null;
			if (WornSame(part, out var worn))
			{
				text2 = Responder.Instance.CASModel.GetDesignPreset(worn);
			}
			else
			{
				worn = cat.GetWornPart(part.BodyType);
				if (worn.Key.InstanceId != 0)
				{
					ObjectDesigner.SetCASPart(worn.Key);
				}
			}
			bool flag = !string.IsNullOrEmpty(text2);
			int num = Math.Min(list.Count, 29);
			int num2 = -1;
			if (flag)
			{
				for (int i = 0; i < num; i++)
				{
					if (CASUtils.DesignPresetCompare(text2, list[i].mPresetString))
					{
						num2 = i;
						break;
					}
				}
			}
			bool flag2 = flag && num2 < 0;
			if (num == 0 && !flag2)
			{
				sWhy = "this outfit has no designs to show";
				if (sShown)
				{
					Hide();
				}
				return false;
			}
			if (!EnsurePopup())
			{
				sWhy = "the swatch box could not be made";
				return false;
			}
			Color outline = Outline();
			for (int j = 0; j < 30; j++)
			{
				WindowBase val = sCellWindows[j];
				if (j >= num)
				{
					val.Visible = false;
					continue;
				}
				Paint(j, ColorsOf(list[j].mPresetString));
				val.FillColor = ((j == num2) ? kOutlineSelected : outline);
				val.Visible = true;
			}
			int num3 = num + (flag2 ? 1 : 0);
			sPlus.Visible = flag2;
			if (flag2)
			{
				sPlus.Position = CellPosition(num);
			}
			int num4 = (num3 + 5 - 1) / 5;
			// BetterCAS: the box's pixels through BCScale (see the top of the class).
			float s = BetterCAS.BCScale.Factor;
			float num5 = 142f * s;
			float num6 = (20f + (float)num4 * 22f + (float)(num4 - 1) * 3f) * s;
			sPanel.Area = new Rect(0f, 0f, num5, num6);
			for (int k = 0; k < 2; k++)
			{
				sFrames[k].Area = new Rect(0f, 0f, num5, num6);
			}
			Vector2 val2 = tile.WindowToScreen(new Vector2(0f, 0f));
			Rect area = tile.Area;
			float num7 = val2.x - 3f * s;
			float num8 = val2.y + area.Height - (2f + 3f) * s;
			Window mainWindow = UIManager.GetMainWindow();
			if ((WindowBase)(object)mainWindow != (WindowBase)null)
			{
				Rect area2 = ((WindowBase)mainWindow).Area;
				float edge = 4f * s;
				if (num8 + num6 > area2.Height - edge)
				{
					num8 = val2.y - num6 + (2f + 3f) * s;
				}
				if (num7 + num5 > area2.Width - edge)
				{
					num7 = area2.Width - edge - num5;
				}
				if (num7 < edge)
				{
					num7 = edge;
				}
				if (num8 < edge)
				{
					num8 = edge;
				}
			}
			WindowBase parent = sRoot.Parent;
			Vector2 val3 = (Vector2)((parent != (WindowBase)null) ? parent.ScreenToWindow(new Vector2(num7, num8)) : new Vector2(num7, num8));
			sRoot.Area = new Rect(val3.x, val3.y, val3.x + num5, val3.y + num6);
			sRoot.Visible = true;
			sRoot.MoveToFront();
			ReleaseThumb();
			sShown = true;
			sShownTile = tile;
			sShownPart = part;
			sShownIndex = index;
			sShownPresets = list;
			sShownCount = num;
			sShownSelected = num2;
			BindThumb(tile, part, num);
			sOpens++;
			sWhy = "box opened with " + num + " swatch(es)" + (flag2 ? " and the + square" : string.Empty) + " at " + (int)num7 + "," + (int)num8 + ", size " + (int)(num5 - 6f * s) + "x" + (int)(num6 - 6f * s) + ", root visible " + sRoot.Visible;
			return true;
		}

		// BetterCAS: the outline of a swatch. The game's blue stayed blue on the dark panel of
		// an interface theme: under a theme it is the theme's text colour (opaque), as the
		// other blues of BetterCAS. The green of the chosen swatch is not a blue: kept, as
		// the game's own colours that are not blue (BetterCASGameIcons). Without a theme, the
		// game's blue, as before.
		private static Color Outline()
		{
			if (BetterCAS.BetterCASThemeText.Themed())
			{
				return new Color(BetterCAS.BetterCASThemeText.Ink().ARGB | 0xFF000000u);
			}
			return kOutline;
		}

		private static Vector2 CellPosition(int index)
		{
			// BetterCAS: through BCScale (see the top of the class).
			float s = BetterCAS.BCScale.Factor;
			float num = 25f * s;
			return new Vector2(10f * s + (float)(index % 5) * num, 10f * s + (float)(index / 5) * num);
		}

		private static void Paint(int cell, List<Color> colors)
		{
			int num = Math.Min(colors.Count, 3);
			if (num == 0)
			{
				colors.Add(kNoColor);
				num = 1;
			}
			int num2 = 18;
			// BetterCAS: through BCScale (see the top of the class).
			float s = BetterCAS.BCScale.Factor;
			for (int i = 0; i < 3; i++)
			{
				WindowBase val = sBands[cell][i];
				val.Visible = i < num;
				if (i < num)
				{
					float num3 = (2f + (float)(num2 * i / num)) * s;
					float num4 = (2f + (float)(num2 * (i + 1) / num)) * s;
					val.Area = new Rect(num3, 2f * s, num4, 20f * s);
					val.FillColor = colors[i];
				}
			}
		}

		private static void OnCellDown(WindowBase sender, UIMouseEventArgs args)
		{
			if (sBroken)
			{
				return;
			}
			try
			{
				if (args != null && (int)args.MouseKey != 1000)
				{
					return;
				}
				CASClothingCategory val = Category();
				if ((WindowBase)(object)val == (WindowBase)null || !sShown || sShownPresets == null || !(sender.Tag is int))
				{
					return;
				}
				// BetterCAS: the tile shows another outfit now: this box is out of date.
				if (!ShownTileStillSame())
				{
					DropStaleBox();
					if (args != null)
					{
						((UIHandledEventArgs)args).Handled = true;
					}
					return;
				}
				int num = (int)sender.Tag;
				if (num < 0 || num >= sShownPresets.Count)
				{
					return;
				}
				CASPartPreset val2 = sShownPresets[num];
				bool flag = val.IsAccessoryType(sShownPart.BodyType);
				CASPart worn = default(CASPart);
				bool flag2 = flag && WornSame(sShownPart, out worn);
				if (flag)
				{
					bool flag3 = flag2 && num == sShownSelected;
					bool flag4 = !flag2 && sPutOnKey == sShownPart.Key && System.Environment.TickCount - sPutOnTick < 4000;
					if (flag3 || flag4)
					{
						if (args != null)
						{
							((UIHandledEventArgs)args).Handled = true;
						}
						return;
					}
				}
				if (!flag)
				{
					val.SelectItem(sShownPart, val2);
				}
				if (sCompactTile)
				{
					UIImage val3 = ImageFor(num);
					object obj = ((sShownTile != (WindowBase)null && !sShownTile.Disposed) ? sShownTile.Tag : null);
					if ((val3 != (UIImage)null || flag) && obj != null && IsTileTag(obj) && (object)sTagThumb != null)
					{
						sTagData.SetValue(obj, val2);
						if (val3 != (UIImage)null)
						{
							sTagThumb.SetValue(obj, val3);
							UpdateThumb();
						}
					}
				}
				if (!flag)
				{
					MarkTile(val, val2);
				}
				else if (flag2)
				{
					Responder.Instance.CASModel.RequestCommitPresetToPart(worn, val2.mPresetString);
					Audio.StartSound("ui_tertiary_button");
				}
				else
				{
					PutOnAccessory(val, val2);
					sPutOnKey = sShownPart.Key;
					sPutOnTick = System.Environment.TickCount;
				}
				sShownSelected = num;
				Color outline = Outline();
				for (int i = 0; i < 30; i++)
				{
					if (sCellWindows[i].Visible)
					{
						sCellWindows[i].FillColor = ((i == num) ? kOutlineSelected : outline);
					}
				}
				sPlus.Visible = false;
				sApplies++;
				if (args != null)
				{
					((UIHandledEventArgs)args).Handled = true;
				}
			}
			catch (Exception ex)
			{
				Fail("Pick", ex);
			}
		}

		private static bool WornSame(CASPart part, out CASPart worn)
		{
			worn = default(CASPart);
			if (part.Key.InstanceId == 0)
			{
				return false;
			}
			List<CASPart> wornParts = Responder.Instance.CASModel.GetWornParts(part.BodyType);
			if (wornParts == null)
			{
				return false;
			}
			foreach (CASPart item in wornParts)
			{
				if (item.Key == part.Key)
				{
					worn = item;
					return true;
				}
			}
			return false;
		}

		private static void PutOnAccessory(CASClothingCategory cat, CASPartPreset picked)
		{
			WindowBase val = sShownTile;
			object obj = ((val != (WindowBase)null && !val.Disposed) ? val.Tag : null);
			if (obj != null && IsTileTag(obj) && object.ReferenceEquals(sTagData.GetValue(obj), picked))
			{
				if ((object)sWinHandle == null)
				{
					sWinHandle = typeof(WindowBase).GetField("mWinHandle", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				}
				object obj2 = (((object)sWinHandle != null) ? sWinHandle.GetValue(val) : null);
				if (obj2 is uint && (uint)obj2 != 0)
				{
					Rect area = val.Area;
					bool flag = false;
					UIManager.ProcessEvent((uint)obj2, 6u, 0u, 0u, 1000, 0, 0, area.Width * 0.5f, area.Height * 0.5f, 0f, 0f, ref flag, (string)null);
					return;
				}
			}
			cat.SelectItem(sShownPart, picked);
			MarkTile(cat, picked);
		}

		private static void MarkTile(CASClothingCategory cat, CASPartPreset picked)
		{
			CASClothingRow val = (((WindowBase)(object)sShownRow != (WindowBase)null && !((WindowBase)sShownRow).Disposed) ? sShownRow : RowOf(sShownTile));
			if ((WindowBase)(object)val == (WindowBase)null)
			{
				return;
			}
			int selectedItem = sShownIndex;
			if (!sCompactTile && (object)sRowItems != null && (object)sTagType != null && sRowItems.GetValue(val) is ArrayList arrayList)
			{
				foreach (object item in arrayList)
				{
					if (item != null && (object)item.GetType() == sTagType)
					{
						object value = sTagData.GetValue(item);
						CASPartPreset val2 = (CASPartPreset)((value is CASPartPreset) ? value : null);
						if (val2 != null && val2.mPart.Key == picked.mPart.Key && val2.mPresetId == picked.mPresetId)
						{
							selectedItem = (int)sTagIndex.GetValue(item);
							break;
						}
					}
				}
			}
			val.SelectedItem = selectedItem;
			cat.OnRowInItemSelected(val, sShownPart.BodyType);
		}

		private static void OnPlusDown(WindowBase sender, UIMouseEventArgs args)
		{
			if (sBroken)
			{
				return;
			}
			try
			{
				if (args != null && (int)args.MouseKey != 1000)
				{
					return;
				}
				CASClothingCategory val = Category();
				WindowBase val2 = sShownTile;
				// BetterCAS: the tile shows another outfit now: this box is out of date.
				if (sShown && !ShownTileStillSame())
				{
					DropStaleBox();
					return;
				}
				if ((WindowBase)(object)val == (WindowBase)null || !sShown || val2 == (WindowBase)null || val2.Disposed || !WornSame(sShownPart, out var worn))
				{
					return;
				}
				ObjectDesigner.SetCASPart(worn.Key);
				string designPreset = Responder.Instance.CASModel.GetDesignPreset(worn);
				if (!string.IsNullOrEmpty(designPreset))
				{
					ObjectDesigner.AddDesignPreset(designPreset);
					sSaves++;
					if (args != null)
					{
						((UIHandledEventArgs)args).Handled = true;
					}
					Open(val, val2);
				}
			}
			catch (Exception ex)
			{
				Fail("Save", ex);
			}
		}

		public static List<Color> ColorsOf(string xml)
		{
			List<Color> list = new List<Color>(3);
			if (string.IsNullOrEmpty(xml))
			{
				return list;
			}
			for (int i = 0; i < kPatterns.Length && list.Count < 3; i++)
			{
				string text = Value(xml, 0, xml.Length, kPatterns[i] + " Enabled");
				if (text != null && text.Length == 5 && (text[0] == 'f' || text[0] == 'F'))
				{
					continue;
				}
				int num = xml.IndexOf("variable=\"" + kPatterns[i] + "\"", StringComparison.Ordinal);
				if (num < 0)
				{
					continue;
				}
				int num2 = xml.IndexOf("</pattern>", num, StringComparison.Ordinal);
				if (num2 < 0)
				{
					num2 = xml.Length;
				}
				string text2 = Value(xml, num, num2, "Color");
				int num3 = 0;
				while (text2 == null && num3 <= 4)
				{
					text2 = Value(xml, num, num2, "Color " + num3);
					num3++;
				}
				Color color;
				if (text2 != null)
				{
					if (!TryColor(text2, out color))
					{
						continue;
					}
				}
				else if (!TryHsv(xml, num, num2, out color))
				{
					continue;
				}
				bool flag = false;
				for (int j = 0; j < list.Count; j++)
				{
					Color val = list[j];
					if (val.Red != color.Red)
					{
						continue;
					}
					Color val2 = list[j];
					if (val2.Green == color.Green)
					{
						Color val3 = list[j];
						if (val3.Blue == color.Blue)
						{
							flag = true;
						}
					}
				}
				if (!flag)
				{
					list.Add(color);
				}
			}
			return list;
		}

		private static string Value(string xml, int from, int to, string key)
		{
			string text = "key=\"" + key + "\"";
			int num = xml.IndexOf(text, from, StringComparison.Ordinal);
			if (num < 0 || num >= to)
			{
				return null;
			}
			int num2 = xml.IndexOf('>', num);
			int num3 = xml.IndexOf("value=\"", num + text.Length, StringComparison.Ordinal);
			if (num3 < 0 || (num2 >= 0 && num3 > num2))
			{
				return null;
			}
			num3 += 7;
			int num4 = xml.IndexOf('"', num3);
			if (num4 >= 0)
			{
				return xml.Substring(num3, num4 - num3);
			}
			return null;
		}

		private static bool TryColor(string text, out Color color)
		{
			color = kNoColor;
			string[] array = text.Split(new char[1] { ',' });
			if (array.Length < 3)
			{
				return false;
			}
			if (!TryFloat(array[0], out var result) || !TryFloat(array[1], out var result2) || !TryFloat(array[2], out var result3))
			{
				return false;
			}
			color = new Color(Channel(result), Channel(result2), Channel(result3));
			return true;
		}

		private static bool TryHsv(string xml, int start, int end, out Color color)
		{
			color = kNoColor;
			float result = 0f;
			float result2 = 0f;
			float result3 = 0f;
			if (!TryFloat(Value(xml, start, end, "Base H Bg"), out var result4) || !TryFloat(Value(xml, start, end, "Base S Bg"), out var result5) || !TryFloat(Value(xml, start, end, "Base V Bg"), out var result6))
			{
				return false;
			}
			TryFloat(Value(xml, start, end, "H Bg"), out result);
			TryFloat(Value(xml, start, end, "S Bg"), out result2);
			TryFloat(Value(xml, start, end, "V Bg"), out result3);
			result4 += result;
			result4 -= (float)Math.Floor(result4);
			result5 = Clamp01(result5 + result2);
			result6 = Clamp01(result6 + result3);
			float value = result6;
			float value2 = result6;
			float value3 = result6;
			if (result5 > 0f)
			{
				float num = result4 * 6f;
				int num2 = (int)Math.Floor(num) % 6;
				float num3 = num - (float)Math.Floor(num);
				float num4 = result6 * (1f - result5);
				float num5 = result6 * (1f - result5 * num3);
				float num6 = result6 * (1f - result5 * (1f - num3));
				switch (num2)
				{
				case 0:
					value = result6;
					value2 = num6;
					value3 = num4;
					break;
				case 1:
					value = num5;
					value2 = result6;
					value3 = num4;
					break;
				case 2:
					value = num4;
					value2 = result6;
					value3 = num6;
					break;
				case 3:
					value = num4;
					value2 = num5;
					value3 = result6;
					break;
				case 4:
					value = num6;
					value2 = num4;
					value3 = result6;
					break;
				default:
					value = result6;
					value2 = num4;
					value3 = num5;
					break;
				}
			}
			color = new Color(Channel(value), Channel(value2), Channel(value3));
			return true;
		}

		private static float Clamp01(float value)
		{
			if (!(value < 0f))
			{
				if (!(value > 1f))
				{
					return value;
				}
				return 1f;
			}
			return 0f;
		}

		private static int Channel(float value)
		{
			int num = (int)(value * 255f + 0.5f);
			if (num >= 0)
			{
				if (num <= 255)
				{
					return num;
				}
				return 255;
			}
			return 0;
		}

		private static bool TryFloat(string text, out float result)
		{
			result = 0f;
			if (text == null)
			{
				return false;
			}
			int i = 0;
			int length;
			for (length = text.Length; i < length && text[i] == ' '; i++)
			{
			}
			bool flag = false;
			if (i < length && (text[i] == '-' || text[i] == '+'))
			{
				flag = text[i] == '-';
				i++;
			}
			double num = 0.0;
			double num2 = 1.0;
			bool flag2 = false;
			bool flag3 = false;
			for (; i < length; i++)
			{
				char c = text[i];
				if (c >= '0' && c <= '9')
				{
					flag2 = true;
					if (flag3)
					{
						num2 /= 10.0;
						num += (double)(c - 48) * num2;
					}
					else
					{
						num = num * 10.0 + (double)(c - 48);
					}
				}
				else
				{
					if (c != '.' || flag3)
					{
						break;
					}
					flag3 = true;
				}
			}
			if (!flag2)
			{
				return false;
			}
			if (i < length && (text[i] == 'e' || text[i] == 'E'))
			{
				i++;
				bool flag4 = false;
				if (i < length && (text[i] == '-' || text[i] == '+'))
				{
					flag4 = text[i] == '-';
					i++;
				}
				int num3 = 0;
				for (; i < length && text[i] >= '0' && text[i] <= '9'; i++)
				{
					num3 = num3 * 10 + (text[i] - 48);
				}
				for (int j = 0; j < num3 && j < 40; j++)
				{
					num = (flag4 ? (num / 10.0) : (num * 10.0));
				}
			}
			result = (float)(flag ? (0.0 - num) : num);
			return true;
		}

		static Swatches()
		{
		}
	}
}

namespace BetterCAS
{
	// What the other BetterCAS files call: MainClass starts the swatches, "Hide by pack"
	// reads and flips their switch.
	internal static class BetterCASSwatches
	{
		internal static bool Enabled
		{
			get { return !global::CASSwatches.Swatches.SwitchedOff; }
		}

		internal static void Toggle()
		{
			global::CASSwatches.Swatches.SwitchedOff = !global::CASSwatches.Swatches.SwitchedOff;
			global::CASSwatches.Swatches.StopOtherCopies();
		}

		// "Color swatches: selected garment only" (CAS options).
		internal static bool SelectedOnly
		{
			get { return global::CASSwatches.Swatches.SelectedOnly; }
		}

		internal static void ToggleSelectedOnly()
		{
			global::CASSwatches.Swatches.SelectedOnly = !global::CASSwatches.Swatches.SelectedOnly;
		}

		internal static void Start()
		{
			global::CASSwatches.Swatches.Start();
		}
	}
}
