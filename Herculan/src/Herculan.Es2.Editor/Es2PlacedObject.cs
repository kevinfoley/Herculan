using System.Numerics;
using Herculan.Engine.Numerics;
using Herculan.Es2.Scene;
using Herculan.Es2.Sim;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>An object of ES2's scene, with the roster record it stands for.</summary>
/// <param name="key">The roster record; <see cref="PlacedObject.NoRecord"/> for the ghost of a drag, which stands for none.</param>
/// <param name="scene">The scene's object.</param>
internal sealed class Es2PlacedObject(ObjectKey key, SceneObject scene) : PlacedObject(key) {
	/// <summary>An object standing for no record, for a drag to draw, or null for a type the install has nothing for.</summary>
	/// <param name="built">The scene's object, or null for none.</param>
	public static Es2PlacedObject? Ghost(SceneObject? built) => built != null ? new Es2PlacedObject(NoRecord, built) : null;

	/// <summary>The scene's object.</summary>
	public SceneObject Scene { get; } = scene;

	/// <inheritdoc cref="SceneObject.Object"/>
	public SimObject Object => Scene.Object;

	/// <inheritdoc cref="SceneObject.Model"/>
	public SceneModel? Model => Scene.Model;

	/// <inheritdoc cref="SceneObject.Placement"/>
	public MissionPlacement Placement {
		get => Scene.Placement;
		set => Scene.Placement = value;
	}

	/// <inheritdoc/>
	public override Vec3i Position => Object.Position;

	/// <inheritdoc/>
	public override int Heading => Object.Heading;

	/// <inheritdoc/>
	public override void Stand(Vec3i position, int heading) {
		Object.Position = position;
		Object.Face(heading);
	}

	/// <inheritdoc/>
	public override Team Team => (Team)Object.Side;

	/// <summary>As wide as the drawn model of a herc, a flyer or a ground vehicle; a structure gets none.</summary>
	public override int DiscRadius =>
		Object is MechObject or FlyerObject or BaseObject { Class: BaseObject.StructureClass.GroundVehicle } ? Object.ShapeRadius : 0;

	/// <inheritdoc/>
	public override int HitRadius => Object.HitRadius;

	/// <inheritdoc/>
	public override Matrix4x4 Transform => MissionScene.TransformOf(Scene);

	/// <inheritdoc/>
	public override PlacedShape? Shape => Model is { } model
		? new PlacedShape(model.Key, model.Mesh, model.TriangleVertexCount, model.GroundMesh)
		: null;
}
