using Herculan.Engine.Content;
using Herculan.Es1.Panels;
using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Messages;

/// <summary>
/// The pilot channel (<c>DialogPortVtable</c>, <c>000931b6</c>)
/// (docs/es1/simulation/cockpit-messages.md#the-pilot-channel). A squadmate's line goes up in a box of the squadmate's
/// color, sized to the line and centered on the 320-wide screen, with the speaker's name before it. The show plays
/// nothing: the speaker's comm box on the Heads-Down Display speaks the line. The begin and end callbacks of
/// <see cref="Hdd.Es1HddDisplay"/> and the latch writes of <see cref="Hdd.Es1HddCommBox.Service"/> put the line up as
/// the face begins to talk and take it down once the script has ended.
///
/// <para>The box is lifted off the screen and put back around everything that draws under it: the cockpit's frame puts
/// the screen back (<see cref="RestoreBackground"/>) before the 3D pass, and <see cref="Update"/> saves the new screen
/// under it and paints it again after. The view changes and the Heads-Down Display's screen copy do the same around
/// their own draws.</para>
/// </summary>
public sealed class Es1PilotChannel : Es1MessagePort {
	/// <summary>The characters of the message's text <c>PilotMessagePort_ComposeLine</c> appends, its <c>strncat</c>'s count.</summary>
	public const int TextLimit = 0x4a;

	/// <summary><c>000931da</c>, the name a line from no squadmate is signed with, and <c>000931df</c>, what follows the name.</summary>
	public const string NoSpeaker = "XXXX", NameSeparator = ": ";

	/// <summary>The box's left edge less half the line's width, the columns it adds to the width, and the text's center.</summary>
	public const int BoxLeft = 150, BoxPadding = 20, TextCenter = 160;

	/// <summary>The box's fill and frame for a line from no squadmate, the brushes {0, 63} and {4, 53}.</summary>
	public const byte NoSpeakerFill = 63, NoSpeakerFrame = 53;

	private readonly HudFont? _font;

	/// <summary><c>+0x468</c>, the screen under the box.</summary>
	private ushort[]? _under;

	/// <summary><c>+0x46c</c>, the box as painted.</summary>
	private ushort[]? _painted;

	/// <summary>
	/// <c>DialogPort_Ctor</c> (<c>0002f3d8</c>) (docs/es1/simulation/cockpit-messages.md#building-the-two-ports).
	/// Retail's two save buffers are the size of the rect; here each is the size of the box it last saved.
	/// </summary>
	/// <param name="cockpit">The cockpit.</param>
	/// <param name="rect">The channel's rectangle.</param>
	/// <param name="tables">The message tables.</param>
	/// <param name="font"><c>ColorSchemePanels</c>[2], <c>cpred</c> (<c>00092d48</c>), the line's font; none draws no
	/// text and measures 0.</param>
	internal Es1PilotChannel(Es1Cockpit cockpit, Es1Rect rect, Es1MessageTables tables, HudFont? font)
		: base(cockpit, rect, tables) {
		_font = font;
	}

	/// <summary><c>PilotMessagePort_LineBuffer</c> (<c>000b0e64</c>), the line <see cref="SetText"/> last composed.</summary>
	public string LineBuffer { get; private set; } = string.Empty;

	/// <summary>
	/// <c>Ai_PostSquadMessage</c> (<c>0001a188</c>) (docs/es1/simulation/cockpit-messages.md#posting): posts a line
	/// about a machine to the pilot channel, unless the machine is destroyed and <paramref name="force"/> is clear.
	/// With no cockpit built, which retail always has, nothing.
	/// </summary>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="machine">The machine the message is about.</param>
	/// <param name="force">Whether to post though the machine is destroyed.</param>
	/// <param name="id">The message id, whose low byte is posted.</param>
	public static void PostSquadMessage(Es1SimGlobals globals, Es1Mech machine, bool force, short id) {
		if (machine.Destroyed && !force) {
			return;
		}

		globals.CockpitViewInstance?.PilotChannel.Post((byte)id, machine);
	}

	/// <summary>
	/// <c>PilotMessagePort_Show</c> (<c>0002f4f4</c>) (docs/es1/simulation/cockpit-messages.md#the-pilot-channel):
	/// false while a view change is staged. Otherwise puts the current message up in a box sized to it, keeping the
	/// screen under the box and the box as painted for the later repaints, and answers true. As retail's, the saves add
	/// the canvas origin to the box and the restores do not.
	/// </summary>
	protected override bool Show() {
		if (Cockpit.ViewChangeStaged) {
			return false;
		}

		SetText(Current);
		LineUp = true;
		var display = Cockpit.Display;
		int drawn = display.PairDrawn;
		display.SourcePage = drawn;
		var canvas = Cockpit.PushCanvasContext();
		var origin = canvas.Origin;
		int width = _font?.Measure(LineBuffer) ?? 0;
		int x0 = origin.X - (width >> 1) + BoxLeft;
		Box = Box with { X0 = x0, X1 = x0 + width + BoxPadding };
		_under = canvas.SaveRegion(Box.Offset(origin.X, origin.Y));
		int squad = Cockpit.SquadIndexOf(Current?.Subject);
		byte fill = squad == -1 ? NoSpeakerFill : (byte)Es1Cockpit.SquadSlotColor(squad);
		byte frame = squad == -1 ? NoSpeakerFrame : (byte)(fill - 1);
		canvas.FillRect(Box.X0, Box.Y0, Box.X1, Box.Y1, fill);
		canvas.OutlineRect(Box.X0, Box.Y0, Box.X1, Box.Y1, frame);
		canvas.DrawString(_font, LineBuffer, origin.X + TextCenter - (width >> 1), Box.Y1 - 1);
		CopyBoxBetweenPages(1);
		_painted = canvas.SaveRegion(Box.Offset(origin.X, origin.Y));
		if (Cockpit.CurrentView != Es1CockpitViews.ExternalView) {
			display.Cursor.Show();
		}

		display.DrawPage = drawn;
		return true;
	}

	/// <summary>
	/// <c>PilotMessagePort_ComposeLine</c> (<c>0002f454</c>): composes <see cref="LineBuffer"/> from the speaker's
	/// name, <see cref="NameSeparator"/> and the record's first <see cref="TextLimit"/> characters, or empties it with
	/// no record; answers it. A subject in no squadmate slot, a null one included, is signed <see cref="NoSpeaker"/>. A
	/// slot whose name is not set, which retail's squadmates never are, reads as empty, an engine guard.
	/// </summary>
	/// <param name="record">The message, or null.</param>
	protected override string SetText(Es1QueuedMessage? record) {
		if (record == null) {
			LineBuffer = string.Empty;
			return LineBuffer;
		}

		int squad = Cockpit.SquadIndexOf(record.Subject);
		string name = squad == -1 ? NoSpeaker : Cockpit.SquadPilotName(squad) ?? string.Empty;
		string text = record.Text ?? string.Empty;
		LineBuffer = name + NameSeparator + (text.Length > TextLimit ? text[..TextLimit] : text);
		return LineBuffer;
	}

	/// <summary>
	/// <c>PilotMessagePort_Erase</c> (<c>0002f7ec</c>) (docs/es1/simulation/cockpit-messages.md#the-pilot-channel), the
	/// take-down: runs the end callbacks, then puts the screen under the box back. True with the line down, including
	/// when none was up; false while a view change holds it up.
	/// </summary>
	protected override bool Erase() {
		if (!LineUp) {
			return true;
		}

		if (Cockpit.ViewChangeStaged) {
			return false;
		}

		if (Current is { } current) {
			foreach (var callback in EndCallbacks) {
				callback(current);
			}
		}

		Restore(Cockpit.PushCanvasContext(), _under);
		CopyBoxBetweenPages(1);
		LineUp = false;
		return true;
	}

	/// <summary>
	/// <c>PilotMessagePort_Update</c> (<c>0002f8c4</c>), once a frame after the gunsight
	/// (docs/es1/simulation/main-loop.md#the-frame): repaints a line that is up unless a view change is staged, then
	/// runs <see cref="Es1MessagePort.Tick"/>. It sets no ready latch.
	/// </summary>
	public override void Update() {
		if (LineUp && !Cockpit.ViewChangeStaged) {
			Cockpit.Display.SourcePage = Cockpit.Display.PairDrawn;
			Paint();
		}

		Tick();
	}

	/// <summary>
	/// <c>PilotMessagePort_RestoreBackground</c> (<c>0002fb74</c>): while a line is up, puts the screen under the box
	/// back, lifting the box off the draw page.
	/// </summary>
	public override void RestoreBackground() {
		if (LineUp) {
			Restore(Cockpit.PushCanvasContext(), _under);
		}
	}

	/// <summary>
	/// <c>PilotMessagePort_RedrawFromSaveUnder</c> (<c>0002fbd0</c>): while a line is up, saves the screen under the
	/// box anew and puts the painted box back over it. Unlike the show it tests no view change.
	/// </summary>
	public override void Paint() {
		if (!LineUp) {
			return;
		}

		var canvas = Cockpit.PushCanvasContext();
		_under = canvas.SaveRegion(Box.Offset(canvas.Origin.X, canvas.Origin.Y));
		Restore(canvas, _painted);
	}

	/// <summary>Puts saved cells back at the box's top-left (<c>Region_Restore</c>); none puts back nothing.</summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="cells">The saved cells, or null.</param>
	private void Restore(Es1PanelCanvas canvas, ushort[]? cells) {
		if (cells != null) {
			canvas.RestoreRegion(Box, Box.X0, Box.Y0, cells);
		}
	}
}
