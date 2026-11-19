using HercWorks.Core.Data.File.Dat.Shell;

namespace HercWorks.Core.Io.Transform.Shell;

/// <summary>
/// Reads and writes ES1's <c>cfg\damage.dat</c> (<see cref="Es1DamageRepairCost"/>;
/// docs/es1/formats/herc-catalogs.md#cfgdamagedat), the five runs <c>LoadDamageDat_Shell</c> (<c>ES1GO 000387a8</c>) reads.
/// The weapon values run to the file's end: 18 in the retail file, 22 in the expansion's. Writing a parsed file gives back
/// its bytes.
///
/// <para>A file shorter than the retail 72 bytes, or of an odd length, throws <see cref="InvalidDataException"/>.</para>
/// </summary>
public class Es1DamageRepairCostTransformer : ByteTransformer<Es1DamageRepairCost> {
	private const int HeadLength = 2 * (1 + DamageRepairCost.ExternalGroupCount + Es1DamageRepairCost.InternalCount + 1);

	private const int RetailLength = HeadLength + 2 * Es1DamageRepairCost.WeaponCount;

	/// <exception cref="InvalidDataException">The file is shorter than 72 bytes or of an odd length.</exception>
	public override Es1DamageRepairCost? Parse(byte[]? inputArray) {
		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}

		if (inputArray.Length < RetailLength || inputArray.Length % 2 != 0) {
			throw new InvalidDataException($"The file is {inputArray.Length} bytes, not an even length of at least {RetailLength}.");
		}

		SetBytes(inputArray);
		return new Es1DamageRepairCost {
			ChassisScale = IndexShortLE(),
			ExternalGroupPercent = IndexShortLEArray(DamageRepairCost.ExternalGroupCount),
			InternalPercent = IndexShortLEArray(Es1DamageRepairCost.InternalCount),
			WeaponScale = IndexShortLE(),
			WeaponValue = IndexShortLEArray((inputArray.Length - HeadLength) / 2),
		};
	}

	public override byte[]? Write(Es1DamageRepairCost source) {
		using var o = new MemoryStream();
		var w = new BinaryWriter(o);
		w.Write(source.ChassisScale);
		foreach (short value in source.ExternalGroupPercent.Concat(source.InternalPercent).Append(source.WeaponScale).Concat(source.WeaponValue)) {
			w.Write(value);
		}

		w.Flush();
		return o.ToArray();
	}
}
