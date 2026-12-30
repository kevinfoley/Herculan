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
		EditorText.Note("Vanilla cannot play a mission that has its own zone.");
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
		if (fields.Draw(new Es1ZoneShapeSelection(index), new Vec3i(shape.Frame.X, shape.Frame.Y, shape.Frame.Z), withZ: false, enabled: given) is { } typed) {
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
