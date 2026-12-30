using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// Creates, reshapes and deletes the open mission's trigger areas, each edit one step of the <see cref="EditHistory">undo
/// history</see>, through <see cref="TriggerAreaEditing"/>'s record edits on the mission's <c>.MSN</c>; the scene and the indices are then
/// synced with the document (<see cref="SceneSync"/>), as a new area's records are exported last and a shape change or a
/// delete adds or removes points, which moves every later point of block 1
/// (docs/herculan/editor-design.md#which-record-an-edit-writes). A corner, centre or radius
/// move is <see cref="PointMover"/>'s.
///
/// <para>Areas are taken by their row-9 GUID, as the selections name them, from the layout, every area of the <c>.MSN</c>
/// included, whatever its condition; one whose corner or center references a position the layout has none for can be deleted,
/// and nothing else. The edits wait for the frame's ImGui to be rendered (<see cref="RecordEditTool.RunRequest"/>), since the rebuild
/// changes what the panels list; <see cref="AreaPlacing"/> calls <see cref="CreateBox"/> and <see cref="CreateCircle"/> at
/// the same point of the frame.</para>
/// </summary>
public sealed class AreaEditor : RecordEditTool {
	private const int AreaRow = MissionSchema.AreaRow;

	private readonly MissionDocument _source;
	private readonly MissionIndex _index;
	private readonly PointMover _mover;
	private readonly SelectionState _selection;
	private readonly ReferrerReader _referrers;

	public AreaEditor(MissionDocument source, MissionIndex index, PointMover mover, EditHistory history, SceneSync sync,
			SelectionState selection, ReferrerReader referrers)
			: base(history, sync) {
		_source = source;
		_index = index;
		_mover = mover;
		_selection = selection;
		_referrers = referrers;
	}

	/// <summary>Why a row-9 area cannot be edited, or null when it can.</summary>
	/// <param name="area">The row-9 GUID.</param>
	public string? WhyFixed(short area) => _mover.WhyFixedArea(area);

	/// <summary>What keeps an area from being deleted; <see cref="DeleteBlockers.None"/> when nothing does.</summary>
	/// <param name="area">The row-9 GUID.</param>
	public DeleteBlockers BlockersOf(short area) {
		if (_index.Layout.Entry(AreaRow, area) == null) {
			return DeleteBlockers.Because(FeatureMoves.AreaGone);
		}

		return new DeleteBlockers(null, _referrers.Of(TriggerAreaEditing.Namers(_source, area)));
	}

	/// <summary>Asks for an area to be a box or a circle.</summary>
	/// <param name="area">The row-9 GUID.</param>
	/// <param name="circle">True for a circle, false for a box.</param>
	public void RequestShape(short area, bool circle) =>
		Ask(() => WhyFixed(area)
			?? Commit(() => TriggerAreaEditing.SetShape(_source, area, circle ? TriggerAreaEditing.Circle : TriggerAreaEditing.Box), () => Select(area)));

	/// <summary>Asks for an area to be deleted.</summary>
	/// <param name="area">The row-9 GUID.</param>
	public void RequestDelete(short area) => Ask(() => {
		var blockers = BlockersOf(area);
		if (!blockers.None) {
			return blockers.Fixed ?? "Not deleted: a trigger references it.";
		}

		return Commit(() => TriggerAreaEditing.Delete(_source, area));
	});

	/// <inheritdoc/>
	public override bool DeleteSelection(EditorSelection selection) {
		if (selection is not AreaSelection area) {
			return false;
		}

		RequestDelete(area.Guid);
		return true;
	}

	/// <summary>
	/// Adds a box and selects it; one with no width or no depth
	/// adds nothing. Answers why it could not, or null.
	/// </summary>
	/// <param name="corner">One corner.</param>
	/// <param name="opposite">The opposite corner.</param>
	public string? CreateBox(Vec3i corner, Vec3i opposite) {
		if (corner.X == opposite.X || corner.Y == opposite.Y) {
			return null;
		}

		short area = -1;
		return Commit(() => TriggerAreaEditing.CreateBox(_source, (corner.X, corner.Y), (opposite.X, opposite.Y), out area), () => Select(area));
	}

	/// <summary>
	/// Adds a circle and selects it; a radius of 0
	/// adds nothing. Answers why it could not, or null.
	/// </summary>
	/// <param name="centre">The circle's centre.</param>
	/// <param name="radius">The radius in world units.</param>
	public string? CreateCircle(Vec3i centre, int radius) {
		if (radius <= 0) {
			return null;
		}

		short area = -1;
		return Commit(() => TriggerAreaEditing.CreateCircle(_source, (centre.X, centre.Y), radius, out area), () => Select(area));
	}

	private void Select(short area) => _selection.Current = new AreaSelection(area);
}
