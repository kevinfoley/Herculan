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

/// <summary>A zone shape that a drag from the Toolbox would add, standing for no record.</summary>
/// <param name="kind">Its index in the theater's library.</param>
internal sealed class Es1ZoneShapeGhost(short kind) : PlacedObject(NoRecord) {
	private Vec3i _position;
	private int _heading;

	/// <summary>The shape as the scene places it.</summary>
	public Es1PlacedShape Placed =>
		Es1ZoneScene.Place([new Es1ZoneShape { ShapeIndex = kind, X = _position.X, Y = _position.Y, Z = _position.Z, Angles = [0, 0, unchecked((short)_heading)] }])[0];

	/// <summary>No team's: a value the base class asks for and nothing reads.</summary>
	public override Team Team => default;

	/// <inheritdoc/>
	public override int DiscRadius => 0;

	/// <inheritdoc/>
	public override Vec3i Position => _position;

	/// <inheritdoc/>
	public override int Heading => _heading;

	/// <inheritdoc/>
	public override int HitRadius => 0;

	/// <inheritdoc/>
	public override Matrix4x4 Transform => WorldScale.ToRenderMatrix(Placed.Frame);

	/// <inheritdoc/>
	public override PlacedShape? Shape => null;

	/// <inheritdoc/>
	public override void Stand(Vec3i position, int heading) => (_position, _heading) = (position, heading);
}
