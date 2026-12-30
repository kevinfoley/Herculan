namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// Row 9 (64 bytes) — a flyer (docs/es1/formats/msn-mission-file.md#flyers). Unset values and
/// exported fields are as <see cref="Es1Mech"/>'s summary describes.
/// </summary>
public class Es1Flyer : MapObject, IConditioned, IRandomPicker {
	/// <summary>0x02 — condition ref.</summary>
	public short ConditionRef { get; set; }

	/// <summary>0x04 — random table key; a template supplies 0x08–0x3F.</summary>
	public short RandomTableKey { get; set; }

	/// <summary>0x06 — not read by the load, not exported.</summary>
	public short Word06 { get; set; }

	/// <summary>0x08–0x2F — 20 words the simulator does not use (docs/es1/formats/msn-mission-file.md#the-words-the-simulator-passes-over); exported, unset 0.</summary>
	public short[] Words08 { get; set; } = new short[20];
	public const int Words08Word = 0x08 / 2;

	/// <summary>0x30 — point ref (row 3).</summary>
	public short PointRef { get; set; }
	public const int PointRefWord = 0x30 / 2;

	/// <summary>0x32 — heading ref (row 4).</summary>
	public short HeadingRef { get; set; }
	public const int HeadingRefWord = 0x32 / 2;

	/// <summary>0x34 — the type, which the simulator's first pass keeps.</summary>
	public short Type { get; set; }
	public const int TypeWord = 0x34 / 2;

	/// <summary>0x36 — the out-of-action flag number (docs/es1/formats/msn-mission-file.md#flyers); exported, unset <c>-1</c>.</summary>
	public short OutOfActionFlag { get; set; }
	public const int OutOfActionFlagWord = 0x36 / 2;

	/// <summary>0x38 — the out-of-action operation, with <see cref="OutOfActionFlag"/>; exported, unset <c>-1</c>.</summary>
	public short OutOfActionOperation { get; set; }
	public const int OutOfActionOperationWord = 0x38 / 2;

	/// <summary>0x3A — action ref (row 7).</summary>
	public short EngagedActionRef { get; set; }
	public const int EngagedActionRefWord = 0x3A / 2;

	/// <summary>0x3C — action ref (row 7).</summary>
	public short DefeatedActionRef { get; set; }
	public const int DefeatedActionRefWord = 0x3C / 2;

	/// <summary>0x3E — a word, exported; unset 100.</summary>
	public short Word3E { get; set; }
	public const int Word3EWord = 0x3E / 2;
}
