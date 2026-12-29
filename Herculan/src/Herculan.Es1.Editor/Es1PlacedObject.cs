using System.Numerics;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>A unit built alone for a roster record (<see cref="Es1Units"/>), standing in ES1's scene.</summary>
/// <param name="key">The roster record; <see cref="PlacedObject.NoRecord"/> for the ghost of a drag, which stands for none.</param>
/// <param name="team">The team of its group.</param>
/// <param name="builtFrom">The words of its record it was built from (<see cref="Es1Units.WordsOf"/>).</param>
/// <param name="shape">Its shape as a click tests it, or null for none.</param>
internal abstract class Es1PlacedObject(ObjectKey key, Team team, short[] builtFrom, PlacedShape? shape) : PlacedObject(key) {
	private Team _team = team;

	/// <summary>The words of its record it was built from (<see cref="Es1Units.WordsOf"/>).</summary>
	public short[] BuiltFrom { get; } = builtFrom;

	/// <inheritdoc/>
	public override Team Team => _team;

	/// <inheritdoc/>
	public override PlacedShape? Shape { get; } = shape;

	/// <summary>Its frame, in world units.</summary>
	public abstract Transform3 Frame { get; }

	/// <inheritdoc/>
	public override Matrix4x4 Transform => WorldScale.ToRenderMatrix(Frame);

	/// <summary>Puts it on a team, for a side change.</summary>
	/// <param name="side">The team.</param>
	public void Join(Team side) => _team = side;
}

/// <summary>A HERC in ES1's scene.</summary>
/// <param name="mech">The machine.</param>
/// <inheritdoc cref="Es1PlacedObject"/>
internal sealed class Es1PlacedMech(ObjectKey key, Team team, short[] builtFrom, PlacedShape? shape, Es1Mech mech)
		: Es1PlacedObject(key, team, builtFrom, shape) {
	/// <summary>The machine.</summary>
	public Es1Mech Mech { get; } = mech;

	/// <inheritdoc/>
	public override Vec3i Position => Mech.Position;

	/// <inheritdoc/>
	public override int Heading => Mech.Heading;

	/// <inheritdoc/>
	public override int HitRadius => Mech.ShapeRadius;

	/// <inheritdoc/>
	public override int DiscRadius => Mech.ShapeRadius;

	/// <inheritdoc/>
	public override Transform3 Frame => Mech.Frame;

	/// <inheritdoc/>
	public override void Stand(Vec3i position, int heading) {
		Mech.Position = position;
		Mech.Rotation = (0, 0, unchecked((short)heading));
	}
}

/// <summary>A flyer in ES1's scene.</summary>
/// <param name="flyer">The flyer.</param>
/// <inheritdoc cref="Es1PlacedObject"/>
internal sealed class Es1PlacedFlyer(ObjectKey key, Team team, short[] builtFrom, PlacedShape? shape, Es1Flyer flyer)
		: Es1PlacedObject(key, team, builtFrom, shape) {
	/// <summary>The flyer.</summary>
	public Es1Flyer Flyer { get; } = flyer;

	/// <inheritdoc/>
	public override Vec3i Position => Flyer.Position;

	/// <inheritdoc/>
	public override int Heading => Flyer.Heading;

	/// <inheritdoc/>
	public override int HitRadius => Flyer.ShapeRadius;

	/// <inheritdoc/>
	public override int DiscRadius => Flyer.ShapeRadius;

	/// <inheritdoc/>
	public override Transform3 Frame => Flyer.Frame;

	/// <inheritdoc/>
	public override void Stand(Vec3i position, int heading) {
		Flyer.Position = position;
		Flyer.Rotation = (0, 0, unchecked((short)heading));
	}
}

/// <summary>A structure in ES1's scene, which gets no disc.</summary>
/// <param name="structure">The structure.</param>
/// <inheritdoc cref="Es1PlacedObject"/>
internal sealed class Es1PlacedStructure(ObjectKey key, Team team, short[] builtFrom, PlacedShape? shape, Es1Base structure)
		: Es1PlacedObject(key, team, builtFrom, shape) {
	/// <summary>The structure.</summary>
	public Es1Base Structure { get; } = structure;

	/// <inheritdoc/>
	public override Vec3i Position => Structure.Position;

	/// <inheritdoc/>
	public override int Heading => Structure.Heading;

	/// <inheritdoc/>
	public override int HitRadius => Structure.ShapeRadius;

	/// <inheritdoc/>
	public override int DiscRadius => 0;

	/// <inheritdoc/>
	public override Transform3 Frame => Structure.Frame;

	/// <inheritdoc/>
	public override void Stand(Vec3i position, int heading) {
		Structure.Position = position;
		Structure.Rotation = (0, 0, unchecked((short)heading));
	}
}
