using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es1.Shell;
using Herculan.Es1.Shell.Hangar;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary><see cref="HardpointHighlight"/> for ES1, at the pose the unit was built in.</summary>
internal sealed class Es1HardpointHighlight : HardpointHighlight {
	/// <inheritdoc/>
	protected override IEnumerable<Vec3i> Points(PlacedObject placed, int chassis, int slot) =>
		placed is Es1PlacedMech { Mech: var mech } && mech.Type.GunLayout?.Hardpoints is { } hardpoints && mech.Type.Type == chassis
			? hardpoints.Where(hardpoint => hardpoint.LoadoutSlot == slot).Select(hardpoint =>
				Transform3.Concat(mech.PartNodeTransform(hardpoint.BoneId) ?? Transform3.Identity, mech.Frame)
					.TransformPoint(hardpoint.Offset[0], hardpoint.Offset[1], hardpoint.Offset[2])).ToList()
			: [];
}
