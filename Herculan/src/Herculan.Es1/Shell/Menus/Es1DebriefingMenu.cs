using System.Globalization;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Shell.MessageBox;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell.Menus;

/// <summary>
/// The debriefing's screen object, class <c>DebriefingMenu</c>, screens 1510 and 1520
/// (docs/es1/shell/debriefing.md).
/// </summary>
public sealed class Es1DebriefingMenu : Es1Menu {
	/// <summary>A single mission's debriefing, <c>dlg\menu1510.dlg</c>.</summary>
	public const short Screen = 1510;

	/// <summary>A career's debriefing, <c>dlg\menu1520.dlg</c>.</summary>
	public const short CareerScreen = 1520;

	/// <summary>The results panel, the kind-14 hotspot whose handler is <see cref="ResultsHandler"/>.</summary>
	public const short ResultsPanel = 1522;

	/// <summary>The controls of the five ids of the table at <c>00080c64</c>.</summary>
	private const short PageUp = 101, PageDown = 102, MainMenu = 1000, Mission = 1100, Proceed = 1710;

	/// <summary>The career menu, which PROCEED > sets <see cref="Es1ShellScreens.ReturnScreen"/> to.</summary>
	private const short CareerMenu = 1200;

	/// <summary>The <c>.ANM</c> MAIN MENU and MISSION > leave with.</summary>
	private const string LeaveAnm = "anm\\esiege2.anm";

	private readonly Es1ShellDialog _dialog;

	/// <summary>
	/// <c>DebriefingMenu_Ctor</c>'s (<c>0002c422</c>) screen object; its load of the block is <see cref="Load"/>'s, which the
	/// screen's case runs next.
	/// </summary>
	/// <param name="context">What the shell's menus are built with.</param>
	/// <param name="dialog"><c>Shell_Dialog</c> (<c>0009afc8</c>), which the debriefing is loaded into.</param>
	public Es1DebriefingMenu(Es1MenuContext context, Es1ShellDialog dialog) : base(context) {
		_dialog = dialog;
	}

	/// <summary>
	/// <c>DebriefingMenu_Ctor</c>'s load (docs/es1/shell/debriefing.md#opening-it): the mission's <c>DEB:</c> block for its
	/// outcome, on its first page. The waits are those of the box the load deletes.
	/// </summary>
	public IEnumerable<Es1ShellWait> Load() {
		var mission = Context.Mission;
		bool matched = Engine.Settings.TweakSettings.Current.GetSettingValue(Settings.Es1TweakSettingDefinitions.FixDebriefings);
		foreach (var wait in _dialog.LoadConditional(mission.Outcome, Es1MissionText.DebriefingTag, mission.TextPath, mission.ReadFlag,
				matched ? (ordinal, blocks) => MatchedBlock(ordinal, blocks, mission.RestoredMissionKind) : null)) {
			yield return wait;
		}
	}

	/// <summary>
	/// The block written for an outcome where the file has the other kinds' count of blocks. Kinds 0, 1, 2 and 6 report a
	/// clean success, then success and failure by the squad's four damage tiers, nine in all; the rest have eight, with no
	/// block of its own for the clean success (docs/es1/shell/debriefing.md#which-text). Retail reads the block of the
	/// outcome's ordinal whatever the count, so in such a file it shows a neighbor's. <b>This engine's own</b>, under
	/// <see cref="Settings.Es1TweakSettingDefinitions.FixDebriefings"/>.
	/// </summary>
	/// <param name="ordinal">The outcome's ordinal.</param>
	/// <param name="blocks">The file's count of <c>DEB:</c> blocks.</param>
	/// <param name="kind">The mission's kind, its header word 3.</param>
	internal static short MatchedBlock(short ordinal, int blocks, short kind) {
		bool nineOutcomes = kind is 0 or 1 or 2 or 6;
		return (nineOutcomes, blocks) switch {
			(true, 8) when ordinal > 0 => (short)(ordinal - 1),
			(false, 9) when ordinal > 3 => (short)(ordinal + 1),
			_ => ordinal,
		};
	}

	/// <summary>
	/// Slot <c>+8</c>, <c>DebriefingMenu_OnMessage</c> (<c>0002c638</c>)
	/// (docs/es1/shell/debriefing.md#the-buttons-and-keys).
	/// </summary>
	public override void OnMessage(ref Es1MenuMessage message) {
		var screens = Context.Screens;
		switch (message.Target) {
			case PageUp:
				// 0002c661.
				_dialog.PrevPage();
				break;
			case PageDown:
				// 0002c670.
				_dialog.NextPage();
				break;
			case MainMenu:
			case Mission:
				// 0002c67f and 0002c6a3: the return screen the button's own id.
				screens.ReturnScreen = message.Target;
				screens.AnmName = LeaveAnm;
				screens.AnmMode = 2;
				break;
			case Proceed:
				// 0002c6c7: the target 5555 when the word +0xa8 of the roster's record its word +7 selects is not -1,
				// read from the roster in either mode, not through CareerRecord_Current.
				if (Context.Mission.Roster.CurrentRecord.Equipment.LastKind != -1) {
					message = message with { Target = Es1CareerMenu.TechRelease };
				}

				screens.ReturnScreen = CareerMenu;
				break;
		}
	}

	/// <summary>
	/// Slot <c>+4</c>, <c>DebriefingMenu_Dtor</c> (<c>0002c574</c>) (docs/es1/shell/debriefing.md#leaving-it): the
	/// debriefing's box deleted on every way out. Its destructor waits for nothing, so the deletion is run through here.
	/// </summary>
	public override void Dtor() {
		foreach (var _ in _dialog.DeleteBox()) {
		}
	}

	/// <summary>The panel's font slots: <c>cstats_2</c> for the labels, <c>cstats_1</c> for the values.</summary>
	private const int LabelFontSlot = 9, ValueFontSlot = 8;

	/// <summary>The panel's fill and frame color.</summary>
	private const byte PanelColor = 0x1f;

	/// <summary>The handler of the hotspot 1522, <c>DebriefingResultsHotspot_Draw</c>.</summary>
	/// <param name="context">The menus' shared context.</param>
	public static Es1HotspotHandler ResultsHandler(Es1MenuContext context) => (render, rect, _) => DrawResults(context, render, rect);

	/// <summary>
	/// <c>DebriefingResultsHotspot_Draw</c> (<c>000175d7</c>) (docs/es1/shell/debriefing.md#the-results-panel), in the
	/// window's render context. The labels count from <see cref="Es1ShellLines.StatsLines"/>.
	/// </summary>
	/// <param name="context">The menu context.</param>
	/// <param name="render">The render context drawn through.</param>
	/// <param name="rect">The hotspot's rectangle.</param>
	private static void DrawResults(Es1MenuContext context, Es1ShellRenderContext render, Es1Rect rect) {
		var data = context.Data;
		var mission = context.Mission;
		var results = mission.Results;
		var labels = data.Fonts[LabelFontSlot];
		var values = data.Fonts[ValueFontSlot];
		int x0 = rect.X0, y0 = rect.Y0;

		render.Alignment = 0;
		// Raster_FillFrameRectColours (0004b8d8): the rect filled under the brush {0, fill}, then its edges under {4, frame}.
		var canvas = render.Canvas;
		canvas.FillRect(rect.X0, rect.Y0, rect.X1, rect.Y1, PanelColor);
		canvas.OutlineRect(rect.X0, rect.Y0, rect.X1, rect.Y1, PanelColor);

		// The labels, in the code's order: SALVAGE:, KILLS, HERCS:, FLYERS:, STRUCTURES:, SQUAD LOSSES:, WEAPONS RECOVERED:,
		// NEW TECHNOLOGY RECOVERED:, YOURS and TOTAL.
		int stats = data.Lines.StatsLines;
		render.DrawString(labels, Line(data, stats + 4), x0 + 5, y0 + 8);
		render.DrawString(labels, Line(data, stats + 5), x0 + 5, y0 + 17);
		render.DrawString(labels, Line(data, stats + 6), x0 + 14, y0 + 26);
		render.DrawString(labels, Line(data, stats + 8), x0 + 14, y0 + 35);
		render.DrawString(labels, Line(data, stats + 7), x0 + 14, y0 + 44);
		render.DrawString(labels, Line(data, stats + 12), x0 + 5, y0 + 53);
		render.DrawString(labels, Line(data, stats + 13), x0 + 5, y0 + 62);
		render.DrawString(labels, Line(data, stats + 14), x0 + 5, y0 + 71);
		render.DrawString(labels, Line(data, stats + 10), x0 + 83, y0 + 17);
		render.DrawString(labels, Line(data, stats + 11), x0 + 118, y0 + 17);

		// The salvage, the dword 0007fcf4.
		render.DrawString(values, Decimal(results.Salvage), x0 + 89, y0 + 8);

		// YOURS: the words +0x25, +0x29 and +0x27 of CareerRecord_Current's record, its pilot entry 0's gains of HERCs, flyers
		// and structures. In Shell_Mode 0 the results' read sets the record before this screen opens; the test for it is an
		// engine guard.
		if (mission.CurrentRecord is { } record) {
			short[] gains = record.Pilots[0].Gains;
			render.DrawString(values, Decimal(gains[0]), x0 + 94, y0 + 26);
			render.DrawString(values, Decimal(gains[2]), x0 + 94, y0 + 35);
			render.DrawString(values, Decimal(gains[1]), x0 + 94, y0 + 44);
		}

		// SQUAD LOSSES:, the word 0007ebca.
		render.DrawString(values, Decimal(results.LostPilots), x0 + 94, y0 + 53);

		// TOTAL: the words 0009ae5c, 0009ae60 and 0009ae5e, HERCs, flyers and structures.
		render.DrawString(values, Decimal(results.Totals[0]), x0 + 127, y0 + 26);
		render.DrawString(values, Decimal(results.Totals[2]), x0 + 127, y0 + 35);
		render.DrawString(values, Decimal(results.Totals[1]), x0 + 127, y0 + 44);

		// WEAPONS RECOVERED:, the pair count 000817cc; the results' read keeps no pairs for a negative count, so such a count
		// shows 0 here where retail shows the word.
		render.DrawString(values, Decimal(results.Pairs.Length), x0 + 127, y0 + 62);

		render.Alignment = 2;
		render.FieldWidth = rect.X1 - rect.X0;
		render.DrawString(values, data.NewTechnology, x0, y0 + 81);
	}

	/// <summary>A line of <c>eng\watext.bin</c>; null past the table or without it, an engine guard.</summary>
	/// <param name="data">The shell's shared data.</param>
	/// <param name="number">The line's number.</param>
	private static string? Line(Es1ShellData data, int number) => data.Text is { } text && number < text.Length ? text[number] : null;

	/// <summary>The signed decimal, <c>sprintf</c>'s <c>%d</c> and <c>%ld</c>.</summary>
	private static string Decimal(int value) => value.ToString(CultureInfo.InvariantCulture);
}
