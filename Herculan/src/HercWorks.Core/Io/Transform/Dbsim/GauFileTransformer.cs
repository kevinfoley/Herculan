using HercWorks.Core.Data.File.Gau;
using HercWorks.Core.Data.Struct;

namespace HercWorks.Core.Io.Transform.Dbsim;

/// <summary>
/// Transforms byte[] data to and from .GAU cockpit layouts (<see cref="GAUFile"/>;
/// docs/retail/formats/gau-cockpit-layout.md).
///
/// <para>The rects past the header are surfaced from <see cref="GAUFile.Remainder"/>, which <see cref="Write"/> writes back
/// verbatim, so the bytes that have no property of their own survive a round trip.</para>
/// </summary>
public class GauFileTransformer : ByteTransformer<GAUFile> {
	private const int WeaponSlotCount = 10;
	/// <summary>
	/// Bytes between the end of the shield display and the start of the MFD panel's rect: zero in every retail file, and kept raw.
	/// </summary>
	private const int RemainderBeforeMfdPanelLength = 256;

	/// <summary>Bytes between the end of Throttle (offset 1064) and the start of HeadingTape (offset 1104) — see the GAUFile class doc comment.</summary>
	private const int RemainderBeforeHeadingTapeLength = 40;

	/// <summary>Byte offset of <see cref="HGunsightComplex"/>'s rect inside <see cref="GAUFile.RemainderBeforeHeadingTape"/>, which starts at content offset 1064.</summary>
	private const int GunsightComplexRemainderOffset = 24;

	/// <summary>Bytes between the end of HeadingTape (offset 1120) and the start of Reticle (offset 1136) — the two readout anchors.</summary>
	private const int RemainderBeforeReticleLength = 16;

	/// <summary>Byte offset of <see cref="HGunsightArea"/>'s rect inside <see cref="GAUFile.Remainder"/>, which starts at content offset 1144.</summary>
	private const int GunsightAreaRemainderOffset = 4;

	/// <summary>And <see cref="HAutoTrackLegend"/>'s rect, content offset 1164 inside the same remainder.</summary>
	private const int AutoTrackLegendRemainderOffset = 20;

	/// <summary>And <see cref="HHudScanner"/>'s point, content offset 1196 inside the same remainder.</summary>
	private const int HudScannerRemainderOffset = 52;

	/// <summary>And <see cref="HPilotMessagePort"/>'s rect, content offset 1668.</summary>
	private const int PilotMessagePortRemainderOffset = 524;

	/// <summary>And <see cref="HMessageTicker"/>'s rect, content offset 1684 — the file's last field.</summary>
	private const int MessageTickerRemainderOffset = 540;

	public override GAUFile? Parse(byte[]? inputArray) {
		if (inputArray == null) {
			return null;
		}

		SetBytes(inputArray);

		var gau = new GAUFile {
			HudOrigin = new PixelPoint(IndexIntLE(), IndexIntLE()),
			HudScreenSize = new PixelSize(IndexIntLE(), IndexIntLE()),
			WeaponListTotal = IndexIntLE(),
		};

		var weapons = new HWeaponPanelItem[WeaponSlotCount];
		for (int i = 0; i < WeaponSlotCount; i++) {
			weapons[i] = ReadRect(() => new HWeaponPanelItem());
		}
		gau.Weapons = weapons;

		Skip(288); // offset 180-467, zero in every retail file; holds the weapon gauge factories' runtime scratch slots — see GAUFile's doc comment.

		Skip(16); // the console buttons' record head, zero in every retail file

		gau.ChainButton = ReadRect(() => new HButtonBasic());
		gau.LinkButton = ReadRect(() => new HButtonBasic());
		gau.AutoTrackButton = ReadRect(() => new HButtonBasic());

		Skip(32); // the fourth console button's rect and the energy meter's record head, both zero

		gau.EnergyMeter = ReadRect(() => new HMeter());

		Skip(36); // zero in every retail file

		gau.ShieldDisplay = ReadShieldDisplay();

		gau.RemainderBeforeMfdPanel = IndexSegment(RemainderBeforeMfdPanelLength);

		gau.MfdPanel = ReadRect(() => new HMfdPanel());

		Skip(48); // zero in every retail file; the last 16 bytes are the throttle's record head

		gau.Throttle = ReadThrottle();

		gau.RemainderBeforeHeadingTape = IndexSegment(RemainderBeforeHeadingTapeLength);

		// The throttle's direction and center tick are in the same record as its track, but past its fill bars. They are surfaced on
		// the widget and left in the remainder, which is what is written back.
		gau.Throttle.SlideMode = IntLE(gau.RemainderBeforeHeadingTape, 0);
		gau.Throttle.TickOffsetX = IntLE(gau.RemainderBeforeHeadingTape, 8);

		// Offset 1088, the remainder's last four ints: the gunsight complex's own rect — see HGunsightComplex.
		// Surfaced the same way, left in the remainder.
		int complexX0 = IntLE(gau.RemainderBeforeHeadingTape, GunsightComplexRemainderOffset);
		int complexY0 = IntLE(gau.RemainderBeforeHeadingTape, GunsightComplexRemainderOffset + 4);
		int complexX1 = IntLE(gau.RemainderBeforeHeadingTape, GunsightComplexRemainderOffset + 8);
		int complexY1 = IntLE(gau.RemainderBeforeHeadingTape, GunsightComplexRemainderOffset + 12);
		gau.GunsightComplex = new HGunsightComplex {
			Origin = new PixelPoint(complexX0, complexY0),
			Size = new PixelSize(complexX1 - complexX0, complexY1 - complexY0),
		};

		gau.HeadingTape = ReadRect(() => new HHeadingTape());

		gau.RemainderBeforeReticle = IndexSegment(RemainderBeforeReticleLength);

		gau.Reticle = new HReticle { Origin = new PixelPoint(IndexIntLE(), IndexIntLE()) };

		gau.Remainder = IndexSegment(inputArray.Length - Index);

		// Offset 1148, four ints into the remainder past the offset-1144 int the gunsight complex
		// hands its reticle child. Surfaced on its own widget and left in the remainder as well, the
		// same way the throttle's two ints above are, so ObjectToBytes stays a verbatim write-back.
		int areaX0 = IntLE(gau.Remainder, GunsightAreaRemainderOffset);
		int areaY0 = IntLE(gau.Remainder, GunsightAreaRemainderOffset + 4);
		int areaX1 = IntLE(gau.Remainder, GunsightAreaRemainderOffset + 8);
		int areaY1 = IntLE(gau.Remainder, GunsightAreaRemainderOffset + 12);
		gau.GunsightArea = new HGunsightArea {
			Origin = new PixelPoint(areaX0, areaY0),
			Size = new PixelSize(areaX1 - areaX0, areaY1 - areaY0),
		};

		// Offset 1164, straight after it: the ATT legend's box — see HAutoTrackLegend. Surfaced the
		// same way, left in the remainder.
		int legendX0 = IntLE(gau.Remainder, AutoTrackLegendRemainderOffset);
		int legendY0 = IntLE(gau.Remainder, AutoTrackLegendRemainderOffset + 4);
		int legendX1 = IntLE(gau.Remainder, AutoTrackLegendRemainderOffset + 8);
		int legendY1 = IntLE(gau.Remainder, AutoTrackLegendRemainderOffset + 12);
		gau.AutoTrackLegend = new HAutoTrackLegend {
			Origin = new PixelPoint(legendX0, legendY0),
			Size = new PixelSize(legendX1 - legendX0, legendY1 - legendY0),
		};

		// Offset 1196, eight ints further on: the floating scanner repeater's top-left, a bare
		// point with no size — see HHudScanner. Surfaced the same way, left in the remainder.
		gau.HudScanner = new HHudScanner {
			Origin = new PixelPoint(
				IntLE(gau.Remainder, HudScannerRemainderOffset),
				IntLE(gau.Remainder, HudScannerRemainderOffset + 4)),
		};

		// Offset 1668, the four ints before those: the pilot and squad channel's box — see
		// HPilotMessagePort. Surfaced the same way as the two above.
		int pilotX0 = IntLE(gau.Remainder, PilotMessagePortRemainderOffset);
		int pilotY0 = IntLE(gau.Remainder, PilotMessagePortRemainderOffset + 4);
		int pilotX1 = IntLE(gau.Remainder, PilotMessagePortRemainderOffset + 8);
		int pilotY1 = IntLE(gau.Remainder, PilotMessagePortRemainderOffset + 12);
		gau.PilotMessagePort = new HPilotMessagePort {
			Origin = new PixelPoint(pilotX0, pilotY0),
			Size = new PixelSize(pilotX1 - pilotX0, pilotY1 - pilotY0),
			TrainingLift = IntLE(gau.Remainder, PilotMessagePortRemainderOffset - 4),
		};

		// Offset 1684, the file's last four ints: the cockpit message ticker's box — see
		// HMessageTicker. Surfaced the same way as the two above.
		int tickerX0 = IntLE(gau.Remainder, MessageTickerRemainderOffset);
		int tickerY0 = IntLE(gau.Remainder, MessageTickerRemainderOffset + 4);
		int tickerX1 = IntLE(gau.Remainder, MessageTickerRemainderOffset + 8);
		int tickerY1 = IntLE(gau.Remainder, MessageTickerRemainderOffset + 12);
		gau.MessageTicker = new HMessageTicker {
			Origin = new PixelPoint(tickerX0, tickerY0),
			Size = new PixelSize(tickerX1 - tickerX0, tickerY1 - tickerY0),
		};

		return gau;
	}

	/// <summary>Reads one 16-byte (X1,Y1,X2,Y2) rectangle and converts it to the widget's inherited Origin/Size.</summary>
	private T ReadRect<T>(Func<T> factory) where T : WidgetBase {
		int x1 = IndexIntLE();
		int y1 = IndexIntLE();
		int x2 = IndexIntLE();
		int y2 = IndexIntLE();

		var widget = factory();
		widget.Origin = new PixelPoint(x1, y1);
		widget.Size = new PixelSize(x2 - x1, y2 - y1);
		return widget;
	}

	/// <summary>
	/// Reads the ShieldsGauge block at offset 616: a header rect whose first two ints are an origin
	/// offset added to the rest, then the two facing boxes and the two numeric-readout rects — see
	/// <see cref="HShieldDisplay"/> for the constructor this mirrors.
	/// </summary>
	private HShieldDisplay ReadShieldDisplay() {
		var display = new HShieldDisplay {
			HeaderRaw = ReadShieldSlot(),
			FrontBoxRaw = ReadShieldSlot(),
			RearBoxRaw = ReadShieldSlot(),
			FrontLabelRaw = ReadShieldSlot(),
			RearLabelRaw = ReadShieldSlot(),
		};

		// The widget's bounding box is the two facing boxes together.
		int left = Math.Min(display.FrontBox.X, display.RearBox.X);
		int top = Math.Min(display.FrontBox.Y, display.RearBox.Y);
		int right = Math.Max(display.FrontBox.X + display.FrontBoxSize.Width,
			display.RearBox.X + display.RearBoxSize.Width);
		int bottom = Math.Max(display.FrontBox.Y + display.FrontBoxSize.Height,
			display.RearBox.Y + display.RearBoxSize.Height);
		display.Origin = new PixelPoint(left, top);
		display.Size = new PixelSize(right - left, bottom - top);

		return display;
	}

	private int[] ReadShieldSlot() => new[] { IndexIntLE(), IndexIntLE(), IndexIntLE(), IndexIntLE() };

	/// <summary>One little-endian int out of an already-captured raw segment.</summary>
	private static int IntLE(byte[]? segment, int offset) =>
		segment != null && offset + 4 <= segment.Length ? BitConverter.ToInt32(segment, offset) : 0;

	/// <summary>Reads the throttle's track rect, then the corners of its two fill bars.</summary>
	private HThrottle ReadThrottle() {
		var throttle = ReadRect(() => new HThrottle());

		for (int i = 0; i < throttle.BarCorners.Length; i++) {
			throttle.BarCorners[i] = new PixelPoint(IndexIntLE(), IndexIntLE());
		}

		return throttle;
	}

	public override byte[]? Write(GAUFile gau) {
		using var outStream = new MemoryStream();
		void Emit(byte[] bytes) => outStream.Write(bytes, 0, bytes.Length);

		Emit(WriteIntLE(gau.HudOrigin.X));
		Emit(WriteIntLE(gau.HudOrigin.Y));
		Emit(WriteIntLE(gau.HudScreenSize.Width));
		Emit(WriteIntLE(gau.HudScreenSize.Height));
		Emit(WriteIntLE(gau.WeaponListTotal));

		foreach (var weapon in gau.Weapons ?? Array.Empty<HWeaponPanelItem>()) {
			WriteRect(Emit, weapon);
		}

		Emit(new byte[288]); // offset 180-467, zero in every retail file.
		Emit(new byte[16]); // the console buttons' record head

		WriteRect(Emit, gau.ChainButton!);
		WriteRect(Emit, gau.LinkButton!);
		WriteRect(Emit, gau.AutoTrackButton!);

		Emit(new byte[32]); // 2 null widget slots, offset 532/548.

		WriteRect(Emit, gau.EnergyMeter!);

		Emit(new byte[36]);

		WriteShieldSlot(Emit, gau.ShieldDisplay!.HeaderRaw);
		WriteShieldSlot(Emit, gau.ShieldDisplay.FrontBoxRaw);
		WriteShieldSlot(Emit, gau.ShieldDisplay.RearBoxRaw);
		WriteShieldSlot(Emit, gau.ShieldDisplay.FrontLabelRaw);
		WriteShieldSlot(Emit, gau.ShieldDisplay.RearLabelRaw);

		if (gau.RemainderBeforeMfdPanel != null) {
			Emit(gau.RemainderBeforeMfdPanel);
		}

		WriteRect(Emit, gau.MfdPanel!);

		Emit(new byte[48]); // 3 null widget slots, offset 968/984/1000.

		WriteRect(Emit, gau.Throttle!);
		foreach (var pt in gau.Throttle!.BarCorners) {
			Emit(WriteIntLE(pt.X));
			Emit(WriteIntLE(pt.Y));
		}

		if (gau.RemainderBeforeHeadingTape != null) {
			Emit(gau.RemainderBeforeHeadingTape);
		}

		WriteRect(Emit, gau.HeadingTape!);

		if (gau.RemainderBeforeReticle != null) {
			Emit(gau.RemainderBeforeReticle);
		}

		Emit(WriteIntLE(gau.Reticle!.Origin.X));
		Emit(WriteIntLE(gau.Reticle.Origin.Y));

		if (gau.Remainder != null) {
			Emit(gau.Remainder);
		}

		return outStream.ToArray();
	}

	/// <summary>Writes a widget's Origin/Size back out as a 16-byte (X1,Y1,X2,Y2) rectangle.</summary>
	private void WriteRect(Action<byte[]> write, WidgetBase widget) {
		write(WriteIntLE(widget.Origin.X));
		write(WriteIntLE(widget.Origin.Y));
		write(WriteIntLE(widget.Origin.X + widget.Size.Width));
		write(WriteIntLE(widget.Origin.Y + widget.Size.Height));
	}

	/// <summary>Writes a shield-display slot's 4 raw ints back out verbatim, in on-disk order.</summary>
	private void WriteShieldSlot(Action<byte[]> write, int[] raw) {
		foreach (int v in raw) {
			write(WriteIntLE(v));
		}
	}
}
