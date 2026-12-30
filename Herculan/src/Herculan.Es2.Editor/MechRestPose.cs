using Herculan.Engine.Anim;
using Herculan.Engine.Numerics;
using Herculan.Es2.Sim;

namespace Herculan.Es2.Editor;

/// <summary>
/// A HERC's parts as the editor draws its chassis: at the rest pose, which is the default transforms of the shape's
/// animation list, and which a shape instance with no threads holds. The simulation's own pose
/// (<see cref="MechObject.PartTransform"/>) is the one its locomotion thread stands on, which the editor never draws.
/// The editor's choice, as is drawing every detail part at its finest level (<see cref="Es2MissionDrawables"/>), where DBSIM
/// picks one by distance.
/// </summary>
internal sealed class MechRestPose {
	private readonly MechObject _mech;
	private readonly ShapeInstance? _rest;

	/// <summary>Takes a HERC's rest pose.</summary>
	/// <param name="mech">The HERC.</param>
	public MechRestPose(MechObject mech) {
		_mech = mech;
		_rest = mech.Animation is { } animation ? new ShapeInstance(animation) : null;
	}

	/// <summary>
	/// A part's shape-to-world frame at the rest pose, through the HERC's own frame. A part the shape has no transform for
	/// stands at the HERC's origin, as <see cref="MechObject.PartTransform"/> puts one.
	/// </summary>
	/// <param name="partId">The part, in the <c>.DTS</c> part id space the <c>.GL</c> hardpoint list uses.</param>
	public Transform3 PartFrame(int partId) {
		int node = _rest?.Animation.TransformIdOfPart(partId) ?? -1;
		return _rest != null && node >= 0 ? Transform3.Concat(_rest.NodeTransform(node), _mech.WorldFrame) : _mech.WorldFrame;
	}
}
