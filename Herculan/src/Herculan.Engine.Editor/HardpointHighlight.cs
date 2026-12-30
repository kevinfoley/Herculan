using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Engine.Platform;
using Herculan.Engine.Render;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// Shows in the 3D view where a HERC's hardpoint is while the pointer is over its row in the Properties panel, or while that
/// row's weapon list is open (<see cref="MachineFitView"/>), the editor's choice. It draws a dot at the hardpoint on the HERC in the scene, labelled
/// with the hardpoint's number as the panel gives it.
///
/// <para>The point is the <c>.GL</c> record's bone, at the rest pose the editor draws the chassis in, moved by the record's
/// mount-point offset (docs/retail/formats/gun-layout-gl.md#record). Every record that draws from the fit slot is marked, an
/// invisibly-mounted one included. A fitted weapon hangs from that point, shifted to one side by its own template, so the dot marks where the hardpoint is rather than where a gun's model sits.</para>
///
/// <para>A point on the far side of the HERC from the camera is drawn as a ring rather than a dot, since the mark is drawn over
/// the HERC whichever side it is on. Nothing is marked for a HERC the view does not draw, nor while the fit being edited is of another chassis than
/// the HERC in the scene, as a random table's option can be.</para>
/// </summary>
public abstract class HardpointHighlight {
	// In pixels on a 100% display (ScaledImGui.Scaled).
	private const float DotRadius = 5f;
	private const float LabelGap = 8f;

	// How far round the HERC, from the side facing the camera, a hardpoint has to be to count as on its far side: the cosine
	// of the angle between the hardpoint's offset from the HERC's upright axis and the camera's. Below zero, so a hardpoint
	// seen edge-on, as from straight above, counts as on the near side.
	private const double FarSideCosine = -0.25;

	private (short Guid, int Chassis, int Slot)? _pointed;

	/// <summary>Marks a hardpoint for this frame; the last one marked in a frame is the one drawn.</summary>
	/// <param name="guid">The herc's row-12 GUID.</param>
	/// <param name="chassis">The <c>MECHS.NAM</c> type of the fit being edited.</param>
	/// <param name="slot">The fit slot, from 0.</param>
	public void Point(short guid, int chassis, int slot) => _pointed = (guid, chassis, slot);

	/// <summary>
	/// Draws this frame's mark into ImGui's background list, under every panel, and clears it. Called after the Properties
	/// panel, which marks it.
	/// </summary>
	/// <param name="camera">The camera the scene was drawn with.</param>
	/// <param name="index">The scene's objects, by the records they stand for.</param>
	/// <param name="shown">Whether the view draws an object.</param>
	public void Draw(Camera camera, MissionIndex index, Func<PlacedObject, bool> shown) {
		if (_pointed is not var (guid, chassis, slot)) {
			return;
		}

		_pointed = null;
		if (index.ObjectOf(new ObjectSelection(MissionSchema.MechRow, guid)) is not { } placed || !shown(placed)) {
			return;
		}

		var project = new ScreenProjection(camera);
		var drawList = ImGui.GetBackgroundDrawList();
		float radius = ScaledImGui.Scaled(DotRadius);
		uint color = OverlayDrawing.Pack(OverlayDrawing.SelectedColor);
		foreach (var point in Points(placed, chassis, slot)) {
			if (project.ToScreen(WorldScale.ToRender(point)) is not { } at) {
				continue;
			}

			bool farSide = FarSide(camera.Position, placed.Position, point);
			if (farSide) {
				drawList.AddCircle(at, radius, color, 0, ScaledImGui.Scaled(2f));
			} else {
				drawList.AddCircleFilled(at, radius + 1f, 0xff000000);
				drawList.AddCircleFilled(at, radius, color);
			}

			OverlayDrawing.Label(drawList, at + new Vector2(ScaledImGui.Scaled(LabelGap), 0f),
				$"Hardpoint {slot + 1}", OverlayDrawing.SelectedColor);
		}
	}

	/// <summary>
	/// Where the hardpoints that draw from a fit slot are on the HERC in the scene, in world units; none when that HERC is of
	/// another chassis.
	/// </summary>
	/// <param name="placed">The HERC in the scene.</param>
	/// <param name="chassis">The chassis of the fit being edited.</param>
	/// <param name="slot">The fit slot.</param>
	protected abstract IEnumerable<Vec3i> Points(PlacedObject placed, int chassis, int slot);

	// Whether <point> is on the far side of a HERC standing at <origin> from a camera at <eye>, measured round the HERC's upright
	// axis at the point's height.
	private static bool FarSide(Vec3i eye, Vec3i origin, Vec3i point) {
		double outX = point.X - origin.X, outY = point.Y - origin.Y;
		double toEyeX = eye.X - origin.X, toEyeY = eye.Y - origin.Y, toEyeZ = eye.Z - point.Z;
		double outLength = Math.Sqrt(outX * outX + outY * outY);
		double eyeLength = Math.Sqrt(toEyeX * toEyeX + toEyeY * toEyeY + toEyeZ * toEyeZ);
		return outLength > 0 && eyeLength > 0 && (outX * toEyeX + outY * toEyeY) / (outLength * eyeLength) < FarSideCosine;
	}
}
