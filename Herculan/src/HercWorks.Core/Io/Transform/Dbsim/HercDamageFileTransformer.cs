using HercWorks.Core.Data.File.Dbsim;
using HercWorks.Core.Data.Struct.Herc;
using HercWorks.Vol;

namespace HercWorks.Core.Io.Transform.Dbsim;

/// <summary>
/// Transforms byte[] data to and from .DMG component tables (<see cref="HercSimDamage"/>;
/// docs/retail/formats/dmg-damage-file.md#layout).
///
/// <para>Three rules a HERC's file does not show, because every HERC has the same counts and SKIMMER does not:</para>
/// <list type="number">
/// <item><b>The component count is variable.</b> A HERC has 29 and SKIMMER 1, so loop the file's own count.</item>
/// <item><b>So is the internals count, and nothing pads it.</b> HERCs store 22 and SKIMMER 1; the
/// components follow the last stored internal directly.</item>
/// <item><b><c>SpillWeight</c> is written raw, not scaled.</b></item>
/// </list>
/// </summary>
public class HercDamageFileTransformer : ByteTransformer<HercSimDamage> {
	public override HercSimDamage? Parse(byte[]? inputArray) {
		Index = 0;

		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}

		var data = new HercSimDamage();

		SetBytes(inputArray);

		var internals = new HercSimDamage.InternalsHealth[IndexShortLE()];
		data.InternalsTotal = (short)internals.Length;

		for (int i = 0; i < data.InternalsTotal; i++) {
			// Keep every slot, not just the first ten: slots 10 and 11 are the rear leg servos of a four-legged chassis, which
			// Mech_ComponentDamageWrite reads alongside slots 0 and 1.
			var system = data.NewInternalsHealth();
			system.Id = (short)i;
			system.Armor = IndexShortLE();
			if (system.Armor != 0) {
				system.Name = HercInternals.GetById((short)i);
			}

			internals[i] = system;
		}
		data.Internals = internals;

		short totalComponents = IndexShortLE();

		data.ComponentData = new HercSimDamage.HercPiece[totalComponents];
		for (int i = 0; i < totalComponents; i++) {
			data.ComponentData[i] = ParseHercPiece(data);
		}

		return data;
	}

	public override byte[]? Write(HercSimDamage data) {
		using var outStream = new MemoryStream();

		var internals = data.Internals ?? Array.Empty<HercSimDamage.InternalsHealth>();
		Emit(outStream, WriteShortLE((short)internals.Length));
		foreach (var system in internals) {
			Emit(outStream, WriteShortLE(system.Armor));
		}

		Emit(outStream, WriteShortLE((short)data.ComponentData!.Length));

		foreach (var piece in data.ComponentData) {
			WritePiece(outStream, piece);
		}

		return outStream.ToArray();
	}

	/// <summary>
	/// One piece record — <c>HercPiece_ReadRecord</c> (<c>0040cff8</c>) itself, which the sim
	/// <c>WEAPONS.DAT</c> reader runs too (see <see cref="WeaponsSimTransformer"/>). Advances
	/// the offset past everything it read.
	/// </summary>
	/// <param name="bytes">The buffer.</param>
	/// <param name="offset">Where the record starts; advanced past it.</param>
	public HercSimDamage.HercPiece ReadPiece(byte[] bytes, ref int offset) {
		SetBytes(bytes);
		Index = offset;
		var piece = ParseHercPiece(new HercSimDamage());
		offset = Index;
		return piece;
	}

	/// <summary>The write side of <see cref="ReadPiece"/>: 8 bytes, then 4 per dependent.</summary>
	public void WritePiece(Stream outStream, HercSimDamage.HercPiece piece) {
		var internals = piece.MappedInternals ?? Array.Empty<HercSimDamage.InternalsTarget>();

		Emit(outStream, WriteShortLE(piece.Armor));
		Emit(outStream, WriteShortLE(piece.DebrisFlags));
		outStream.WriteByte(piece.ParentComponent);
		outStream.WriteByte(piece.DestructionFlags);
		Emit(outStream, WriteShortLE((short)internals.Length));

		foreach (var t in internals) {
			Emit(outStream, WriteShortLE(t.SpillWeight));
			Emit(outStream, WriteShortLE(t.InternalsId!.Id));
		}
	}

	private HercSimDamage.HercPiece ParseHercPiece(HercSimDamage data) {
		var piece = data.NewHercPiece();
		piece.Armor = IndexShortLE();
		piece.DebrisFlags = IndexShortLE();
		piece.ParentComponent = IndexByte();
		piece.DestructionFlags = IndexByte();

		piece.MappedInternals = new HercSimDamage.InternalsTarget[IndexShortLE()];
		for (int i = 0; i < piece.MappedInternals.Length; i++) {
			var internalComp = data.NewInternalsTarget();
			internalComp.SpillWeight = IndexShortLE();
			internalComp.InternalsId = HercInternals.GetById(IndexShortLE());
			piece.MappedInternals[i] = internalComp;
		}
		return piece;
	}

	private static void Emit(Stream outArr, byte[] data) => outArr.Write(data, 0, data.Length);
}
