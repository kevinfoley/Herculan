namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// Row 8 (106 bytes; 88 in a file in the other layout) — a mech (docs/es1/formats/msn-mission-file.md#mechs). Each unset value given
/// is the one a record with a repeated GUID leaves alone when it overlays an earlier one. Fields
/// the doc calls exported are copied to <c>data\script.dat</c> without the load reading them.
/// </summary>
public class Es1Mech : MapObject, IConditioned, IRandomPicker {
	/// <summary>0x02 — condition ref.</summary>
	public short ConditionRef { get; set; }

	/// <summary>0x04 — random table key; a template supplies 0x08–0x69.</summary>
	public short RandomTableKey { get; set; }

	/// <summary>0x06 — not read by the load, not exported.</summary>
	public short Word06 { get; set; }

	/// <summary>0x08–0x2F — the radar setting, the cruise speed and 18 words that are 0 in every retail record; exported, unset 0.</summary>
	public short[] Words08 { get; set; } = new short[20];
	public const int Words08Word = 0x08 / 2;

	/// <summary>0x30 — the type, which the simulator's first pass keeps for the slot.</summary>
	public short Type { get; set; }
	public const int TypeWord = 0x30 / 2;

	/// <summary>0x32–0x45 — the weapon fit, ten words, exported; unset <c>-1</c>. The mode-0 squad builder copies the first <i>n</i>, <i>n</i> a slot count it looks up for <see cref="Type"/>.</summary>
	public short[] Weapons { get; set; } = new short[10];
	public const int WeaponsWord = 0x32 / 2;

	/// <summary>0x46 — point ref (row 3).</summary>
	public short PointRef { get; set; }
	public const int PointRefWord = 0x46 / 2;

	/// <summary>0x48 — heading ref (row 4).</summary>
	public short HeadingRef { get; set; }
	public const int HeadingRefWord = 0x48 / 2;

	/// <summary>0x4A — the out-of-action flag number (docs/es1/formats/msn-mission-file.md#flyers); exported, unset <c>-1</c>.</summary>
	public short OutOfActionFlag { get; set; }
	public const int OutOfActionFlagWord = 0x4A / 2;

	/// <summary>0x4C — the out-of-action operation, with <see cref="OutOfActionFlag"/>; exported, unset <c>-1</c>.</summary>
	public short OutOfActionOperation { get; set; }
	public const int OutOfActionOperationWord = 0x4C / 2;

	/// <summary>
	/// 0x4E–0x61 — the weapons' ammunition types, ten words, exported; unset 5. The mode-0 squad builder copies as many of them as of
	/// <see cref="Weapons"/>'s. In a file in the other layout, one word, and the four fields after it
	/// stand 18 bytes earlier (docs/es1/formats/msn-mission-file.md#a-file-in-another-layout).
	/// </summary>
	public short[] Ammunition { get; set; } = new short[10];
	public const int AmmunitionWord = 0x4E / 2;

	/// <summary>0x62 — a word, exported; unset 2.</summary>
	public short Word62 { get; set; }
	public const int Word62Word = 0x62 / 2;

	/// <summary>0x64 — action ref (row 7).</summary>
	public short EngagedActionRef { get; set; }
	public const int EngagedActionRefWord = 0x64 / 2;

	/// <summary>0x66 — action ref (row 7).</summary>
	public short DefeatedActionRef { get; set; }
	public const int DefeatedActionRefWord = 0x66 / 2;

	/// <summary>0x68 — the starting condition in per cent, exported; unset 100.</summary>
	public short StartingCondition { get; set; }
	public const int StartingConditionWord = 0x68 / 2;
}
