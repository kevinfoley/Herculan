namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// FILE - ES1's <c>data\script.dat</c>: the mission as the shell's load leaves it for the simulator, ten header words and
/// nine blocks, each an <c>int16</c> count and that many records of the fields the simulator reads, refs resolved
/// (docs/es1/formats/script-dat.md#writing). Written by <see cref="Io.Transform.Common.Es1MissionLoad"/>, read and written
/// byte for byte by <see cref="Io.Transform.Common.Es1ScriptDatTransformer"/>.
///
/// <para>A block record's fields are the <c>.MSN</c> record's (<see cref="Es1MissionFile"/>), in their order, without the
/// leading words the load keeps to itself.</para>
/// </summary>
public class Es1ScriptDat {
	/// <summary>The HERC slots the simulator's load has, the squad's among them (docs/es1/formats/script-dat.md#reading).</summary>
	public const int MechSlots = 100;

	/// <summary>The flyer slots the load has.</summary>
	public const int FlyerSlots = 50;

	/// <summary>The structure slots the load has.</summary>
	public const int BaseSlots = 50;

	/// <summary>How many header words lead the file.</summary>
	public const int HeaderLength = 10;

	/// <summary>
	/// The ten header words, the load's <c>000ab21a</c>–<c>000ab22c</c>, with the load's mode at index 2
	/// (docs/es1/formats/script-dat.md#writing).
	/// </summary>
	public short[] Header { get; set; } = new short[HeaderLength];

	/// <summary>Block 1, the points.</summary>
	public Es1ScriptPoint[] Points { get; set; } = [];

	/// <summary>Block 2, the headings: each <see cref="Heading10.Degrees"/>.</summary>
	public short[] Headings { get; set; } = [];

	/// <summary>Block 3, the waypoint groups: each one's <see cref="WaypointGroup.Waypoints"/>, block-1 refs.</summary>
	public short[][] WaypointGroups { get; set; } = [];

	/// <summary>Block 4, the trigger areas.</summary>
	public Es1ScriptTriggerArea[] TriggerAreas { get; set; } = [];

	/// <summary>Block 5, the actions.</summary>
	public Es1ScriptAction[] Actions { get; set; } = [];

	/// <summary>Block 6, the mechs.</summary>
	public Es1ScriptMech[] Mechs { get; set; } = [];

	/// <summary>Block 7, the flyers.</summary>
	public Es1ScriptFlyer[] Flyers { get; set; } = [];

	/// <summary>Block 8, the bases.</summary>
	public Es1ScriptBase[] Bases { get; set; } = [];

	/// <summary>Block 9, the groups.</summary>
	public Es1ScriptGroup[] Groups { get; set; } = [];

	/// <summary>
	/// The bytes after block 9. The shell's writer opens the file without truncating it, so a mission shorter than the
	/// one written before leaves that one's tail here (docs/es1/formats/script-dat.md#writing); the simulator reads none
	/// of it. Kept so a file read gives back its bytes.
	/// </summary>
	public byte[] Tail { get; set; } = [];
}

/// <summary>A block-1 point, 12 bytes.</summary>
public class Es1ScriptPoint {
	/// <inheritdoc cref="MapPoint22.X"/>
	public int X { get; set; }

	/// <inheritdoc cref="MapPoint22.Y"/>
	public int Y { get; set; }

	/// <inheritdoc cref="MapPoint22.Z"/>
	public int Z { get; set; }
}

/// <summary>A block-4 trigger area, 6 bytes.</summary>
public class Es1ScriptTriggerArea {
	/// <inheritdoc cref="TriggerArea12.Shape"/>
	public short Shape { get; set; }

	/// <inheritdoc cref="TriggerArea12.PointRef"/>
	public short PointRef { get; set; }

	/// <inheritdoc cref="TriggerArea12.SecondPointOrRadius"/>
	public short Word0A { get; set; }
}

/// <summary>A block-5 action, 24 bytes.</summary>
public class Es1ScriptAction {
	/// <inheritdoc cref="Es1Action.Type"/>
	public short Type { get; set; }

	/// <inheritdoc cref="Es1Action.Verb"/>
	public short Verb { get; set; }

	/// <inheritdoc cref="Es1Action.AreaRefs"/>
	public short[] AreaRefs { get; set; } = new short[8];

	/// <inheritdoc cref="Es1Action.Flag"/>
	public short Flag { get; set; }

	/// <inheritdoc cref="Es1Action.Operation"/>
	public short Operation { get; set; }
}

/// <summary>A block-6 mech, 98 bytes: the <c>.MSN</c> record's <c>0x08</c>–<c>0x69</c>.</summary>
public class Es1ScriptMech {
	/// <inheritdoc cref="Es1Mech.Words08"/>
	public short[] Words08 { get; set; } = new short[20];

	/// <inheritdoc cref="Es1Mech.Type"/>
	public short Type { get; set; }

	/// <inheritdoc cref="Es1Mech.Weapons"/>
	public short[] Weapons { get; set; } = new short[10];

	/// <inheritdoc cref="Es1Mech.PointRef"/>
	public short PointRef { get; set; }

	/// <inheritdoc cref="Es1Mech.HeadingRef"/>
	public short HeadingRef { get; set; }

	/// <inheritdoc cref="Es1Mech.OutOfActionFlag"/>
	public short OutOfActionFlag { get; set; }

	/// <inheritdoc cref="Es1Mech.OutOfActionOperation"/>
	public short OutOfActionOperation { get; set; }

	/// <inheritdoc cref="Es1Mech.Ammunition"/>
	public short[] Ammunition { get; set; } = new short[10];

	/// <inheritdoc cref="Es1Mech.Word62"/>
	public short Word62 { get; set; }

	/// <inheritdoc cref="Es1Mech.EngagedActionRef"/>
	public short EngagedActionRef { get; set; }

	/// <inheritdoc cref="Es1Mech.DefeatedActionRef"/>
	public short DefeatedActionRef { get; set; }

	/// <inheritdoc cref="Es1Mech.StartingCondition"/>
	public short StartingCondition { get; set; }
}

/// <summary>A block-7 flyer, 56 bytes: the <c>.MSN</c> record's <c>0x08</c>–<c>0x3f</c>.</summary>
public class Es1ScriptFlyer {
	/// <inheritdoc cref="Es1Flyer.Words08"/>
	public short[] Words08 { get; set; } = new short[20];

	/// <inheritdoc cref="Es1Flyer.PointRef"/>
	public short PointRef { get; set; }

	/// <inheritdoc cref="Es1Flyer.HeadingRef"/>
	public short HeadingRef { get; set; }

	/// <inheritdoc cref="Es1Flyer.Type"/>
	public short Type { get; set; }

	/// <inheritdoc cref="Es1Flyer.OutOfActionFlag"/>
	public short OutOfActionFlag { get; set; }

	/// <inheritdoc cref="Es1Flyer.OutOfActionOperation"/>
	public short OutOfActionOperation { get; set; }

	/// <inheritdoc cref="Es1Flyer.EngagedActionRef"/>
	public short EngagedActionRef { get; set; }

	/// <inheritdoc cref="Es1Flyer.DefeatedActionRef"/>
	public short DefeatedActionRef { get; set; }

	/// <inheritdoc cref="Es1Flyer.Word3E"/>
	public short Word3E { get; set; }
}

/// <summary>A block-8 base, 16 bytes: the <c>.MSN</c> record's <c>0x08</c>–<c>0x17</c>.</summary>
public class Es1ScriptBase {
	/// <inheritdoc cref="Es1Base.Type"/>
	public short Type { get; set; }

	/// <inheritdoc cref="Es1Base.PointRef"/>
	public short PointRef { get; set; }

	/// <inheritdoc cref="Es1Base.HeadingRef"/>
	public short HeadingRef { get; set; }

	/// <inheritdoc cref="Es1Base.OutOfActionFlag"/>
	public short OutOfActionFlag { get; set; }

	/// <inheritdoc cref="Es1Base.OutOfActionOperation"/>
	public short OutOfActionOperation { get; set; }

	/// <inheritdoc cref="Es1Base.EngagedActionRef"/>
	public short EngagedActionRef { get; set; }

	/// <inheritdoc cref="Es1Base.DefeatedActionRef"/>
	public short DefeatedActionRef { get; set; }

	/// <inheritdoc cref="Es1Base.StartingCondition"/>
	public short StartingCondition { get; set; }
}

/// <summary>A block-9 group, 82 bytes: the <c>.MSN</c> record's <c>0x06</c>–<c>0x57</c>.</summary>
public class Es1ScriptGroup {
	/// <inheritdoc cref="Es1Group.Words06"/>
	public short[] Words06 { get; set; } = new short[20];

	/// <inheritdoc cref="Es1Group.MemberKind"/>
	public short MemberKind { get; set; }

	/// <inheritdoc cref="Es1Group.Formation"/>
	public short Formation { get; set; }

	/// <inheritdoc cref="Es1Group.Order"/>
	public short Order { get; set; }

	/// <inheritdoc cref="Es1Group.PointRef"/>
	public short PointRef { get; set; }

	/// <inheritdoc cref="Es1Group.HeadingRef"/>
	public short HeadingRef { get; set; }

	/// <inheritdoc cref="Es1Group.WaypointGroupRef"/>
	public short WaypointGroupRef { get; set; }

	/// <inheritdoc cref="Es1Group.MemberRefs"/>
	public short[] MemberRefs { get; set; } = new short[8];

	/// <inheritdoc cref="Es1Group.Side"/>
	public short Side { get; set; }

	/// <inheritdoc cref="Es1Group.TargetKind"/>
	public short TargetKind { get; set; }

	/// <inheritdoc cref="Es1Group.TargetRef"/>
	public short TargetRef { get; set; }

	/// <inheritdoc cref="Es1Group.ActionRef"/>
	public short ActionRef { get; set; }

	/// <inheritdoc cref="Es1Group.Word52"/>
	public short Word52 { get; set; }

	/// <inheritdoc cref="Es1Group.OutOfActionFlag"/>
	public short OutOfActionFlag { get; set; }

	/// <inheritdoc cref="Es1Group.OutOfActionOperation"/>
	public short OutOfActionOperation { get; set; }
}
