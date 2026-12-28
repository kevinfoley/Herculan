namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// A field of a GUID-keyed <c>.MSN</c> record that an edit writes through <see cref="MissionDocument.SetField"/>: its
/// row, its word (the model classes' <c>…Word</c> constants), and its unset value. Each game lists its own
/// (<see cref="Es2Field"/>, <see cref="Es1.Es1Field"/>).
/// </summary>
public sealed class MsnField {
	private readonly Func<MapObject, short> _get;
	private readonly Action<MapObject, short> _set;

	/// <param name="schema">The game's schema, whose overlay gives the word its unset value.</param>
	/// <param name="row">The row.</param>
	/// <param name="word">The field's word.</param>
	/// <param name="get">Reads the field of a record of the row.</param>
	/// <param name="set">Writes the field of a record of the row.</param>
	internal MsnField(MissionSchema schema, int row, int word, Func<MapObject, short> get, Action<MapObject, short> set) {
		Row = row;
		Word = word;
		Unset = schema.Unset(row, word);
		_get = get;
		_set = set;
	}

	public int Row { get; }

	public int Word { get; }

	/// <summary>The value the load's overlay of a repeated GUID skips for this word (<see cref="MissionSchema.Unset"/>).</summary>
	public short Unset { get; }

	public short Get(MapObject record) => _get(record);

	public void Set(MapObject record, short value) => _set(record, value);
}
