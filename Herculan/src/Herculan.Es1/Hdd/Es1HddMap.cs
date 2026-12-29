using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Numerics;
using Herculan.Es1.Mfd;
using Herculan.Es1.Panels;
using Herculan.Es1.Sim;
using Herculan.Es1.View;
using Es1ObjectLimits = HercWorks.Core.Data.File.Msn.Es1.Es1ObjectLimits;

namespace Herculan.Es1.Hdd;

/// <summary>
/// The command screen's map (docs/es1/simulation/hdd-command-screen.md#the-map): the camera looking straight down and
/// its projection, the view's center, scale, grid and pans, the markers, and the paint of the grid, the border, the
/// ground and the markers. Retail keeps all of it in the command screen's own object, whose offsets the members cite;
/// this engine holds it apart from <see cref="Es1HddCommandScreen"/>'s order column, message row and picks, which it
/// reads through <see cref="Screen"/>.
/// </summary>
public sealed class Es1HddMap {
	/// <summary>The markers the constructor builds, and the expansion's.</summary>
	public const int BaseMarkerCount = Es1ObjectLimits.BaseMarkerCap, ExpansionMarkerCount = Es1ObjectLimits.ExpansionMarkerCap;

	/// <summary>The magnifiers' step and the scale's upper limit in the base game, and the lower limit of both builds.</summary>
	public const int BaseZoomStep = 50000, BaseMaxScale = 1000000, MinScale = 50000;

	/// <summary>The steps the expansion splits the zoom's range into, and the least its step may be.</summary>
	public const int ExpansionZoomSteps = 25, ExpansionLeastZoomStep = 5000;

	/// <summary>How far the map's center may be panned from the origin on each axis.</summary>
	public const int PanLimit = 5000000;

	/// <summary>What the constructor grows the mission box by on every edge.</summary>
	public const int BoxMargin = 60000;

	/// <summary>
	/// The world span whose screen span the grid's lines are a sixteenth of: squares of 50000 units, and in the expansion
	/// of 200000.
	/// </summary>
	public const int BaseGridWorldSpan = 800000, ExpansionGridWorldSpan = 3200000;

	/// <summary><c>TSCamera_Ctor</c>'s perspective shift for the map's camera: a focal length of 2⁷ = 128 pixels, and the expansion's 2⁸.</summary>
	public const int BaseFocalShift = 7, ExpansionFocalShift = 8;

	/// <summary>
	/// The first <c>int16</c> of <c>HddMapView_Angles</c> (<c>000b1604</c>), which <c>HddCommandScreen_StaticInit</c>
	/// (<c>000420b0</c>) sets with roll and heading 0: the camera's pitch, straight down.
	/// </summary>
	public const short Pitch = unchecked((short)0xc000);

	/// <summary>The palette indices the map draws in.</summary>
	public const byte MapFill = 0x36, GridColor = 0x37, BorderColor = 0x35, ChosenFrameColor = 0x3c;

	/// <summary>The one palette entry the map's ground takes, <c>Palette_SetRampsToRange</c>({<c>0x38</c>, 1}, 1, 14).</summary>
	public const byte GroundEntry = 0x38;

	private readonly bool _expansion;
	private readonly Es1HddMarker[] _markers;
	private readonly IReadOnlyList<DynamixBitmap>? _icons;
	private Transform3 _cameraFrame, _worldToView;

	/// <summary>
	/// The map's part of <c>HddCommandScreen_Ctor</c> (<c>ES1DBSIM 0003ee58</c>)
	/// (docs/es1/simulation/hdd-command-screen.md#building-it--hddcommandscreen_ctor-0003ee58): the camera, the full zoom-out
	/// scale, the zoom and pan steps and the markers. A viewport under two pixels wide or tall, where retail divides by zero,
	/// takes a width of 1, an engine guard. The expansion's (<c>ES1XDBSIM 00042fc4</c>) differs as
	/// docs/es1/simulation/hdd-command-screen.md#the-expansions-map says.
	/// </summary>
	/// <param name="screen">The command screen the map belongs to.</param>
	/// <param name="viewport">The map viewport.</param>
	internal Es1HddMap(Es1HddCommandScreen screen, Es1Rect viewport) {
		Screen = screen;
		var display = screen.Display;
		_expansion = display.Cockpit.Globals.Build.IsExpansion;
		_markers = new Es1HddMarker[_expansion ? ExpansionMarkerCount : BaseMarkerCount];
		FocalShift = _expansion ? ExpansionFocalShift : BaseFocalShift;
		MapViewport = viewport;
		MapOrigin = (-((MapViewport.X1 - MapViewport.X0) >> 1), -((MapViewport.Y1 - MapViewport.Y0) >> 1));
		var box = display.Cockpit.Globals.MissionBox;
		GrownBox = new Es1MissionBox(box.MinX - BoxMargin, box.MinY - BoxMargin, box.MaxX + BoxMargin, box.MaxY + BoxMargin);
		int byWidth = (((GrownBox.MaxX - GrownBox.MinX) >> 1) << FocalShift) / Math.Max(MapOrigin.X * -2, 1);
		int byHeight = (((GrownBox.MaxY - GrownBox.MinY) >> 1) << FocalShift) / Math.Max(MapOrigin.Y * -2, 1);
		Scale = Math.Max(byWidth, byHeight) << 1;
		(MaxScale, ZoomStep) = _expansion
			? (Scale, Math.Max((Scale - MinScale) / ExpansionZoomSteps, ExpansionLeastZoomStep))
			: (BaseMaxScale, BaseZoomStep);
		RecomputePanStep();

		_icons = display.Resources?.Invoke("dba", "ICONS.DBA") is { } iconBytes
			? new DynamixBitmapArrayTransformer().Parse(iconBytes)?.Images
			: null;
		for (int i = 0; i < _markers.Length; i++) {
			_markers[i] = new Es1HddMarker(screen);
		}

		GridDirty = true;
	}

	/// <summary>The command screen whose map this is, for the chosen unit, the selected squadmate, its pick and the blink phase.</summary>
	public Es1HddCommandScreen Screen { get; }

	/// <summary><c>+0x18</c>, <c>+0x1c</c>, the map's center, the camera's <i>x</i> and <i>y</i>.</summary>
	public int CenterX { get; private set; }

	/// <inheritdoc cref="CenterX"/>
	public int CenterY { get; private set; }

	/// <summary><c>+0x20</c>, the scale, the camera's height: a scale <i>s</i> draws <i>s</i> / 2^<see cref="FocalShift"/> world units to a pixel.</summary>
	public int Scale { get; private set; }

	/// <summary>The camera's perspective shift, <see cref="BaseFocalShift"/> or <see cref="ExpansionFocalShift"/>; its near plane is 2^shift.</summary>
	public int FocalShift { get; }

	/// <summary>The scale the zoom out stops at: <see cref="BaseMaxScale"/>, or the expansion's <c>HddMap_FullScale</c> (<c>ES1XDBSIM 000b8d2c</c>), the scale the map opens at.</summary>
	public int MaxScale { get; }

	/// <summary>The magnifiers' step: <see cref="BaseZoomStep"/>, or the expansion's <c>HddMap_ZoomStep</c> (<c>ES1XDBSIM 000b8d30</c>).</summary>
	public int ZoomStep { get; }

	/// <summary><c>+0x24</c>/<c>+0x28</c>, the world origin's point in the map's context, and <c>+0x2c</c>, the screen span of <see cref="GridWorldSpan"/>.</summary>
	public (int X, int Y) GridOrigin { get; private set; }

	/// <inheritdoc cref="GridOrigin"/>
	public int GridSpan { get; private set; }

	/// <summary><see cref="BaseGridWorldSpan"/> or <see cref="ExpansionGridWorldSpan"/>.</summary>
	private int GridWorldSpan => _expansion ? ExpansionGridWorldSpan : BaseGridWorldSpan;

	/// <summary><c>+0x30</c>, the grid wants recomputing.</summary>
	public bool GridDirty { get; private set; }

	/// <summary><c>+0x31</c>, the markers, <see cref="BaseMarkerCount"/> or <see cref="ExpansionMarkerCount"/>; <see cref="MarkerTotal"/> of them built.</summary>
	public IReadOnlyList<Es1HddMarker> Markers => _markers;

	/// <summary><c>+0x71</c>, the map viewport, in the canvas's coordinates.</summary>
	public Es1Rect MapViewport { get; }

	/// <summary>The map's render context's origin <c>+0x220</c>/<c>+0x224</c>, minus half the viewport.</summary>
	public (int X, int Y) MapOrigin { get; }

	/// <summary><c>+0x109</c>, the markers are built.</summary>
	public bool MarkersBuilt { get; private set; }

	/// <summary><c>+0x10a</c>, the markers built, an <c>int16</c>.</summary>
	public short MarkerTotal { get; private set; }

	/// <summary><c>+0x114</c>, <c>+0x118</c>, the pan offsets added to the cockpit's machine's position for the map's center.</summary>
	public int PanX { get; internal set; }

	/// <inheritdoc cref="PanX"/>
	public int PanY { get; internal set; }

	/// <summary><c>+0x125</c>–<c>+0x12d</c>, the center and the scale the map's last paint used.</summary>
	public (int X, int Y, int Scale) LastView { get; private set; }

	/// <summary><c>+0x145</c>, the pan step, <see cref="RecomputePanStep"/>'s.</summary>
	public int PanStep { get; private set; }

	/// <summary><c>+0x160</c>, the mission box grown by <see cref="BoxMargin"/> on every edge.</summary>
	public Es1MissionBox GrownBox { get; }

	/// <summary><c>+0x170</c>, the map cursor: the last map click as a world point.</summary>
	public Vec3i MapCursor { get; private set; }

	/// <summary><c>HddMarker_Icons</c> (<c>00094870</c>), a global: the frames of <c>DBA\ICONS.DBA</c>; none when the file is missing.</summary>
	public IReadOnlyList<DynamixBitmap>? Icons => _icons;

	/// <summary>The frame of <see cref="Icons"/> at an index, or none.</summary>
	/// <param name="index">The frame's index.</param>
	internal DynamixBitmap? Icon(int index) => _icons != null && index >= 0 && index < _icons.Count ? _icons[index] : null;

	private Es1HddDisplay Display => Screen.Display;

	private Es1Cockpit Cockpit => Display.Cockpit;

	// ---- The view.

	/// <summary>
	/// <c>HddMap_ZoomOut</c> (<c>0003fc70</c>, <c>ES1XDBSIM 00043e54</c>)
	/// (docs/es1/simulation/hdd-command-screen.md#the-map): a step out, unless that passes <see cref="MaxScale"/>.
	/// </summary>
	public void ZoomOut() {
		if (Scale + ZoomStep <= MaxScale) {
			Zoom(ZoomStep);
		}
	}

	/// <summary><c>HddMap_ZoomIn</c> (<c>0003fca4</c>, <c>ES1XDBSIM 00043e8c</c>): a step in, unless that passes <see cref="MinScale"/>.</summary>
	public void ZoomIn() {
		if (Scale - ZoomStep >= MinScale) {
			Zoom(-ZoomStep);
		}
	}

	/// <summary><c>HddMap_PanLeft</c> (<c>0003fcd4</c>): a pan step toward −<i>x</i>, unless the center would pass <see cref="PanLimit"/>.</summary>
	public void PanLeft() {
		if (CenterX - PanStep >= -PanLimit) {
			PanX -= PanStep;
			Screen.MapDirty = true;
		}
	}

	/// <summary><c>HddMap_PanRight</c> (<c>0003fd00</c>): a pan step toward +<i>x</i>, within the same limit.</summary>
	public void PanRight() {
		if (CenterX + PanStep <= PanLimit) {
			PanX += PanStep;
			Screen.MapDirty = true;
		}
	}

	/// <summary><c>HddMap_PanUp</c> (<c>0003fd2c</c>): a pan step toward +<i>y</i>, within the same limit.</summary>
	public void PanUp() {
		if (CenterY + PanStep <= PanLimit) {
			PanY += PanStep;
			Screen.MapDirty = true;
		}
	}

	/// <summary><c>HddMap_PanDown</c> (<c>0003fd58</c>): a pan step toward −<i>y</i>, within the same limit.</summary>
	public void PanDown() {
		if (CenterY - PanStep >= -PanLimit) {
			PanY -= PanStep;
			Screen.MapDirty = true;
		}
	}

	/// <summary>
	/// <c>HddMap_RecomputePanStep</c> (<c>00041994</c>, <c>ES1XDBSIM 00045ca4</c>)
	/// (docs/es1/simulation/hdd-command-screen.md#the-map): the pan step for the current scale. The base game's product wraps
	/// at 32 bits as retail's does. In the expansion a full scale of <see cref="MinScale"/>, where it divides by zero, takes a
	/// range of 1, an engine guard.
	/// </summary>
	public void RecomputePanStep() {
		if (_expansion) {
			int range = MaxScale - MinScale;
			PanStep = unchecked(((Scale - MinScale) >> 8) * 95000) / (range == 0 ? 1 : range) * 256 + 5000;
		} else {
			PanStep = unchecked(((Scale - MinScale) >> 3) * 11875) / 118750 * 8 + 5000;
		}
	}

	/// <summary><c>HddMap_ToViewport</c> (<c>0003fd84</c>): the point plus the viewport's corner and its half-extent.</summary>
	/// <param name="point">The point.</param>
	/// <returns>The point on the canvas.</returns>
	public (int X, int Y) ToViewport((int X, int Y) point) =>
		(point.X + MapViewport.X0 + ((MapViewport.X1 - MapViewport.X0) >> 1),
			point.Y + MapViewport.Y0 + ((MapViewport.Y1 - MapViewport.Y0) >> 1));

	/// <summary><c>HddMap_FromViewport</c> (<c>0003fdc4</c>): the point less the viewport's corner and its half-extent.</summary>
	/// <param name="point">The point.</param>
	/// <returns>The point in the map's context.</returns>
	public (int X, int Y) FromViewport((int X, int Y) point) =>
		(point.X - MapViewport.X0 - ((MapViewport.X1 - MapViewport.X0) >> 1),
			point.Y - MapViewport.Y0 - ((MapViewport.Y1 - MapViewport.Y0) >> 1));

	/// <summary>
	/// <c>HddCommandScreen_InstallMapContext</c> (<c>0003fe04</c>): the map's render context, clipped to the map viewport with
	/// (0, 0) at its center. The context is handed to what draws rather than installed (<see cref="Es1PanelCanvas"/>).
	/// </summary>
	/// <param name="installed">The context installed.</param>
	/// <returns>The map's context.</returns>
	public Es1PanelCanvas InstallMapContext(Es1PanelCanvas installed) {
		var origin = installed.Origin;
		return new Es1PanelCanvas(installed.Display, new Es1Rect(MapViewport.X0 - origin.X, MapViewport.Y0 - origin.Y,
			MapViewport.X1 - origin.X, MapViewport.Y1 - origin.Y), MapOrigin);
	}

	/// <summary>
	/// <c>HddCommandScreen_HitTestMarker</c> (<c>00040410</c>) (docs/es1/simulation/hdd-command-screen.md#the-map): turns a map
	/// click into <see cref="MapCursor"/> and finds the object under it.
	/// </summary>
	/// <param name="point">The point in the map viewport.</param>
	/// <returns>The first live object within five pixels of the point on each axis, or null.</returns>
	public IEs1SimObject? HitTestMarker((int X, int Y) point) {
		InstallCamera();
		var (x, y) = FromViewport(point);
		y = -y;
		MapCursor = ViewToWorld(x, y);
		var corner = ViewToWorld(x - 5, y - 5);
		int reach = MapCursor.X - corner.X;
		foreach (var simObject in Cockpit.Globals.LiveObjects) {
			var p = simObject.Position;
			if (p.X - reach < MapCursor.X && p.Y - reach < MapCursor.Y && MapCursor.X < p.X + reach && MapCursor.Y < p.Y + reach) {
				return simObject;
			}
		}

		return null;
	}

	/// <summary>
	/// <c>HddCommandScreen_IsOnMap</c> (<c>00041bb8</c>) (docs/es1/simulation/hdd-command-screen.md#tabs-step).
	/// </summary>
	/// <param name="point">The point in the world.</param>
	/// <returns>Whether the point shows in the map viewport, edges included.</returns>
	public bool IsOnMap(Vec3i point) {
		InstallCamera();
		var (x, y) = ToViewport(Project(point));
		return MapViewport.Contains(x, y);
	}

	// ---- Drawing.

	/// <summary>
	/// <c>HddCommandScreen_BuildMapMarkers</c> (<c>00040a40</c>)
	/// (docs/es1/simulation/hdd-command-screen.md#building-the-markers): the route's markers, then the objects'.
	///
	/// <para>Engine guards: retail counts past the markers and writes through the pointer after the array, and this engine
	/// stops at the markers there are; it also skips an object with no group or a class-1 object that is not a structure,
	/// which retail reads through. The markers past the count, which retail frees and leaves in the array, stay here
	/// unbuilt.</para>
	///
	/// <para>The expansion's (<c>ES1XDBSIM 00044c14</c>;
	/// docs/es1/simulation/hdd-command-screen.md#the-expansions-markers) walks the pools and adds the route last.</para>
	/// </summary>
	public void BuildMapMarkers() {
		var globals = Cockpit.Globals;
		if (_expansion) {
			AddObjectMarkers(globals.Structures.Live);
			AddObjectMarkers(globals.MechPool);
			AddObjectMarkers(globals.Flyers.Live);
			AddRouteMarkers();
		} else {
			AddRouteMarkers();
			AddObjectMarkers(globals.LiveObjects);
		}

		MarkersBuilt = true;
	}

	/// <summary><see cref="BuildMapMarkers"/>'s route markers.</summary>
	private void AddRouteMarkers() {
		if (Cockpit.Machine?.Group?.Route is not { } route) {
			return;
		}

		int count = Math.Min(route.Length - 1, 9);
		for (int i = 0; i < count && MarkerTotal < _markers.Length; i++) {
			var marker = _markers[MarkerTotal++];
			marker.Frame = (short)i;
			marker.RoutePoint = route[i + 1];
			marker.SetSize(9);
		}
	}

	/// <summary><see cref="BuildMapMarkers"/>'s markers of a list of objects.</summary>
	/// <param name="objects">The objects, in the order their markers are painted.</param>
	private void AddObjectMarkers(IEnumerable<IEs1SimObject> objects) {
		var machine = Cockpit.Machine;
		foreach (var simObject in objects) {
			if (MarkerTotal >= _markers.Length) {
				return;
			}

			if (MarkerFor(simObject, machine) is not { } kind) {
				continue;
			}

			var marker = _markers[MarkerTotal++];
			marker.Frame = kind.Frame;
			marker.Object = simObject;
			marker.Class = simObject.TargetClass;
			marker.SetSize(kind.Size);
			marker.Ranged = kind.Ranged;
			if (kind.Ranged) {
				marker.RangedSize = (short)kind.Size;
				marker.MinimumApparentSize = 0;
				marker.PixelColor = kind.PixelColor;
				marker.ApparentReference = Es1HddMarker.ApparentReferenceSize;
			}
		}
	}

	/// <summary>
	/// <c>HddCommandScreen_DrawMap</c> (<c>00040d4c</c>)
	/// (docs/es1/simulation/hdd-command-screen.md#drawing-the-map): the fill, the grid, the border, the ground, the markers and
	/// the chosen unit's frame. The ground is drawn as a world pass into the map's rect
	/// (<see cref="Es1VideoMemory.DrawWorldView"/>, <see cref="Es1RectScene.HddMapZoneShapes"/>), where retail rasterizes it
	/// into the rect's palette indices (this engine's departure). With no machine, where retail reads through a null pointer,
	/// the center stays where it was, and a grid span of 0 or less, whose loops would never end in retail, draws no grid,
	/// engine guards. The expansion's (<c>ES1XDBSIM 00044f78</c>) frames the chosen unit from the center of its marker
	/// (docs/es1/simulation/hdd-command-screen.md#the-expansions-map).
	/// </summary>
	public void DrawMap() {
		var canvas = Cockpit.PushCanvasContext();
		var map = InstallMapContext(canvas);
		map.FillRect(MapOrigin.X, MapOrigin.Y, -MapOrigin.X, -MapOrigin.Y, MapFill);
		if (Display.Dropout.Dark) {
			return;
		}

		if (Cockpit.Machine is { } machine) {
			CenterX = machine.Position.X + PanX;
			CenterY = machine.Position.Y + PanY;
		}

		if (CenterX != LastView.X || CenterY != LastView.Y || Scale != LastView.Scale) {
			GridDirty = true;
			LastView = (CenterX, CenterY, Scale);
		}

		InstallCamera();
		if (GridDirty) {
			GridOrigin = Project(new Vec3i(0, 0, 0));
			GridSpan = Project(new Vec3i(GridWorldSpan, GridWorldSpan, 0)).X - GridOrigin.X;
			GridDirty = false;
		}

		DrawGrid(map);
		var low = Project(new Vec3i(GrownBox.MinX, GrownBox.MinY, 0));
		var high = Project(new Vec3i(GrownBox.MaxX, GrownBox.MaxY, 0));
		map.OutlineRect(low.X, low.Y, high.X, high.Y, BorderColor);
		canvas.Display.DrawWorldView(map.Rect, new Es1RectView(new Vec3i(CenterX, CenterY, Scale), (Pitch, 0, 0), 1 << FocalShift,
			FocalShift, (-MapOrigin.X, -MapOrigin.Y), map.Rect.X0, Es1RectScene.HddMapZoneShapes));

		Es1HddMarker? chosen = null;
		for (int i = 0; i < MarkerTotal; i++) {
			if (PlaceMarker(map, _markers[i])) {
				chosen = _markers[i];
			}
		}

		if (chosen != null) {
			var (x0, y0) = FromViewport((chosen.Rect.X0, chosen.Rect.Y0));
			var (x1, y1) = FromViewport((chosen.Rect.X1, chosen.Rect.Y1));
			int grow = chosen.DrawnHalfSize;
			if (_expansion) {
				var (halfX, halfY) = chosen.HalfSize;
				map.OutlineRect(x0 + halfX - grow - 2, y0 + halfY - grow - 2, x1 - halfX + grow + 1, y1 - halfY + grow + 1,
					ChosenFrameColor);
			} else {
				map.OutlineRect(x0 - grow, y0 - grow, x1 + grow - 1, y1 + grow - 1, ChosenFrameColor);
			}
		}
	}

	// ---- Internals.

	/// <summary>The marker at an index, unless retail has freed it: past the count once the markers are built.</summary>
	/// <param name="index">The marker's index.</param>
	internal Es1HddMarker? LiveMarker(int index) =>
		index >= 0 && index < _markers.Length && (!MarkersBuilt || index < MarkerTotal) ? _markers[index] : null;

	/// <summary>Builds the camera's frame over the map's center at the scale's height, and its inverse, the world-to-view transform.</summary>
	internal void InstallCamera() {
		_cameraFrame = Transform3.FromEuler(Pitch, 0, 0);
		_cameraFrame.X = CenterX;
		_cameraFrame.Y = CenterY;
		_cameraFrame.Z = Scale;
		_worldToView = _cameraFrame.Inverted();
	}

	/// <summary>
	/// Projects a world point into the map's context, world +<i>y</i> up. A point at depth 0, where retail divides by it, is
	/// taken at depth 1, an engine guard.
	/// </summary>
	/// <param name="point">The point in the world.</param>
	/// <returns>The point in the map's context.</returns>
	internal (int X, int Y) Project(Vec3i point) {
		var view = _worldToView.TransformPoint(point.X, point.Y, point.Z);
		int depth = view.Y == 0 ? 1 : view.Y;
		return (unchecked(view.X << FocalShift) / depth, -(unchecked(view.Z << FocalShift) / depth));
	}

	/// <summary>A magnifier's step: the scale moved and the pan step, grid and map brought up to date.</summary>
	/// <param name="step">What the scale moves by.</param>
	private void Zoom(int step) {
		Scale += step;
		RecomputePanStep();
		GridDirty = true;
		Screen.MapDirty = true;
	}

	/// <summary>The grid's lines (docs/es1/simulation/hdd-command-screen.md#drawing-the-map).</summary>
	/// <param name="map">The map's canvas.</param>
	private void DrawGrid(Es1PanelCanvas map) {
		if (GridSpan <= 0) {
			return;
		}

		int left = MapOrigin.X, right = -MapOrigin.X, top = MapOrigin.Y, bottom = -MapOrigin.Y;
		Lines(GridOrigin.X, left, right, x => map.DrawLine(x, top, x, bottom, GridColor));
		Lines(GridOrigin.Y, top, bottom, y => map.DrawLine(left, y, right, y, GridColor));

		void Lines(int origin, int low, int high, Action<int> draw) {
			int at = origin;
			for (int i = 1; at < high; i++) {
				draw(at);
				at = unchecked(i * GridSpan >> 4) + origin;
			}

			at = origin - (GridSpan >> 4);
			for (int i = -2; low < at; i--) {
				draw(at);
				at = unchecked(i * GridSpan >> 4) + origin;
			}
		}
	}

	/// <summary>
	/// Places and paints one marker (docs/es1/simulation/hdd-command-screen.md#drawing-the-map), with the selected squadmate's
	/// link line and blink.
	///
	/// <para>Retail also places a blinking marker at the last-known point of an object with a flag that every constructor sets
	/// and no store has been found to clear, so this port leaves the case out
	/// (docs/es1/simulation/mfd-scanner.md#the-contacts).</para>
	///
	/// <para>Engine guard: an object with no group is skipped, where retail reads through a null pointer.</para>
	/// </summary>
	/// <param name="map">The map's canvas.</param>
	/// <param name="marker">The marker.</param>
	/// <returns>Whether the marker was placed and its object is the chosen unit.</returns>
	private bool PlaceMarker(Es1PanelCanvas map, Es1HddMarker marker) {
		Vec3i point;
		bool chosen = false;
		var simObject = marker.Object;
		if (simObject == null) {
			point = marker.RoutePoint;
		} else {
			if (simObject.Group is not { } group) {
				return false;
			}

			bool sideZero = group.Side == 0;
			if ((simObject.Immobilized || simObject.Destroyed) && !sideZero) {
				return false;
			}

			if (!simObject.RadarVisible && !(sideZero && group.Action == null)) {
				return false;
			}

			point = simObject.Position;
			chosen = ReferenceEquals(simObject, Screen.ChosenUnit);
		}

		var (x, y) = Project(point);
		var at = ToViewport((x - marker.HalfSize.X, y - marker.HalfSize.Y));
		marker.LastTopLeft = (marker.Rect.X0, marker.Rect.Y0);
		marker.MoveTo(at);
		if (simObject != null && Screen.SelectedSlot != Es1HddCommandScreen.None
				&& ReferenceEquals(simObject, Cockpit.SquadmateMachines[Screen.SelectedSlot])) {
			DrawLinkLine(map, marker);
			if (Screen.PilotSelected && Screen.BlinkPhase) {
				return chosen;
			}
		}

		if (marker.Ranged) {
			marker.Distance = SimMath.FastMagnitude3D(point.X - CenterX, point.Y - CenterY, point.Z - Scale);
		}

		marker.Paint();
		return chosen;
	}

	/// <summary>
	/// Draws the line from the marker's center to the selected squadmate's pick, the current one while it is held, else the
	/// saved one (docs/es1/simulation/hdd-command-screen.md#drawing-the-map). The expansion draws no line to a current unit on
	/// side 1 that is not radar-visible. As in <see cref="PlaceMarker"/>, retail's last-known point case is left out.
	///
	/// <para>Engine guard: a pick whose kind is neither a point nor a unit, or whose unit is missing, draws nothing, where
	/// retail draws to a stale point or reads through a null pointer.</para>
	/// </summary>
	/// <param name="map">The map's canvas.</param>
	/// <param name="marker">The marker.</param>
	private void DrawLinkLine(Es1PanelCanvas map, Es1HddMarker marker) {
		int slot = Screen.SelectedSlot;
		var pick = Screen.Picks[slot];
		int color;
		Vec3i? end;
		if (pick.CurrentHeld) {
			color = Es1Cockpit.SquadSlotColor(slot);
			end = pick.CurrentKind == Es1HddPickRecord.PointKind ? pick.CurrentPoint
				: pick.CurrentKind == Es1HddPickRecord.UnitKind ? pick.CurrentUnit?.Position : null;
			if (_expansion && pick.CurrentKind == Es1HddPickRecord.UnitKind
					&& pick.CurrentUnit is { RadarVisible: false, Group: { } group } && (sbyte)group.Side == 1) {
				return;
			}
		} else if (pick.SavedHeld) {
			color = Es1Cockpit.SquadSlotColor(slot) - 1;
			end = pick.SavedKind == Es1HddPickRecord.PointKind ? pick.SavedPoint
				: pick.SavedKind == Es1HddPickRecord.UnitKind ? pick.SavedUnit?.Position : null;
		} else {
			return;
		}

		if (color == 0 || end is not { } target) {
			return;
		}

		var (x, y) = FromViewport((marker.Rect.X0, marker.Rect.Y0));
		var (ex, ey) = Project(target);
		map.DrawLine(x + marker.HalfSize.X, y + marker.HalfSize.Y, ex, ey, (byte)color);
	}

	/// <summary>
	/// An object's marker (docs/es1/simulation/hdd-command-screen.md#building-the-markers). The expansion's landing craft takes
	/// the armed structures' frames, and its structures have their own colors
	/// (docs/es1/simulation/hdd-command-screen.md#the-expansions-markers).
	/// </summary>
	/// <param name="simObject">The object.</param>
	/// <param name="machine">The cockpit's machine, or null.</param>
	/// <returns>The frame, size, whether it is ranged and the ranged pixel's color, or null for no marker.</returns>
	private (short Frame, int Size, bool Ranged, short PixelColor)? MarkerFor(IEs1SimObject simObject, Es1Mech? machine) {
		switch (simObject.TargetClass) {
			case Es1MfdStatusScreen.HercClass:
				if (ReferenceEquals(simObject, machine)) {
					return (0x12, 7, false, 0);
				}

				if (simObject.Group is not { } group) {
					return null;
				}

				if (group.Side != 0) {
					return (9, 7, false, 0);
				}

				int slot = Cockpit.SquadIndexOf(simObject);
				return ((short)(slot == Es1HddCommandScreen.None ? 0x36 : 0x1b + 9 * slot), 7, false, 0);
			case Es1MfdStatusScreen.FlyerClass:
				return (0x3f, 5, false, 0);
			case Es1MfdStatusScreen.StructureClass:
				if (simObject is not Es1Base { Group: { } baseGroup } structure) {
					return null;
				}

				bool friendly = baseGroup.Side == 0;
				bool armed = structure.Type.Index is Es1Base.FirstRadarType or Es1Base.LastRadarType or Es1Base.ArmedType
					|| _expansion && structure.Type.Index == Es1Base.LandingCraftType;
				short color = _expansion
					? friendly ? (short)1 : armed ? (short)7 : (short)0x35
					: friendly ? (short)0x32 : (short)0x35;
				return armed
					? (friendly ? (short)0x4b : (short)0x49, 7, true, color)
					: (friendly ? (short)0x4a : (short)0x48, 13, true, color);
			default:
				return null;
		}
	}

	/// <summary>A point of the map's context taken back to the world through the camera's frame.</summary>
	/// <param name="x">The point's x on the map.</param>
	/// <param name="y">The point's y on the map.</param>
	/// <returns>The world point.</returns>
	private Vec3i ViewToWorld(int x, int y) =>
		_cameraFrame.TransformPoint(unchecked(x * Scale) >> FocalShift, Scale, unchecked(y * Scale) >> FocalShift);
}
