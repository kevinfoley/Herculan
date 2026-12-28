using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// What the Properties panel shows for one kind of selection (<see cref="PropertiesPanel"/>). Each game's editor supplies its
/// own list of them.
/// </summary>
internal abstract class SelectionView {
	/// <summary>Draws the view of a selection when it is of this view's kind, and answers whether it is.</summary>
	/// <param name="selection">The selection.</param>
	public abstract bool TryDraw(EditorSelection selection);
}

/// <summary>The view of the selections of type <typeparamref name="T"/>.</summary>
/// <typeparam name="T">The kind of selection.</typeparam>
/// <param name="kind">What the kind is called, which heads a selection whose record the mission no longer has.</param>
/// <param name="found">Whether the mission has a selection's record.</param>
/// <param name="draw">Draws the view of a selection whose record the mission has.</param>
internal sealed class SelectionView<T>(string kind, Func<T, bool> found, Action<T> draw) : SelectionView where T : EditorSelection {
	/// <inheritdoc/>
	public override bool TryDraw(EditorSelection selection) {
		if (selection is not T selected) {
			return false;
		}

		if (found(selected)) {
			draw(selected);
		} else {
			// Until the next sync clears the selection.
			ImGui.Text(kind);
			EditorText.Note("Not found.");
		}

		return true;
	}
}
