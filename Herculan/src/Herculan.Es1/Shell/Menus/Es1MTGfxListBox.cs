using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Dyn;
using Herculan.Es1.Panels;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell.Menus;

/// <summary>
/// A picture tile, a <c>.DLG</c> kind-16 record's control, class <c>MTGfxListBox</c>
/// (docs/es1/shell/menu-controls.md#the-picture-tile): one frame of a bitmap array inside the rect. The base classes'
/// fields are kept here, as <see cref="Es1MTStrListBox"/> keeps them.
/// </summary>
public sealed class Es1MTGfxListBox : Es1DUIControl {
	/// <summary>The <c>STYLES.DAT</c> record the empty frame is drawn with.</summary>
	private const int FrameStyle = 3;

	/// <summary>The frame color the constructor stores.</summary>
	private const short DefaultFrameColor = 10;

	private readonly Es1ShellData _data;
	private readonly Es1MenuBanks _banks;

	/// <summary>
	/// <c>MTGfxListBox_Ctor</c> (<c>0001eaef</c>) (docs/es1/shell/menu-controls.md#the-picture-tile). A bank of none counts 0
	/// frames and keeps the word as the frame, an engine guard where retail reads the count through a null pointer and divides
	/// by it.
	/// </summary>
	/// <param name="data">The shell's shared data.</param>
	/// <param name="banks">The banks <see cref="Dtor"/> hands <paramref name="bank"/> back to, retail's statics.</param>
	/// <param name="max">The slider's maximum, before the bank's frame count replaces it.</param>
	/// <param name="min">The slider's minimum.</param>
	/// <param name="word">The word the frame is taken from.</param>
	/// <param name="id">The tile's control id.</param>
	/// <param name="bank">The tile's frames, or null.</param>
	/// <param name="rect">The tile's rectangle.</param>
	public Es1MTGfxListBox(Es1ShellData data, Es1MenuBanks banks, short max, short min, short word, short id,
			IReadOnlyList<DynamixBitmap>? bank, Es1Rect rect) : base(false, 0, rect) {
		_data = data;
		_banks = banks;
		Id = id;
		Min = min;
		Count = max;
		TrackY = word;
		PreviousTrackY = word;
		ThumbHeight = 1;
		Tracking = 1;
		Bank = bank;
		Count = (short)(bank?.Count ?? 0);
		Frame = Count != 0 ? (short)(word % Count) : word;
		Style = data.Styles is { } styles && FrameStyle < styles.Styles.Length ? styles.Styles[FrameStyle] : null;
		FrameColor = DefaultFrameColor;
		Framed = false;
		Changed = false;
	}

	/// <summary>The slider's minimum.</summary>
	public short Min { get; }

	/// <summary>The slider's maximum, which the constructor sets to the bank's frame count.</summary>
	public short Count { get; }

	/// <summary>The tracked point's y, relative to the window; the constructor stores the word there.</summary>
	public short TrackY { get; private set; }

	/// <summary>The tracked point's y before the last <see cref="SetTrackPoint"/>.</summary>
	public short PreviousTrackY { get; private set; }

	/// <summary>How far above the rect's bottom <see cref="SetTrackPoint"/> holds the point.</summary>
	public short ThumbHeight { get; }

	/// <summary>The bitmap array; none when its file does not read.</summary>
	public IReadOnlyList<DynamixBitmap>? Bank { get; private set; }

	/// <summary>The frame shown; one below 0 or past the bank shows the empty frame.</summary>
	public short Frame { get; private set; }

	/// <summary>The empty frame's <c>STYLES.DAT</c> record; none when the table lacks it.</summary>
	public Es1WidgetStyle? Style { get; }

	/// <summary>Whether the tile is framed in <see cref="FrameColor"/>.</summary>
	public bool Framed { get; private set; }

	/// <summary>The frame's color.</summary>
	public short FrameColor { get; private set; }

	/// <summary>Slot <c>+4</c>, <c>MTGfxListBox_Dtor</c> (<c>0001ec76</c>): the bank freed (<see cref="Es1MenuBanks.Free"/>).</summary>
	public override void Dtor() {
		_banks.Free(Bank);
		Bank = null;
	}

	/// <summary>
	/// Slot <c>+8</c>, <c>MTGfxListBox_Draw</c> (<c>0001ed21</c>): the frame, or an empty corner frame for one outside the
	/// bank, and while <see cref="Framed"/> a one-color box one pixel in.
	/// </summary>
	public override void Draw(Es1ShellRenderContext context) {
		if (Bank is { } bank && Frame >= 0 && Frame < Count) {
			context.Blit(bank[Frame], Rect.X0 + 1, Rect.Y0 + 1);
		} else {
			Es1CornerFrame.Draw(context.Canvas, Style, Rect, _data.Corners);
		}

		if (Framed) {
			context.Canvas.OutlineRect(Rect.X0 + 1, Rect.Y0 + 1, Rect.X1 - 1, Rect.Y1 - 1, (byte)FrameColor);
		}

		Changed = false;
	}

	/// <summary>
	/// Slot <c>+0xc</c>, <c>MTGfxListBox_TrackSelect</c> (<c>0001ef5b</c>): the previous or next frame for a point above or
	/// below the rect, which <see cref="SetTrackPoint"/> keeps a press from reaching.
	/// </summary>
	public override void Invalidate() {
		if (TrackY < Rect.Y0) {
			PrevFrame();
		} else if (Rect.Y1 < TrackY) {
			NextFrame();
		}
	}

	/// <summary>Slot <c>+0x10</c>, <c>MTGfxListBox_Highlight</c> (<c>0001efa7</c>).</summary>
	public override void Highlight() {
		Framed = true;
		Changed = true;
	}

	/// <summary>Slot <c>+0x14</c>, <c>MTGfxListBox_HighlightIn</c> (<c>0001efbd</c>): framed in the color.</summary>
	/// <param name="color">The frame color.</param>
	public void HighlightIn(short color) {
		FrameColor = color;
		Highlight();
	}

	/// <summary>Slot <c>+0x18</c>, <c>MTGfxListBox_Unhighlight</c> (<c>0001efe0</c>).</summary>
	public override void Unhighlight() {
		Framed = false;
		Changed = true;
	}

	/// <summary>Slot <c>+0x1c</c>, <c>MTGfxListBox_PrevFrame</c> (<c>0001eef0</c>): the frame less 1 while it is above 0.</summary>
	public void PrevFrame() {
		if (Frame > 0) {
			Frame--;
		}

		Changed = true;
	}

	/// <summary>
	/// Slot <c>+0x20</c>, <c>MTGfxListBox_NextFrame</c> (<c>0001ef12</c>): the next frame, returning 1 when it went round. A
	/// count of 0 leaves the frame and returns 0, an engine guard where retail divides by it.
	/// </summary>
	public short NextFrame() {
		int next = Frame + 1;
		Changed = true;
		if (Count == 0) {
			return 0;
		}

		Frame = (short)(next % Count);
		return (short)(next / Count);
	}

	/// <summary>Slot <c>+0x24</c>, <c>MTGfxListBox_SetFrame</c> (<c>0001ef3f</c>): the frame stored as given.</summary>
	/// <param name="frame">The frame.</param>
	public void SetFrame(short frame) {
		Frame = frame;
		Changed = true;
	}

	/// <summary>
	/// Slot <c>+0x2c</c>, the value a release posts, <c>DUIVSlider_GetValue</c> (<c>0001ab2c</c>): retail computes the
	/// slider's position from a thumb rect the constructor never fills. That is unported and the base's 1 is posted; the
	/// handlers of the retail menus' tiles read only the target.
	/// </summary>
	public override short GetValue() => 1;

	/// <summary>Slot <c>+0x38</c>, <c>DUIVSlider_SetTrackPoint</c> (<c>0001aac3</c>): the point's y held within the rect.</summary>
	public override void SetTrackPoint(int x, int y) {
		PreviousTrackY = TrackY;
		if (y < Rect.Y0) {
			TrackY = (short)Rect.Y0;
		} else if (Rect.Y1 - ThumbHeight < y) {
			TrackY = (short)(Rect.Y1 - ThumbHeight);
		} else {
			TrackY = (short)y;
		}
	}
}
