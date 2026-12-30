namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// Row 11 (88 bytes) — a group (docs/es1/formats/msn-mission-file.md#groups). Unset values and
/// exported fields are as <see cref="Es1Mech"/>'s summary describes.
/// </summary>
public class Es1Group : MapObject, IConditioned {
	/// <summary>0x02 — condition ref.</summary>
	public short ConditionRef { get; set; }

	/// <summary>0x04 — not read by the load, not exported.</summary>
	public short Word04 { get; set; }

	/// <summary>0x06–0x2D — 20 words the simulator does not use (docs/es1/formats/msn-mission-file.md#the-words-the-simulator-passes-over); exported, unset 0.</summary>
	public short[] Words06 { get; set; } = new short[20];
	public const int Words06Word = 0x06 / 2;

	/// <summary>0x2E — the row <see cref="MemberRefs"/> name: 0 mechs, 1 flyers, 2 bases.</summary>
	public short MemberKind { get; set; }
	public const int MemberKindWord = 0x2E / 2;

	/// <summary>0x30 — the formation, an index into <c>formations.dat</c>'s formations (docs/es1/formats/formations-dat.md); exported, unset <c>-1</c>.</summary>
	public short Formation { get; set; }
	public const int FormationWord = 0x30 / 2;

	/// <summary>0x32 — the order, the AI state the members take (docs/es1/simulation/mech-ai.md#choosing-a-state--mech_aiselectbehaviour-0001892c); exported, unset <c>-1</c>.</summary>
	public short Order { get; set; }
	public const int OrderWord = 0x32 / 2;

	/// <summary>0x34 — point ref (row 3).</summary>
	public short PointRef { get; set; }
	public const int PointRefWord = 0x34 / 2;

	/// <summary>0x36 — heading ref (row 4).</summary>
	public short HeadingRef { get; set; }
	public const int HeadingRefWord = 0x36 / 2;

	/// <summary>0x38 — waypoint group ref (row 5).</summary>
	public short WaypointGroupRef { get; set; }
	public const int RouteRefWord = 0x38 / 2;

	/// <summary>0x3A–0x49 — eight member refs into the row <see cref="MemberKind"/> names.</summary>
	public short[] MemberRefs { get; set; } = new short[8];
	public const int MemberRefsWord = 0x3A / 2;

	/// <summary>0x4A — the side, its low byte; exported, unset <c>-1</c>. For a base member the simulator's first pass keeps it beside the base's type.</summary>
	public short Side { get; set; }
	public const int SideWord = 0x4A / 2;

	/// <summary>0x4C — the row <see cref="TargetRef"/> names: 0 groups, 1 mechs, 2 flyers, 3 bases.</summary>
	public short TargetKind { get; set; }
	public const int TargetKindWord = 0x4C / 2;

	/// <summary>0x4E — the group's target, a ref into the row <see cref="TargetKind"/> names.</summary>
	public short TargetRef { get; set; }
	public const int TargetRefWord = 0x4E / 2;

	/// <summary>0x50 — action ref (row 7).</summary>
	public short ActionRef { get; set; }
	public const int ActionRefWord = 0x50 / 2;

	/// <summary>0x52 — a word the simulator does not use (docs/es1/formats/msn-mission-file.md#the-words-the-simulator-passes-over); exported, unset <c>-1</c>.</summary>
	public short Word52 { get; set; }
	public const int Word52Word = 0x52 / 2;

	/// <summary>0x54 — the out-of-action flag number (docs/es1/formats/msn-mission-file.md#flyers); exported, unset <c>-1</c>.</summary>
	public short OutOfActionFlag { get; set; }
	public const int OutOfActionFlagWord = 0x54 / 2;

	/// <summary>0x56 — the out-of-action operation, with <see cref="OutOfActionFlag"/>; exported, unset <c>-1</c>.</summary>
	public short OutOfActionOperation { get; set; }
	public const int OutOfActionOperationWord = 0x56 / 2;
}
