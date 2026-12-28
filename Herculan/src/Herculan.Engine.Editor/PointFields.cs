using Herculan.Engine.Numerics;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// A point's X and Y, and optionally Z, as typed fields in world units, which a view applies when one lets go, through
/// <see cref="PointMover.Commit"/> as a drag of the move handles does, as one step of the undo history; and the warning
/// that a point stands outside the mission's play area as opened. The object, group, route and trigger-area views share it.
/// </summary>
public sealed class PointFields {
	private readonly SceneRules _rules;
	private readonly MissionBox _box;

	// A point being typed, and what it is for, until its field lets go.
	private object? _draftFor;
	private Vec3i _draft;

	/// <param name="rules">The game's rules, which say what the edge of the play area sets.</param>
	/// <param name="box">The mission box as opened (<see cref="PointMover.LoadedBox"/>).</param>
	public PointFields(SceneRules rules, MissionBox box) {
		_rules = rules;
		_box = box;
	}

	/// <summary>
	/// Draws a point's X and Y, and Z when asked, as fields for a key,
	/// disabled when not enabled. Answers the point typed once a field lets go after an edit that
	/// changes it, Z kept as the point's without the Z; else null. A view drawing several
	/// points gives each its own key, compared by <see cref="object.Equals(object?)"/>, and its own ImGui ID.
	/// </summary>
	/// <param name="key">What the fields edit.</param>
	/// <param name="at">The point.</param>
	/// <param name="withZ">Whether Z is drawn too.</param>
	/// <param name="enabled">Whether the fields are enabled.</param>
	public Vec3i? Draw(object key, Vec3i at, bool withZ, bool enabled = true) {
		// Another point's draft is dropped once nothing is being typed: the selection moved on.
		if (_draftFor != null && !_draftFor.Equals(key) && !ImGui.IsAnyItemActive()) {
			_draftFor = null;
		}

		bool drafting = enabled && key.Equals(_draftFor);
		var shown = drafting ? _draft : at;
		int x = shown.X, y = shown.Y, z = shown.Z;
		bool changed = false, done = false;
		ImGui.BeginDisabled(!enabled);
		changed |= Field("X", ref x, ref done);
		changed |= Field("Y", ref y, ref done);
		if (withZ) {
			changed |= Field("Z", ref z, ref done);
		}

		ImGui.EndDisabled();
		if (!enabled) {
			return null;
		}

		if (changed) {
			_draftFor = key;
			_draft = new Vec3i(x, y, withZ ? z : at.Z);
		}

		if (!done || !key.Equals(_draftFor)) {
			return null;
		}

		var draft = _draft;
		_draftFor = null;
		return draft.X != at.X || draft.Y != at.Y || (withZ && draft.Z != at.Z) ? draft : null;
	}

	/// <summary>
	/// Says when a point is outside the mission box as opened, which a row-6 point outside it grows: a test of the point's X and
	/// Y alone, as the box is of the points alone (<see cref="MissionIndex.Box"/>). The UI calls the box the play area.
	/// </summary>
	/// <param name="at">The point.</param>
	public void BoxWarning(Vec3i at) {
		if (!_box.IsEmpty && (at.X < _box.MinX || at.X > _box.MaxX || at.Y < _box.MinY || at.Y > _box.MaxY)) {
			EditorText.Note($"Outside the mission's play area: the play area grows to include it, and with it {_rules.PlayAreaMarks}.");
		}
	}

	private static bool Field(string label, ref int value, ref bool done) {
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(140f));
		bool changed = ImGui.InputInt(label, ref value, 0, 0);
		done |= ImGui.IsItemDeactivatedAfterEdit();
		return changed;
	}
}
