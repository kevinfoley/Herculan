using System.Numerics;
using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Gl;
using Herculan.Engine.Numerics;
using Herculan.Engine.Platform;
using Herculan.Engine.Render;
using Herculan.Es1.Scene;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary>
/// The "Zone Shapes" tab of the "Toolbox": the shapes of the mission's theater, added to its own zone. A mission without one is
/// offered one here.
/// </summary>
/// <param name="mission">The open mission.</param>
internal sealed class Es1ZoneShapeTab(Func<Es1EditorMission> mission) : UnitTab("Zone Shapes") {
	/// <inheritdoc/>
	public override IReadOnlyList<UnitEntry> Entries => mission().ZoneShapeKinds.Select(kind => new UnitEntry(kind.Index, kind.Label)).ToList();

	/// <inheritdoc/>
	public override bool Joins => false;

	/// <inheritdoc/>
	public override bool HasTeam => false;

	/// <inheritdoc/>
	public override string? WhyNoAdd =>
		mission().ZoneShapes.WhyFixed != null ? "Shapes can be added once the mission has its own zone." : mission().ZoneShapes.WhyNoAdd;

	/// <inheritdoc/>
	public override void DrawControls() {
		if (Es1ZoneShapeView.DrawGive(mission().ZoneShapes)) {
			ImGui.Separator();
		}
	}

	/// <summary>Nothing: a shape is in no group.</summary>
	/// <param name="group"><inheritdoc cref="UnitTab.WhyNotJoin" path="/param[@name='group']/node()"/></param>
	public override string? WhyNotJoin(short group) => "A zone's shapes are in no group.";

	/// <inheritdoc/>
	public override string? Add(int typeIndex, Team team, int x, int y, short? group) => mission().ZoneShapes.Add((short)typeIndex, x, y);

	/// <inheritdoc/>
	public override IReadOnlyList<Ghost> BuildGhosts(int typeIndex, Team team) => [new Ghost(new Es1ZoneShapeGhost((short)typeIndex), 0)];

	/// <inheritdoc/>
	public override void StandGhosts(int typeIndex, IReadOnlyList<Ghost> ghosts, Vec3i at) {
		foreach (var ghost in ghosts) {
			ghost.Object.Stand(new Vec3i(at.X, at.Y, 0), 0);
		}
	}
}
