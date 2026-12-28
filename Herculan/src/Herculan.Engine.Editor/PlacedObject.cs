using System.Numerics;
using Herculan.Engine.Gl;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Engine.Editor;

/// <summary>
/// An object built for a roster record, as the editor's shared code reads it: where it stands now and the shape a click is
/// tested against. Each game's editor derives its own over the object its scene draws. It stands for one record for good, and
/// is kept while an undo or redo may put it back, so it is compared by reference.
/// </summary>
/// <param name="key">The roster record it stands for, or <see cref="NoRecord"/>.</param>
public abstract class PlacedObject(ObjectKey key) {
	/// <summary>The key of an object that stands for no record: the ghost of a drag.</summary>
	public static readonly ObjectKey NoRecord = new(-1, -1);

	/// <summary>The roster record it stands for.</summary>
	public ObjectKey Key { get; } = key;

	/// <summary>The team it fights on.</summary>
	public abstract Team Team { get; }

	/// <summary>
	/// The radius of the disc painted in its team's colour on the ground under it (<see cref="TeamDiscs"/>), in world units;
	/// 0 for an object that gets none, such as a structure.
	/// </summary>
	public abstract int DiscRadius { get; }

	/// <summary>Where it stands, in world units.</summary>
	public abstract Vec3i Position { get; }

	/// <summary>The way it faces, as a binary angle.</summary>
	public abstract int Heading { get; }

	/// <summary>Stands it at a position and heading.</summary>
	/// <param name="position">The position, in world units.</param>
	/// <param name="heading">The heading, a binary angle.</param>
	public abstract void Stand(Vec3i position, int heading);

	/// <summary>The radius a shot hits it within, in world units.</summary>
	public abstract int HitRadius { get; }

	/// <summary>What takes its model to render space.</summary>
	public abstract Matrix4x4 Transform { get; }

	/// <summary>Its model's shape, or null when its type has no model.</summary>
	public abstract PlacedShape? Shape { get; }
}

/// <summary>The triangles of a model that several objects may share.</summary>
/// <param name="Key">The model's key, the same for every object that shares it.</param>
/// <param name="Mesh">Its vertices, in the model's own space, the triangles' first.</param>
/// <param name="TriangleVertexCount">How many of <paramref name="Mesh"/>'s vertices are triangles'; 0 for a model of billboards alone.</param>
/// <param name="Ground">The shadow and floor plates it lays on the ground, or null for none.</param>
public readonly record struct PlacedShape(string Key, MeshVertex[] Mesh, int TriangleVertexCount, MeshBuild? Ground);
