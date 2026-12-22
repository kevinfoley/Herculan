using HercWorks.Core.Data.File.Dbsim;

namespace HercWorks.Core.Io.Transform.Dbsim;

/// <summary>
/// Transforms byte[] data to and from ES1's .TAP input tapes (see <see cref="Es1InputTape"/> for the model and
/// docs/es1/formats/tap-input-tape.md#the-frames for the format). New: no Java equivalent — read from ES1DBSIM's own
/// writer and reader, <c>Input_ReadPlayerInput</c> (<c>0004cb14</c>).
///
/// <para>The frame stream has no count and no terminator: playback reads a frame's 14 bytes and its mouse-event count
/// and stops when either read comes up short. A trailing record whose bytes run short is dropped here, as
/// <see cref="InputTapeTransformer"/> drops one, and the reader also stops at a negative mouse-event count. Both are this
/// reader's own rules, so that what it reads writes back byte for byte: retail plays a record whose 18 fixed bytes are
/// whole however its events end, and treats a count below 1 as no events.</para>
///
/// <para>The expansion's record, from <c>ES1XDBSIM 00051f84</c>
/// (docs/es1/formats/tap-input-tape.md#the-expansions-frames), has the second button word before the mouse-event count,
/// a key count after it, and the keys after the events; the same rules hold for its keys and their count. Nothing in a
/// tape says which it is, so the caller does.</para>
/// </summary>
/// <param name="expansion">Whether the tapes are the expansion's.</param>
public class Es1InputTapeTransformer(bool expansion = false) : InputTapeTransformerBase<Es1InputTape> {
	/// <summary>The fixed part of a base-game frame record: the 14 bytes read as one, then the <c>int32</c> mouse-event count.</summary>
	public const int FrameFixedSize = 18;

	/// <summary>The fixed part of an expansion frame record: the 16 bytes read as one, then the two <c>int32</c> counts.</summary>
	public const int ExpansionFrameFixedSize = 24;

	/// <summary>One of the expansion's keys.</summary>
	public const int KeySize = 2;

	public override Es1InputTape? Parse(byte[]? inputArray) {
		if (inputArray == null) {
			return null;
		}

		SetBytes(inputArray);
		if (IndexBundle() is not { } bundle) {
			return null;
		}

		var tape = new Es1InputTape { Bundle = bundle };
		int fixedSize = expansion ? ExpansionFrameFixedSize : FrameFixedSize;
		while (Index + fixedSize <= inputArray.Length) {
			var frame = new Es1InputTape.Frame {
				CommandWord = IndexShortLE(),
				Axes = IndexShortLEArray(4),
				TickDelta = IndexShortLE(),
				Buttons = (Es1InputTape.Button)(ushort)IndexShortLE(),
			};

			if (expansion) {
				frame.ExtraButtons = (Es1InputTape.ExtraButton)(ushort)IndexShortLE();
			}

			int mouseCount = IndexIntLE();
			int keyCount = expansion ? IndexIntLE() : 0;
			if (mouseCount < 0 || keyCount < 0
					|| Index + (long)mouseCount * MouseEventSize + (long)keyCount * KeySize > inputArray.Length) {
				break;
			}

			for (int m = 0; m < mouseCount; m++) {
				frame.MouseEvents.Add(IndexMouseEvent());
			}

			for (int k = 0; k < keyCount; k++) {
				frame.Keys.Add((ushort)IndexShortLE());
			}

			tape.Frames.Add(frame);
		}

		return tape;
	}

	public override byte[]? Write(Es1InputTape tape) {
		if (tape == null) {
			return null;
		}

		using var outStream = new MemoryStream();
		Emit(outStream, WriteBundle(tape.Bundle));
		foreach (var frame in tape.Frames) {
			Emit(outStream, WriteFrame(frame));
		}

		return outStream.ToArray();
	}

	/// <summary>
	/// One frame record: the command word, the four axes, the tick delta, the button word, the mouse-event count and the
	/// events, with the expansion's second button word, key count and keys in their places. A recorder writes <see cref="InputTapeTransformerBase{T}.WriteBundle"/>, then this once per frame.
	/// </summary>
	public byte[] WriteFrame(Es1InputTape.Frame frame) {
		using var outStream = new MemoryStream();
		Emit(outStream, WriteShortLE(frame.CommandWord));
		Emit(outStream, WriteShortLESegment(frame.Axes));
		Emit(outStream, WriteShortLE(frame.TickDelta));
		Emit(outStream, WriteShortLE((short)frame.Buttons));
		if (expansion) {
			Emit(outStream, WriteShortLE((short)frame.ExtraButtons));
		}

		Emit(outStream, WriteIntLE(frame.MouseEvents.Count));
		if (expansion) {
			Emit(outStream, WriteIntLE(frame.Keys.Count));
		}

		foreach (var mouse in frame.MouseEvents) {
			EmitMouseEvent(outStream, mouse);
		}

		if (expansion) {
			foreach (ushort key in frame.Keys) {
				Emit(outStream, WriteShortLE((short)key));
			}
		}

		return outStream.ToArray();
	}
}
