using System.Globalization;
using System.Text;
using HercWorks.Core.Data.File.Dbsim;
using HercWorks.Core.Data.File.Dyn;
using Herculan.Es1.Panels;
using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Hdd;

/// <summary>
/// Page 1 of the Heads-Down Display, the damage screen (docs/es1/simulation/hdd-damage-screen.md): the subject machine's
/// paper doll, each region tinted by its damage, beside twelve rows that each give the integrity of a component, an
/// internal system or a weapon, in three views, structural (<c>S</c>), internal (<c>I</c>) and weapons (<c>W</c>). Its
/// table is <c>HDDDamageVtable</c> (<c>00094aaa</c>).
/// </summary>
public sealed class Es1HddDamageScreen : Es1HddPage {
	/// <summary>The views, by <see cref="View"/>.</summary>
	public const int StructuralView = 0, InternalView = 1, WeaponsView = 2;

	/// <summary>The label pairs, one per row shown.</summary>
	public const int RowCount = 12;

	/// <summary><c>STRINGS0.STR</c>'s groups of the structural and internal views' names (docs/es1/formats/str-strings.md#the-groups).</summary>
	public const int StructuralGroup = 12, InternalGroup = 13;

	/// <summary>The structural and internal views' row counts.</summary>
	public const int StructuralRows = 0x13, InternalRows = 0xc;

	/// <summary>The first readout of each view in <see cref="Es1Mech.ReadDamageReadouts"/>.</summary>
	public const int FirstStructural = 1, FirstInternal = 20, FirstWeapon = 32;

	/// <summary>The palette indices the screen fills with: the labels', the no-subject label's and the page's.</summary>
	public const byte LabelFill = 0x3f, NoSubjectFill = 0x3b, PageFill = 0x1f;

	/// <summary>The palette indices the full redraw's recolor passes take: what they mute to, the doll's key and the icons' key.</summary>
	public const byte MutedColor = 0x32, DollKey = 0x36, IconKey = 0x38;

	/// <summary>The weapons view's names: <c>HddDamage_WeaponNames</c> (<c>000b160c</c>), ten pointers.</summary>
	public const int WeaponNameCount = 10;

	/// <summary>The bytes of <c>HddDamage_WeaponNameBuffer</c> (<c>000b1634</c>–<c>000b1693</c>), in 8-byte slots.</summary>
	public const int WeaponNameBufferSize = 0x60, WeaponNameSlot = 8;

	/// <summary>The string the value column's width is measured on, <c>100</c> (<c>00094ac6</c>).</summary>
	private const string WidestValue = "100";

	/// <summary><c>Label_SetRect</c>'s flags 1, which start the text at the anchor.</summary>
	private const int LeftAligned = 1;

	/// <summary>The rows' label font by damage state 0 to 4: <c>cpgreen</c>, <c>cpylw</c>, <c>cporange</c>, <c>cpred</c> and <c>cpgrey</c>, <c>ColorSchemePanels</c> 1, 3, 9, 2 and 7.</summary>
	private static readonly int[] StateFonts = [1, 3, 9, 2, 7];

	private readonly Es1Label[] _names = new Es1Label[RowCount];
	private readonly Es1Label[] _values = new Es1Label[RowCount];
	private readonly Es1Label _caption;
	private readonly Es1Label _noSubject;
	private readonly short[] _drawnReadings = new short[Es1Mech.DamageReadingCount];
	private readonly byte[] _weaponNameBuffer = new byte[WeaponNameBufferSize];
	private readonly int[] _weaponNames = new int[WeaponNameCount];

	/// <summary>
	/// <c>HddDamageScreen_Ctor</c> (<c>ES1DBSIM 00042164</c>)
	/// (docs/es1/simulation/hdd-damage-screen.md#building-it--hdddamagescreen_ctor-00042164): builds the row, caption and
	/// no-subject labels and starts on the structural view.
	/// </summary>
	/// <param name="display">The display the screen belongs to.</param>
	/// <param name="damageColumn">The damage column's rectangle.</param>
	/// <param name="screen">The screen's rectangle.</param>
	internal Es1HddDamageScreen(Es1HddDisplay display, Es1Rect damageColumn, Es1Rect screen)
		: base(display, damageColumn, screen) {
		var green = display.Font(Es1CockpitViews.CpGreen);
		int cell = green?.CellHeight ?? 0, width = green?.Measure(WidestValue) ?? 0;
		for (int i = 0; i < RowCount; i++) {
			int top = damageColumn.Y0 + i * cell;
			_names[i] = new Es1Label(green) { FillColor = LabelFill };
			_names[i].SetRect(LeftAligned, new Es1Rect(damageColumn.X0 + 12, top, damageColumn.X1 - width, top + 4), 0, -1);
			_values[i] = new Es1Label(green) { FillColor = LabelFill };
			_values[i].SetRect(LeftAligned, new Es1Rect(damageColumn.X1 - width, top, damageColumn.X1, top + 4), 0, -1);
		}

		_caption = new Es1Label(green);
		_caption.SetRect(Es1Label.Centered, new Es1Rect(screen.X0 + 0x14, screen.Y1 - 2 - cell, screen.X0 + 0x3c, screen.Y1 - 2), 0, -1);
		Array.Fill(_weaponNames, -1);
		SetView(StructuralView);
		DrawnView = -1;
		Subject = display.DamageSubject;
		DrawnSubject = Subject;
		_drawnReadings[FirstStructural] = 1;
		_drawnReadings[FirstInternal] = 1;
		_drawnReadings[FirstWeapon] = 1;
		int middleX = ((screen.X1 - screen.X0) >> 1) + screen.X0, middleY = ((screen.Y1 - screen.Y0) >> 1) + screen.Y0;
		_noSubject = new Es1Label(display.Font(Es1CockpitViews.CpRed)) { FillColor = NoSubjectFill };
		_noSubject.SetRect(Es1Label.Centered, new Es1Rect(middleX - 0x28, middleY, middleX + 0x28, middleY + 10), 0, -1);
	}

	/// <summary><c>+0x10</c> and <c>+0x40</c>, the twelve name labels and the twelve value labels.</summary>
	public IReadOnlyList<Es1Label> NameLabels => _names;

	/// <inheritdoc cref="NameLabels"/>
	public IReadOnlyList<Es1Label> ValueLabels => _values;

	/// <summary><c>+0x70</c>, the subject's caption.</summary>
	public Es1Label Caption => _caption;

	/// <summary>
	/// <c>+0x74</c>, the view, <see cref="StructuralView"/> to <see cref="WeaponsView"/>, which is also the entry of
	/// <c>STRINGS0.STR</c> group 11 that <see cref="Es1HddDisplay.SetTitle"/> shows on page 1.
	/// </summary>
	public int View { get; private set; }

	/// <summary><c>+0x78</c>, the view the last update drew, −1 to force a full redraw.</summary>
	public int DrawnView { get; private set; }

	/// <summary><c>+0x7c</c>, the row offset, the first row the labels show.</summary>
	public int RowOffset { get; private set; }

	/// <summary><c>+0x80</c>, the row offset the last update drew.</summary>
	public int DrawnOffset { get; private set; }

	/// <summary>
	/// <c>+0x84</c>, the view's name list as <see cref="SetView"/> writes it: <c>STRINGS0.STR</c>'s group, or −1 for the
	/// weapons view's <c>HddDamage_WeaponNames</c>. What reads it is Open (docs/es1/simulation/hdd-damage-screen.md#open);
	/// the update picks its names itself.
	/// </summary>
	public int NameList { get; private set; }

	/// <summary><c>+0x88</c>, the row count.</summary>
	public int RowTotal { get; private set; }

	/// <summary><c>+0x8c</c>, the 42 readouts the last update drew.</summary>
	public IReadOnlyList<short> DrawnReadings => _drawnReadings;

	/// <summary><c>+0xe0</c>, the subject the last update drew.</summary>
	public IEs1SimObject? DrawnSubject { get; private set; }

	/// <summary><c>+0xe4</c>, the subject, the display's <see cref="Es1HddDisplay.DamageSubject"/> as the last update read it.</summary>
	public IEs1SimObject? Subject { get; private set; }

	/// <summary><c>+0xe8</c>, the no-subject label.</summary>
	public Es1Label NoSubjectLabel => _noSubject;

	/// <summary>
	/// <c>HddDamage_TintGuard</c> (<c>000b1694</c>), a global the update sets before a tint; what reads it is Open
	/// (docs/es1/simulation/hdd-damage-screen.md#open). Kept with the screen, of which the simulator builds one, as the
	/// next two.
	/// </summary>
	public bool TintGuard { get; private set; }

	/// <summary>The dword at <c>000b16b0</c>, a global the weapons view's tint stores 0 in; what reads it is Open (docs/es1/simulation/hdd-damage-screen.md#open).</summary>
	public int Dword16B0 { get; private set; }

	/// <summary>
	/// <c>HddDamage_WeaponNames</c> (<c>000b160c</c>)[index]: the string at the slot of
	/// <c>HddDamage_WeaponNameBuffer</c> (<c>000b1634</c>) the entry points at, up to its terminating zero.
	/// </summary>
	/// <param name="index">The weapon's index.</param>
	/// <returns>The name, or null for an entry no update has set, one <see cref="BlankEmptyMounts"/> cleared or an index outside the ten.</returns>
	public string? WeaponName(int index) {
		if (index < 0 || index >= WeaponNameCount || _weaponNames[index] < 0) {
			return null;
		}

		int start = _weaponNames[index];
		int end = Array.IndexOf(_weaponNameBuffer, (byte)0, start);
		return Encoding.Latin1.GetString(_weaponNameBuffer, start, (end < 0 ? WeaponNameBufferSize : end) - start);
	}

	private Es1Cockpit Cockpit => Display.Cockpit;

	// ---- The slots.

	/// <summary>
	/// Slot <c>+4</c>, <c>HddDamageScreen_Repaint</c> (<c>000423a8</c>) (docs/es1/simulation/hdd-damage-screen.md#views):
	/// the view drawn −1, so the update redraws the whole page, then <see cref="Draw"/> with no copy. It does not read
	/// <see cref="Es1HddPage.Stage"/>.
	/// </summary>
	public override void Repaint() {
		DrawnView = -1;
		Draw(false);
	}

	/// <summary>Slot <c>+8</c>, <c>HddDamageScreen_Tick</c> (<c>000423c4</c>): <see cref="Draw"/> with the copy.</summary>
	public override void Update() => Draw(true);

	/// <summary>Slot <c>+0xc</c>, <c>HddDamageScreen_HideNoOp</c> (<c>00042399</c>): nothing.</summary>
	public override void Hide() {
	}

	/// <summary>
	/// Slot <c>+0x10</c>, <c>HddDamageScreen_Show</c> (<c>00043294</c>): <see cref="SetView"/> of the view, then the view
	/// drawn −1.
	/// </summary>
	public override void Show() {
		SetView(View);
		DrawnView = -1;
	}

	/// <summary>Slot <c>+0x14</c>, <c>HddDamageScreen_KeyDispatch</c> (<c>0004239f</c>): 0.</summary>
	public override short KeyDispatch(ushort code) => 0;

	// ---- The views.

	/// <summary>
	/// <c>HddDamageScreen_SetView</c> (<c>000423d8</c>) (docs/es1/simulation/hdd-damage-screen.md#views): sets the view, its
	/// name list and its row count, and goes back to the first row. A HERC with no mount manager, which retail reads through,
	/// has no weapon rows, an engine guard.
	/// </summary>
	/// <param name="view">The view.</param>
	public void SetView(int view) {
		View = view;
		RowOffset = 0;
		DrawnOffset = -1;
		switch (view) {
			case StructuralView:
				NameList = StructuralGroup;
				RowTotal = StructuralRows;
				break;
			case InternalView:
				NameList = InternalGroup;
				RowTotal = InternalRows;
				break;
			case WeaponsView:
				NameList = -1;
				RowTotal = (Subject as Es1Mech)?.Mounts?.Mounts.Count ?? 0;
				break;
		}
	}

	/// <summary><c>HddDamageScreen_NextView</c> (<c>0004246c</c>): <see cref="SetView"/> with the view one on, 2 wrapping to 0.</summary>
	public void NextView() => SetView(View < WeaponsView ? View + 1 : StructuralView);

	/// <summary><c>HddDamageScreen_PrevView</c> (<c>00042494</c>): <see cref="SetView"/> with the view one back, 0 wrapping to 2.</summary>
	public void PrevView() => SetView(View < InternalView ? WeaponsView : View - 1);

	/// <summary>
	/// <c>HddDamageScreen_PageDown</c> (<c>000424bc</c>): the row offset plus <see cref="RowCount"/> while that stays below
	/// the row count. What calls it is Open (docs/es1/simulation/hdd-damage-screen.md#open).
	/// </summary>
	public void PageDown() {
		if (RowOffset + RowCount < RowTotal) {
			RowOffset += RowCount;
		}
	}

	/// <summary>
	/// <c>HddDamageScreen_PageUp</c> (<c>000424dc</c>): the row offset less <see cref="RowCount"/> while that stays at or
	/// above 0. What calls it is Open (docs/es1/simulation/hdd-damage-screen.md#open).
	/// </summary>
	public void PageUp() {
		if (RowOffset - RowCount >= 0) {
			RowOffset -= RowCount;
		}
	}

	// ---- Drawing.

	/// <summary>
	/// <c>HddDamageScreen_Update</c> (<c>000424f8</c>)
	/// (docs/es1/simulation/hdd-damage-screen.md#drawing-it--hdddamagescreen_update-000424f8): redraws the whole page on a new
	/// subject, view or row offset, and otherwise the rows and tints whose readings changed. While the display is dark it only
	/// fills the screen.
	///
	/// <para>Engine guards: a subject that is not a HERC, which the display's target step never hands the page, is not drawn,
	/// and a chassis with no <c>.PDG</c> or no such view, where retail reads through a null record, draws no doll and no
	/// region rows.</para>
	/// </summary>
	/// <param name="copy">Whether to copy the drawn rects to the page on the screen.</param>
	private void Draw(bool copy) {
		if (Display.Dropout.Dark) {
			Cockpit.PushCanvasContext().FillRect(Screen.X0, Screen.Y0, Screen.X1, Screen.Y1, PageFill);
			Copy(Screen, copy);
			return;
		}

		Subject = Display.DamageSubject;
		bool newSubject = !ReferenceEquals(Subject, DrawnSubject), newView = View != DrawnView, newOffset = RowOffset != DrawnOffset;
		if (newSubject) {
			SetView(View);
			DrawnSubject = Subject;
		}

		if (newView) {
			DrawnView = View;
		}

		if (newOffset) {
			DrawnOffset = RowOffset;
		}

		bool full = newSubject || newView || newOffset;
		var readings = new short[Es1Mech.DamageReadingCount];
		var data = new ViewData(0, 0, null, null, [], [], (0, 0), 0);
		if (Subject == null) {
			if (!newSubject && !newView) {
				return;
			}

			RowOffset = DrawnOffset;
		} else {
			if (Subject is not Es1Mech machine) {
				return;
			}

			if (View == WeaponsView) {
				RebuildWeaponNames(machine);
			}

			data = ViewOf(machine);
			readings = machine.ReadDamageReadouts();
			if (!full && Same(readings, data.First, data.Compared)) {
				return;
			}
		}

		var canvas = Cockpit.PushCanvasContext();
		var video = canvas.Display;
		video.SourcePage = video.DrawPage;
		if (!newSubject && !newView) {
			if (newOffset) {
				var first = _names[0].Rect;
				var last = _values[RowCount - 1].Rect;
				canvas.FillRect(first.X0, first.Y0, last.X1, last.Y1, PageFill);
			}
		} else {
			canvas.FillRect(Screen.X0, Screen.Y0, Screen.X1, Screen.Y1, PageFill);
			Display.SetSubjectCaption(canvas, _caption);
			if (Subject == null) {
				_noSubject.SetText(canvas, Display.NoSubjectText);
				Copy(Screen, copy);
				return;
			}

			PaintDoll(canvas, data);
		}

		int rows = View == WeaponsView ? data.Icons.Count : data.Regions.Length;
		for (int i = 0; i < rows; i++) {
			DrawRow(canvas, data, readings, i, full, copy);
		}

		Array.Copy(readings, _drawnReadings, _drawnReadings.Length);
		if (full) {
			Copy(Screen, copy);
		}
	}

	/// <summary>
	/// <b>This engine's own:</b> whether an empty mount's name entry is cleared, which leaves its row blank. Retail keeps the
	/// entry an earlier update set, so the row names a weapon of a machine viewed before. From
	/// <see cref="Engine.Settings.TweakSettingDefinitions.FixEmptyHardpointNames"/>.
	/// </summary>
	public static bool BlankEmptyMounts =>
		Engine.Settings.TweakSettings.Current.GetSettingValue(Engine.Settings.TweakSettingDefinitions.FixEmptyHardpointNames);

	/// <summary>
	/// Rebuilds the weapons view's names from the mounts, in retail's 8-byte slots
	/// (docs/es1/simulation/hdd-damage-screen.md#drawing-it--hdddamagescreen_update-000424f8). Nothing bounds retail's copy,
	/// so a long name reads joined to the next one's, which is ported. A copy past the buffer's end, which retail writes into
	/// the globals after it, stops at the end, and a mount past the ten pointers stores none: engine guards.
	/// </summary>
	/// <param name="machine">The subject.</param>
	private void RebuildWeaponNames(Es1Mech machine) {
		var mounts = machine.Mounts?.Mounts ?? [];
		int count = RowTotal, slot = 0;
		RowTotal = 0;
		for (int i = 0; i < count; i++) {
			if (i < mounts.Count && mounts[i] is { } mount) {
				byte[] name = Encoding.Latin1.GetBytes(mount.DisplayName() + "\0");
				int start = slot * WeaponNameSlot;
				if (start < WeaponNameBufferSize) {
					Array.Copy(name, 0, _weaponNameBuffer, start, Math.Min(name.Length, WeaponNameBufferSize - start));
				}

				if (RowTotal < WeaponNameCount) {
					_weaponNames[RowTotal] = start < WeaponNameBufferSize ? start : -1;
				}

				slot++;
			} else if (RowTotal < WeaponNameCount && BlankEmptyMounts) {
				_weaponNames[RowTotal] = -1;
			}

			RowTotal++;
		}
	}

	/// <summary>The current view's readouts, doll and weapon icons for the machine.</summary>
	/// <param name="machine">The subject.</param>
	/// <returns>The view's data.</returns>
	private ViewData ViewOf(Es1Mech machine) {
		var (first, compared, dollView) = View switch {
			StructuralView => (FirstStructural, StructuralRows, StructuralView),
			InternalView => (FirstInternal, InternalRows, InternalView),
			_ => (FirstWeapon, RowTotal, StructuralView),
		};
		var doll = machine.Type.PaperDoll?.Entries is { } views && dollView < views.Length ? views[dollView] : null;
		var origin = ((doll?.Origin.X ?? 0) + Screen.X0, (doll?.Origin.Y ?? 0) + Screen.Y0);
		int end = Math.Min(RowTotal, RowOffset + RowCount);
		var icons = machine.WeaponIcons;
		if (View == WeaponsView && icons.Count < end) {
			end = icons.Count;
		}

		return new ViewData(first, compared, doll, machine.Type.PaperDollPicture(dollView), doll?.Regions ?? [], icons, origin, end);
	}

	/// <summary>
	/// The full redraw's doll: its picture, the weapon icons, and the recolor passes that mute the icons in the structural and
	/// internal views and the doll in the weapons view
	/// (docs/es1/simulation/hdd-damage-screen.md#drawing-it--hdddamagescreen_update-000424f8).
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="data">The view's data.</param>
	private void PaintDoll(Es1PanelCanvas canvas, ViewData data) {
		var (x, y) = data.Origin;
		canvas.Blit(data.Picture, x, y);
		if (View is StructuralView or InternalView) {
			BlitWeaponIcons(canvas, data.Origin, data.Icons);
			foreach (var icon in data.Icons) {
				Es1PaperDoll.RecolorRect(canvas, (int)Es1PaperDoll.RecolorMode.Replace, MutedColor, IconKey, icon.Rect.Offset(x, y));
			}
		} else if (View == WeaponsView) {
			var size = data.Doll?.Size ?? default;
			Es1PaperDoll.RecolorRect(canvas, (int)Es1PaperDoll.RecolorMode.Fill, MutedColor, DollKey, new Es1Rect(x, y, x + size.X, y + size.Y));
			foreach (var region in data.Regions) {
				if (region.ColorId != DollKey) {
					Es1PaperDoll.RecolorRect(canvas, (int)Es1PaperDoll.RecolorMode.Fill, MutedColor, region.ColorId, RegionRect(region).Offset(x, y));
				}
			}

			BlitWeaponIcons(canvas, data.Origin, data.Icons);
			foreach (var icon in data.Icons) {
				Es1PaperDoll.RecolorRect(canvas, (int)Es1PaperDoll.RecolorMode.Replace, IconKey, DollKey, icon.Rect.Offset(x, y));
			}
		}
	}

	/// <summary>
	/// One row (docs/es1/simulation/hdd-damage-screen.md#the-rows): tints its region or weapon icon on the doll and, while the
	/// row is shown, writes its name and integrity.
	///
	/// <para>Engine guards: a structural region with index 1 or 3 in the first row reads itself for the region before it,
	/// where retail reads the bytes before the array; a region index outside the readouts reads 0; a group entry missing from
	/// the strings gives no name; and the weapons view with no region tints nothing.</para>
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="data">The view's data.</param>
	/// <param name="readings">The readouts.</param>
	/// <param name="row">The row.</param>
	/// <param name="full">Whether this is a full redraw.</param>
	/// <param name="copy">Whether to copy the drawn rects to the page on the screen.</param>
	private void DrawRow(Es1PanelCanvas canvas, ViewData data, short[] readings, int row, bool full, bool copy) {
		bool shown = RowOffset <= row && row < data.End, tints = true;
		short tintNew, tintDrawn, nameNew, nameDrawn;
		PaperDollGraphic.ViewRegion? tintRegion, stateRegion;
		Es1Rect rect;
		int key, mode;
		string? name;
		if (View == WeaponsView) {
			var icon = data.Icons[row];
			rect = icon.Rect;
			key = DollKey;
			mode = (int)Es1PaperDoll.RecolorMode.Shift;
			tintNew = nameNew = Reading(readings, data.First + row);
			tintDrawn = nameDrawn = Reading(_drawnReadings, data.First + row);
			tintRegion = stateRegion = data.Regions.Length > 0 ? data.Regions[0] : null;
			name = WeaponName(icon.MountIndex);
		} else {
			var region = data.Regions[row];
			int k = region.Index;
			tintNew = nameNew = Reading(readings, data.First + k);
			tintDrawn = nameDrawn = Reading(_drawnReadings, data.First + k);
			tintRegion = stateRegion = region;
			if (View == StructuralView && k is 0 or 2) {
				tintNew = (short)((tintNew + Reading(readings, data.First + k + 1)) >> 1);
				tintDrawn = (short)((tintDrawn + Reading(_drawnReadings, data.First + k + 1)) >> 1);
			} else if (View == StructuralView && k is 1 or 3) {
				tints = false;
				stateRegion = row > 0 ? data.Regions[row - 1] : region;
			}

			rect = RegionRect(region);
			key = region.ColorId;
			mode = region.RecolorMode;
			name = Display.Text(View == StructuralView ? StructuralGroup : InternalGroup, k);
		}

		var (x, y) = data.Origin;
		rect = rect.Offset(x, y);
		bool setName = shown;
		if (tints && tintRegion != null && (full || tintNew != tintDrawn)) {
			TintGuard = true;
			if (View == WeaponsView) {
				Dword16B0 = 0;
			}

			var (newState, newTint) = Es1PaperDoll.PickRegionTint(tintRegion, tintNew);
			var (drawnState, drawnTint) = Es1PaperDoll.PickRegionTint(tintRegion, tintDrawn);
			if (full || newState != drawnState) {
				if (View == WeaponsView) {
					Es1PaperDoll.RecolorRect(canvas, mode, newTint, full ? key : drawnTint, rect);
				} else {
					Es1PaperDoll.RecolorRectFromArt(canvas, mode, newTint, key, data.Origin, data.Picture, rect);
				}

				Copy(rect, copy);
			}
		}

		short state = 0;
		if (name == null || (!full && nameNew == nameDrawn)) {
			shown = false;
			setName = false;
		} else {
			state = State(stateRegion, nameNew);
			if (!full && state == State(stateRegion, nameDrawn)) {
				setName = false;
			}
		}

		if (!shown) {
			return;
		}

		var font = Display.Font(StateFonts[state]);
		int pair = row - RowOffset;
		if (setName) {
			_names[pair].Font = font;
			_names[pair].SetText(canvas, name);
			Copy(_names[pair].Rect, !full && copy);
		}

		_values[pair].Font = font;
		_values[pair].SetText(canvas, ((0x100 - nameNew) * 100 >> 8).ToString(CultureInfo.InvariantCulture));
		Copy(_values[pair].Rect, !full && copy);
	}

	/// <summary>
	/// <c>HddDamageScreen_BlitWeaponIcons</c> (<c>000432b0</c>): each icon with a bitmap blitted with its flags at its point
	/// plus the origin.
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="origin">The doll's origin.</param>
	/// <param name="icons">The weapon icons.</param>
	private static void BlitWeaponIcons(Es1PanelCanvas canvas, (int X, int Y) origin, IReadOnlyList<Es1WeaponIcon> icons) {
		foreach (var icon in icons) {
			if (icon.Bitmap != null) {
				canvas.Blit(icon.Bitmap, icon.Position.X + origin.X, icon.Position.Y + origin.Y, icon.BlitFlags);
			}
		}
	}

	/// <summary>Compares a run of the readouts with the drawn ones, retail's <c>memcmp</c>; entries past the 42 are not compared.</summary>
	/// <param name="readings">The readouts.</param>
	/// <param name="first">The first entry.</param>
	/// <param name="count">The number of entries.</param>
	/// <returns>Whether they are equal.</returns>
	private bool Same(short[] readings, int first, int count) {
		for (int i = first; i < first + count && i < readings.Length; i++) {
			if (readings[i] != _drawnReadings[i]) {
				return false;
			}
		}

		return true;
	}

	/// <summary>The damage state <see cref="Es1PaperDoll.PickRegionTint"/> gives on the region, or <see cref="Es1PaperDoll.ToConditionState"/> with none.</summary>
	/// <param name="region">The region, or null.</param>
	/// <param name="reading">The reading.</param>
	/// <returns>The state.</returns>
	private static short State(PaperDollGraphic.ViewRegion? region, short reading) =>
		region != null ? Es1PaperDoll.PickRegionTint(region, reading).State : Es1PaperDoll.ToConditionState(reading);

	private static short Reading(short[] readings, int index) => index >= 0 && index < readings.Length ? readings[index] : (short)0;

	private static Es1Rect RegionRect(PaperDollGraphic.ViewRegion region) =>
		new(region.TopLeft.X, region.TopLeft.Y, region.BottomRight.X, region.BottomRight.Y);

	/// <summary><see cref="Es1Cockpit.DrawToCockpit"/> of the rect with 1 when the copy flag is set.</summary>
	/// <param name="rect">The rect.</param>
	/// <param name="copy">Whether to copy.</param>
	private void Copy(Es1Rect rect, bool copy) {
		if (copy) {
			Cockpit.DrawToCockpit(rect);
		}
	}

	/// <summary>What the update reads for the view.</summary>
	/// <param name="First">The first readout.</param>
	/// <param name="Compared">The number of readouts compared.</param>
	/// <param name="Doll">The <c>.PDG</c> view.</param>
	/// <param name="Picture">The view's picture.</param>
	/// <param name="Regions">The view's regions.</param>
	/// <param name="Icons">The weapon icons.</param>
	/// <param name="Origin">The doll's origin on the canvas.</param>
	/// <param name="End">The row the rows shown end at.</param>
	private readonly record struct ViewData(int First, int Compared, PaperDollGraphic.ViewEntry? Doll, DynamixBitmap? Picture,
		PaperDollGraphic.ViewRegion[] Regions, IReadOnlyList<Es1WeaponIcon> Icons, (int X, int Y) Origin, int End);
}
