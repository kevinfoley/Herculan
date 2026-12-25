using HercWorks.Core.Data.File.Dbsim;
using HercWorks.Vol;

namespace HercWorks.Core.Io.Transform.Dbsim;

/// <summary>Transforms byte[] data to and from <c>WEAPONS.PDG</c> (<see cref="WeaponPaperDiagram"/>).</summary>
public class WeaponPDGTransformer : ByteTransformer<WeaponPaperDiagram> {
	public override WeaponPaperDiagram? Parse(byte[]? inputArray) {
		Index = 0;

		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}

		SetBytes(inputArray);

		var data = new WeaponPaperDiagram();

		var entries = new WeaponPaperDiagram.Entry[IndexIntLE()];

		for (int i = 0; i < entries.Length; i++) {
			var entry = data.NewEntry();
			entry.Width = IndexIntLE();
			entry.Height = IndexIntLE();

			entries[i] = entry;
		}
		data.Entries = entries;

		return data;
	}

	public override byte[]? Write(WeaponPaperDiagram data) {

		using var outStream = new MemoryStream();

		void WriteInt(int i) {
			var b = WriteIntLE(i);
			outStream.Write(b, 0, b.Length);
		}

		WriteInt(data.Entries!.Length);

		for (int i = 0; i < data.Entries.Length; i++) {
			WriteInt(data.Entries[i].Width);
			WriteInt(data.Entries[i].Height);
		}

		return outStream.ToArray();
	}
}
