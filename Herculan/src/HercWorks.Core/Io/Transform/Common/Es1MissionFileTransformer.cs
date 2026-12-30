using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;

namespace HercWorks.Core.Io.Transform.Common;

/// <summary>
/// Transforms byte[] data to and from ES1's .MSN mission files (<see cref="Es1MissionFile"/>): the
/// revision word, then the eleven rows in the order ES1's loader reads them
/// (docs/es1/formats/msn-mission-file.md#the-layout). Writing a parsed file gives back its bytes.
///
/// <para>A file that does not follow that layout is read in the other layout
/// (docs/es1/formats/msn-mission-file.md#a-file-in-another-layout), in which <c>B0_C1_20.MSN</c> and
/// <c>B0_C1_30.MSN</c> stand: ten header words in place of the header-patch row, after the revision, and
/// 88-byte mechs. Writing gives back the layout the file was read in. A file that follows neither throws
/// <see cref="InvalidDataException"/>: a row whose count is negative or whose records cannot fit the
/// bytes left, or bytes left over after the groups. The loader itself tests none of this.</para>
/// </summary>
public class Es1MissionFileTransformer : ByteTransformer<Es1MissionFile> {
	private const int ConditionSize = 14;
	private const int HeaderPatchSize = 22;
	private const int HeaderWordCount = 10;
	private const int PointSize = 22;
	private const int HeadingSize = 10;
	private const int WaypointGroupFixedSize = 10;
	private const int TriggerAreaSize = 12;
	private const int ActionSize = 30;
	private const int MechSize = 106;
	private const int OtherLayoutMechSize = 88;
	private const int FlyerSize = 64;
	private const int BaseSize = 24;
	private const int GroupSize = 88;

	/// <exception cref="InvalidDataException">The file follows neither layout.</exception>
	public override Es1MissionFile? Parse(byte[]? inputArray) {
		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}

		try {
			return ParseLayout(inputArray, otherLayout: false);
		} catch (InvalidDataException loaderLayout) {
			try {
				return ParseLayout(inputArray, otherLayout: true);
			} catch (InvalidDataException otherLayout) {
				throw new InvalidDataException($"{loaderLayout.Message} In the other layout: {otherLayout.Message}", loaderLayout);
			}
		}
	}

	private Es1MissionFile ParseLayout(byte[] inputArray, bool otherLayout) {
		SetBytes(inputArray);
		Require(2, "the revision word");

		var data = new Es1MissionFile { Revision = IndexShortLE() };
		if (otherLayout) {
			Require(HeaderWordCount * 2, "the header words");
			data.HeaderWords = IndexShortLEArray(HeaderWordCount);
		}

		data.Conditions = ReadRow("conditions", ConditionSize, ParseCondition);
		if (!otherLayout) {
			data.HeaderPatches = ReadRow("header patches", HeaderPatchSize, ParseHeaderPatch);
		}

		data.Points = ReadRow("points", PointSize, ParsePoint);
		data.Headings = ReadRow("headings", HeadingSize, ParseHeading);
		data.WaypointGroups = ReadRow("waypoint groups", WaypointGroupFixedSize, ParseWaypointGroup);
		data.TriggerAreas = ReadRow("trigger areas", TriggerAreaSize, ParseTriggerArea);
		data.Actions = ReadRow("actions", ActionSize, ParseAction);
		data.Mechs = otherLayout
			? ReadRow("mechs", OtherLayoutMechSize, () => ParseMech(1))
			: ReadRow("mechs", MechSize, () => ParseMech(10));
		data.Flyers = ReadRow("flyers", FlyerSize, ParseFlyer);
		data.Bases = ReadRow("bases", BaseSize, ParseBase);
		data.Groups = ReadRow("groups", GroupSize, ParseGroup);

		int left = GetBytes().Length - Index;
		if (left != 0) {
			throw new InvalidDataException($"{left} bytes follow the groups at 0x{Index:x}; the layout ends there.");
		}

		return data;
	}

	/// <summary>
	/// Reads a row's count and its records. A waypoint group's size is its fixed part, whose waypoints
	/// <see cref="ParseWaypointGroup"/> checks.
	/// </summary>
	/// <typeparam name="T">The record type.</typeparam>
	/// <param name="row">The row's name.</param>
	/// <param name="minSize">A record's size, or for waypoint groups its fixed part.</param>
	/// <param name="parseOne">Parses one record.</param>
	private T[] ReadRow<T>(string row, int minSize, Func<T> parseOne) {
		Require(2, $"the {row}' count");
		int at = Index;
		int count = IndexShortLE();
		int left = GetBytes().Length - Index;
		if (count < 0 || (long)count * minSize > left) {
			throw new InvalidDataException(
				$"The {row}' count at 0x{at:x}, {count}, of {minSize}-byte records does not fit the {left} bytes left; not the loader's layout.");
		}

		var records = new T[count];
		for (int i = 0; i < count; i++) {
			records[i] = parseOne();
		}

		return records;
	}

	private void Require(int bytes, string what) {
		if (GetBytes().Length - Index < bytes) {
			throw new InvalidDataException($"The file ends at 0x{GetBytes().Length:x}, inside {what}.");
		}
	}

	private MissionCondition14 ParseCondition() => new() {
		GUID = IndexShortLE(),
		ConditionRef = IndexShortLE(),
		Type = IndexShortLE(),
		FlagIndexOrRangeLower = IndexShortLE(),
		OperatorOrRangeUpperOrResult = IndexShortLE(),
		ComparisonOperand = IndexShortLE(),
		LatestDraw = IndexShortLE(),
	};

	private Es1HeaderPatch ParseHeaderPatch() => new() {
		ConditionRef = IndexShortLE(),
		HeaderWords = IndexShortLEArray(10),
	};

	private MapPoint22 ParsePoint() => new() {
		GUID = IndexShortLE(),
		ConditionRef = IndexShortLE(),
		RandomTableKey = IndexShortLE(),
		Unk06 = IndexShortLE(),
		SumFlag = IndexShortLE(),
		X = IndexIntLE(),
		Y = IndexIntLE(),
		Z = IndexIntLE(),
	};

	private Heading10 ParseHeading() => new() {
		GUID = IndexShortLE(),
		ConditionRef = IndexShortLE(),
		RandomTableKey = IndexShortLE(),
		Unk06 = IndexShortLE(),
		Degrees = IndexShortLE(),
	};

	private WaypointGroup ParseWaypointGroup() {
		Require(WaypointGroupFixedSize, "a waypoint group");
		var group = new WaypointGroup {
			GUID = IndexShortLE(),
			ConditionRef = IndexShortLE(),
			RandomTableKey = IndexShortLE(),
			Unk06 = IndexShortLE(),
		};

		int at = Index;
		int count = IndexShortLE();
		if (count < 0 || (long)count * 2 > GetBytes().Length - Index) {
			throw new InvalidDataException($"The waypoint count at 0x{at:x}, {count}, does not fit the bytes left; not the loader's layout.");
		}

		group.Waypoints = IndexShortLEArray(count);
		return group;
	}

	private TriggerArea12 ParseTriggerArea() => new() {
		GUID = IndexShortLE(),
		ConditionRef = IndexShortLE(),
		Unk04 = IndexShortLE(),
		Shape = IndexShortLE(),
		PointRef = IndexShortLE(),
		SecondPointOrRadius = IndexShortLE(),
	};

	private Es1Action ParseAction() => new() {
		GUID = IndexShortLE(),
		ConditionRef = IndexShortLE(),
		Word04 = IndexShortLE(),
		Type = IndexShortLE(),
		Verb = IndexShortLE(),
		AreaRefs = IndexShortLEArray(8),
		Flag = IndexShortLE(),
		Operation = IndexShortLE(),
	};

	/// <param name="words4E">The words at 0x4E: ten, or one in the other layout.</param>
	private Es1Mech ParseMech(int words4E) => new() {
		GUID = IndexShortLE(),
		ConditionRef = IndexShortLE(),
		RandomTableKey = IndexShortLE(),
		Word06 = IndexShortLE(),
		Words08 = IndexShortLEArray(20),
		Type = IndexShortLE(),
		Weapons = IndexShortLEArray(10),
		PointRef = IndexShortLE(),
		HeadingRef = IndexShortLE(),
		OutOfActionFlag = IndexShortLE(),
		OutOfActionOperation = IndexShortLE(),
		Ammunition = IndexShortLEArray(words4E),
		Word62 = IndexShortLE(),
		EngagedActionRef = IndexShortLE(),
		DefeatedActionRef = IndexShortLE(),
		StartingCondition = IndexShortLE(),
	};

	private Es1Flyer ParseFlyer() => new() {
		GUID = IndexShortLE(),
		ConditionRef = IndexShortLE(),
		RandomTableKey = IndexShortLE(),
		Word06 = IndexShortLE(),
		Words08 = IndexShortLEArray(20),
		PointRef = IndexShortLE(),
		HeadingRef = IndexShortLE(),
		Type = IndexShortLE(),
		OutOfActionFlag = IndexShortLE(),
		OutOfActionOperation = IndexShortLE(),
		EngagedActionRef = IndexShortLE(),
		DefeatedActionRef = IndexShortLE(),
		Word3E = IndexShortLE(),
	};

	private Es1Base ParseBase() => new() {
		GUID = IndexShortLE(),
		ConditionRef = IndexShortLE(),
		RandomTableKey = IndexShortLE(),
		Word06 = IndexShortLE(),
		Type = IndexShortLE(),
		PointRef = IndexShortLE(),
		HeadingRef = IndexShortLE(),
		OutOfActionFlag = IndexShortLE(),
		OutOfActionOperation = IndexShortLE(),
		EngagedActionRef = IndexShortLE(),
		DefeatedActionRef = IndexShortLE(),
		StartingCondition = IndexShortLE(),
	};

	private Es1Group ParseGroup() => new() {
		GUID = IndexShortLE(),
		ConditionRef = IndexShortLE(),
		Word04 = IndexShortLE(),
		Words06 = IndexShortLEArray(20),
		MemberKind = IndexShortLE(),
		Formation = IndexShortLE(),
		Order = IndexShortLE(),
		PointRef = IndexShortLE(),
		HeadingRef = IndexShortLE(),
		WaypointGroupRef = IndexShortLE(),
		MemberRefs = IndexShortLEArray(8),
		Side = IndexShortLE(),
		TargetKind = IndexShortLE(),
		TargetRef = IndexShortLE(),
		ActionRef = IndexShortLE(),
		Word52 = IndexShortLE(),
		OutOfActionFlag = IndexShortLE(),
		OutOfActionOperation = IndexShortLE(),
	};

	// ==========================================================================================
	// Write path
	// ==========================================================================================

	public override byte[]? Write(Es1MissionFile data) {
		using var o = new MemoryStream();
		var w = new BinaryWriter(o);

		w.Write(data.Revision);
		if (data.HeaderWords != null) {
			Words(w, data.HeaderWords);
		}

		WriteRow(w, data.Conditions, (w, e) => Words(w, e.GUID, e.ConditionRef, e.Type, e.FlagIndexOrRangeLower,
			e.OperatorOrRangeUpperOrResult, e.ComparisonOperand, e.LatestDraw));
		if (data.HeaderWords == null) {
			WriteRow(w, data.HeaderPatches, (w, e) => {
				w.Write(e.ConditionRef);
				Words(w, e.HeaderWords);
			});
		}

		WriteRow(w, data.Points, WriteRecord);
		WriteRow(w, data.Headings, WriteRecord);
		WriteRow(w, data.WaypointGroups, WriteRecord);
		WriteRow(w, data.TriggerAreas, WriteRecord);
		WriteRow(w, data.Actions, WriteRecord);
		WriteRow(w, data.Mechs, WriteRecord);
		WriteRow(w, data.Flyers, WriteRecord);
		WriteRow(w, data.Bases, WriteRecord);
		WriteRow(w, data.Groups, WriteRecord);

		w.Flush();
		return o.ToArray();
	}

	/// <summary>Writes a record of one of the rows whose records have a GUID.</summary>
	/// <param name="w">The writer.</param>
	/// <param name="record">The record.</param>
	private static void WriteRecord(BinaryWriter w, MapObject record) {
		switch (record) {
			case MapPoint22 e:
				Words(w, e.GUID, e.ConditionRef, e.RandomTableKey, e.Unk06, e.SumFlag);
				w.Write(e.X);
				w.Write(e.Y);
				w.Write(e.Z);
				break;
			case Heading10 e:
				Words(w, e.GUID, e.ConditionRef, e.RandomTableKey, e.Unk06, e.Degrees);
				break;
			case WaypointGroup e:
				Words(w, e.GUID, e.ConditionRef, e.RandomTableKey, e.Unk06, (short)e.Waypoints.Length);
				Words(w, e.Waypoints);
				break;
			case TriggerArea12 e:
				Words(w, e.GUID, e.ConditionRef, e.Unk04, e.Shape, e.PointRef, e.SecondPointOrRadius);
				break;
			case Es1Action e:
				Words(w, e.GUID, e.ConditionRef, e.Word04, e.Type, e.Verb);
				Words(w, e.AreaRefs);
				Words(w, e.Flag, e.Operation);
				break;
			case Es1Mech e:
				Words(w, e.GUID, e.ConditionRef, e.RandomTableKey, e.Word06);
				Words(w, e.Words08);
				w.Write(e.Type);
				Words(w, e.Weapons);
				Words(w, e.PointRef, e.HeadingRef, e.OutOfActionFlag, e.OutOfActionOperation);
				Words(w, e.Ammunition);
				Words(w, e.Word62, e.EngagedActionRef, e.DefeatedActionRef, e.StartingCondition);
				break;
			case Es1Flyer e:
				Words(w, e.GUID, e.ConditionRef, e.RandomTableKey, e.Word06);
				Words(w, e.Words08);
				Words(w, e.PointRef, e.HeadingRef, e.Type, e.OutOfActionFlag, e.OutOfActionOperation, e.EngagedActionRef, e.DefeatedActionRef, e.Word3E);
				break;
			case Es1Base e:
				Words(w, e.GUID, e.ConditionRef, e.RandomTableKey, e.Word06, e.Type, e.PointRef, e.HeadingRef, e.OutOfActionFlag, e.OutOfActionOperation,
					e.EngagedActionRef, e.DefeatedActionRef, e.StartingCondition);
				break;
			case Es1Group e:
				Words(w, e.GUID, e.ConditionRef, e.Word04);
				Words(w, e.Words06);
				Words(w, e.MemberKind, e.Formation, e.Order, e.PointRef, e.HeadingRef, e.WaypointGroupRef);
				Words(w, e.MemberRefs);
				Words(w, e.Side, e.TargetKind, e.TargetRef, e.ActionRef, e.Word52, e.OutOfActionFlag, e.OutOfActionOperation);
				break;
			default:
				throw new ArgumentException($"A {record.GetType().Name} is not a record of ES1's rows with a GUID.", nameof(record));
		}
	}

	/// <summary>A record of a row with a GUID as the words the file holds.</summary>
	/// <param name="record">The record.</param>
	internal static short[] Words(MapObject record) {
		using var o = new MemoryStream();
		var w = new BinaryWriter(o);
		WriteRecord(w, record);
		w.Flush();
		byte[] bytes = o.ToArray();
		var words = new short[bytes.Length / 2];
		Buffer.BlockCopy(bytes, 0, words, 0, bytes.Length);
		return words;
	}

	/// <summary>A record of a row read from words, as <see cref="Words(MapObject)"/> gives them; a mech in the loader's layout.</summary>
	/// <param name="row">The row, by <see cref="MissionSchema"/>'s number.</param>
	/// <param name="words">The record's words.</param>
	internal MapObject Record(int row, short[] words) {
		var bytes = new byte[words.Length * 2];
		Buffer.BlockCopy(words, 0, bytes, 0, bytes.Length);
		SetBytes(bytes);
		return row switch {
			MissionSchema.PointRow => ParsePoint(),
			MissionSchema.HeadingRow => ParseHeading(),
			MissionSchema.RouteRow => ParseWaypointGroup(),
			MissionSchema.AreaRow => ParseTriggerArea(),
			MissionSchema.ActionRow => ParseAction(),
			MissionSchema.MechRow => ParseMech(10),
			MissionSchema.FlyerRow => ParseFlyer(),
			MissionSchema.StructureRow => ParseBase(),
			MissionSchema.GroupRow => ParseGroup(),
			_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Not a row of ES1's file whose records have a GUID."),
		};
	}

	private static void WriteRow<T>(BinaryWriter w, T[] records, Action<BinaryWriter, T> writeOne) {
		w.Write((short)records.Length);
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
