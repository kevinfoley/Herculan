using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// A value being typed or dragged in a field, held until the field lets go and then answered once, so an edit made in the field is
/// one undo step. It is held under what the field edits, so a draft of one record is never applied to another drawn in its place.
/// </summary>
/// <typeparam name="T">The value's type.</typeparam>
public sealed class Draft<T> where T : struct {
	private object? _key;
	private T _value;

	/// <summary>
	/// The value a field shows: its draft, or the current value without one. Another field's draft is dropped once nothing is
	/// being typed, as the selection has moved on.
	/// </summary>
	/// <param name="key">What the field edits, compared by <see cref="object.Equals(object?)"/>.</param>
	/// <param name="current">The current value.</param>
	public T Shown(object key, T current) {
		if (_key != null && !_key.Equals(key) && !ImGui.IsAnyItemActive()) {
			_key = null;
		}

		return key.Equals(_key) ? _value : current;
	}

	/// <summary>Takes what the field just drawn did; answers its draft once it lets go, else null.</summary>
	/// <param name="key">What the field edits.</param>
	/// <param name="changed">Whether the field changed its value this frame.</param>
	/// <param name="value">The value it holds.</param>
	/// <param name="letGo">Whether it let go after an edit (<see cref="ImGui.IsItemDeactivatedAfterEdit"/>).</param>
	public T? Take(object key, bool changed, T value, bool letGo) {
		if (changed) {
			_key = key;
			_value = value;
		}

		if (!letGo || !key.Equals(_key)) {
			return null;
		}

		_key = null;
		return _value;
	}
}
