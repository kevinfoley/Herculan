using System.Numerics;
using Herculan.Engine.Numerics;
using Herculan.Es2.Scene;
using Herculan.Es2.Sim;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>An object of ES2's scene, with the roster record it stands for.</summary>
/// <param name="key">The roster record; <see cref="NoRecord"/> for the ghost of a drag, which stands for none.</param>
/// <param name="scene">The scene's object.</param>
internal sealed class Es2PlacedObject(ObjectKey key, SceneObject scene) : PlacedObject(key) {
	/// <summary>The key of an object that stands for no record.</summary>
	public static readonly ObjectKey NoRecord = new(-1, -1);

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
	public override int HitRadius => Object.HitRadius;

	/// <inheritdoc/>
	public override Matrix4x4 Transform => MissionScene.TransformOf(Scene);

	/// <inheritdoc/>
	public override PlacedShape? Shape => Model is { } model
		? new PlacedShape(model.Key, model.Mesh, model.TriangleVertexCount, model.GroundMesh)
		: null;
}
