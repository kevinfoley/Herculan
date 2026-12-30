namespace Herculan.Engine.Editor;

/// <summary>
/// One of an open mission's edit tools. A panel, a menu or a key queues a request on it, and the tool makes the edit once the
/// frame's ImGui is rendered, since an edit changes what the panels list. The mission lists its tools in the order their
/// requests run.
/// </summary>
public interface IEditorTool {
	/// <summary>Makes the edit asked for since the last call, if any, as one step of the undo history.</summary>
	void RunRequest();

	/// <summary>
	/// Forgets why the last edit was refused, once the refusal is no longer about what is shown: something else is selected, or a
	/// step was undone or redone.
	/// </summary>
	void ForgetFailure() {
	}

	/// <summary>Queues the delete of a selection whose kind this tool deletes.</summary>
	/// <param name="selection">The selection.</param>
	/// <returns>Whether the selection is this tool's to delete; the first tool that answers true ends the search.</returns>
	bool DeleteSelection(EditorSelection selection) => false;
}
