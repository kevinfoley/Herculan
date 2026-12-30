using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.Sim;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="Es2MissionCheck"/> over the document's <c>.MSN</c>, every version at once, each finding tied to the selection that
/// shows the record it names: a route, area, trigger, countdown, group
/// or condition by its GUID, an objective by its row-17 index, a herc, flyer or structure as its object in the scene, and an
/// order as the first group, in layout order, whose orders reference it.
/// </summary>
internal sealed class MissionLint {
	private const int TimerRow = 11;
	private const int OrderRow = 15;
	private const int ObjectiveRow = 17;

	/// <param name="index">The layout's groups and objects, which an order's and an object's finding is shown through.</param>
	/// <param name="types">
	/// Which structure types are invulnerable, for the check's <see cref="MissionCheckKind.NeverWrittenOff"/>, and which are
	/// armed, for its <see cref="MissionCheckKind.ArmedVehicleInConvoy"/>.
	/// </param>
	public MissionLint(Es2MissionDocument source, Es2MissionIndex index, RosterTypeNames types) {
		Findings = EditorFinding.List(Es2MissionCheck.Run(source.Layout, source.Mission, types.IsInvulnerable, BaseObject.IsGroundVehicle, types.IsArmed),
			index, finding => TargetOf(finding, index));
	}

	public IReadOnlyList<EditorFinding> Findings { get; }

	// The selections of the records only ES2 has.
	private static EditorSelection? TargetOf(MissionCheckFinding finding, Es2MissionIndex index) {
		short guid = (short)finding.Key;
		return finding.Row switch {
			TimerRow => new TimerSelection(guid),
			OrderRow => index.Groups.FirstOrDefault(group => group.Orders.Contains(guid)) is { } group
				? new GroupSelection(group.Guid)
				: null,
			ObjectiveRow => new ObjectiveSelection(finding.Key),
			_ => null,
		};
	}
}
