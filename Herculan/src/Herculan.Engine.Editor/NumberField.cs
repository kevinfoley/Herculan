using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>A typed whole number, applied when its field lets go (<see cref="Draft{T}"/>). One instance serves every such field of a view.</summary>
public sealed class NumberField {
	private readonly Draft<int> _draft = new();

	/// <summary>
	/// Draws the field at the width the caller has set; answers the number, kept to its limits, when the field lets go after a
	/// change, else null.
	/// </summary>
	/// <param name="label">The field's ImGui label.</param>
	/// <param name="key">What the field edits, the record it belongs to included.</param>
	/// <param name="current">The current number.</param>
	/// <param name="min">The least it can be.</param>
	/// <param name="max">The most it can be.</param>
	public int? Draw(string label, object key, int current, int min, int max) {
		int shown = _draft.Shown(key, current);
		bool changed = ImGui.InputInt(label, ref shown, 0, 0);
		if (_draft.Take(key, changed, shown, ImGui.IsItemDeactivatedAfterEdit()) is not { } typed) {
			return null;
		}

		int value = Math.Clamp(typed, min, max);
		return value != current ? value : null;
	}
}
