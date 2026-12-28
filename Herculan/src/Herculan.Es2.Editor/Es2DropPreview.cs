using Herculan.Engine.Numerics;
using Herculan.Es2.Scene;

namespace Herculan.Es2.Editor;

/// <summary>
/// The herc, flyer, ground vehicle, structure or base a Toolbox drag would add, built as the add builds it
/// (<see cref="HercPlacer.Ghost"/>, <see cref="FlyerPlacer.Ghost"/>, <see cref="VehiclePlacer.Ghost"/>,
/// <see cref="StructurePlacer.Ghost"/>). It stands where the add's object will stand
/// on a point at Z 0 (<see cref="GroundStanding.Standing"/>, <see cref="GroundStanding.Settled"/>): a herc at its ride
/// height above the ground as it is, a flyer at 5,000 units, a ground vehicle or a structure on the ground before the add
/// levels it. A base is one ghost per member, each where <see cref="StructurePlacer.BasePlaces"/> stands it, so the whole
/// base jumps a ground tile at a time; the preview leaves the ground alone, painting no pad and levelling nothing.
/// </summary>
/// <param name="mission">The mission.</param>
/// <param name="drawing">What draws the ghosts.</param>
internal sealed class Es2DropPreview(EditorMission mission, ISceneDrawing drawing) : DropPreview<ToolboxDrag>(drawing) {
	/// <summary>One ghost, or for a base one per member slot whose type the install has.</summary>
	/// <param name="drag">The drag.</param>
	protected override IReadOnlyList<Ghost> Build(ToolboxDrag drag) {
		if (drag.Kind == ToolboxKind.Base) {
			var types = BaseTemplates.All[drag.TypeIndex].Types;
			return Enumerable.Range(0, types.Count).SelectMany(slot => Of(mission.Placer.Ghost(types[slot], drag.Side), slot)).ToList();
		}

		return Of(drag.Kind switch {
			ToolboxKind.Herc => mission.Hercs.Ghost(drag.TypeIndex, drag.Side),
			ToolboxKind.Flyer => mission.Flyers.Ghost(drag.TypeIndex, drag.Side),
			ToolboxKind.Vehicle => mission.Vehicles.Ghost(drag.TypeIndex, drag.Side),
			_ => mission.Placer.Ghost(drag.TypeIndex, drag.Side)
		}, 0);
	}

	/// <inheritdoc/>
	protected override void Stand(ToolboxDrag drag, IReadOnlyList<Ghost> ghosts, Vec3i at) {
		var terrain = mission.Scene.World.Terrain;
		var places = drag.Kind == ToolboxKind.Base
			? mission.Placer.BasePlaces(BaseTemplates.All[drag.TypeIndex], at.X, at.Y)
			: null;
		foreach (var (placed, slot) in ghosts) {
			var ghost = (Es2PlacedObject)placed;
			var (x, y) = places != null ? (places[slot].Position.X, places[slot].Position.Y) : (at.X, at.Y);
			ghost.Stand(GroundStanding.Settled(terrain, ghost.Object, GroundStanding.Standing(terrain, ghost, x, y, 0)),
				places?[slot].Heading ?? ghost.Heading);
		}
	}

	private static IReadOnlyList<Ghost> Of(SceneObject? built, int slot) =>
		built != null ? [new Ghost(new Es2PlacedObject(Es2PlacedObject.NoRecord, built), slot)] : [];
}
