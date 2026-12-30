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

/// <summary>
/// The "Zone Shapes" tab of the "Toolbox": the shapes of the mission's theater, added to its own zone. A mission without one is
/// offered one here.
/// </summary>
/// <param name="mission">The open mission.</param>
internal sealed class Es1ZoneShapeTab(Func<Es1EditorMission> mission) : UnitTab("Zone Shapes") {
	/// <inheritdoc/>
	public override IReadOnlyList<UnitEntry> Entries => mission().ZoneShapeKinds.Select(kind => new UnitEntry(kind.Index, kind.Label)).ToList();

	/// <inheritdoc/>
	public override bool Joins => false;

	/// <inheritdoc/>
	public override bool HasTeam => false;

	/// <inheritdoc/>
	public override string? WhyNoAdd =>
		mission().ZoneShapes.WhyFixed != null ? "Shapes can be added once the mission has its own zone." : mission().ZoneShapes.WhyNoAdd;

	/// <inheritdoc/>
	public override void DrawControls() {
		if (Es1ZoneShapeView.DrawGive(mission().ZoneShapes)) {
			ImGui.Separator();
		}
	}

	/// <summary>Nothing: a shape is in no group.</summary>
	/// <param name="group"><inheritdoc cref="UnitTab.WhyNotJoin" path="/param[@name='group']/node()"/></param>
	public override string? WhyNotJoin(short group) => "A zone's shapes are in no group.";

	/// <inheritdoc/>
	public override string? Add(int typeIndex, Team team, int x, int y, short? group) => mission().ZoneShapes.Add((short)typeIndex, x, y);

	/// <inheritdoc/>
	public override IReadOnlyList<Ghost> BuildGhosts(int typeIndex, Team team) => [new Ghost(new Es1ZoneShapeGhost((short)typeIndex), 0)];

	/// <inheritdoc/>
	public override void StandGhosts(int typeIndex, IReadOnlyList<Ghost> ghosts, Vec3i at) {
		foreach (var ghost in ghosts) {
			ghost.Object.Stand(new Vec3i(at.X, at.Y, 0), 0);
		}
	}
}

/// <summary>The "Properties" of one of the zone's shapes: its kind, position and heading, and its delete.</summary>
/// <param name="editor">Makes the edits.</param>
/// <param name="scene">The scene, whose shapes a drag's preview moves.</param>
/// <param name="kinds">The theater's shapes.</param>
/// <param name="fields">The fields of the position.</param>
internal sealed class Es1ZoneShapeView(Es1ZoneShapeEditor editor, Func<Es1ZoneScene> scene, Func<IReadOnlyList<Es1ZoneShapeKind>> kinds,
		PointFields fields) {
	private const int Turn = 0x10000;

	/// <summary>
	/// Offers the mission its own zone when it has none, with why. Answers whether it did.
	/// </summary>
	/// <param name="editor">Gives it one.</param>
	public static bool DrawGive(Es1ZoneShapeEditor editor) {
		if (editor.WhyFixed is not { } why) {
			return false;
		}

		EditorText.Wrapped($"{why} The mission's own zone starts as a copy that only this mission uses.");
		if (ImGui.Button("Give the mission its own zone")) {
			editor.RequestOwnZone();
		}

		// The Delete key asks for a delete where the button cannot.
		EditorText.Reason(editor.Failure, "Not changed: ");
		EditorText.Note("The original game cannot play a mission that has its own zone.");
		return true;
	}

	/// <summary>Draws a shape's view.</summary>
	/// <param name="index">The shape.</param>
	public void Draw(int index) {
		var shape = scene().Shapes[index];
		ImGui.Text("Zone shape");
		bool given = !DrawGive(editor);
		ImGui.Separator();
		ImGui.BeginDisabled(!given);
		DrawKind(index, shape.ShapeIndex);
		if (fields.Draw(new ZoneShapeSelection(index), new Vec3i(shape.Frame.X, shape.Frame.Y, shape.Frame.Z), withZ: false, enabled: given) is { } typed) {
			editor.RequestMove(index, typed);
		}

		DrawHeading(index);
		if (ImGui.Button("Delete")) {
			editor.RequestDelete(index);
		}

		ImGui.EndDisabled();
	}

	private void DrawKind(int index, int current) {
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Shape:");
		ImGui.SameLine();
		ImGui.SetNextItemWidth(-1f);
		var offered = kinds();
		if (EditorText.BeginCombo("##kind", offered.FirstOrDefault(kind => kind.Index == current)?.Label ?? $"Shape {current}")) {
			foreach (var kind in offered) {
				if (ImGui.Selectable(kind.Label, kind.Index == current) && kind.Index != current) {
					editor.RequestKind(index, kind.Index);
				}
			}

			ImGui.EndCombo();
		}
	}

	// The heading in 32nds of a turn: a list of them, and a step either way, which goes to the next 32nd from one between two.
	private void DrawHeading(int index) {
		int heading = editor.Shapes[index].Angles[2] & (Turn - 1);
		const int step = Es1OwnZoneEditing.HeadingStep;
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Heading:");
		ImGui.SameLine();
		if (ImGui.Button("-##turn")) {
			editor.RequestHeading(index, ((heading + step - 1) / step - 1) * step);
		}

		ImGui.SameLine();
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(110f));
		if (EditorText.BeginCombo("##heading", Degrees(heading))) {
			for (int choice = 0; choice < Turn; choice += step) {
				if (ImGui.Selectable(Degrees(choice), choice == heading) && choice != heading) {
					editor.RequestHeading(index, choice);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.SameLine();
		if (ImGui.Button("+##turn")) {
			editor.RequestHeading(index, (heading / step + 1) * step);
		}
	}

	private static string Degrees(int heading) => $"{heading * 360f / Turn:0.##} deg";
}
