using Herculan.Engine.Numerics;
using Herculan.Es2.Sim;

namespace Herculan.Es2.Editor;

/// <summary><see cref="HardpointHighlight"/> for ES2, at the rest pose the editor draws the chassis in (<see cref="MechRestPose"/>).</summary>
internal sealed class Es2HardpointHighlight : HardpointHighlight {
	/// <inheritdoc/>
	protected override IEnumerable<Vec3i> Points(PlacedObject placed, int chassis, int slot) {
		if (placed is not Es2PlacedObject { Object: MechObject { Hardpoints.Hardpoints: { } hardpoints } mech } unit
				|| unit.Placement.TypeIndex != chassis) {
			return [];
		}

		var pose = new MechRestPose(mech);
		return hardpoints.Where(hardpoint => hardpoint.LoadoutSlot == slot).Select(hardpoint => pose.PartFrame(hardpoint.BoneId)
			.TransformPoint(hardpoint.Offset[0], hardpoint.Offset[1], hardpoint.Offset[2])).ToList();
	}
}
