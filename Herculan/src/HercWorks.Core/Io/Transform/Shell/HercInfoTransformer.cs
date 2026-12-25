using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.Struct.Vshell.Hercs;
using HercWorks.Vol;

namespace HercWorks.Core.Io.Transform.Shell;

/// <summary>Transforms byte[] data to and from <c>HERC_INF.DAT</c> (<see cref="HercInf"/>).</summary>
public class HercInfoTransformer : ByteTransformer<HercInf> {
	public override HercInf? Parse(byte[]? inputArray) {
		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}

		SetBytes(inputArray);
		short totalHercs = IndexShortLE();

		var hercInfo = new HercInf(totalHercs);

		for (short i = 0; i < totalHercs; i += 1) {
			var item = new HercInfEntry();
			item.HercId = IndexShortLE();
			item.Weight = IndexShortLE();
			item.Speed = IndexShortLE();
			item.HardpointTotal = IndexShortLE();
			item.SalvageReq = IndexShortLE();
			item.Unknown0A = IndexShortLE();
			item.BuildMissionCount = IndexShortLE();
			item.AvailabilityFlag = IndexShortLE();
			hercInfo.Data[i] = item;
		}

		return hercInfo;
	}

	public override byte[]? Write(HercInf data) {

		using var objectBytes = new MemoryStream();

		void Emit(byte[] bytes) => objectBytes.Write(bytes, 0, bytes.Length);

		Emit(WriteShortLE(data.TotalHercs));

		foreach (var entry in data.Data) {
			Emit(WriteShortLE(entry.HercId));
			Emit(WriteShortLE(entry.Weight));
			Emit(WriteShortLE(entry.Speed));
			Emit(WriteShortLE(entry.HardpointTotal));
			Emit(WriteShortLE(entry.SalvageReq));
			Emit(WriteShortLE(entry.Unknown0A));
			Emit(WriteShortLE(entry.BuildMissionCount));
			Emit(WriteShortLE(entry.AvailabilityFlag));
		}
		return objectBytes.ToArray();
	}
}
