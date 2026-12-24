using System.Text;
using HercWorks.Core.Data.File.Dat.Sim;
using Herculan.Engine.Content;
using Herculan.Es1.Panels;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell.Menus;

/// <summary>
/// The name box, class <c>MTEditBox</c> (docs/es1/shell/career.md#the-name-box): a framed line of up to 12 typed
/// characters after a blinking caret, the <c>.DLG</c>'s kind-2 record.
/// </summary>
public sealed class Es1MTEditBox : Es1DUIControl {
	/// <summary>The bytes of the text, which the constructor zeroes and <c>Esc</c> clears.</summary>
	public const int TextLength = 13;

	/// <summary>A character is stored only while the cursor is below this.</summary>
	private const short MaxCursor = 12;

	/// <summary>
	/// The bytes the box's indexes reach (docs/es1/shell/career.md#past-the-end). Past <see cref="TextLength"/> retail reads
	/// whatever the allocation left; they are zero here, and an index past them reads 0 and writes nothing, engine guards.
	/// </summary>
	private const int BufferLength = 0x86 - 0x46;

	/// <summary>The caret's inset from the rect's left, top and bottom, and the text's from its left and bottom.</summary>
	private const int Inset = 3;

	/// <summary>The caret's color.</summary>
	private const byte CaretColor = 0x17;

	/// <summary>The box's <c>Shell_Fonts</c> entry, the second <c>nm_green</c>.</summary>
	private const int FontSlot = 7;

	/// <summary>The <c>STYLES.DAT</c> record the box is framed with.</summary>
	private const int FrameStyle = 3;

	/// <summary>The cursor at which <see cref="Invalidate"/>'s third path stops moving the first character shown.</summary>
	private const short PlaceCursorBound = 13;

	private readonly Es1ShellData _data;
	private readonly Es1MenuGlobals _globals;
	private readonly byte[] _text = new byte[BufferLength];

	/// <summary><c>MTEditBox_Ctor</c> (<c>0001f442</c>) (docs/es1/shell/career.md#the-name-box).</summary>
	/// <param name="data">The shell's shared data.</param>
	/// <param name="globals">The menus' globals.</param>
	/// <param name="id">The box's id.</param>
	/// <param name="rect">The box's rectangle.</param>
	public Es1MTEditBox(Es1ShellData data, Es1MenuGlobals globals, short id, Es1Rect rect) : base(false, 0, rect) {
		_data = data;
		_globals = globals;
		Id = id;
		if (!globals.DebugMode && !globals.ScanKeysRegistered) {
			// 00027bbf, the keyboard device's getter, whose answer is dropped.
			globals.Keyboard?.AddSubscriber(globals.ScanKeySubscriber, ScanKeyCodes);
			globals.ScanKeysRegistered = true;
		}

		Tracking = 2;
		Frame = data.Styles is { } styles && FrameStyle < styles.Styles.Length ? styles.Styles[FrameStyle] : null;
		Font = data.Fonts[FontSlot];
		Alignment = 0;
		CaretX = Rect.X0 + Inset;
		Cursor = 0;
		FirstShown = 0;
		End = 1;
		Changed = false;
	}

	/// <summary>The codes <c>Shell_ScanKeySubscriber</c> is registered for.</summary>
	internal static readonly byte[] ScanKeyCodes =[0x39, 0x4b, 0x4d, 0x48, 0x50, 0x0e, 0x47, 0x4f, 0x01, 0x53];

	/// <summary><c>+0x28</c>: the <i>x</i> of the last press, and the caret's <i>x</i> once placed.</summary>
	public short TrackX { get; private set; }

	/// <summary>The caret line's <i>x</i>.</summary>
	public int CaretX { get; private set; }

	/// <summary>The font, <c>nm_green</c>.</summary>
	public HudFont? Font { get; }

	/// <summary>The alignment the draw sets on the render context.</summary>
	public int Alignment { get; }

	/// <summary>The index the next character goes to.</summary>
	public short Cursor { get; private set; }

	/// <summary>The first character shown.</summary>
	public short FirstShown { get; private set; }

	/// <summary>The text's length + 1 as the slots keep it, which is not always the length (docs/es1/shell/career.md#past-the-end).</summary>
	public short End { get; private set; }

	/// <summary>The frame record.</summary>
	public Es1WidgetStyle? Frame { get; }

	/// <summary>A byte of the text; 0 outside the bytes kept, an engine guard.</summary>
	/// <param name="index">The byte's offset in the text.</param>
	private byte At(int index) => index >= 0 && index < _text.Length ? _text[index] : (byte)0;

	private void Set(int index, byte value) {
		if (index >= 0 && index < _text.Length) {
			_text[index] = value;
		}
	}

	/// <summary>
	/// The byte's width in <see cref="Font"/>. A byte the font has no glyph for is 0 wide here; the base game reads before
	/// its width table.
	/// </summary>
	private int GlyphWidth(byte c) => Font?.Width((char)c) ?? 0;

	/// <summary>Slot <c>+4</c>, <c>MTEditBox_Dtor</c> (<c>0001f66f</c>).</summary>
	public override void Dtor() {
		if (_globals.ScanKeysRegistered) {
			_globals.Keyboard?.RemoveSubscriber(_globals.ScanKeySubscriber);
			_globals.ScanKeysRegistered = false;
		}
	}

	/// <summary>
	/// Slot <c>+8</c>, <c>MTEditBox_Draw</c> (<c>0001f738</c>): the frame, the caret while pushed and blinking on, and the
	/// non-zero bytes from <see cref="FirstShown"/> to <see cref="End"/>, that one included.
	/// </summary>
	public override void Draw(Es1ShellRenderContext context) {
		context.Alignment = Alignment;
		var canvas = context.Canvas;
		Es1CornerFrame.Draw(canvas, Frame, Rect, _data.Corners);
		if (State == Pushed && _globals.BlinkOn()) {
			canvas.DrawLine(CaretX, Rect.Y1 - Inset, CaretX, Rect.Y0 + Inset, CaretColor);
		}

		int x = Rect.X0 + Inset;
		for (short i = FirstShown; i <= End; i++) {
			byte c = At(i);
			if (c != 0) {
				canvas.DrawString(Font, ((char)c).ToString(), x, Rect.Y1 - Inset);
				x += GlyphWidth(c);
			}
		}

		Changed = false;
	}

	/// <summary>
	/// Slot <c>+0xc</c>, <c>MTEditBox_PlaceCursor</c> (<c>0001f85f</c>): the cursor moved by <see cref="TrackX"/>
	/// (docs/es1/shell/career.md#the-name-box). With the cursor at 13 or more retail's loop never ends; here it stops, an
	/// engine guard.
	/// </summary>
	public override void Invalidate() {
		if (TrackX < Rect.X0 + Inset) {
			if (FirstShown > 0) {
				FirstShown--;
				Cursor--;
				SetCaret(Rect.X0 + Inset);
				Changed = true;
			}

			return;
		}

		if (TrackX <= Rect.X1 - Inset) {
			int x = Rect.X0 + Inset;
			for (short i = FirstShown; i <= End; i++) {
				byte c = At(i);
				int width = c == 0 ? 1 : GlyphWidth(c);
				x += width;
				if (x - width <= TrackX && TrackX < x) {
					Cursor = i;
					UpdateCaret();
					Changed = true;
				}
			}

			return;
		}

		while (Rect.X1 - Inset < TrackX && Cursor < PlaceCursorBound) {
			FirstShown++;
			UpdateCaret();
		}

		Changed = true;
	}

	/// <summary>The caret's <i>x</i> and <see cref="TrackX"/> set.</summary>
	/// <param name="x">The caret's <i>x</i>.</param>
	private void SetCaret(int x) {
		CaretX = x;
		TrackX = (short)x;
	}

	/// <summary>
	/// <c>MTEditBox_UpdateCaret</c> (<c>0001f9a0</c>): the caret after the bytes from <see cref="FirstShown"/> up to the
	/// cursor.
	/// </summary>
	private void UpdateCaret() {
		short x = (short)(Rect.X0 + Inset);
		for (short i = FirstShown; i < Cursor; i++) {
			x += (short)GlyphWidth(At(i));
		}

		SetCaret(x);
	}

	/// <summary>Slot <c>+0x30</c>, <c>MTEditBox_GetText</c> (<c>0001f647</c>): the text up to its first 0 byte.</summary>
	public string GetText() {
		int end = Array.IndexOf(_text, (byte)0);
		return Encoding.Latin1.GetString(_text, 0, end < 0 ? _text.Length : end);
	}

	/// <summary>Slot <c>+0x38</c>, <c>MTEditBox_SetTrackPoint</c> (<c>0001f656</c>).</summary>
	/// <param name="x">The point's column.</param>
	/// <param name="y">The point's row, which the box does not keep.</param>
	public override void SetTrackPoint(int x, int y) => TrackX = (short)x;

	/// <summary>
	/// Slot <c>+0x3c</c>, <c>MTEditBox_TypeChar</c> (<c>0001fa19</c>): a printable character stored at the cursor, the
	/// expansion taking codes to <c>0xff</c>.
	/// </summary>
	/// <param name="value">The character.</param>
	public override void SetTextFromTable(short value) => TypeChar((ushort)value);

	/// <inheritdoc cref="SetTextFromTable"/>
	private void TypeChar(ushort value) {
		if (value > 0x1f && value < (_data.Build.IsExpansion ? 0x100 : 0x80) && Cursor < MaxCursor) {
			Set(Cursor, (byte)value);
			Cursor++;
			End++;
			UpdateCaret();
		}

		Changed = true;
	}

	/// <summary>
	/// Slot <c>+0x40</c>, <c>MTEditBox_HandleKey</c> (<c>0001fa7e</c>): the ten editing keys
	/// (docs/es1/shell/career.md#the-name-box). Nothing while inactive.
	/// </summary>
	/// <param name="code">The key code.</param>
	public override void SendKey(short code) {
		if (State == Inactive) {
			return;
		}

		switch (code) {
			case 0x39:
				TypeChar(0x20);
				break;
			case 0x4b:
				if (Cursor != 0) {
					Cursor--;
				}

				UpdateCaret();
				break;
			case 0x4d:
				if (Cursor < End - 1) {
					Cursor++;
				}

				UpdateCaret();
				break;
			case 0x0e:
				Backspace();
				UpdateCaret();
				break;
			case 0x01:
				Array.Clear(_text, 0, TextLength);
				FirstShown = 0;
				Cursor = 0;
				End = 1;
				SetCaret(Rect.X0 + Inset);
				break;
			case 0x47:
				FirstShown = 0;
				Cursor = 0;
				SetCaret(Rect.X0 + Inset);
				break;
			case 0x4f:
				Cursor = (short)(End - 1);
				UpdateCaret();
				break;
			case 0x53:
				Delete();
				break;
		}

		Changed = true;
	}

	/// <summary><c>Backspace</c> (docs/es1/shell/career.md#the-name-box).</summary>
	private void Backspace() {
		if (Cursor == 0) {
			Cursor = 0;
			FirstShown = 0;
			End = 1;
		} else if (End - 1 == Cursor) {
			End--;
			Cursor--;
			Set(Cursor, 0);
		} else {
			Cursor--;
			Set(Cursor, 0x20);
		}
	}

	/// <summary><c>Del</c>: the bytes after the cursor moved one to the left.</summary>
	private void Delete() {
		if (Cursor >= End - 1) {
			return;
		}

		short i = Cursor;
		for (; i < End - 1; i++) {
			Set(i, At(i + 1));
		}

		Set(i, 0);
		End--;
	}
}
