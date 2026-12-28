using System.Numerics;
using HercWorks.Core.Data.File.Dat.Sim;
using Herculan.Engine.Gl;
using Herculan.Engine.Platform;
using Herculan.Es2.Shell;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// What ES2's File &gt; New mission was asked for: its terrain is either a zone the install has or its own, the other null.
/// </summary>
/// <param name="Name">The mission's name.</param>
/// <param name="Zone">A zone the install has, or null.</param>
/// <param name="OwnZone">The mission's own terrain, or null.</param>
/// <param name="Theater">The theater.</param>
/// <param name="Night">Whether it is played by night.</param>
internal sealed record Es2NewMissionRequest(string Name, ZoneChoice? Zone, ZoneFiles? OwnZone, short Theater, bool Night)
	: NewMissionRequest(Name);

/// <summary>
/// ES2's choices in File &gt; New mission: its terrain, a zone from the ones the install has (<see cref="MissionZones"/>) or
/// its own from a terrain image (<see cref="TerrainImageForm"/>), pictured as its heightmap; a theater
/// (<see cref="TheaterNames"/>); and day or night.
/// </summary>
internal sealed class Es2NewMissionDialog : NewMissionDialog {
	// In pixels on a 100% display (ScaledImGui.Scaled).
	private const float ListHeight = 300f;
	private const float TheaterWidth = 160f;

	private readonly Func<IReadOnlyList<ZoneChoice>> _listZones;
	private readonly Func<IReadOnlyList<string>> _listTheaters;
	private readonly Func<short, GpuTexture?> _heightmap;
	private readonly TerrainImageForm _terrain;
	private IReadOnlyList<ZoneChoice>? _zones;
	private IReadOnlyList<string>? _theaters;
	private int _zone;
	private bool _fromImage;
	private int _theater;
	private bool _night;

	/// <param name="saving">The save path, whose name rules a new mission takes.</param>
	/// <param name="listZones">Lists the zones; called the first time the dialog opens.</param>
	/// <param name="listTheaters">Labels the theaters, in theater order; called the first time the dialog opens.</param>
	/// <param name="heightmap">A zone's heightmap picture (<see cref="ZoneHeightmaps"/>), or null for none.</param>
	/// <param name="terrain">The fields of a terrain of the mission's own.</param>
	public Es2NewMissionDialog(MissionSaving saving, Func<IReadOnlyList<ZoneChoice>> listZones,
			Func<IReadOnlyList<string>> listTheaters, Func<short, GpuTexture?> heightmap, TerrainImageForm terrain) : base(saving) {
		_listZones = listZones;
		_listTheaters = listTheaters;
		_heightmap = heightmap;
		_terrain = terrain;
	}

	/// <inheritdoc/>
	protected override string NameRules =>
		$"Name: up to {SavedMissions.MaxNameLength} letters, digits or _. File > Save writes it into the install as "
		+ $"{MissionFileLaunch.MissionFolder}\\<name>{MissionFileLaunch.MissionExtension}.";

	/// <inheritdoc/>
	protected override bool CanCreate => _fromImage || _zones is { Count: > 0 };

	/// <inheritdoc/>
	protected override void LoadChoices() {
		_zones ??= _listZones();
		_theaters ??= _listTheaters();
	}

	/// <inheritdoc/>
	protected override bool ChoicesMade() {
		if (!_fromImage || _terrain.HasImage) {
			return true;
		}

		_terrain.AskForImage();
		return false;
	}

	/// <inheritdoc/>
	protected override NewMissionRequest Request(string name) => _fromImage
		? new Es2NewMissionRequest(name, null, _terrain.Zone, (short)_theater, _night)
		: new Es2NewMissionRequest(name, _zones![Math.Clamp(_zone, 0, _zones.Count - 1)], null, (short)_theater, _night);

	/// <inheritdoc/>
	protected override void DrawChoices(nint owner) {
		var zones = _zones ?? [];
		ImGui.TextUnformatted("Terrain:");
		if (ImGui.RadioButton("Vanilla zone", !_fromImage)) {
			_fromImage = false;
		}

		ImGui.SameLine();
		if (ImGui.RadioButton("From an image", _fromImage)) {
			_fromImage = true;
		}

		if (_fromImage) {
			_terrain.Draw(owner);
		} else if (zones.Count == 0) {
			ImGui.TextWrapped("The install has no terrain zones.");
		} else if (ImGui.BeginListBox("##zones", new Vector2(-1f, ScaledImGui.Scaled(ListHeight)))) {
			for (int i = 0; i < zones.Count; i++) {
				if (EditorText.WrappedSelectable(zones[i].Label, $"zone{i}", i == _zone)) {
					_zone = i;
				}
			}

			ImGui.EndListBox();
		}

		Spacer();
		var theaters = _theaters ?? [];
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted("Theater:");
		ImGui.SameLine();
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(TheaterWidth));
		if (EditorText.BeginCombo("##theater", _theater < theaters.Count ? theaters[_theater] : $"{_theater}")) {
			for (int i = 0; i < theaters.Count; i++) {
				if (ImGui.Selectable(theaters[i], i == _theater)) {
					_theater = i;
				}
			}

			ImGui.EndCombo();
		}

		ImGui.SameLine();
		if (ImGui.RadioButton("Day", !_night)) {
			_night = false;
		}

		ImGui.SameLine();
		if (ImGui.RadioButton("Night", _night)) {
			_night = true;
		}

		Spacer();
		ImGui.TextWrapped("The mission is the player's HERC alone, with one waypoint to reach.");
	}

	/// <inheritdoc/>
	protected override void DrawPicture() {
		if (_fromImage) {
			_terrain.DrawPicture(ImGui.GetContentRegionAvail().X);
		} else if (_zones is { Count: > 0 } zones) {
			DrawHeightmap(zones[Math.Clamp(_zone, 0, zones.Count - 1)].Zone);
		}
	}

	// The zone's heightmap, fitted into the column's square, and what its shades mean.
	private void DrawHeightmap(short zone) {
		if (_heightmap(zone) is not { } texture) {
			ImGui.TextWrapped($"Zone {zone}'s heightmap could not be read.");
			return;
		}

		float side = ImGui.GetContentRegionAvail().X;
		float scale = side / Math.Max(texture.Width, texture.Height);
		var border = ImGui.GetStyle().Colors[(int)ImGuiCol.Border];
		ImGui.Image((nint)texture.Handle, new Vector2(texture.Width * scale, texture.Height * scale), Vector2.Zero, Vector2.One,
			Vector4.One, border);
		ImGui.TextWrapped("Higher ground is lighter.");
	}
}
