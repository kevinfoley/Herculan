namespace Herculan.Es2.Editor;

/// <summary>Runs <see cref="ObjectDeleter"/>'s queued delete as one of the mission's tools, reporting one it refuses.</summary>
/// <param name="deleter">The deleter.</param>
/// <param name="index">The mission's index, which finds the object a selection names.</param>
/// <param name="names">What the report calls the object.</param>
internal sealed class ObjectDeleteTool(ObjectDeleter deleter, Es2MissionIndex index, MissionNames names) : IEditorTool {
	/// <inheritdoc/>
	public void RunRequest() {
		if (deleter.TakeRequest() is { } deleting && deleter.Delete(deleting) is { } reason) {
			Console.Error.WriteLine($"Cannot delete {(index.KeyOf(deleting) is { } key ? names.Object(key).Full : "the object")}: {reason}");
		}
	}

	/// <inheritdoc/>
	public bool DeleteSelection(EditorSelection selection) {
		if (selection is not ObjectSelection selected) {
			return false;
		}

		if (index.ObjectOf(selected) is { } placed) {
			deleter.Request(placed);
		}

		return true;
	}
}
