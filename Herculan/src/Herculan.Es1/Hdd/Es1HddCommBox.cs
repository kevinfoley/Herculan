using System.Globalization;
using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Dbsim;
using Herculan.Engine.Content;
using Herculan.Es1.Messages;
using Herculan.Es1.Panels;
using Herculan.Es1.Sim;
using Herculan.Es1.Sound;
using Herculan.Es1.View;

namespace Herculan.Es1.Hdd;

/// <summary>
/// One of the Heads-Down Display's three comm-box gauges (docs/es1/simulation/hdd-comm-boxes.md#the-gauge): a
/// squadmate's name, condition and orders while idle (<see cref="PaintIdle"/>), and while the squadmate speaks
/// (<see cref="BeginMessage"/>, <see cref="Service"/>) static, the talking face or the death scream.
///
/// <para>Retail hands its paints the display and the slot; here the box keeps both.</para>
/// </summary>
public sealed class Es1HddCommBox {
	/// <summary>The labels in the gauge's order: the name, <c>STATUS:</c>, the condition, <c>OBJECTIVE:</c>, the order line, and a sixth whose text the comm boxes' code never sets.</summary>
	public const int NameLabel = 0, StatusLabel = 1, ConditionLabel = 2, ObjectiveLabel = 3, OrderLabel = 4, LabelCount = 6;

	/// <summary>The offset pairs a gauge holds, and the entries <c>ofs\pilot&lt;p&gt;</c> is read for.</summary>
	public const int OffsetPairs = 30, OffsetEntries = 27;

	/// <summary>The frames of <c>dba\static</c> <see cref="PaintStatic"/> steps through.</summary>
	public const int StaticFrames = 5;

	/// <summary>The fill of the video rect behind the idle labels and the face, and of the sixth label.</summary>
	public const byte IdleFill = 0x3f, CornerFill = 0x3b;

	/// <summary>The states of <see cref="State"/>: idle, static before the face, the face talking, static after it.</summary>
	public const int Idle = 0, StaticBefore = 1, Talking = 2, StaticAfter = 3;

	/// <summary>The clock counts of static before the face talks and after it, a third of a second.</summary>
	public const uint StaticCounts = 0x14;

	/// <summary>The message id of the death scream, <c>%</c>, which talks through <see cref="PaintScream"/>.</summary>
	public const byte ScreamMessage = 0x25;

	/// <summary>The scream's face, its clock counts before the first flip, and its least counts and random bound after each.</summary>
	public const int ScreamFrame = 0x1b, ScreamFirstCounts = 5, ScreamLeastCounts = 5, ScreamCountsBound = 0x14;

	/// <summary>The full bank's first head frame, of three, which <see cref="PaintPilotFrame"/> draws under the mouth.</summary>
	public const int FirstHeadFrame = 24, HeadFrames = 3;

	/// <summary>The low-memory bank's head frame, and the offset pair it is drawn at.</summary>
	public const int LowMemoryHeadFrame = 6, LowMemoryHeadPair = 24;

	/// <summary>
	/// <c>HddLowMemFrameMap</c> (<c>00094494</c>): the low-memory bank's frame for each of the 28 portrait frames, the
	/// image's values.
	/// </summary>
	private static readonly short[] LowMemoryFrameMap =
		[1, 0, 1, 4, 2, 4, 5, 4, 2, 4, 4, 3, 3, 3, 4, 5, 5, 2, 4, 4, 4, 1, 2, 4, 6, 6, 6, 7];

	/// <summary>
	/// <c>STRINGS0.STR</c>'s groups the idle paint reads (docs/es1/formats/str-strings.md#the-groups): 24 the five
	/// conditions, 29 <c>STATUS:</c> and <c>OBJECTIVE:</c>, 34 the order lines.
	/// </summary>
	public const int ConditionGroup = 24, CaptionGroup = 29, OrderGroup = 34;

	/// <summary>
	/// <c>HddStaticFramePos</c> (<c>000b15fc</c>), where the static is blitted in the box's clip;
	/// <c>HddDisplay_StaticInit</c> (<c>0003edac</c>) zeroes it.
	/// </summary>
	private static readonly (int X, int Y) StaticFramePos = (0, 0);

	/// <summary>The label rows below the box's top, from the second label to the fifth.</summary>
	private static readonly int[] LabelRows = [16, 24, 32, 40];

	private readonly Es1Label?[] _labels = new Es1Label?[LabelCount];
	private readonly (int X, int Y)[] _offsets = new (int X, int Y)[OffsetPairs];

	/// <summary><c>CommBox_ElementCtor</c> (<c>ES1DBSIM 0003cab8</c>).</summary>
	/// <param name="display">The display the box is one of.</param>
	/// <param name="slot">The box's slot, 0 to 2.</param>
	internal Es1HddCommBox(Es1HddDisplay display, int slot) {
		Display = display;
		Slot = slot;
	}

	/// <summary>The display the box is one of.</summary>
	public Es1HddDisplay Display { get; }

	/// <summary>The box's slot, 0 to 2, its squadmate's in <see cref="Es1Cockpit.SquadmateMachines"/>.</summary>
	public int Slot { get; }

	/// <summary><c>+0x00</c>–<c>+0x14</c>, the six labels by <see cref="NameLabel"/> and the rest; none until <see cref="Load"/>.</summary>
	public IReadOnlyList<Es1Label?> Labels => _labels;

	/// <summary><c>+0x1c</c>, a byte <see cref="Es1HddDisplay"/>'s end callback clears; what reads it is Open (docs/es1/simulation/hdd-comm-boxes.md#open).</summary>
	public byte Byte1C { get; internal set; }

	/// <summary><c>+0x18</c>, the pilot's bank, <c>dba\pilot&lt;p&gt;</c> or the low-memory <c>pilot&lt;p&gt;s</c>; none when it is missing.</summary>
	public IReadOnlyList<DynamixBitmap>? Bank { get; private set; }

	/// <summary><c>+0x1d</c>, the video rect: the box's button's rect, inset by one pixel in the base game, which the display's repaint sets.</summary>
	public Es1Rect VideoRect { get; set; }

	/// <summary><c>+0x2d</c>, the marker rect, the <c>.GAU</c>'s, which the box's button paints in highlight mode 1.</summary>
	public Es1Rect MarkerRect { get; set; }

	/// <summary><c>+0x3d</c>, the 30 offset pairs, pair <i>k</i> where entry <i>k</i> of <c>ofs\pilot&lt;p&gt;</c> puts it.</summary>
	public IReadOnlyList<(int X, int Y)> Offsets => _offsets;

	/// <summary><c>+0x12d</c>, the id of the line the box last began, its low byte.</summary>
	public byte MessageId { get; private set; }

	/// <summary><c>+0x12e</c>, the static's frame, 0 to 4.</summary>
	public byte StaticFrame { get; private set; }

	/// <summary><c>+0x12f</c>, the speech slot of the line the box last began, none when its load failed.</summary>
	public Es1SpeechSlot? SpeechSlot { get; private set; }

	/// <summary><c>+0x133</c>, set for the full bank and clear for the low-memory one.</summary>
	public bool FullBank { get; private set; }

	/// <summary><c>+0x135</c>, the portrait number, the pilot index / 3.</summary>
	public short Portrait { get; private set; }

	/// <summary><c>+0x137</c>, the pilot's name, none until <see cref="Load"/> sets it, and none for an entry past the names.</summary>
	public string? Name { get; set; }

	/// <summary><c>+0x13b</c>, the state, <see cref="Idle"/> to <see cref="StaticAfter"/>.</summary>
	public int State { get; set; }

	/// <summary><c>+0x13f</c>, the state as the state machine last left it.</summary>
	public int PreviousState { get; private set; }

	/// <summary><c>+0x143</c>, the clock count at which the static ends, or the scream next flips.</summary>
	public uint Deadline { get; internal set; }

	/// <summary><c>+0x147</c>, the comms-out latch, set for a destroyed squadmate.</summary>
	public bool CommsOutLatch { get; set; }

	/// <summary><c>+0x148</c> and <c>+0x149</c>, the scream's phase and its previous value.</summary>
	public (byte Phase, byte Previous) Scream { get; private set; }

	/// <summary>
	/// The box's share of <c>HddGauge_LoadPilotFrames</c> (<c>0003dab4</c>)
	/// (docs/es1/simulation/hdd-comm-boxes.md#who-is-in-it--hddgauge_loadpilotframes-0003dab4): loads the pilot's name, voice
	/// lines, offsets and portrait bank, builds the six labels and returns the box to idle. On an expansion install the name
	/// goes by the pilot's own number rather than the portrait's
	/// (docs/es1/simulation/hdd-comm-boxes.md#the-expansions-names).
	///
	/// <para>Engine guards, where retail asserts, writes past the pairs or reads into the next string group: a missing
	/// <c>ofs\</c> file leaves the pairs at (0, 0), a missing bank leaves none, an offset entry whose index is outside the
	/// pairs is not taken, and an entry past the names' first group gives no name.</para>
	/// </summary>
	/// <param name="pilot">The pilot, after the first box's override.</param>
	internal void Load(short pilot) {
		var cockpit = Display.Cockpit;
		short portrait = (short)Es1Cockpit.PilotPortraitOf(pilot);
		Portrait = portrait;
		var names = Display.PilotNames?.Group(0);
		int nameEntry = cockpit.Globals.Build.IsExpansion ? pilot : portrait;
		Name = names != null && nameEntry >= 0 && nameEntry < names.Count ? names[nameEntry].Text : null;
		cockpit.PilotChannel.SystemMessagesIndex((byte)Es1Cockpit.PilotVoiceBankOf(portrait), (sbyte)Slot);

		string file = "PILOT" + portrait;
		if (Display.Resources?.Invoke("ofs", file + ".OFS") is { } bytes
				&& new PilotOffsetFileTransformer().Parse(bytes) is { Entries: { } entries }) {
			foreach (var entry in entries.Take(OffsetEntries)) {
				if (entry.Index >= 0 && entry.Index < OffsetPairs) {
					_offsets[entry.Index] = (entry.X, entry.Y);
				}
			}
		}

		FullBank = !cockpit.Preferences.LowMemory;
		Bank = Display.Resources?.Invoke("dba", file + (FullBank ? "" : "S") + ".DBA") is { } bank
			? new DynamixBitmapArrayTransformer().Parse(bank)?.Images
			: null;

		var red = Display.Font(Es1CockpitViews.CpRed);
		var blue = Display.Font(Es1CockpitViews.CpBlue);
		int h = red?.CellHeight ?? 0;
		var rect = Display.Buttons[Es1HddDisplay.FirstCommBoxButton + Slot].Rect;
		_labels[NameLabel] = Label(red, new Es1Rect(rect.X0 + 2, rect.Y0 + 4, rect.X1 - 2, rect.Y0 + 4 + h),
			Es1Cockpit.SquadSlotColor(Slot));
		for (int i = 0; i < LabelRows.Length; i++) {
			int top = rect.Y0 + LabelRows[i];
			_labels[StatusLabel + i] = Label(i % 2 == 0 ? blue : red, new Es1Rect(rect.X0, top, rect.X1, top + h), 0);
		}

		_labels[LabelCount - 1] = Label(red, new Es1Rect(rect.X0, rect.Y1 - 10, rect.X0 + 10, rect.Y1), CornerFill);
		PreviousState = 0;
		State = 0;
		StaticFrame = 0;
		CommsOutLatch = false;
		Scream = (0, 0);

		static Es1Label Label(HudFont? font, Es1Rect rect, int fill) {
			var label = new Es1Label(font) { FillColor = fill };
			label.SetRect(Es1Label.Centered, rect);
			return label;
		}
	}

	/// <summary>
	/// <c>HddGauge_PaintIdle</c> (<c>0003df60</c>) (docs/es1/simulation/hdd-comm-boxes.md#the-three-paints): the squadmate's
	/// name, condition and order, or static for a destroyed squadmate. With no squadmate in the slot, which a box with a name
	/// always has, nothing is drawn, an engine guard.
	/// </summary>
	public void PaintIdle() {
		var cockpit = Display.Cockpit;
		if (!cockpit.RectCornerVisible(Display.ScreenRect) || cockpit.SquadmateMachines[Slot] is not { } machine) {
			return;
		}

		if (machine.Destroyed) {
			PaintStatic();
			return;
		}

		var canvas = cockpit.PushCanvasContext();
		canvas.FillRect(VideoRect.X0, VideoRect.Y0, VideoRect.X1, VideoRect.Y1, IdleFill);
		_labels[NameLabel]?.SetText(canvas, Name);
		_labels[StatusLabel]?.SetText(canvas, Display.Text(CaptionGroup, 0));
		_labels[ConditionLabel]?.SetText(canvas, Display.Text(ConditionGroup, ConditionIndex(machine)));
		_labels[ObjectiveLabel]?.SetText(canvas, Display.Text(CaptionGroup, 1));
		_labels[OrderLabel]?.SetText(canvas, Display.Text(OrderGroup, machine.SquadOrderLineIndex()));
	}

	/// <summary>
	/// <c>HddGauge_PaintStatic</c> (<c>0003e400</c>) (docs/es1/simulation/hdd-comm-boxes.md#the-three-paints): the next frame
	/// of static in the box, and the name over it. With no bank or frame, which retail reads unchecked, no static is blitted,
	/// an engine guard.
	/// </summary>
	public void PaintStatic() {
		var cockpit = Display.Cockpit;
		if (!cockpit.RectCornerVisible(Display.ScreenRect)) {
			return;
		}

		var bank = Display.StaticBank;
		PushVideoClip().Blit(bank != null && StaticFrame < bank.Count ? bank[StaticFrame] : null, StaticFramePos.X,
			StaticFramePos.Y);
		StaticFrame++;
		if (StaticFrame == StaticFrames) {
			StaticFrame = 0;
		}

		_labels[NameLabel]?.SetText(cockpit.PushCanvasContext(), Name);
	}

	/// <summary>
	/// <c>CommBox_BeginMessage</c> (<c>0003e060</c>) (docs/es1/simulation/hdd-comm-boxes.md#starting-a-line): loads the
	/// lip-sync script and the recording of a queued line for this box's portrait.
	/// </summary>
	/// <param name="record">The queued message.</param>
	/// <returns>Whether the line loaded.</returns>
	internal bool BeginMessage(Es1QueuedMessage record) {
		ushort id = (ushort)record.Id;
		MessageId = (byte)id;
		byte attribute = record.Attribute1;
		string suffix = "_" + (id < 10 ? "0" : "") + id.ToString(CultureInfo.InvariantCulture)
			+ (attribute < 100 ? "0" : "") + (attribute < 10 ? "0" : "")
			+ attribute.ToString(CultureInfo.InvariantCulture);
		string voice = "P" + Es1Cockpit.PilotVoiceBankOf(Portrait).ToString(CultureInfo.InvariantCulture) + suffix;
		string script = "P" + (char)(byte)('A' + Portrait) + suffix;
		var cockpit = Display.Cockpit;
		SpeechSlot = cockpit.Globals.VoiceLines.LoadLine(script, voice, cockpit.Globals.Clock.Clock, Display.Resources);
		return SpeechSlot != null;
	}

	/// <summary>
	/// The box's step of <c>HddDisplay_ServiceCommBoxes</c> (<c>0003e574</c>)
	/// (docs/es1/simulation/hdd-comm-boxes.md#the-state-machine--hdddisplay_servicecommboxes-0003e574): idle, static, the
	/// talking face or the scream, and static again.
	///
	/// <para>Engine guards, where retail reads unchecked: with no speech slot, which a talking box always has, the frame is
	/// −1, and with no squadmate in the slot the comms-out latch is left.</para>
	/// </summary>
	/// <param name="now">The clock count.</param>
	internal void Service(uint now) {
		switch (State) {
			case Idle:
				ServiceIdle();
				break;
			case StaticBefore:
				if (Deadline <= now && !CommsOutLatch) {
					State = Talking;
					ServiceTalking(now);
				} else {
					PaintStatic();
				}

				break;
			case Talking:
				ServiceTalking(now);
				break;
			case StaticAfter:
				if (Deadline <= now) {
					State = Idle;
					ServiceIdle();
				} else {
					PaintStatic();
				}

				break;
		}

		PreviousState = State;
	}

	/// <summary>
	/// <c>HddGauge_PaintPilotFrame</c> (<c>0003e1cc</c>) (docs/es1/simulation/hdd-comm-boxes.md#the-three-paints): a head
	/// chosen at random on each paint with the mouth frame over it, or in low memory the small bank's head and mapped mouth,
	/// then the name. A frame or pair past the bank, the pairs or the map, which retail reads unchecked, blits nothing, an
	/// engine guard.
	/// </summary>
	/// <param name="frame">The pilot frame.</param>
	public void PaintPilotFrame(short frame) {
		var cockpit = Display.Cockpit;
		if (!cockpit.RectCornerVisible(Display.ScreenRect)) {
			return;
		}

		cockpit.PushCanvasContext().FillRect(VideoRect.X0, VideoRect.Y0, VideoRect.X1, VideoRect.Y1, IdleFill);
		var clip = PushVideoClip();
		if (FullBank) {
			int head = FirstHeadFrame + (int)((uint)(int)cockpit.Globals.PresentationRandom.Next() % HeadFrames);
			Blit(clip, head, head);
			Blit(clip, frame, frame);
		} else {
			Blit(clip, LowMemoryHeadFrame, LowMemoryHeadPair);
			Blit(clip, frame >= 0 && frame < LowMemoryFrameMap.Length ? LowMemoryFrameMap[frame] : -1, frame);
		}

		_labels[NameLabel]?.SetText(cockpit.PushCanvasContext(), Name);
	}

	/// <summary>
	/// <c>HddGauge_PaintScream</c> (<c>0003e348</c>) (docs/es1/simulation/hdd-comm-boxes.md#the-three-paints): flips between
	/// the screaming face and static at random intervals.
	/// </summary>
	/// <param name="now">The clock count.</param>
	public void PaintScream(uint now) {
		if (!Display.Cockpit.RectCornerVisible(Display.ScreenRect)) {
			return;
		}

		var (phase, previous) = Scream;
		if (phase == 0) {
			PaintPilotFrame(ScreamFrame);
			if (Deadline < now) {
				phase++;
			}
		} else if (phase == 1) {
			PaintStatic();
			if (Deadline < now) {
				phase--;
			}
		}

		if (phase != previous) {
			uint counts = (uint)Display.Cockpit.Globals.PresentationRandom.NextBelow(ScreamCountsBound);
			Deadline = now + Math.Max(counts, (uint)ScreamLeastCounts);
		}

		Scream = (phase, phase);
	}

	/// <summary>The idle state's step: the idle paint and its copy while the box has just come idle or a copy is pending.</summary>
	private void ServiceIdle() {
		if (PreviousState != Idle || Display.IdleRepaintPending) {
			PaintIdle();
			Display.IdleRepaintPending = !Display.Cockpit.DrawToCockpit(VideoRect, 1);
		}
	}

	/// <summary>The talking state's step (see <see cref="Service"/>).</summary>
	/// <param name="now">The clock count.</param>
	private void ServiceTalking(uint now) {
		var cockpit = Display.Cockpit;
		var channel = cockpit.PilotChannel;
		short frame;
		if (PreviousState == State) {
			frame = SpeechSlot is { } playing ? FrameOf(playing) : (short)-1;
		} else {
			channel.Ready = true;
			frame = SpeechSlot is { } slot && cockpit.Globals.VoiceLines.Start(slot) ? FrameOf(slot) : (short)-1;
			if (MessageId == ScreamMessage) {
				Deadline = now + ScreamFirstCounts;
			}
		}

		if (frame == -1) {
			channel.Cancelled = true;
			if (MessageId == ScreamMessage) {
				CommsOutLatch = true;
				State = StaticBefore;
			} else {
				State = StaticAfter;
				Deadline = now + StaticCounts;
				if (!cockpit.Globals.Sound.IsPlaying(Sound.Es1Sound.StaticRow)) {
					cockpit.Globals.Sound.Play(Sound.Es1Sound.StaticRow);
				}

				if (cockpit.SquadmateMachines[Slot] is { Destroyed: true }) {
					CommsOutLatch = true;
				}
			}

			PaintStatic();
		} else if (MessageId == ScreamMessage) {
			PaintScream(now);
		} else {
			PaintPilotFrame(frame);
		}
	}

	/// <summary>The slot's frame, on an expansion install <see cref="Es1SpeechSlot.ShownFrame"/>, so the face stays up until the recording ends.</summary>
	/// <param name="slot">The speech slot.</param>
	private short FrameOf(Es1SpeechSlot slot) =>
		Display.Cockpit.Globals.Build.IsExpansion ? slot.ShownFrame() : slot.Frame;

	/// <summary>A frame of the bank at an offset pair in a clip, or nothing past either.</summary>
	/// <param name="clip">The clip to blit in.</param>
	/// <param name="index">The frame's index.</param>
	/// <param name="pair">The offset pair's index.</param>
	private void Blit(Es1PanelCanvas clip, int index, int pair) {
		if (Bank is { } bank && index >= 0 && index < bank.Count && pair >= 0 && pair < OffsetPairs) {
			clip.Blit(bank[index], _offsets[pair].X, _offsets[pair].Y);
		}
	}

	/// <summary>
	/// <c>HddGauge_ConditionIndex</c> (<c>0003ded8</c>) (docs/es1/simulation/hdd-comm-boxes.md#the-three-paints): the
	/// condition shown for a machine, from the mean of its damage readouts 1 to 19.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <returns>The entry of <see cref="ConditionGroup"/>, from 0, <c>OK</c>, to 4, <c>DESTROYED</c>.</returns>
	public static int ConditionIndex(Es1Mech machine) {
		var readings = machine.ReadDamageReadouts();
		int sum = 0;
		for (int i = 1; i <= 19; i++) {
			sum += readings[i];
		}

		int percent = (0x100 - sum / 19) * 100 >> 8;
		return percent >= 90 ? 0 : percent >= 74 ? 1 : percent >= 51 ? 2 : percent >= 1 ? 3 : 4;
	}

	/// <summary>
	/// <c>CommBox_PushVideoClip</c> (<c>0003e790</c>): a canvas clipped to <see cref="VideoRect"/>, with its origin at the
	/// rect's corner. Retail installs a shared clip context, which <c>CommBox_PopVideoClip</c> (<c>0003e828</c>) takes off;
	/// here one is made at each call, so there is nothing to pop.
	/// </summary>
	/// <returns>The clipped canvas.</returns>
	internal Es1PanelCanvas PushVideoClip() {
		var canvas = Display.Cockpit.PushCanvasContext();
		var origin = canvas.Origin;
		return new Es1PanelCanvas(canvas.Display, VideoRect.Offset(-origin.X, -origin.Y));
	}
}
