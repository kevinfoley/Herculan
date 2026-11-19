using HercWorks.Core.Data.File.Dat.Shell;

namespace HercWorks.Core.Io.Transform.Shell;

/// <summary>
/// Reads and writes the ES1 expansion's <c>cfg\HERC_RES.DAT</c> (<see cref="Es1HercResources"/>), as <c>HercResources_Load</c>
/// (<c>ES1XGO 00020dc0</c>) reads it (docs/es1/formats/herc-diagrams.md#the-expansions-resource-file).
/// </summary>
public class Es1HercResourcesTransformer : Es1WalkedFileTransformer<Es1HercResources> {
	protected override Es1HercResources ReadFile() {
		var chassis = new Es1HercResourceRecord[NonNegative(ReadInt16())];
		for (int i = 0; i < chassis.Length; i++) {
			var r = chassis[i] = new Es1HercResourceRecord { Chassis = ReadInt16() };
			r.MountDrawOrder = ReadInt16s(NonNegative(ReadInt16()));
			r.WeaponBank = ReadPath();
			r.DamagedWeaponBank = ReadPath();
			r.OutlineBank = ReadPath();
			r.DamageMarkBank = ReadPath();
			r.BuildBank = ReadPath();
			r.BodyPoint = [ReadInt32(), ReadInt32()];
			r.BuildPoints = new int[NonNegative(ReadInt32())][];
			for (int k = 0; k < r.BuildPoints.Length; k++) {
				r.BuildPoints[k] = [ReadInt32(), ReadInt32()];
			}

			r.LayoutFile = ReadPath();
			r.DamageMarksFile = ReadPath();
		}

		return new Es1HercResources { Chassis = chassis };
	}

	protected override void WriteFile(BinaryWriter w, Es1HercResources source) {
		w.Write(checked((short)source.Chassis.Length));
		foreach (var r in source.Chassis) {
			w.Write(r.Chassis);
			w.Write(checked((short)r.MountDrawOrder.Length));
			WriteInt16s(w, r.MountDrawOrder);
			foreach (string path in new[] { r.WeaponBank, r.DamagedWeaponBank, r.OutlineBank, r.DamageMarkBank, r.BuildBank }) {
				WriteCString(w, path);
			}

			w.Write(r.BodyPoint[0]);
			w.Write(r.BodyPoint[1]);
			w.Write(r.BuildPoints.Length);
			foreach (int[] point in r.BuildPoints) {
				w.Write(point[0]);
				w.Write(point[1]);
			}

			WriteCString(w, r.LayoutFile);
			WriteCString(w, r.DamageMarksFile);
		}
	}

	private string ReadPath() => ReadCString(Es1HercResources.PathBufferLength);

	private int NonNegative(int count) =>
		count >= 0 ? count : throw new InvalidDataException($"A count before {Index} is {count}.");
}
