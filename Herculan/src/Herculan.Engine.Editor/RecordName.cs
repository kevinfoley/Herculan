namespace Herculan.Engine.Editor;

/// <summary>
/// A record's name as the editor shows it: what it is and does, and its number in its row, which a view draws dimmed
/// after the text so a link still reads.
/// </summary>
/// <param name="Text">What the record is and does.</param>
/// <param name="Number">Its number in its row; null for a record with no number, such as the player's squad.</param>
public readonly record struct RecordName(string Text, string? Number = null) {
	/// <summary>The text and the number, as one string.</summary>
	public string Full => Number is null ? Text : $"{Text} {Number}";

	/// <summary>
	/// The number the editor shows for a record: its place in the layout's row counted from 1, which nothing is matched
	/// against a file through.
	/// </summary>
	/// <param name="position">The record's place in its row, from 0.</param>
	public static int NumberAt(int position) => position + 1;

	public override string ToString() => Full;
}
