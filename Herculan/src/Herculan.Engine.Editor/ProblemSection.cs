using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>One mission check finding, with the selection that shows the record it is about, if the editor has one.</summary>
/// <param name="Finding">The finding.</param>
/// <param name="Target">The selection, or null.</param>
public sealed record EditorFinding(MissionCheckFinding Finding, EditorSelection? Target) {
	/// <summary>
	/// The findings to list. Two missing refs of one record to the same row, in other fields or to other GUIDs, read as one
	/// sentence, so the second is left out.
	/// </summary>
	/// <param name="findings">What the check found.</param>
	/// <param name="index">The mission's index, which says whether an object is in the scene.</param>
	/// <param name="own">The selection of a record only this game has, or null to leave it to the shared kinds.</param>
	public static IReadOnlyList<EditorFinding> List(IEnumerable<MissionCheckFinding> findings, MissionIndex index,
			Func<MissionCheckFinding, EditorSelection?>? own = null) => findings
		.DistinctBy(finding => (finding.Kind, finding.Row, finding.Key, finding.RefersTo, finding.InSomeVersions,
			finding.Kind == MissionCheckKind.MissingRecord ? 0 : finding.Value))
		.Select(finding => new EditorFinding(finding, own?.Invoke(finding) ?? TargetOf(finding, index)))
		.ToList();

	private static EditorSelection? TargetOf(MissionCheckFinding finding, MissionIndex index) {
		short guid = (short)finding.Key;
		return finding.Row switch {
			// A finding about a row as a whole is about no record.
			_ when finding.Key == -1 => null,
			MissionSchema.ConditionRow => new ConditionSelection(guid),
			MissionSchema.RouteRow => new RouteSelection(guid),
			MissionSchema.AreaRow => new AreaSelection(guid),
			MissionSchema.ActionRow => new ActionSelection(guid),
			// A roster record no group places has no object in the scene.
			>= MissionSchema.MechRow and <= MissionSchema.StructureRow when index.ObjectOf(new ObjectKey(finding.Row, guid)) != null =>
				new ObjectSelection(finding.Row, guid),
			MissionSchema.GroupRow => new GroupSelection(guid),
			_ => null,
		};
	}
}

/// <summary>
/// The mission check's findings, open by default when there are any, each in the editor's words. A finding whose record the
/// editor can show selects it.
/// </summary>
/// <param name="index">The mission's index.</param>
/// <param name="selection">What is selected.</param>
/// <param name="check">Runs the game's mission check over the mission as it is.</param>
/// <param name="text">A finding's line in the list.</param>
/// <param name="needs">
/// The section's heading where its findings are no problems but what the mission needs. It is then left out when there are none, and
/// closed by default. Null for "Problems".
/// </param>
public sealed class ProblemSection(MissionIndex index, SelectionState selection, Func<IReadOnlyList<EditorFinding>> check,
		Func<EditorFinding, string> text, string? needs = null) : OutlinerSection(index, selection) {
	private static readonly Vector4 LinkColor = new(0.55f, 0.78f, 1f, 1f);
	private static readonly Vector4 SelectedColor = new(1f, 0.85f, 0.1f, 1f);

	private IReadOnlyList<EditorFinding> _findings = check();

	/// <summary>Runs the mission check again and lists its findings in place of the last ones, for a mission built again.</summary>
	public void Recheck() => _findings = check();

	/// <inheritdoc/>
	public override void Draw() {
		if (needs != null && _findings.Count == 0) {
			return;
		}

		var flags = needs == null && _findings.Count > 0 ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None;
		if (!ImGui.CollapsingHeader($"{needs ?? "Problems"} ({_findings.Count})###{needs ?? "problems"}", flags)) {
			return;
		}

		if (_findings.Count == 0) {
			EditorText.Note("None found.");
			return;
		}

		// Wrapped text rather than a Selectable, whose label does not wrap and most messages are
		// wider than the panel.
		foreach (var finding in _findings) {
			ImGui.BulletText(string.Empty);
			ImGui.SameLine();
			if (finding.Target is not { } target) {
				EditorText.Wrapped(text(finding));
				continue;
			}

			ImGui.PushStyleColor(ImGuiCol.Text, Selection.Is(target) ? SelectedColor : LinkColor);
			EditorText.Wrapped(text(finding));
			ImGui.PopStyleColor();
			Choose(target, ImGui.IsItemClicked());
		}
	}
}
