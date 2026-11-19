using HercWorks.Core.Data.File.Dat.Sim;

namespace HercWorks.Core.Io.Transform.Dbsim;

/// <summary>
/// Reads and writes ES1's <c>dat\BASES.DAT</c> (<see cref="Es1BasesDat"/>; docs/es1/formats/bases-dat.md): the 54-byte
/// records of the base game's simulator, or with <c>expansion</c> the 70-byte ones the expansion's simulator reads
/// (docs/es1/formats/bases-dat.md#the-expansions-copy). The simulator's build decides the layout, not the file, so the
/// caller says which. Writing a parsed file gives back its bytes.
///
/// <para>A file whose length is not its count's 2 + the record length × <i>n</i> throws <see cref="InvalidDataException"/>,
/// so a file this model would not give back whole is rejected.</para>
/// </summary>
public class Es1BasesDatTransformer(bool expansion = false) : ByteTransformer<Es1BasesDat> {
	private int RecordLength => expansion ? Es1BaseTypeRecord.ExpansionLength : Es1BaseTypeRecord.Length;

	/// <exception cref="InvalidDataException">The file is not 2 + the record length × its count bytes.</exception>
	public override Es1BasesDat? Parse(byte[]? inputArray) {
		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}

		SetBytes(inputArray);
		short count = inputArray.Length >= 2 ? IndexShortLE() : (short)-1;
		if (count < 0 || inputArray.Length != 2 + count * RecordLength) {
			throw new InvalidDataException(
				$"The file is {inputArray.Length} bytes, not 2 + {RecordLength} × its count {count}.");
		}

		var types = new Es1BaseTypeRecord[count];
		for (int i = 0; i < count; i++) {
			var t = types[i] = new Es1BaseTypeRecord {
				TypeIndex = IndexShortLE(),
				ShapeIndex = IndexShortLE(),
				HulkTypeIndex = IndexShortLE(),
				ShapeSet = IndexShortLE(),
			};
			if (!expansion) {
				t.Fields08 = IndexShortLEArray(23);
				continue;
			}

			short first = IndexShortLE();
			t.ExtraComponentMaxima = IndexShortLEArray(Es1BaseTypeRecord.ExtraComponents);
			t.Fields08 = [first, .. IndexShortLEArray(22)];
			t.ExpansionCollisionModel = IndexShortLE();
		}

		return new Es1BasesDat { Types = types };
	}

	/// <exception cref="InvalidDataException">A record's layout is not the one this transformer writes.</exception>
	public override byte[]? Write(Es1BasesDat source) {
		using var o = new MemoryStream();
		var w = new BinaryWriter(o);
		w.Write((short)source.Types.Length);
		foreach (var t in source.Types) {
			if ((t.ExtraComponentMaxima != null) != expansion) {
				throw new InvalidDataException($"Type {t.TypeIndex} is not in the {(expansion ? "expansion's" : "base game's")} layout.");
			}

			w.Write(t.TypeIndex);
			w.Write(t.ShapeIndex);
			w.Write(t.HulkTypeIndex);
			w.Write(t.ShapeSet);
			for (int k = 0; k < t.Fields08.Length; k++) {
				w.Write(t.Fields08[k]);
				if (k == 0 && t.ExtraComponentMaxima != null) {
					foreach (short value in t.ExtraComponentMaxima) {
						w.Write(value);
					}
				}
			}

			if (expansion) {
				w.Write(t.ExpansionCollisionModel);
			}
		}

		w.Flush();
		return o.ToArray();
	}
}
