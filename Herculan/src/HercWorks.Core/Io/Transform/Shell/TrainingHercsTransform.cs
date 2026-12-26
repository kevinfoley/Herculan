using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.Struct;
using HercWorks.Core.Data.Struct.Vshell.Hercs;
using HercWorks.Vol;

namespace HercWorks.Core.Io.Transform.Shell;

/// <summary>Transforms byte[] data to and from <c>TRN_HERC.DAT</c> (<see cref="TrainingHercs"/>).</summary>
public class TrainingHercsTransform : ByteTransformer<TrainingHercs> {
	public override TrainingHercs? Parse(byte[]? inputArray) {
		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}
		SetBytes(inputArray);

		var training = new TrainingHercs {
			Data = new List<ShellHercData>()
		};

		while (Index < Bytes!.Length) {
			var herc = new ShellHercData();
			herc.HercId = IndexShortLE();
			herc.BuildPercent = IndexShortLE();
			herc.BuildMissionsLeft = IndexShortLE();
			herc.Hardpoints = new Dictionary<short, UiWeaponEntry>();
			int activeHardpoints = IndexShortLE();

			for (int h = 0; h < activeHardpoints; h++) {
				var entry = new UiWeaponEntry();
				short id = IndexShortLE();
				entry.WeaponId = IndexShortLE();
				entry.Condition = IndexShortLE();
				entry.Guidance = MissileType.GetById(IndexShortLE());
				herc.Hardpoints[id] = entry;
			}
			training.Data.Add(herc);
		}
		return training;
	}

	public override byte[]? Write(TrainingHercs training) {
		using var outStream = new MemoryStream();

		void Emit(byte[] bytes) => outStream.Write(bytes, 0, bytes.Length);

		foreach (var herc in training.Data!) {
			Emit(WriteShortLE(herc.HercId));
			Emit(WriteShortLE(herc.BuildPercent));
			Emit(WriteShortLE(herc.BuildMissionsLeft));
			Emit(WriteShortLE((short)herc.Hardpoints!.Count));

			foreach (var id in herc.Hardpoints.Keys) {
				var entry = herc.Hardpoints[id];
				Emit(WriteShortLE(id));
				Emit(WriteShortLE(entry.WeaponId));
				Emit(WriteShortLE(entry.Condition));
				Emit(WriteShortLE((short)entry.Guidance!.Id));
			}
		}

		return outStream.ToArray();
	}
}
