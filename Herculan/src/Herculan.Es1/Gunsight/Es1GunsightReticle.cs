using Herculan.Engine.Numerics;
using Herculan.Es1.View;

namespace Herculan.Es1.Gunsight;

/// <summary>
/// A gunsight child that also holds the reticle's arm lengths and center, <c>GunsightChild_CtorWithFields</c>
/// (<c>ES1DBSIM 00033ed8</c>). The target box reads the outer arm length as its corners' length, and the click surface
/// keeps the cursor in the center (docs/es1/simulation/cockpit-gunsight-hud.md#the-reticle).
/// </summary>
public abstract class Es1GunsightFieldChild : Es1GunsightChild {
	protected Es1GunsightFieldChild(Es1Cockpit cockpit, Es1Rect rect) : base(cockpit, rect) {
	}

	/// <summary><c>+0x14</c>, the inner end of the reticle's arms.</summary>
	public int Inner { get; set; } = 3;

	/// <summary><c>+0x18</c>, their outer end, and the target box's corners' length.</summary>
	public int Outer { get; set; } = 6;

	/// <summary><c>+0x1c</c>, the <i>x</i> of the reticle's center, or of the cursor.</summary>
	public int CenterX { get; set; } = 0xa0;

	/// <summary><c>+0x20</c>, its <i>y</i>.</summary>
	public int CenterY { get; set; } = 0x3a;
}

/// <summary>
/// The reticle, <c>Gunsight_Reticle_Ctor</c> (<c>00033f1c</c>): a cross of four lines with a gap at its middle
/// (docs/es1/simulation/cockpit-gunsight-hud.md#the-reticle).
/// </summary>
public sealed class Es1GunsightReticle : Es1GunsightFieldChild {
	/// <summary>The pen's color.</summary>
	public const byte Color = 0x38;

	public Es1GunsightReticle(Es1Cockpit cockpit, Es1Rect rect) : base(cockpit, rect) {
	}

	/// <summary>
	/// <c>Gunsight_ReticlePaint</c> (<c>00033f64</c>), in the canvas push: four arms about the center, each from
	/// <see cref="Es1GunsightFieldChild.Inner"/> to <see cref="Es1GunsightFieldChild.Outer"/> pixels out.
	/// </summary>
	public override void Paint() {
		var canvas = Cockpit.PushCanvasContext();
		canvas.DrawLine(CenterX + Inner, CenterY, CenterX + Outer, CenterY, Color);
		canvas.DrawLine(CenterX - Outer, CenterY, CenterX - Inner, CenterY, Color);
		canvas.DrawLine(CenterX, CenterY - Outer, CenterX, CenterY - Inner, Color);
		canvas.DrawLine(CenterX, CenterY + Inner, CenterX, CenterY + Outer, Color);
	}
}

/// <summary>
/// The target box, <c>Gunsight_TargetIndicator_Ctor</c> (<c>0003403c</c>): four corners around the gunsight's
/// selection, read from the state block the builder points it at
/// (docs/es1/simulation/cockpit-gunsight-hud.md#the-target-box).
/// </summary>
public class Es1GunsightTargetIndicator : Es1GunsightFieldChild {
	/// <summary>The box's height is held between these, in rows.</summary>
	public const int MinHeight = 25, MaxHeight = 75;

	/// <summary>The colors by the target's side: 1 for side 0, <see cref="OtherSideColor"/> for any other.</summary>
	public const byte SideZeroColor = 1, OtherSideColor = 0x35;

	/// <summary>The least view depth either point may have, the main camera's near plane.</summary>
	public const int NearDepth = Es1Camera.NearPlane;

	public Es1GunsightTargetIndicator(Es1Cockpit cockpit, Es1Rect rect) : base(cockpit, rect) {
	}

	/// <summary><c>+0x24</c>, the gunsight's state block.</summary>
	public Es1GunsightState? State { get; set; }

	/// <summary><c>+0x28</c>–<c>+0x34</c>, the box as the paint last placed it.</summary>
	public Es1Rect Box { get; protected set; }

	/// <summary>
	/// <c>Gunsight_TargetIndicatorPaint</c> (<c>000340c0</c>): while the gunsight has a selection, places the box
	/// by projecting two points above the target through the installed view (<see cref="Es1ViewProjection"/>) and draws
	/// its corners in the side's color through the scene's render context, as L-shaped lines without lock and filled
	/// triangles with it (docs/es1/simulation/cockpit-gunsight-hud.md#the-target-box).
	///
	/// <para>The identity model transform retail installs around the projection, saving and putting back the one installed,
	/// and the pen and brush it saves and restores, are this port's arguments rather than state. With no view installed yet,
	/// before the first 3D pass, or a target with no group, whose side retail reads through, it draws nothing: engine
	/// guards.</para>
	/// </summary>
	public override void Paint() {
		if (Cockpit.Projection is { } view && Paint(Cockpit.SceneCanvas(), view) is { } box) {
			Box = box;
		}
	}

	/// <summary>
	/// <see cref="Paint()"/> through <paramref name="scene"/> and <paramref name="view"/> in place of the scene's render
	/// context and the installed view, leaving <see cref="Box"/> as it is: <b>this engine's own</b> use, the canvas's side
	/// panels drawing the forward view's box (<see cref="Es1Gunsight.PaintTargetBoxBeside"/>).
	/// </summary>
	/// <param name="scene">The render context the corners are drawn through.</param>
	/// <param name="view">The view the two points are projected through.</param>
	/// <returns>The box as placed, or <see langword="null"/> when nothing is drawn.</returns>
	internal Es1Rect? Paint(Es1SceneCanvas scene, Es1ViewProjection view) {
		if (State is not { Selection: { } target, SelectionArmed: true } block || target.Group is not { } group) {
			return null;
		}

		int r = block.SelectionRadius;
		var p = block.SelectionPosition;
		int low = p.Z - (r >> 1);
		var first = view.ModelToView(new Vec3i(p.X, p.Y, low));
		var second = view.ModelToView(new Vec3i(p.X, p.Y, low + r * 2));
		if (first.Y < NearDepth || second.Y < NearDepth) {
			return null;
		}

		var lower = view.ProjectToScreen(Es1ViewProjection.PerspectiveDivide(first));
		var upper = view.ProjectToScreen(Es1ViewProjection.PerspectiveDivide(second));
		int lowerRow = lower.Y, upperRow = upper.Y;
		int h = Math.Abs(lowerRow - upperRow);
		if (h < MinHeight) {
			int d = (short)((MinHeight - h) >> 1);
			upperRow -= d;
			lowerRow += d;
			h = MinHeight;
		} else if (h > MaxHeight) {
			int d = (short)((h - MaxHeight) >> 1);
			upperRow += d;
			lowerRow -= d;
			h = MaxHeight;
		}

		var box = new Es1Rect(upper.X - (h >> 1), upperRow, upper.X + (h >> 1), lowerRow);
		var (x0, y0, x1, y1) = (box.X0, box.Y0, box.X1, box.Y1);
		int across = CornerLength(x1 - x0), down = CornerLength(y1 - y0);
		byte color = group.Side == 0 ? SideZeroColor : OtherSideColor;
		if (!block.LockLamp) {
			scene.DrawLine(x0, y0, x0, y0 + down, color);
			scene.DrawLine(x0, y0, x0 + across, y0, color);
			scene.DrawLine(x1 - across, y0, x1, y0, color);
			scene.DrawLine(x1, y0, x1, y0 + down, color);
			scene.DrawLine(x1, y1 - down, x1, y1, color);
			scene.DrawLine(x1 - across, y1, x1, y1, color);
			scene.DrawLine(x0, y1 - down, x0, y1, color);
			scene.DrawLine(x0, y1, x0 + across, y1, color);
		} else {
			scene.FillPolygon([(x0, y0 + down), (x0 + across, y0), (x0 + across, y0 + down)], color);
			scene.FillPolygon([(x1 - across, y0 + down), (x1 - across, y0), (x1, y0 + down)], color);
			scene.FillPolygon([(x1 - across, y1), (x1 - across, y1 - down), (x1, y1 - down)], color);
			scene.FillPolygon([(x0, y1 - down), (x0 + across, y1 - down), (x0 + across, y1)], color);
		}

		return box;

		// A side's corner length: Outer when the side is longer than that, half the side otherwise.
		int CornerLength(int side) => side <= Outer ? side >> 1 : Outer;
	}
}

/// <summary>
/// The unused child, <c>Gunsight_UnusedChild_Ctor</c> (<c>00034710</c>): a target box whose paint,
/// <c>Gunsight_UnusedChild_Paint</c> (<c>00034755</c>), draws nothing
/// (docs/es1/simulation/cockpit-gunsight-hud.md#what-the-box-is-drawn-through).
/// </summary>
public sealed class Es1GunsightUnusedChild : Es1GunsightTargetIndicator {
	public Es1GunsightUnusedChild(Es1Cockpit cockpit, Es1Rect rect) : base(cockpit, rect) {
	}

	/// <summary><c>Gunsight_UnusedChild_Paint</c>: nothing.</summary>
	public override void Paint() {
	}
}
