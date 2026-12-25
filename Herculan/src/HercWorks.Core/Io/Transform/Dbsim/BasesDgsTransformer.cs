using HercWorks.Core.Data.File.Dgs;
using HercWorks.Core.Data.File.Dts;
using HercWorks.Core.Data.Struct;

namespace HercWorks.Core.Io.Transform.Dbsim;

/// <summary>
/// Reads the structure shape libraries <c>dgs\BASES.DGS</c> and <c>dgs\BHULKS.DGS</c> into <see cref="GridShape"/>s. The file is
/// a flat, sequential list of tagged records, which <c>BaseType_ResolveShape</c> (<c>00474cd8</c>) walks from the start to
/// reach an index. Layout and derivation: docs/retail/formats/dgs-hd0-notes.md#dgs-container-format.
///
/// <para>A record's embedded child is an ordinary <c>.DTS</c> chunk, read with <see cref="DTSModelTransformer.ReadOneObject"/>,
/// and the rest of its shape with <see cref="DTSModelTransformer.ReadShapeTail"/>. Its tail is the collision height field,
/// <see cref="GridShapeCollision"/>. Every record is padded to an even total length.</para>
/// </summary>
public class BasesDgsTransformer : ByteTransformer<GridShapeLibrary> {
	/// <summary>The record header's classId, and the record's own leading 4 on-disk bytes.</summary>
	private const int ShapeTag = 0x02BC0001;

	/// <summary><c>[classId:int32][payloadSize:int32]</c>.</summary>
	private const int RecordHeaderLength = 8;

	/// <summary>
	/// Entries in a collision volume's height table — 256 <c>int32</c>s, one per byte code a grid
	/// cell can hold, which is the 1024-byte block the original reads in one call.
	/// </summary>
	private const int HeightTableEntries = 256;

	public override GridShapeLibrary? Parse(byte[]? inputArray) {
		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}

		SetBytes(inputArray);

		var dtsReader = new DTSModelTransformer();
		var shapes = new List<GridShape>();

		while (Index + RecordHeaderLength <= inputArray.Length) {
			int recordStart = Index;
			int tag = IndexIntLE();
			int payloadSize = IndexIntLE();

			if (payloadSize < 0 || (long)Index + payloadSize > inputArray.Length) {
				throw new InvalidDataException(
					$"BASES.DGS record at offset {recordStart} declares a {payloadSize}-byte " +
					$"payload, which does not fit the {inputArray.Length}-byte file.");
			}

			int payloadEnd = Index + payloadSize;

			shapes.Add(tag == ShapeTag ? ReadShape(dtsReader, payloadEnd) : SkipUnrecognized(payloadEnd));

			if (Index != payloadEnd) {
				throw new InvalidDataException(
					$"BASES.DGS record at offset {recordStart} (tag 0x{tag:x8}) declares " +
					$"{payloadSize} payload bytes but the reader consumed {Index - (recordStart + RecordHeaderLength)}" +
					$" — the record shape does not match this file.");
			}

			// Every record's on-disk footprint (header + payload) is padded to an even total.
			if ((payloadSize & 1) != 0) {
				Index += 1;
			}
		}

		return new GridShapeLibrary {
			Shapes = shapes.ToArray()
		};
	}

	/// <summary>Not a real record — reserved for a tag this library doesn't recognize, skipped by its own declared length rather than guessed at.</summary>
	private GridShape SkipUnrecognized(int payloadEnd) {
		Index = payloadEnd;
		return default;
	}

	private GridShape ReadShape(DTSModelTransformer dtsReader, int payloadEnd) {
		IndexShortLE(); // +4 -- unmodelled
		IndexShortLE(); // +6 -- unmodelled
		short boundingRadius = IndexShortLE(); // +8 -- see GridShape.BoundingRadius
		var center = new Vec3Short(IndexShortLE(), IndexShortLE(), IndexShortLE()); // +0xa

		short childCount = IndexShortLE();
		TSObject? geometry = null;
		for (int i = 0; i < childCount; i++) {
			byte[] bytes = GetBytes();
			int index = Index;
			var child = dtsReader.ReadOneObject(bytes, ref index);
			Index = index;
			geometry ??= child; // retail data has exactly one child; first one wins if that ever changes.
		}

		int tailIndex = Index;
		var (sequences, transforms) = dtsReader.ReadShapeTail(GetBytes(), ref tailIndex);
		Index = tailIndex;

		var collision = ReadCollision();

		if (Index > payloadEnd) {
			throw new InvalidDataException(
				$"BASES.DGS shape record overran its own payload by {Index - payloadEnd} bytes " +
				"-- the record shape does not match this file.");
		}

		return new GridShape(boundingRadius, center, geometry, sequences, transforms, collision);
	}

	/// <summary>
	/// The record's collision volume, exactly as <c>GridShape_ReadFromStream</c> reads it: five
	/// scalars, the 256-entry height table (always present, whatever the grid's size), and then one
	/// row of codes per grid row — the row loop is the one thing the original guards, on the row
	/// count alone.
	/// </summary>
	private GridShapeCollision ReadCollision() {
		short columns = IndexShortLE();     // +0x2a
		short rows = IndexShortLE();        // +0x2c
		short originColumn = IndexShortLE(); // +0x2e
		short originRow = IndexShortLE();   // +0x30
		short cellSizeShift = IndexShortLE();   // +0x32

		int[] heights = IndexIntLEArray(HeightTableEntries);

		var cells = new byte[rows < 0 ? 0 : rows][];
		for (int row = 0; row < cells.Length; row++) {
			cells[row] = IndexSegment(columns);
		}

		return new GridShapeCollision(
			columns, rows, originColumn, originRow, cellSizeShift, heights, cells);
	}

	public override byte[]? Write(GridShapeLibrary source) =>
		throw new NotSupportedException("BasesDgsTransformer is read-only -- the engine only draws structures, it never writes .DGS.");
}
