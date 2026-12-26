using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.Struct;
using HercWorks.Core.Data.Struct.Vshell.Hercs;
using HercWorks.Vol;

namespace HercWorks.Core.Io.Transform.Shell;

/// <summary>Transforms byte[] data to and from the shell's <c>WEAPONS.DAT</c> (<see cref="WeaponsDat"/>).</summary>
public class WeaponsDatTransformer : ByteTransformer<WeaponsDat> {
	public override WeaponsDat? Parse(byte[]? inputArray) {
		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}

		SetBytes(inputArray);

		short totalWeapons = IndexShortLE();

		var data = new WeaponsDat(totalWeapons);

		for (int i = 0; i < totalWeapons; i++) {
			var entry = data.AddEntry(i);
			entry.Id = IndexShortLE();
			entry.NameLen = IndexShortLE();
			entry.Name = IndexSegment(entry.NameLen);
			entry.SalvageCost = IndexShortLE();
			entry.StartUnlock = IndexByte();
			entry.AutobuildPriority = IndexShortLE();
		}

		data.StartWeaponTotal = IndexShortLE();
		data.StartingWeapons = new UiWeaponEntry[data.StartWeaponTotal];

		for (int i = 0; i < data.StartWeaponTotal; i++) {
			var item = new UiWeaponEntry();
			item.WeaponId = IndexShortLE();
			item.Condition = IndexShortLE();
			item.Guidance = MissileType.GetById(IndexShortLE());
			data.StartingWeapons[i] = item;
		}

		return data;
	}

	public override byte[]? Write(WeaponsDat data) {
		using var objectBytes = new MemoryStream();

		void Emit(byte[] bytes) => objectBytes.Write(bytes, 0, bytes.Length);

		Emit(WriteShortLE(data.TotalCount));
		for (int i = 0; i < data.TotalCount; i++) {
			var entry = data.Data[i];

			Emit(WriteShortLE(entry.Id));
			Emit(WriteShortLE(entry.NameLen));
			Emit(entry.Name!);
			Emit(WriteShortLE(entry.SalvageCost));
			objectBytes.WriteByte(entry.StartUnlock);
			Emit(WriteShortLE(entry.AutobuildPriority));
		}

		Emit(WriteShortLE(data.StartWeaponTotal));
		for (int i = 0; i < data.StartWeaponTotal; i++) {
			var item = data.StartingWeapons![i];
			Emit(WriteShortLE(item.WeaponId));
			Emit(WriteShortLE(item.Condition));
			Emit(WriteShortLE((short)item.Guidance!.Id));
		}

		return objectBytes.ToArray();
	}
}
