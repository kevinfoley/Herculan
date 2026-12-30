namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// Row 10 (24 bytes) — a base (docs/es1/formats/msn-mission-file.md#bases). Unset values and
/// exported fields are as <see cref="Es1Mech"/>'s summary describes.
/// </summary>
public class Es1Base : MapObject, IConditioned, IRandomPicker {
	/// <summary>0x02 — condition ref.</summary>
	public short ConditionRef { get; set; }

	/// <summary>0x04 — random table key; a template supplies 0x08–0x17.</summary>
	public short RandomTableKey { get; set; }

	/// <summary>0x06 — not read by the load, not exported.</summary>
	public short Word06 { get; set; }

	/// <summary>0x08 — the type, which the simulator's first pass keeps.</summary>
	public short Type { get; set; }
	public const int TypeWord = 0x08 / 2;

	/// <summary>0x0A — point ref (row 3).</summary>
	public short PointRef { get; set; }
	public const int PointRefWord = 0x0A / 2;

	/// <summary>0x0C — heading ref (row 4).</summary>
	public short HeadingRef { get; set; }
	public const int HeadingRefWord = 0x0C / 2;

	/// <summary>0x0E — the out-of-action flag number (docs/es1/formats/msn-mission-file.md#flyers); exported, unset <c>-1</c>.</summary>
	public short OutOfActionFlag { get; set; }
	public const int OutOfActionFlagWord = 0x0E / 2;

	/// <summary>0x10 — the out-of-action operation, with <see cref="OutOfActionFlag"/>; exported, unset <c>-1</c>.</summary>
	public short OutOfActionOperation { get; set; }
	public const int OutOfActionOperationWord = 0x10 / 2;

	/// <summary>0x12 — action ref (row 7).</summary>
	public short EngagedActionRef { get; set; }
	public const int EngagedActionRefWord = 0x12 / 2;

	/// <summary>0x14 — action ref (row 7).</summary>
	public short DefeatedActionRef { get; set; }
	public const int DefeatedActionRefWord = 0x14 / 2;

	/// <summary>0x16 — the starting condition in per cent, exported; unset 100.</summary>
	public short StartingCondition { get; set; }
	public const int StartingConditionWord = 0x16 / 2;
}
