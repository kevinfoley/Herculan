namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// Row #2 (82 bytes/record) of a <c>.MSN</c> file: the mission's own settings, which are the values the simulator reads from the
/// ten-word header at the top of <c>script.dat</c> (the zone, the theater, the time of day, the training mission) and the
/// campaign flags to reset to zero as the mission loads.
///
/// <para>Each record carries a condition, so a mission can hold several and have the campaign's progress decide which apply. Of
/// its 41 words, the first is that condition, the next ten are header values (a word left at its unset value,
/// <see cref="Unset"/>, changes nothing) and the last thirty are flag indices (<c>-1</c> for none). No other row refers to these
/// records. The rules are docs/retail/formats/msn-mission-file.md#the-header-patch--row-2.</para>
///
/// <para>Kept here as raw words so a file round-trips unchanged; the load that applies them is
/// <see cref="Io.Transform.Common.MissionGenerator"/>.</para>
/// </summary>
public class MissionSettingsPatch {
	/// <summary>Raw 41-short (82-byte) record, preserved verbatim for round-trip fidelity.</summary>
	public short[] Data { get; set; } = new short[41];

	/// <summary>The words <see cref="Data"/> holds: a condition, ten header words, thirty flag indices.</summary>
	public const int Words = 41;

	/// <summary>
	/// Where the ten header words start in <see cref="Data"/>, after the condition: <c>script.dat</c> header offset
	/// <c>o</c> is <c>Data[HeaderWordsStart + o / 2]</c>. What each word means is
	/// <see cref="Script.ScriptDat"/>'s and docs/retail/formats/script-dat.md#header-format's.
	/// </summary>
	public const int HeaderWordsStart = 1;

	/// <summary>Where the thirty flag indices to clear start in <see cref="Data"/>.</summary>
	public const int ClearListStart = 11;

	/// <summary>
	/// A header word's unset value, which a record leaves to change nothing and which the header
	/// holds when no record sets the word: 1 for the theater, word 0, and 0 for the rest.
	/// </summary>
	/// <param name="word">The header word's index.</param>
	public static short Unset(int word) => (short)(word == 0 ? 1 : 0);
}
