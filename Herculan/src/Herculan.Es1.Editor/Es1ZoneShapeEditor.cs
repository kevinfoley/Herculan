using System.Numerics;
using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Es1.Editor;

/// <summary>One of the zone's shapes, by its place in the zone's file. A shape has no GUID, so adding or deleting one can give another its place.</summary>
/// <param name="Index">Its place.</param>
internal sealed record Es1ZoneShapeSelection(int Index) : EditorSelection;

/// <summary>One of the zone's shapes, moved by its record.</summary>
/// <param name="Index">Its place in the zone's file.</param>
internal sealed record Es1ZoneShapeTarget(int Index) : MoveTarget;

/// <summary>
/// Gives the mission its own zone and changes that zone's shapes (<see cref="Es1OwnZoneEditing"/>), each change one step of the undo
/// history. The shapes of an archive's zone can be selected and not changed, since other missions are played on it.
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="zones">The install's zones, whose numbers a mission's own does not take.</param>
/// <param name="readZone">Reads a zone of the archives.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
/// <param name="selection">What is selected.</param>
/// <param name="show">Shows shapes in the scene: a drag's preview when the flag is true, and else the document's.</param>
internal sealed class Es1ZoneShapeEditor(Es1MissionDocument source, Es1ZoneCatalog zones, Func<short, Es1ZoneDat> readZone, EditHistory history,
		SceneSync sync, SelectionState selection, Action<IReadOnlyList<Es1ZoneShape>, bool> show) : IEditorTool {
	private Func<string?>? _requested;

	// The archives' zone last read, which the views ask for every frame.
	private (short Zone, Es1ZoneDat File)? _read;

	/// <summary>Why the last change asked for could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Why the shapes cannot be changed, or null when they can.</summary>
	public string? WhyFixed => source.OwnZone == null ? $"Other missions share zone {Zone}, so its shapes cannot be changed." : null;

	/// <summary>Why no shape can be added, or null when one can.</summary>
	public string? WhyNoAdd => WhyFixed ?? Es1OwnZoneEditing.WhyNoAdd(source);

	/// <summary>The number of the zone the mission is played in.</summary>
	public short Zone => source.Layout.HeaderWords[Es1HeaderWords.Zone];

	/// <summary>The records of the zone the mission is played in, its own or the archives'.</summary>
	public IReadOnlyList<Es1ZoneShape> Shapes => (source.OwnZone ?? Archived).Shapes;

	private Es1ZoneDat Archived {
		get {
			if (_read is not var (zone, file) || zone != Zone) {
				_read = (Zone, file = readZone(Zone));
			}

			return file;
		}
	}

	/// <summary>Asks for the mission to have its own zone, a copy of the one it is played in.</summary>
	public void RequestOwnZone() => _requested = Give;

	/// <summary>Asks for a shape to be another of the theater's.</summary>
	/// <param name="index">The shape.</param>
	/// <param name="kind">The index in the theater's library.</param>
	public void RequestKind(int index, short kind) => _requested = () => Change(index, shape => shape.ShapeIndex = kind);

	/// <summary>Asks for a shape to be moved.</summary>
	/// <param name="index">The shape.</param>
	/// <param name="to">Where to.</param>
	public void RequestMove(int index, Vec3i to) => _requested = () => Move(index, to.X, to.Y);

	/// <summary>Asks for a shape to face another way.</summary>
	/// <param name="index">The shape.</param>
	/// <param name="heading">The heading, a binary angle.</param>
	public void RequestHeading(int index, int heading) => _requested = () => Change(index, shape => shape.Angles[2] = unchecked((short)heading));

	/// <summary>Asks for a shape to be deleted.</summary>
	/// <param name="index">The shape.</param>
	public void RequestDelete(int index) => _requested = () => Delete(index);

	/// <inheritdoc/>
	public bool DeleteSelection(EditorSelection selected) {
		if (selected is not Es1ZoneShapeSelection shape) {
			return false;
		}

		RequestDelete(shape.Index);
		return true;
	}

	/// <summary>Makes the change asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}

	/// <inheritdoc/>
	public void ForgetFailure() => Failure = null;

	/// <summary>Moves a shape. Answers why it could not, or null when it did.</summary>
	/// <param name="index">The shape.</param>
	/// <param name="x">Its X.</param>
	/// <param name="y">Its Y.</param>
	public string? Move(int index, int x, int y) => Change(index, shape => (shape.X, shape.Y) = (x, y));

	/// <summary>Adds a shape on the ground and selects it. Answers why it could not, or null when it did.</summary>
	/// <param name="kind">Its index in the theater's library.</param>
	/// <param name="x">Its X.</param>
	/// <param name="y">Its Y.</param>
	public string? Add(short kind, int x, int y) {
		if (WhyNoAdd is { } why) {
			return why;
		}

		Record(Es1OwnZoneEditing.Add(source, kind, x, y), renumbers: true);
		selection.Current = new Es1ZoneShapeSelection(source.OwnZone!.Shapes.Length - 1);
		return null;
	}

	/// <summary>Shows a shape at a position, writing nothing.</summary>
	/// <param name="index">The shape.</param>
	/// <param name="position">The position.</param>
	public void Preview(int index, Vec3i position) =>
		show(Es1OwnZoneEditing.With(Shapes, index, shape => (shape.X, shape.Y) = (position.X, position.Y)), true);

	/// <summary>Shows the shapes where the document has them, which ends a <see cref="Preview"/>.</summary>
	public void CancelPreview() => show(Shapes, true);

	private string? Give() {
		if (source.OwnZone != null) {
			return null;
		}

		if (zones.FreeNumber is not { } number) {
			return "The install has a zone under every number.";
		}

		try {
			Record(Es1OwnZoneEditing.Give(source, number, Archived), renumbers: false);
			return null;
		} catch (Exception ex) when (RecordEditTool.IsRefusal(ex)) {
			return ex.Message;
		}
	}

	private string? Delete(int index) {
		if (WhyFixed is { } why) {
			return why;
		}

		if (index < source.OwnZone!.Shapes.Length) {
			Record(Es1OwnZoneEditing.Delete(source, index), renumbers: true);
		}

		return null;
	}

	private string? Change(int index, Action<Es1ZoneShape> write) {
		if (WhyFixed is { } why) {
			return why;
		}

		if (index < source.OwnZone!.Shapes.Length) {
			Record(Es1OwnZoneEditing.Change(source, index, write), renumbers: false);
		}

		return null;
	}

	private void Record(MsnEdit change, bool renumbers) {
		Follow(renumbers);
		history.Record(new ShapesEdit(this, change, renumbers));
	}

	// Brings the scene in line with the document. A selected shape's place may be another's once the zone has more or fewer.
	private void Follow(bool renumbers) {
		if (renumbers && selection.Current is Es1ZoneShapeSelection) {
			selection.Current = null;
		}

		show(Shapes, false);
		sync.Sync();
	}

	private sealed record ShapesEdit(Es1ZoneShapeEditor Editor, MsnEdit Change, bool Renumbers) : IEditorEdit {
		public void Undo() {
			Editor.Source.Undo(Change);
			Editor.Follow(Renumbers);
		}

		public void Redo() {
			Editor.Source.Redo(Change);
			Editor.Follow(Renumbers);
		}
	}

	private Es1MissionDocument Source => source;
}

/// <summary>
/// The moves of all that ES1's move handles drag: the zone's shapes through <see cref="Es1ZoneShapeEditor"/>, and the rest through
/// <see cref="Es1PointMover"/>. A shape stays on the ground, at height 0, as every retail one is
/// (docs/es1/formats/zone-terrain.md#the-retail-files).
/// </summary>
/// <param name="points">What moves the rest.</param>
/// <param name="shapes">What moves the shapes.</param>
/// <param name="standing">Where a shape stands in the scene, a drag's preview included, or null for one the zone does not have.</param>
internal sealed class Es1GizmoMover(IPointMover points, Es1ZoneShapeEditor shapes, Func<int, Vec3i?> standing) : IPointMover {
	/// <inheritdoc/>
	public IReadOnlyList<MoveTarget> TargetsOf(EditorSelection? selection) =>
		selection is Es1ZoneShapeSelection { Index: var index }
			? shapes.WhyFixed == null && standing(index) != null ? [new Es1ZoneShapeTarget(index)] : []
			: points.TargetsOf(selection);

	/// <inheritdoc/>
	public bool HasOwnHeight(MoveTarget target) => target is not Es1ZoneShapeTarget && points.HasOwnHeight(target);

	/// <inheritdoc/>
	public Vec3i PositionOf(MoveTarget target) => target is Es1ZoneShapeTarget shape ? standing(shape.Index) ?? default : points.PositionOf(target);

	/// <inheritdoc/>
	public Vector3 HandleOrigin(MoveTarget target) =>
		target is Es1ZoneShapeTarget ? WorldScale.ToRender(PositionOf(target)) : points.HandleOrigin(target);

	/// <inheritdoc/>
	public Vec3i Standing(MoveTarget target, int x, int y, int z) =>
		target is Es1ZoneShapeTarget ? new Vec3i(x, y, 0) : points.Standing(target, x, y, z);

	/// <inheritdoc/>
	public void Preview(MoveTarget target, Vec3i position) {
		if (target is Es1ZoneShapeTarget shape) {
			shapes.Preview(shape.Index, position);
		} else {
			points.Preview(target, position);
		}
	}

	/// <inheritdoc/>
	public void Cancel(MoveTarget target, Vec3i before) {
		if (target is Es1ZoneShapeTarget) {
			shapes.CancelPreview();
		} else {
			points.Cancel(target, before);
		}
	}

	/// <inheritdoc/>
	public void Commit(MoveTarget target, Vec3i before, int x, int y, int z) {
		if (target is Es1ZoneShapeTarget shape) {
			shapes.Move(shape.Index, x, y);
		} else {
			points.Commit(target, before, x, y, z);
		}
	}
}
