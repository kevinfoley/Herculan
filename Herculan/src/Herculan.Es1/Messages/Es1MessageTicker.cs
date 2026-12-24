using Herculan.Engine.Content;
using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Messages;

/// <summary>
/// The computer's ticker (table <c>00092f0a</c>) (docs/es1/simulation/cockpit-messages.md#the-ticker). Its line is
/// centered in a plain box, blinks when the line asks for it and comes with a tone; nothing scrolls and nothing is
/// spoken.
/// </summary>
public sealed class Es1MessageTicker : Es1MessagePort {
	/// <summary>The characters of a line <c>MessagePort_SetText</c> copies, its <c>strncpy</c>'s count.</summary>
	public const int TextLimit = 0x50;

	/// <summary>The box's fill, the brush {0, 63}.</summary>
	public const byte FillColor = 63;

	/// <summary>The clock's bit a blinking line is drawn on.</summary>
	public const uint BlinkBit = 0x20;

	private readonly HudFont? _font;

	/// <summary>
	/// The build <c>Cockpit_LoadPanel</c> inlines (docs/es1/simulation/cockpit-panel.md#building-it).
	/// </summary>
	/// <param name="cockpit">The cockpit.</param>
	/// <param name="rect">The ticker's rectangle.</param>
	/// <param name="tables">The message tables.</param>
	/// <param name="font"><c>ColorSchemePanels</c>[2], <c>cpred</c> (<c>00092d48</c>), the line's font; none draws no
	/// text.</param>
	internal Es1MessageTicker(Es1Cockpit cockpit, Es1Rect rect, Es1MessageTables tables, HudFont? font)
		: base(cockpit, rect, tables) {
		_font = font;
	}

	/// <summary><c>+0x468</c>, the blink latch.</summary>
	public bool Blink { get; private set; }

	/// <summary><c>MessagePort_TextBuffer</c> (<c>000b0eb4</c>), the line <see cref="SetText"/> last copied.</summary>
	public string TextBuffer { get; private set; } = string.Empty;

	/// <summary>
	/// <c>Computer_PostMessage</c> (<c>0001a154</c>) (docs/es1/simulation/cockpit-messages.md#posting): posts a line of
	/// the computer's to the ticker. With no cockpit built, which retail always has, nothing.
	/// </summary>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="id">The message id, whose low byte is posted.</param>
	public static void ComputerPostMessage(Es1SimGlobals globals, short id) =>
		globals.CockpitViewInstance?.Ticker.Post((byte)id, null);

	/// <summary>
	/// The <c>Sound_Play</c> id of the tone <c>MessagePort_Show</c> plays for a message, through
	/// <c>MessagePort_ToneTable</c> (<c>000931e4</c>); none for an id the table does not cover.
	/// </summary>
	/// <param name="id">The message id.</param>
	public static short? ToneFor(short id) => id switch {
		0x10 or 0x12 or 0x1b or 0x1c => 0x17,
		8 or 0xb or 0xc or 0xd or 0xf or 0x11 or 0x13 or 0x14 => 0x18,
		6 or 0xe => 0x19,
		>= 0 and <= 0x21 => 0x1a,
		_ => null,
	};

	/// <summary>
	/// <c>MessagePort_Show</c> (<c>0002f96c</c>) (docs/es1/simulation/cockpit-messages.md#the-ticker): puts the current
	/// message up on the screen with its tone. Some ids also set or clear the blink latch. Answers true.
	/// </summary>
	protected override bool Show() {
		SetText(Current);
		LineUp = true;
		Paint();
		CopyBoxBetweenPages(1);
		short id = Current?.Id ?? -1;
		if (id == 0x1f) {
			Blink = true;
		} else if (id is 0x20 or 0x21) {
			Blink = false;
		}

		if (ToneFor(id) is { } tone) {
			Cockpit.Globals.Sound.Play(tone);
		}

		return true;
	}

	/// <summary>
	/// <c>MessagePort_SetText</c> (<c>0002f934</c>): copies the record's first <see cref="TextLimit"/> characters into
	/// <see cref="TextBuffer"/>, which is left empty with no record; answers it.
	/// </summary>
	/// <param name="record">The message, or null.</param>
	protected override string SetText(Es1QueuedMessage? record) {
		string text = record?.Text ?? string.Empty;
		TextBuffer = text.Length > TextLimit ? text[..TextLimit] : text;
		return TextBuffer;
	}

	/// <summary>
	/// <c>MessagePort_Erase</c> (<c>0002fb18</c>): fills the box, on the screen too, and takes the line down. Answers
	/// true whether or not a line was up.
	/// </summary>
	protected override bool Erase() {
		var canvas = Cockpit.PushCanvasContext();
		canvas.FillRect(Box.X0, Box.Y0, Box.X1, Box.Y1, FillColor);
		CopyBoxBetweenPages(1);
		LineUp = false;
		return true;
	}

	/// <summary>
	/// <c>MessageTicker_Update</c> (<c>0002fab8</c>) (docs/es1/simulation/cockpit-messages.md#the-ticker), once a
	/// frame: repaints a line that is up, runs <see cref="Es1MessagePort.Tick"/> with
	/// <see cref="Input.Es1Preferences.MessagePortShowEnabled"/> set for the call, and readies a due message. So a
	/// message goes up the frame after it comes due, and the ticker shows whatever the "RADIO" option holds.
	/// </summary>
	public override void Update() {
		var preferences = Cockpit.Preferences;
		bool saved = preferences.MessagePortShowEnabled;
		preferences.MessagePortShowEnabled = true;
		if (LineUp && !Cockpit.ViewChangeStaged) {
			Paint();
		}

		Tick();
		if (Due) {
			Ready = true;
		}

		preferences.MessagePortShowEnabled = saved;
	}

	/// <summary>
	/// <c>MessageTicker_Paint</c> (<c>0002fa00</c>) (docs/es1/simulation/cockpit-messages.md#the-ticker): fills the box
	/// and draws the line centered in it, unless no line is up or a blinking line is in its off phase. The expansion's
	/// (<c>ES1XDBSIM 000330dc</c>) draws nothing at all unless <c>CockpitView_RectCornerVisible</c> passes the box.
	/// </summary>
	public override void Paint() {
		if (Cockpit.Globals.Build.IsExpansion && !Cockpit.RectCornerVisible(Box)) {
			return;
		}

		var canvas = Cockpit.PushCanvasContext();
		int width = _font?.Measure(TextBuffer) ?? 0;
		int x = Box.X0 + ((Box.X1 - Box.X0) >> 1) - (width >> 1);
		canvas.FillRect(Box.X0, Box.Y0, Box.X1, Box.Y1, FillColor);
		if (LineUp && (!Blink || (Now & BlinkBit) != 0)) {
			canvas.DrawString(_font, TextBuffer, x, Box.Y1 - 1);
		}
	}
}
