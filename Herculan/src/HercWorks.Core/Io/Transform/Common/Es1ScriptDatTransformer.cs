using HercWorks.Core.Data.File.Msn.Es1;

namespace HercWorks.Core.Io.Transform.Common;

/// <summary>
/// Reads and writes ES1's <c>data\script.dat</c> (<see cref="Es1ScriptDat"/>): the header and the nine blocks at the strides
/// docs/es1/formats/script-dat.md#writing gives, then whatever follows, kept as <see cref="Es1ScriptDat.Tail"/>. Writing a
/// parsed file gives back its bytes.
///
/// <para>A file that ends inside the header or a block throws <see cref="InvalidDataException"/>, as does a negative count;
/// the simulator's reader tests neither.</para>
/// </summary>
public class Es1ScriptDatTransformer : ByteTransformer<Es1ScriptDat> {
	/// <exception cref="InvalidDataException">The file ends inside the header or a block, or a count is negative.</exception>
	public override Es1ScriptDat? Parse(byte[]? inputArray) {
		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}

		SetBytes(inputArray);
		Need(Es1ScriptDat.HeaderLength * 2, "the header");
		var file = new Es1ScriptDat { Header = IndexShortLEArray(Es1ScriptDat.HeaderLength) };
		file.Points = Block("points", 12, () => new Es1ScriptPoint { X = IndexIntLE(), Y = IndexIntLE(), Z = IndexIntLE() });
		file.Headings = Block("headings", 2, IndexShortLE);
		file.WaypointGroups = Block("waypoint groups", 2, () => {
			int count = IndexShortLE();
			if (count < 0) {
				throw new InvalidDataException($"A waypoint count at 0x{Index - 2:x} is {count}.");
			}

			Need(count * 2, "a waypoint group");
			return IndexShortLEArray(count);
		});
		file.TriggerAreas = Block("trigger areas", 6, () => new Es1ScriptTriggerArea {
			Shape = IndexShortLE(), PointRef = IndexShortLE(), Word0A = IndexShortLE(),
		});
		file.Actions = Block("actions", 24, () => new Es1ScriptAction {
			Type = IndexShortLE(), Verb = IndexShortLE(), AreaRefs = IndexShortLEArray(8), Flag = IndexShortLE(),
			Operation = IndexShortLE(),
		});
		file.Mechs = Block("mechs", 98, () => new Es1ScriptMech {
			Words08 = IndexShortLEArray(20), Type = IndexShortLE(), Weapons = IndexShortLEArray(10), PointRef = IndexShortLE(),
			HeadingRef = IndexShortLE(), OutOfActionFlag = IndexShortLE(), OutOfActionOperation = IndexShortLE(), Ammunition = IndexShortLEArray(10),
			Word62 = IndexShortLE(), EngagedActionRef = IndexShortLE(), DefeatedActionRef = IndexShortLE(), StartingCondition = IndexShortLE(),
		});
		file.Flyers = Block("flyers", 56, () => new Es1ScriptFlyer {
			Words08 = IndexShortLEArray(20), PointRef = IndexShortLE(), HeadingRef = IndexShortLE(), Type = IndexShortLE(),
			OutOfActionFlag = IndexShortLE(), OutOfActionOperation = IndexShortLE(), EngagedActionRef = IndexShortLE(), DefeatedActionRef = IndexShortLE(),
			Word3E = IndexShortLE(),
		});
		file.Bases = Block("bases", 16, () => new Es1ScriptBase {
			Type = IndexShortLE(), PointRef = IndexShortLE(), HeadingRef = IndexShortLE(), OutOfActionFlag = IndexShortLE(),
			OutOfActionOperation = IndexShortLE(), EngagedActionRef = IndexShortLE(), DefeatedActionRef = IndexShortLE(), StartingCondition = IndexShortLE(),
		});
		file.Groups = Block("groups", 82, () => new Es1ScriptGroup {
			Words06 = IndexShortLEArray(20), MemberKind = IndexShortLE(), Formation = IndexShortLE(), Order = IndexShortLE(),
			PointRef = IndexShortLE(), HeadingRef = IndexShortLE(), WaypointGroupRef = IndexShortLE(),
			MemberRefs = IndexShortLEArray(8), Side = IndexShortLE(), TargetKind = IndexShortLE(), TargetRef = IndexShortLE(),
			ActionRef = IndexShortLE(), Word52 = IndexShortLE(), OutOfActionFlag = IndexShortLE(), OutOfActionOperation = IndexShortLE(),
		});
		file.Tail = inputArray[Index..];
		return file;
	}

	/// <summary>A block's count and records.</summary>
	/// <typeparam name="T">The record type.</typeparam>
	/// <param name="block">The block's name.</param>
	/// <param name="size">A record's size, or a waypoint group's fixed part.</param>
	/// <param name="readOne">Reads one record.</param>
	private T[] Block<T>(string block, int size, Func<T> readOne) {
		Need(2, $"the {block}' count");
		int count = IndexShortLE();
		if (count < 0) {
			throw new InvalidDataException($"The {block}' count at 0x{Index - 2:x} is {count}.");
		}

		var records = new T[count];
		for (int i = 0; i < count; i++) {
			Need(size, $"the {block}");
			records[i] = readOne();
		}

		return records;
	}

	private void Need(int bytes, string what) {
		if (GetBytes().Length - Index < bytes) {
			throw new InvalidDataException($"The file ends at 0x{GetBytes().Length:x}, inside {what}.");
		}
	}

	public override byte[]? Write(Es1ScriptDat data) {
		using var o = new MemoryStream();
		var w = new BinaryWriter(o);
		Words(w, data.Header);
		Block(w, data.Points, (w, e) => {
			w.Write(e.X);
			w.Write(e.Y);
			w.Write(e.Z);
		});
		Block(w, data.Headings, (w, e) => w.Write(e));
		Block(w, data.WaypointGroups, (w, e) => {
			w.Write(checked((short)e.Length));
			Words(w, e);
		});
		Block(w, data.TriggerAreas, (w, e) => Words(w, e.Shape, e.PointRef, e.Word0A));
		Block(w, data.Actions, (w, e) => {
			Words(w, e.Type, e.Verb);
			Words(w, e.AreaRefs);
			Words(w, e.Flag, e.Operation);
		});
		Block(w, data.Mechs, (w, e) => {
			Words(w, e.Words08);
			w.Write(e.Type);
			Words(w, e.Weapons);
			Words(w, e.PointRef, e.HeadingRef, e.OutOfActionFlag, e.OutOfActionOperation);
			Words(w, e.Ammunition);
			Words(w, e.Word62, e.EngagedActionRef, e.DefeatedActionRef, e.StartingCondition);
		});
		Block(w, data.Flyers, (w, e) => {
			Words(w, e.Words08);
			Words(w, e.PointRef, e.HeadingRef, e.Type, e.OutOfActionFlag, e.OutOfActionOperation, e.EngagedActionRef, e.DefeatedActionRef, e.Word3E);
		});
		Block(w, data.Bases, (w, e) => Words(w, e.Type, e.PointRef, e.HeadingRef, e.OutOfActionFlag, e.OutOfActionOperation, e.EngagedActionRef,
			e.DefeatedActionRef, e.StartingCondition));
		Block(w, data.Groups, (w, e) => {
			Words(w, e.Words06);
			Words(w, e.MemberKind, e.Formation, e.Order, e.PointRef, e.HeadingRef, e.WaypointGroupRef);
			Words(w, e.MemberRefs);
			Words(w, e.Side, e.TargetKind, e.TargetRef, e.ActionRef, e.Word52, e.OutOfActionFlag, e.OutOfActionOperation);
		});
		w.Write(data.Tail);
		w.Flush();
		return o.ToArray();
	}

	private static void Block<T>(BinaryWriter w, T[] records, Action<BinaryWriter, T> writeOne) {
		w.Write(checked((short)records.Length));
		foreach (var record in records) {
			writeOne(w, record);
		}
	}

	private static void Words(BinaryWriter w, params short[] words) {
		foreach (short word in words) {
			w.Write(word);
		}
	}
}
