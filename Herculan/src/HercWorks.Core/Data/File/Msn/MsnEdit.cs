namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// One edit of a <see cref="MissionDocument"/>: each part of it the edit changed, as the part stood before and after.
/// <see cref="MissionDocument.Undo"/> and <see cref="MissionDocument.Redo"/> put a part back as one side left it. A history
/// of these is undone last first, so the parts an undo restores are the ones its edit left.
/// </summary>
public sealed class MsnEdit {
	private readonly Dictionary<DocumentPart, (object? Before, object? After)> _parts;

	internal MsnEdit(Dictionary<DocumentPart, (object? Before, object? After)> parts) {
		_parts = parts;
	}

	/// <summary>The rows the edit changed, in order.</summary>
	public IEnumerable<int> Rows => _parts.Keys.OfType<RowPart>().Select(part => part.Row).Order();

	/// <summary>Whether the edit changed the mission's text.</summary>
	public bool ChangesText => _parts.Keys.Any(part => part.IsText);

	/// <summary>
	/// Edits made one after another, as one: each part as the first edit to change it found it, and as the last left it.
	/// </summary>
	/// <param name="edits">The edits, in the order they were made.</param>
	public static MsnEdit Combine(IEnumerable<MsnEdit> edits) {
		var parts = new Dictionary<DocumentPart, (object? Before, object? After)>();
		foreach (var edit in edits) {
			foreach (var (part, sides) in edit._parts) {
				parts[part] = parts.TryGetValue(part, out var first) ? (first.Before, sides.After) : sides;
			}
		}

		return new MsnEdit(parts);
	}

	/// <summary>Puts each changed part of a document back as the edit found it, or as it left it.</summary>
	/// <param name="document">The document to write to.</param>
	/// <param name="after">True for the parts as the edit left them, false for as it found them.</param>
	internal void WriteTo(MissionDocument document, bool after) {
		foreach (var (part, sides) in _parts) {
			part.Restore(document, after ? sides.After : sides.Before);
		}
	}
}

/// <summary>
/// A part of a <see cref="MissionDocument"/> that an edit changes and an undo puts back whole: a row of its file
/// (<see cref="RowPart"/>), or what a game's document holds besides. Two parts that are equal are the same part.
/// </summary>
internal abstract record DocumentPart {
	/// <summary>Whether the part is the mission's text.</summary>
	public virtual bool IsText => false;

	/// <summary>The part as it stands, sharing nothing an edit changes in place.</summary>
	/// <param name="document">The document.</param>
	public abstract object? Copy(MissionDocument document);

	/// <summary>Puts the part back as <see cref="Copy"/> answered it, leaving that copy to be put back again.</summary>
	/// <param name="document">The document.</param>
	/// <param name="state">What <see cref="Copy"/> answered.</param>
	public abstract void Restore(MissionDocument document, object? state);
}

/// <summary>A row of a document's file.</summary>
/// <param name="Row">The row.</param>
internal sealed record RowPart(int Row) : DocumentPart {
	/// <inheritdoc/>
	public override object Copy(MissionDocument document) => MsnRows.Copy(document.Row(Row));

	/// <inheritdoc/>
	public override void Restore(MissionDocument document, object? state) =>
		document.Schema.Row(Row).Set(document.Mission, MsnRows.Copy((Array)state!));
}
