using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Dts;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Render;
using Herculan.Es1.Sim;
using Es1BaseRecord = HercWorks.Core.Data.File.Msn.Es1.Es1Base;
using Es1FlyerRecord = HercWorks.Core.Data.File.Msn.Es1.Es1Flyer;
using Es1MechRecord = HercWorks.Core.Data.File.Msn.Es1.Es1Mech;

namespace Herculan.Es1.Editor;

/// <summary>
/// Builds the scene's units, each alone from its <c>.MSN</c> record (<see cref="Es1UnitBuilder"/>), with the shape a click is tested
/// against: the finest root of its type's model as authored, one per type.
/// </summary>
/// <param name="builder">What the units are built from.</param>
internal sealed class Es1Units(Es1UnitBuilder builder) {
	private readonly Dictionary<string, PlacedShape?> _shapes = new();

	/// <summary>A unit standing where its record is placed, or null for a type the install has nothing for.</summary>
	/// <param name="planned">The record as placed.</param>
	public Es1PlacedObject? Build(Es1PlannedObject planned) {
		var (key, team, words) = (planned.Key, planned.Team, WordsOf(planned));
		Es1PlacedObject? placed = planned.Fields switch {
			Es1MechRecord record when builder.BuildMech(ScriptOf(record)) is { } mech =>
				new Es1PlacedMech(key, team, words, ShapeOf($"mech {record.Type}", mech.Type.Roots.Count > 0 ? mech.Type.Roots[0] : null), mech),
			Es1FlyerRecord record when builder.BuildFlyer(record.Type) is { } flyer =>
				new Es1PlacedFlyer(key, team, words, ShapeOf($"flyer {record.Type}", flyer.Type.Shape), flyer),
			Es1BaseRecord record when builder.BuildStructure((short)team, new Es1ScriptBase { Type = record.Type, Word16 = record.Word16 }) is { } structure =>
				new Es1PlacedStructure(key, team, words,
					structure.Shape is { } shape ? ShapeOf($"structure {shape.Key}", shape.Geometry) : null, structure),
			_ => null,
		};
		placed?.Stand(planned.Position, planned.Heading);
		return placed;
	}

	/// <summary>A unit for a drag to draw, which stands for no record and in no group, or null for a type the install has nothing for.</summary>
	/// <param name="row">The roster row.</param>
	/// <param name="record">The record it is built from.</param>
	/// <param name="team">The team.</param>
	public Es1PlacedObject? Ghost(int row, MapObject record, Team team) =>
		Build(new Es1PlannedObject(PlacedObject.NoRecord, record, Group: -1, MemberIndex: 0, Squad: false, team, default, 0));

	/// <summary>
	/// The words of a record its unit is built from: a HERC's type, loadout and condition, a flyer's type, or a structure's side,
	/// type and condition. A unit serves its record while these stay the same.
	/// </summary>
	/// <param name="planned">The record as placed.</param>
	public static short[] WordsOf(Es1PlannedObject planned) => planned.Fields switch {
		Es1MechRecord mech => [mech.Type, .. mech.Words08, .. mech.Words32, mech.Word4A, mech.Word4C, .. mech.Words4E, mech.Word62, mech.Word68],
		Es1FlyerRecord flyer => [flyer.Type],
		Es1BaseRecord structure => [(short)planned.Team, structure.Type, structure.Word16],
		_ => [],
	};

	private static Es1ScriptMech ScriptOf(Es1MechRecord record) => new() {
		Type = record.Type,
		Words08 = record.Words08,
		Words32 = record.Words32,
		Word4A = record.Word4A,
		Word4C = record.Word4C,
		Words4E = record.Words4E,
		Word62 = record.Word62,
		Word68 = record.Word68,
	};

	private PlacedShape? ShapeOf(string key, TSObject? root) {
		if (!_shapes.TryGetValue(key, out var shape)) {
			var mesh = root != null ? DtsMeshBuilder.BuildRoot(root) : MeshBuild.Empty;
			_shapes[key] = shape = mesh.Vertices.Length > 0 ? new PlacedShape(key, mesh.Vertices, mesh.TriangleVertexCount, null) : null;
		}

		return shape;
	}
}
