using HercWorks.Core.Data.File.Bnd;
using HercWorks.Core.Data.File.Dgs;
using HercWorks.Core.Data.File.Dyn;
using Herculan.Es1.Panels;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell.Map;

/// <summary>
/// <c>ShellMap_Paint</c> (<c>00009ca7</c>), slot <c>+4</c> of <c>ShellMapVtable</c>, and its steps
/// (docs/es1/shell/map.md#a-paint), each drawn on the display's draw page. Each draw is cut to the map's rect, both
/// edges included, as the viewport's clip mode 1 cuts it. The clear and the grid draw at view points about its centre
/// (<see cref="Centred"/>), the other steps at screen points (<see cref="OnScreen"/>); these canvases, made for each
/// paint, stand for <c>Map_PushContext</c> (<c>00008f65</c>) and <c>Map_PopContext</c> (<c>00008f86</c>).
///
/// <para>The slow paint's waits (<see cref="Es1ShellMap.SlowPaint"/>) spin in retail; here the shell's work stands at
/// each (<see cref="Es1ShellWait"/>), so what is drawn on the visible page so far shows.</para>
/// </summary>
public static class Es1ShellMapPaint {
	/// <summary>The clear's color, <c>0x36</c>.</summary>
	public const byte ClearColor = 0x36;

	/// <summary>The grid's pen, <c>0x37</c>.</summary>
	public const byte GridColor = 0x37;

	/// <summary>The bounds' outline and a side-1 base's pixel, <c>0x35</c>.</summary>
	public const byte BoundsColor = 0x35;

	/// <summary>The nav path's pen and brush, <c>0x38</c>.</summary>
	public const byte PathColor = 0x38;

	/// <summary>The pixel of a base on another side and of a squad slot, <c>0x32</c>.</summary>
	public const byte IconColor = 0x32;

	/// <summary>The callout's frame and pointer, <c>0x3b</c>.</summary>
	public const byte CalloutColor = 0x3b;

	/// <summary>The one entry of the zone's shapes' ramp, the <c>int16</c> <c>0x38</c> at <c>0007e330</c>.</summary>
	public const short ShapeRampColor = 0x38;

	/// <summary>The intro's last state, in which the lines fill the left side and the callout is drawn.</summary>
	private const short LastState = 0x13;

	/// <summary>
	/// <c>ShellMap_Paint</c>: the camera installed (<see cref="Es1ShellMap.InstallCamera"/>), then the clear, the zone's
	/// shapes, the grid and bounds, the nav path, the bases, the nav markers, the squad, the objective lines and the
	/// callout.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="display">The display it draws on.</param>
	public static IEnumerable<Es1ShellWait> Paint(Es1ShellMap map, Es1VideoMemory display) {
		map.InstallCamera();
		var centred = Centred(map, display);
		foreach (var wait in Clear(map, centred)) {
			yield return wait;
		}

		foreach (var wait in PaintShapes(map, display)) {
			yield return wait;
		}

		foreach (var wait in PaintGrid(map, centred)) {
			yield return wait;
		}

		var screen = OnScreen(map, display);
		PaintPath(map, screen);
		PaintBases(map, screen);
		PaintNavMarkers(map, screen);
		PaintSquad(map, screen);
		CurrentLine(map, screen);
		PaintCallout(map, screen);
	}

	/// <summary>
	/// <c>ShellMap_ResetViewAndClear</c> (<c>00009c64</c>) (docs/es1/shell/map.md#the-tick): the camera at the full view,
	/// its pan and the gadgets' rects as they were; <see cref="Clear"/>; and <see cref="Es1ShellMap.RedrawDue"/> set.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="display">The display it draws on.</param>
	public static IEnumerable<Es1ShellWait> ResetViewAndClear(Es1ShellMap map, Es1VideoMemory display) {
		(map.CameraX, map.CameraY, map.Altitude) = map.FullView;
		foreach (var wait in Clear(map, Centred(map, display))) {
			yield return wait;
		}

		map.RedrawDue = true;
	}

	/// <summary>The viewport with its translation flag set: a point is the view point about its centre, <see cref="Es1ShellMap.ViewportCentre"/> its origin.</summary>
	/// <param name="map">The map.</param>
	/// <param name="display">The display it draws on.</param>
	private static Es1PanelCanvas Centred(Es1ShellMap map, Es1VideoMemory display) => new(display, map.Rect, map.ViewportCentre);

	/// <summary>The viewport with its translation flag clear: a point is the screen's.</summary>
	/// <param name="map">The map.</param>
	/// <param name="display">The display it draws on.</param>
	private static Es1PanelCanvas OnScreen(Es1ShellMap map, Es1VideoMemory display) => new(display, map.Rect, (map.Rect.X0, map.Rect.Y0));

	/// <summary>
	/// <c>ShellMap_Clear</c> (<c>0000aa3c</c>) (docs/es1/shell/map.md#a-paint): the whole viewport in
	/// <see cref="ClearColor"/>; in the slow paint, then <see cref="Es1ShellMapBnd.ClearWait"/> ticks.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="canvas">The <see cref="Centred"/> canvas.</param>
	private static IEnumerable<Es1ShellWait> Clear(Es1ShellMap map, Es1PanelCanvas canvas) {
		var (left, top) = map.ViewportCentre;
		canvas.FillRect(left, top, unchecked(left + map.Width), unchecked(top + map.Height), ClearColor);
		if (map.SlowPaint) {
			foreach (var wait in WaitTicks(map, map.Bnd.ClearWait)) {
				yield return wait;
			}
		}
	}

	/// <summary>
	/// <c>ShellMap_PaintShapes</c> (<c>0000aff0</c>) (docs/es1/shell/map.md#the-shapes); in the slow paint, then
	/// <see cref="Es1ShellMapBnd.ShapesWait"/> ticks. An object whose shape index is past the theater's shapes, which
	/// retail reads past its array, is passed over, an engine guard.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="display">The display it draws on.</param>
	private static IEnumerable<Es1ShellWait> PaintShapes(Es1ShellMap map, Es1VideoMemory display) {
		var renderer = new Es1ShellShapes(map, display);
		if (map.DrawShapes) {
			renderer.SetColourRamp(map.Bnd.ShapeRamp, [ShapeRampColor]);
		}

		var screen = OnScreen(map, display);
		foreach (var obj in map.Objects) {
			if (map.Shapes is not { } shapes || obj.ShapeIndex < 0 || obj.ShapeIndex >= shapes.Count) {
				continue;
			}

			var shape = shapes[obj.ShapeIndex];
			if (!map.DrawShapes) {
				PaintObjectBitmap(map, screen, obj, shape);
				continue;
			}

			var frames = new short[shape.SequenceList?.Length ?? 0];
			if (frames.Length > 0 && shape.SequenceList![0] != 0) {
				frames[0] = 1;
			}

			renderer.RenderObject(shape, obj, frames);
		}

		if (map.SlowPaint) {
			foreach (var wait in WaitTicks(map, map.Bnd.ShapesWait)) {
				yield return wait;
			}
		}
	}

	/// <summary>
	/// <c>ShellMap_PaintShapes</c>' branch for <see cref="Es1ShellMap.DrawShapes"/> clear, which retail's
	/// <c>SHELLMAP.BND</c> never takes (docs/es1/shell/map.md#the-shapes): the object as <c>dba\mapshp</c>'s first bitmap,
	/// turned by its yaw. A missing bitmap, which retail reads through, draws nothing, an engine guard.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="canvas">The <see cref="OnScreen"/> canvas.</param>
	/// <param name="obj">The zone object.</param>
	/// <param name="shape">Its shape, whose radius sizes the bitmap.</param>
	private static void PaintObjectBitmap(Es1ShellMap map, Es1PanelCanvas canvas, Es1MapObject obj, GridShape shape) {
		var images = map.Resources?.ObjectBitmaps?.Images;
		var centre = map.Project(obj.Position);
		int radius = shape.BoundingRadius * 0x5a82 >> 14;
		var corner = map.Project(unchecked(new Es1MapPoint(obj.Position.X - radius, obj.Position.Y + radius, obj.Position.Z)));
		var half = unchecked((X: centre.X - corner.X, Y: centre.Y - corner.Y));
		short yaw = obj.Angles.C;
		var turned = Es1BitmapFill.Rotate2DPoint(half, Es1BitmapFill.Rotation2D(yaw, shell: true));
		Es1BitmapFill.BlitRotatedScaled(canvas, images is { Length: > 0 } ? images[0] : null, yaw,
			unchecked((half.X << 1, half.Y << 1)), 0, unchecked((centre.X - turned.X, centre.Y - turned.Y)), shell: true);
	}

	/// <summary>
	/// <c>ShellMap_PaintGrid</c> (<c>0000ab58</c>) (docs/es1/shell/map.md#a-paint): the grid, its spacing kept in
	/// <see cref="Es1ShellMap.GridStep"/>, and outside the slow paint the bounds' outline. With a spacing of 0, where
	/// retail divides by 0, no line is drawn, an engine guard.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="canvas">The <see cref="Centred"/> canvas.</param>
	private static IEnumerable<Es1ShellWait> PaintGrid(Es1ShellMap map, Es1PanelCanvas canvas) {
		int spacing = map.Bnd.GridSpacing;
		var origin = map.ViewPoint(default);
		var far = map.ViewPoint(new Es1MapPoint(spacing, spacing, 0));
		int step = unchecked(far.X - origin.X);
		map.GridStep = step < 0 ? unchecked(-step) : step;

		int s = map.GridStep;
		var (left, top) = map.ViewportCentre;
		if (s != 0) {
			unchecked {
				int x = origin.X - ((origin.X - left) / s + 1) * s;
				int y = origin.Y - ((origin.Y - top) / s + 1) * s;
				for (; x < -left; x += s) {
					canvas.DrawLine(x, -top, x, top, GridColor);
					foreach (var wait in GridLineWait(map)) {
						yield return wait;
					}
				}

				for (; y < -top; y += s) {
					canvas.DrawLine(-left, y, left, y, GridColor);
					foreach (var wait in GridLineWait(map)) {
						yield return wait;
					}
				}
			}
		}

		if (!map.SlowPaint) {
			var low = map.ViewPoint(new Es1MapPoint(map.MinX, map.MinY, 0));
			var high = map.ViewPoint(new Es1MapPoint(map.MaxX, map.MaxY, 0));
			canvas.OutlineRect(low.X, low.Y, high.X, high.Y, BoundsColor);
		}

		static IEnumerable<Es1ShellWait> GridLineWait(Es1ShellMap map) =>
			map.SlowPaint ? WaitTicks(map, map.Bnd.GridLineWait) : [];
	}

	/// <summary>
	/// <c>ShellMap_PaintPath</c> (<c>0000b4ec</c>) (docs/es1/shell/map.md#the-path): the pen's leg while
	/// <see cref="Es1ShellMap.RevealedPath"/> is not the waypoint count, then the whole path. A revealed count past the
	/// path's refs, which retail reads past them, takes the point of ref −1, an engine guard.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="canvas">The <see cref="OnScreen"/> canvas.</param>
	private static void PaintPath(Es1ShellMap map, Es1PanelCanvas canvas) {
		if (map.NavPath is not { } path || map.RevealedPath == 0) {
			return;
		}

		if (map.RevealedPath != (ushort)path.Length) {
			int last = map.RevealedPath - 1;
			var from = map.Project(map.PointAt(last < path.Length ? path[last] : -1));
			var pen = map.Project(new Es1MapPoint(map.CameraX, map.CameraY, 0));
			canvas.DrawLine(from.X, from.Y, pen.X, pen.Y, PathColor);
			int radius = map.Bnd.PenRadius;
			canvas.DrawEllipse(unchecked(new Es1Rect(pen.X - radius, pen.Y - radius, pen.X + radius, pen.Y + radius)), PathColor, outline: false);
			return;
		}

		var previous = map.Project(map.PointAt(path.Length > 0 ? path[0] : -1));
		for (int i = 1; i < path.Length && i < map.RevealedPath; i++) {
			var next = map.Project(map.PointAt(path[i]));
			canvas.DrawLine(previous.X, previous.Y, next.X, next.Y, PathColor);
			previous = next;
		}
	}

	/// <summary>
	/// <c>ShellMap_PaintBases</c> (<c>0000b840</c>, <c>ES1XGO 0000c630</c>) (docs/es1/shell/map.md#the-icons). Side 1's
	/// bases are left out while <see cref="Es1ShellMap.HidesSide1Bases"/> is set. The expansion takes its two colors from
	/// <see cref="Es1ShellMapBnd.Side1BaseColor"/> and <see cref="Es1ShellMapBnd.BaseColor"/>.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="canvas">The <see cref="OnScreen"/> canvas.</param>
	private static void PaintBases(Es1ShellMap map, Es1PanelCanvas canvas) {
		var bnd = map.Bnd;
		foreach (var structure in map.Bases) {
			if (structure.Side < 0 || (map.HidesSide1Bases && structure.Side == 1)) {
				continue;
			}

			bool sideOne = structure.Side == 1;
			byte color = bnd.IsExpansion ? unchecked((byte)(sideOne ? bnd.Side1BaseColor : bnd.BaseColor))
				: sideOne ? BoundsColor : IconColor;
			if (structure.Type is 5 or 6 or 8) {
				PaintIcon(map, canvas, Icon(map, sideOne ? bnd.Side1SmallBaseFrame : bnd.SmallBaseFrame), color,
					bnd.SmallBasePixelBelow, bnd.SmallBaseGadgetSize, bnd.SmallBaseWorldSize, map.PointAt(structure.PointRef));
			} else {
				PaintIcon(map, canvas, Icon(map, sideOne ? bnd.Side1BaseFrame : bnd.BaseFrame), color,
					bnd.BasePixelBelow, bnd.BaseGadgetSize, bnd.BaseWorldSize, map.PointAt(structure.PointRef));
			}
		}
	}

	/// <summary>
	/// <c>ShellMap_PaintIcon</c> (<c>0000b9cb</c>, <c>ES1XGO 0000c7b0</c>) (docs/es1/shell/map.md#the-icons): one pixel,
	/// a scaled bitmap (the expansion's box) or the bitmap as it is, by the icon's size <i>z</i> at this altitude. An
	/// altitude of 0, where retail divides by 0, is taken as 1, and a missing frame, which retail reads through, draws no
	/// bitmap, engine guards.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="canvas">What it draws into.</param>
	/// <param name="bitmap">The icon's frame, or null.</param>
	/// <param name="color">The color of the dot, box or outline.</param>
	/// <param name="below">The <i>z</i> below which it is one pixel.</param>
	/// <param name="size">The icon's size.</param>
	/// <param name="worldSize">The icon's size in the world.</param>
	/// <param name="point">The map point.</param>
	private static void PaintIcon(Es1ShellMap map, Es1PanelCanvas canvas, DynamixBitmap? bitmap, byte color, short below,
			short size, int worldSize, Es1MapPoint point) {
		var at = map.Project(point);
		int z = unchecked(worldSize << Es1ShellMap.FocalShift) / (map.Altitude == 0 ? 1 : map.Altitude);
		if (z < below) {
			canvas.Plot(at.X, at.Y, color);
		} else if (bitmap == null) {
			return;
		} else if (z < bitmap.Rows) {
			int half = z >> 1;
			if (map.Bnd.IsExpansion) {
				var (left, top) = (at.X - half, at.Y - half);
				canvas.FillRect(left, top, left + z, top + z, unchecked((byte)map.Bnd.IconBoxFill));
				canvas.OutlineRect(left, top, left + z, top + z, color);
				return;
			}

			canvas.BlitScaled(bitmap, z, z, 0, at.X - half, at.Y - half, shell: true);
		} else {
			canvas.Blit(bitmap, at.X - (size >> 1), at.Y - (size >> 1));
		}
	}

	/// <summary>
	/// <c>ShellMap_PaintNavMarkers</c> (<c>0000bb1c</c>) (docs/es1/shell/map.md#the-icons): the numbered markers on the
	/// path's points after the first, <see cref="Es1ShellMap.RevealedMarkers"/> of them.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="canvas">The <see cref="OnScreen"/> canvas.</param>
	private static void PaintNavMarkers(Es1ShellMap map, Es1PanelCanvas canvas) {
		if (map.NavPath is not { } path || map.RevealedMarkers == 0) {
			return;
		}

		var bnd = map.Bnd;
		int count = Math.Min(path.Length - 1, bnd.LastMarkerFrame - bnd.FirstMarkerFrame + 1);
		for (int i = 0; i < count && i < map.RevealedMarkers; i++) {
			var at = map.Project(map.PointAt(path[i + 1]));
			int half = bnd.MarkerSize >> 1;
			canvas.Blit(Icon(map, bnd.FirstMarkerFrame + i), at.X - half, at.Y - half);
		}
	}

	/// <summary>
	/// <c>ShellMap_PaintSquad</c> (<c>0000bc47</c>) (docs/es1/shell/map.md#the-icons): the first
	/// <see cref="Es1ShellMap.RevealedSquad"/> slots with a member, ref 0 as the player's icon.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="canvas">The <see cref="OnScreen"/> canvas.</param>
	private static void PaintSquad(Es1ShellMap map, Es1PanelCanvas canvas) {
		if (map.RevealedSquad == 0 || map.Squad is not { } squad) {
			return;
		}

		var bnd = map.Bnd;
		int shown = 0;
		for (int slot = 0; slot < Es1ShellMap.SquadSlots && shown < map.RevealedSquad; slot++) {
			short member = squad.MemberRefs[slot];
			if (member == -1) {
				continue;
			}

			var frame = Icon(map, member == 0 ? bnd.PlayerFrame : bnd.SquadmateFrame);
			PaintIcon(map, canvas, frame, IconColor, bnd.SquadPixelBelow, bnd.SquadGadgetSize, bnd.SquadWorldSize,
				map.SquadPositions[slot]);
			shown++;
		}
	}

	/// <summary>
	/// <c>ShellMap_CurrentLine</c> (<c>0000bd83</c>) (docs/es1/shell/map.md#the-lines). Retail's last loop writes past the
	/// objective labels; here a line past the last label is passed over, an engine guard.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="canvas">The <see cref="OnScreen"/> canvas.</param>
	private static void CurrentLine(Es1ShellMap map, Es1PanelCanvas canvas) {
		var lines = map.ObjectiveLines;
		switch (map.IntroState) {
			case 7 or 0xd:
				if (map.IntroLine < lines.Count) {
					string line = lines[map.IntroLine];
					if (line.Length != 0) {
						map.KeptLine = line;
					} else {
						line = map.KeptLine ?? "";
					}

					map.TopLabel.SetText(canvas, line);
				}

				break;
			case 0xe:
				bool showing = map.IntroLine < lines.Count && lines[map.IntroLine].Length != 0;
				map.TopLabel.SetText(canvas, showing ? "" : map.KeptLine ?? "");
				break;
			case LastState:
				int label = 0;
				foreach (string text in lines) {
					if (text.Length != 0 && label < map.ObjectiveLabels.Count) {
						map.ObjectiveLabels[label++].SetText(canvas, text);
					}
				}

				break;
		}
	}

	/// <summary>
	/// <c>ShellMap_PaintCallout</c> (<c>0000bf1b</c>) (docs/es1/shell/map.md#picking-a-gadget). A selected index past the
	/// gadgets, which retail reads past its array, draws nothing, an engine guard.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="canvas">The <see cref="OnScreen"/> canvas.</param>
	private static void PaintCallout(Es1ShellMap map, Es1PanelCanvas canvas) {
		if (map.IntroState != LastState || map.SelectedGadget == -1) {
			return;
		}

		if (map.SelectedGadget < 0 || map.SelectedGadget >= map.Gadgets.Count) {
			return;
		}

		var label = map.CalloutLabel;
		label.SetText(canvas, map.Gadgets[map.SelectedGadget].Text);
		canvas.OutlineRect(label.Rect.X0, label.Rect.Y0, label.Rect.X1, label.Rect.Y1, CalloutColor);
		canvas.FillPolygon(map.CalloutPointer, CalloutColor);
	}

	/// <summary>
	/// A frame of <c>dba\icons</c> (<see cref="Es1ShellMapResources.Icons"/>); none without the array or for a frame
	/// past it, which retail reads past its array, an engine guard.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="frame">The frame's number.</param>
	private static DynamixBitmap? Icon(Es1ShellMap map, int frame) =>
		map.Resources?.Icons?.Images is { } images && frame >= 0 && frame < images.Length ? images[frame] : null;

	/// <summary>
	/// A slow-paint wait: until <c>ShellMap_Ticks</c>, an unsigned count, reaches its value now plus the wait's length.
	/// Without the map's resources there is no clock and nothing waits.
	/// </summary>
	/// <param name="map">The map.</param>
	/// <param name="ticks">The wait's length in ticks.</param>
	internal static IEnumerable<Es1ShellWait> WaitTicks(Es1ShellMap map, int ticks) {
		if (map.Resources is not { } clock) {
			yield break;
		}

		uint deadline = unchecked((uint)(clock.Ticks + ticks));
		if ((uint)clock.Ticks < deadline) {
			yield return Es1ShellWait.For(() => (uint)clock.Ticks >= deadline);
		}
	}
}
