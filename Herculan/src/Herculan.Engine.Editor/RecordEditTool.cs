using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// An edit tool that writes the mission's records. It holds the edit a panel, a menu or a key asks for (<see cref="Ask"/>) until the
/// frame's ImGui is rendered, makes it as one step of the undo history (<see cref="Commit"/>), and says why the last one was refused
/// (<see cref="Failure"/>).
///
/// <para>An edit is asked for from the view of what is selected, or by a key pressed over it, so a refusal is about the selection:
/// it is forgotten once something else is selected, or a step is undone or redone (<see cref="OpenMission"/>).</para>
/// </summary>
/// <param name="history">The undo history an edit is a step of.</param>
/// <param name="sync">What syncs the scene with an edit.</param>
public abstract class RecordEditTool(EditHistory history, SceneSync sync) : IEditorTool {
	private Func<string?>? _asked;

	/// <summary>Why the last edit asked for could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <inheritdoc/>
	public void RunRequest() {
		if (_asked is { } edit) {
			_asked = null;
			Failure = edit();
		}
	}

	/// <inheritdoc/>
	public void ForgetFailure() => Failure = null;

	/// <inheritdoc/>
	public virtual bool DeleteSelection(EditorSelection selection) => false;

	/// <summary>Whether an exception is an edit's refusal, whose message says why, rather than a fault.</summary>
	/// <param name="ex">The exception.</param>
	public static bool IsRefusal(Exception ex) => ex is InvalidOperationException or ArgumentOutOfRangeException;

	/// <summary>Asks for an edit once the frame is drawn, in place of any asked for before it.</summary>
	/// <param name="edit">Makes the edit, and answers why it could not be made, or null.</param>
	protected void Ask(Func<string?> edit) => _asked = edit;

	/// <summary>
	/// Makes a change, syncs the scene with it and records it as one step of the undo history; a change that wrote nothing is no
	/// step. Answers why it was refused, or null.
	/// </summary>
	/// <param name="edit">Writes the records.</param>
	/// <param name="then">Runs once the change is made, to select what it was about.</param>
	protected string? Commit(Func<MsnEdit> edit, Action? then = null) {
		MsnEdit change;
		try {
			change = sync.Run(edit);
		} catch (Exception ex) when (IsRefusal(ex)) {
			return ex.Message;
		}

		if (!change.IsEmpty) {
			history.Record(new RecordsEdit(sync, change));
		}

		then?.Invoke();
		return null;
	}
}
