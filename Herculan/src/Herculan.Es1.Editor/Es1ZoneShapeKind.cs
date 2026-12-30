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

/// <summary>One shape of a theater's library.</summary>
/// <param name="Index">Its index in the library.</param>
/// <param name="Least">The least corner of the box about its model, in the model's own space, in meters.</param>
/// <param name="Greatest">The greatest corner.</param>
internal sealed record Es1ZoneShapeKind(short Index, Vector3 Least, Vector3 Greatest) {
	/// <summary>What the editor calls it. The library has no names, so its number and size tell it apart: "Shape 3 (210 m wide, 60 m high)".</summary>
	public string Label => $"Shape {Index} ({MathF.Max(Greatest.X - Least.X, Greatest.Z - Least.Z):F0} m wide, {Greatest.Y - Least.Y:F0} m high)";

	/// <summary>The sphere about a shape of the kind, in render space.</summary>
	/// <param name="shape">The shape.</param>
	public (Vector3 Centre, float Radius) SphereOf(Es1PlacedShape shape) =>
		(Vector3.Transform((Least + Greatest) / 2f, WorldScale.ToRenderMatrix(shape.Frame)), Vector3.Distance(Least, Greatest) / 2f);

	/// <summary>The kinds of a theater that have a model, among those a mission's own zone may place.</summary>
	/// <param name="models">The theater's library.</param>
	public static IReadOnlyList<Es1ZoneShapeKind> Of(IReadOnlyList<MeshBuild?> models) =>
		Enumerable.Range(0, Math.Min(models.Count, Es1OwnZone.LibraryShapes))
			.Where(index => models[index] is { Vertices.Length: > 0 })
			.Select(index => {
				var corners = models[index]!.Value.Vertices.Select(vertex => vertex.Position).ToList();
				return new Es1ZoneShapeKind((short)index, corners.Aggregate(Vector3.Min), corners.Aggregate(Vector3.Max));
			}).ToList();
}
