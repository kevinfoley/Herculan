using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Io.Transform.Dbsim;

namespace HercWorks.Core.Io.Transform.Shell;

/// <summary>
/// Reads and writes ES1's <c>bst\TECH_0.DAT</c>, <c>TECH_1.DAT</c> and <c>TECH_SNG.DAT</c> (<see cref="Es1TechFile"/>): the
/// retail file of one list, as <c>Tech_Read</c> (<c>ES1GO 00001e16</c>) reads it, and the expansion's of two
/// (docs/es1/formats/bst-battle-sets.md#the-expansions-equipment). The layout is the one the file's length fits, which no
/// file fits both of: one list is 2 + 8 × its count bytes, two are 4 + 8 × their counts. Writing a parsed file gives back
/// its bytes.
///
/// <para>A file that fits neither throws <see cref="InvalidDataException"/>.</para>
/// </summary>
public class Es1TechFileTransformer : Es1CountedTableTransformer<Es1TechFile, Es1TechRecord> {
	protected override int RecordLength => Es1TechRecord.Length;

	/// <exception cref="InvalidDataException">The file is neither one list nor two.</exception>
	public override Es1TechFile? Parse(byte[]? inputArray) {
		if (inputArray is not { Length: >= 2 } || TwoListSplit(inputArray) is not { } first) {
			return base.Parse(inputArray);
		}

		SetBytes(inputArray);
		var records = new Es1TechRecord[first + BitConverter.ToInt16(inputArray, 2 + first * RecordLength)];
		IndexShortLE();
		for (int i = 0; i < records.Length; i++) {
			if (i == first) {
				IndexShortLE();
			}

			records[i] = ReadRecord();
		}

		return new Es1TechFile { Records = records, WeaponListLength = first };
	}

	public override byte[]? Write(Es1TechFile source) {
		if (source.WeaponListLength is not { } first) {
			return base.Write(source);
		}

		using var o = new MemoryStream();
		var w = new BinaryWriter(o);
		foreach (var list in new[] { source.Records[..first], source.Records[first..] }) {
			w.Write((short)list.Length);
			foreach (var record in list) {
				WriteRecord(w, record);
			}
		}

		w.Flush();
		return o.ToArray();
	}

	/// <summary>The first list's count when the file is two lists, else null.</summary>
	/// <param name="bytes">The file.</param>
	private int? TwoListSplit(byte[] bytes) {
		int first = BitConverter.ToInt16(bytes, 0);
		int second = 2 + first * RecordLength;
		if (first < 0 || second + 2 > bytes.Length) {
			return null;
		}

		int count = BitConverter.ToInt16(bytes, second);
		return count >= 0 && bytes.Length == second + 2 + count * RecordLength ? first : null;
	}

	protected override Es1TechRecord ReadRecord() => new() {
		Kind = IndexShortLE(),
		Index = IndexShortLE(),
		GoodGradeMissions = IndexShortLE(),
		AnyGradeMissions = IndexShortLE(),
	};

	protected override void WriteRecord(BinaryWriter w, Es1TechRecord record) {
		w.Write(record.Kind);
		w.Write(record.Index);
		w.Write(record.GoodGradeMissions);
		w.Write(record.AnyGradeMissions);
	}

	protected override Es1TechFile Create(Es1TechRecord[] records) => new() { Records = records };

	protected override IReadOnlyList<Es1TechRecord> RecordsOf(Es1TechFile file) => file.Records;
}
