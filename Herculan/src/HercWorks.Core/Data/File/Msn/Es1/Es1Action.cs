namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// Row 7 (30 bytes) — an action (docs/es1/formats/msn-mission-file.md#actions). Fields the doc calls
/// exported are copied to <c>data\script.dat</c> without the load reading them.
/// </summary>
public class Es1Action : MapObject, IConditioned {
	/// <summary>0x02 — condition ref.</summary>
	public short ConditionRef { get; set; }

	/// <summary>0x04 — not read by the load, not exported.</summary>
	public short Word04 { get; set; }

	/// <summary>0x06 — the type, exported: whose position the areas test.</summary>
	public short Type { get; set; }
	public const int TypeWord = 0x06 / 2;

	/// <summary>0x08 — the verb, exported: how a group waiting on the action arrives in the Expansion Pack.</summary>
	public short Verb { get; set; }
	public const int VerbWord = 0x08 / 2;

	/// <summary>0x0A–0x19 — eight trigger-area refs (row 6).</summary>
	public short[] AreaRefs { get; set; } = new short[8];
	public const int AreaRefsWord = 0x0A / 2;

	/// <summary>0x1A — the flag the action writes when it activates (docs/es1/formats/msn-mission-file.md#actions); exported, unset <c>-1</c>.</summary>
	public short Word1A { get; set; }
	public const int FlagWord = 0x1A / 2;

	/// <summary>0x1C — the operation, with <see cref="Word1A"/>; exported, unset <c>-1</c>.</summary>
	public short Word1C { get; set; }
	public const int OperationWord = 0x1C / 2;
}
