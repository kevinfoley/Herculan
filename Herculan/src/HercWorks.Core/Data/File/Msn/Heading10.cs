namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// Row #7 (10 bytes/record), ES1's fourth row — a heading, <c>script.dat</c> block 2. See
/// docs/retail/formats/msn-mission-file.md, "Row #7 field decode".
/// </summary>
public class Heading10 : MapObject, IConditioned, IRandomPicker {
	/// <summary>0x02 — condition ref.</summary>
	public short ConditionRef { get; set; }
	public const int ConditionRefWord = 0x02 / 2;

	/// <summary>0x04 — random table key; a picked option's template supplies the heading. No retail file of either game sets it.</summary>
	public short RandomTableKey { get; set; }
	public const int RandomTableKeyWord = 0x04 / 2;

	/// <summary>0x06 — -1 in every file of both games; neither load reads it.</summary>
	public short Unk06 { get; set; }

	/// <summary>0x08 — the heading in degrees. ES2 multiplies it by 182 to reach BAM; ES1 keeps its two low bits, as quarter turns (docs/es1/formats/script-dat.md#reading).</summary>
	public short Degrees { get; set; }
	public const int DegreesWord = 0x08 / 2;
}
