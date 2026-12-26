using HercWorks.Core.Data.File.Dbsim;
using HercWorks.Vol;

namespace HercWorks.Core.Io.Transform.Dbsim;

/// <summary>Transforms byte[] data to and from .GL gun layouts (<see cref="GunLayout"/>).</summary>
public class GunLayoutTransformer : ByteTransformer<GunLayout> {
	public override GunLayout? Parse(byte[]? inputArray) {
		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}
		SetBytes(inputArray);

		var data = new GunLayout(IndexShortLE());

		for (int i = 0; i < data.TotalGuns; i++) {
			var entry = data.NewEntry();

			entry.BoneId = IndexShortLE();
			entry.ConvergencePitchNode = IndexShortLE();
			entry.ConvergenceYawNode = IndexShortLE();
			entry.MountingCode = IndexByte();
			entry.FireChainNumber = IndexByte();
			entry.Unk3_0or_Neg5000 = IndexShortLE();
			entry.Unk4_0or_5000 = IndexShortLE();
			entry.Unk5_Neg8000 = IndexShortLE();
			entry.Unk6_16000 = IndexShortLE();
			entry.Offset[0] = IndexShortLE();
			entry.Offset[1] = IndexShortLE();
			entry.Offset[2] = IndexShortLE();
			entry.LinkPartnerOffset = IndexByte();
			entry.LoadoutSlot = IndexByte();
			entry.DebrisPitch = IndexShortLE();

			data.Hardpoints![i] = entry;
		}

		return data;
	}

	public override byte[]? Write(GunLayout src) {

		using var outStream = new MemoryStream();

		var totalBytes = WriteShortLE(src.TotalGuns);
		outStream.Write(totalBytes, 0, totalBytes.Length);

		if (src.Hardpoints != null) {
			for (int i = 0; i < src.TotalGuns; i++) {
				var entry = src.Hardpoints[i];

				Emit(outStream, WriteShortLE(entry.BoneId));
				Emit(outStream, WriteShortLE(entry.ConvergencePitchNode));
				Emit(outStream, WriteShortLE(entry.ConvergenceYawNode));
				outStream.WriteByte(entry.MountingCode);
				outStream.WriteByte(entry.FireChainNumber);
				Emit(outStream, WriteShortLE(entry.Unk3_0or_Neg5000));
				Emit(outStream, WriteShortLE(entry.Unk4_0or_5000));
				Emit(outStream, WriteShortLE(entry.Unk5_Neg8000));
				Emit(outStream, WriteShortLE(entry.Unk6_16000));
				Emit(outStream, WriteShortLE(entry.Offset[0]));
				Emit(outStream, WriteShortLE(entry.Offset[1]));
				Emit(outStream, WriteShortLE(entry.Offset[2]));
				outStream.WriteByte(entry.LinkPartnerOffset);
				outStream.WriteByte(entry.LoadoutSlot);
				Emit(outStream, WriteShortLE(entry.DebrisPitch));
			}
		}

		return outStream.ToArray();
	}

	private static void Emit(MemoryStream outArr, byte[] data) => outArr.Write(data, 0, data.Length);
}
