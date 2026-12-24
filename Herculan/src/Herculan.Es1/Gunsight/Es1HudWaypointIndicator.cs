using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es1.Panels;
using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Gunsight;

/// <summary>
/// The waypoint indicator, <c>HudWaypointIndicator_Ctor</c> (<c>ES1DBSIM 0003475c</c>): a rotation indicator over the
/// heading tape's rect, whose paint marks the next waypoint of the machine's route on the tape or at its end and
/// captions it (docs/es1/simulation/cockpit-gunsight-hud.md#the-waypoint-indicator).
/// </summary>
public sealed class Es1HudWaypointIndicator : Es1HudRotationIndicator {
	/// <summary>The errors that put the marker off the tape: <see cref="OffRight"/> from the first to <c>0x7fff</c>, <see cref="OffLeft"/> from <c>0x8000</c> to the second.</summary>
	public const int RightFrom = 0xe39, LeftTo = 0xf1c7;

	/// <summary>How far past the tape's end the expansion's marker stands for a waypoint off it, <c>ES1XDBSIM 000b88c4</c>; the base game's stands at the end.</summary>
	public const int ExpansionEndGap = 2;

	/// <summary>The marker's brush colour.</summary>
	public const byte MarkerColor = 1;

	/// <summary>The rotation indicator, and a caption centered in the rect and 6 pixels lower.</summary>
	/// <param name="cockpit">The cockpit.</param>
	/// <param name="banks">The gunsight's bitmap banks.</param>
	/// <param name="rect">The indicator's rectangle.</param>
	/// <param name="font">The caption's font, <c>ColorSchemePanels</c>' <c>cpgreen</c>, or null.</param>
	public Es1HudWaypointIndicator(Es1Cockpit cockpit, Es1GunsightBanks banks, Es1Rect rect, HudFont? font)
			: base(cockpit, banks, rect) {
		Caption = new Es1Label(font);
		Caption.SetRect(Es1Label.Centered, rect, 0, 6);
	}

	/// <summary><c>+0x3c</c>, the waypoint's point, its <i>x</i> and <i>y</i>.</summary>
	public (int X, int Y) Point { get; private set; }

	/// <summary><c>+0x45</c>, the waypoint's distance from the machine, in world units and then, once the caption is set, in meters.</summary>
	public int Distance { get; private set; }

	/// <summary><c>+0x49</c>, the waypoint off to the left.</summary>
	public bool OffLeft { get; private set; }

	/// <summary><c>+0x4a</c>, the waypoint off to the right.</summary>
	public bool OffRight { get; private set; }

	/// <summary><c>+0x4b</c>, the caption.</summary>
	public Es1Label Caption { get; }

	/// <summary>The caption's text as the last paint set it; null before one has.</summary>
	public string? CaptionText { get; private set; }

	/// <summary><c>HudWaypointIndicator_ShiftLimits</c> (<c>000347e8</c>), the add-delta slot: the delta added to both limits.</summary>
	public override void AddDelta(short delta) => ShiftLimits(delta);

	/// <summary>
	/// The marker's three points: on the tape at the bearing in <see cref="Es1HudSlideBar.Value"/>, or at the end the
	/// waypoint lies past. The expansion's two end markers stand <see cref="ExpansionEndGap"/> further out
	/// (docs/es1/simulation/cockpit-gunsight-hud.md#the-expansions-gunsight).
	/// </summary>
	/// <returns>The three points.</returns>
	public (int X, int Y)[] Marker() {
		int gap = Cockpit.Globals.Build.IsExpansion ? ExpansionEndGap : 0;
		if (OffLeft) {
			int left = Rect.X0 - gap;
			return [(left, Rect.Y0 + 6), (left, Rect.Y0 + 10), (left - 2, Rect.Y0 + 8)];
		}

		if (OffRight) {
			int right = Rect.X1 + gap;
			return [(right, Rect.Y0 + 6), (right + 2, Rect.Y0 + 8), (right, Rect.Y0 + 10)];
		}

		int x = Rect.X1 - Map(Value);
		return [(x, Rect.Y0 + 8), (x - 2, Rect.Y0 + 5), (x + 2, Rect.Y0 + 5)];
	}

	/// <summary>
	/// <c>Hud_UpdateWaypointIndicator</c> (<c>00034800</c>), the paint: marks the next waypoint of the machine's route and
	/// captions it with its number and its distance in meters
	/// (docs/es1/simulation/cockpit-gunsight-hud.md#the-waypoint-indicator). Nothing without a machine, a group or a
	/// waypoint after the route's cursor.
	/// </summary>
	public override void Paint() {
		if (Cockpit.Machine is not { Group: { } group } machine) {
			return;
		}

		int n = group.RouteCursor + 1;
		if (group.WaypointAt(n) is not { } waypoint) {
			return;
		}

		Point = (waypoint.X, waypoint.Y);
		Distance = SimMath.FastMagnitude2D(Point.X - machine.Position.X, Point.Y - machine.Position.Y);
		Value = Es1MissionGroup.HeadingToward(machine.Position, new Vec3i(Point.X, Point.Y, 0));
		int error = (ushort)(machine.Heading - Value);
		OffRight = error >= RightFrom && error <= 0x7fff;
		OffLeft = error >= 0x8000 && error <= LeftTo;

		var canvas = Cockpit.PushCanvasContext();
		canvas.FillPolygon(Marker(), MarkerColor);
		Distance = Distance / 1000 * 6;
		CaptionText = "WP " + n + ": " + Distance + " M.";
		Caption.SetText(canvas, CaptionText);
	}
}
