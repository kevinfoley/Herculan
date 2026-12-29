using System.Globalization;
using System.Numerics;
using Herculan.Engine.Content;
using Herculan.Engine.Platform;
using Herculan.Engine.Render;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary>What ES1's File &gt; New mission was asked for.</summary>
/// <param name="Name">The mission's name.</param>
/// <param name="Zone">The zone.</param>
/// <param name="Theater">The theater.</param>
/// <param name="Time">The time of day.</param>
/// <param name="Visibility">The visibility.</param>
internal sealed record Es1NewMissionRequest(string Name, short Zone, short Theater, short Time, short Visibility) : NewMissionRequest(Name);

/// <summary>
/// ES1's choices in File &gt; New mission: one of the install's zones (<see cref="Es1ZoneCatalog"/>), pictured from above, and
/// the theater, time of day and visibility.
/// </summary>
/// <param name="saving"><inheritdoc cref="NewMissionDialog(MissionSaving)" path="/param[@name='saving']/node()"/></param>
/// <param name="zones">The install's zones.</param>
/// <param name="theaterCount">How many theaters the install's build has.</param>
internal sealed class Es1NewMissionDialog(MissionSaving saving, Es1ZoneCatalog zones, int theaterCount) : NewMissionDialog(saving) {
	// In pixels on a 100% display (ScaledImGui.Scaled).
	private const float ListHeight = 300f, ChoiceWidth = 160f, DotRadius = 2.5f, PictureMargin = 8f;

	private int _zone;
	private short _theater, _time, _visibility;

	/// <inheritdoc/>
	protected override string NameRules =>
		$"Name: up to {LooseMissionFiles.MaxNameLength} letters, digits or _. File > Save writes it into the install as "
		+ $@"MSN\<name>{Shell.Es1SavedMissions.MissionExtension}.";

	/// <inheritdoc/>
	protected override bool CanCreate => zones.Zones.Count > 0;

	/// <summary>Reads the zones, the first time.</summary>
	protected override void LoadChoices() => _ = zones.Zones;

	/// <inheritdoc/>
	protected override bool ChoicesMade() => true;

	/// <inheritdoc/>
	protected override NewMissionRequest Request(string name) => new Es1NewMissionRequest(name, Chosen.Zone, _theater, _time, _visibility);

	// Only read while the install has zones.
	private Es1ZoneChoice Chosen => zones.Zones[Math.Clamp(_zone, 0, zones.Zones.Count - 1)];

	/// <inheritdoc/>
	protected override void DrawChoices(nint owner) {
		ImGui.TextUnformatted("Zone:");
		if (zones.Zones.Count == 0) {
			ImGui.TextWrapped("The install has no zones.");
		} else if (ImGui.BeginListBox("##zones", new Vector2(-1f, ScaledImGui.Scaled(ListHeight)))) {
			for (int i = 0; i < zones.Zones.Count; i++) {
				if (EditorText.WrappedSelectable(zones.Zones[i].Label, $"zone{i}", i == _zone)) {
					_zone = i;
				}
			}

			ImGui.EndListBox();
		}

		Spacer();
		float width = ScaledImGui.Scaled(ChoiceWidth);
		_theater = Es1SettingsWindow.Choose("Theater:", "##theater", Es1SettingsWindow.Theaters.Take(theaterCount).ToList(), _theater, width) ?? _theater;
		_time = Es1SettingsWindow.Choose("Time of day:", "##time", Es1SettingsWindow.Times, _time, width) ?? _time;
		_visibility = Es1SettingsWindow.Choose("Visibility:", "##visibility", Es1SettingsWindow.Visibilities, _visibility, width) ?? _visibility;
		Spacer();
		ImGui.TextWrapped("The mission is the player's HERC alone, with one waypoint to reach.");
	}

	/// <summary>Draws the zone's shapes from above, north up, each a dot, in a square that holds them all.</summary>
	protected override void DrawPicture() {
		if (zones.Zones.Count == 0) {
			return;
		}

		var chosen = Chosen;
		float side = ImGui.GetContentRegionAvail().X;
		var corner = ImGui.GetCursorScreenPos();
		var draw = ImGui.GetWindowDrawList();
		draw.AddRect(corner, corner + new Vector2(side), ImGui.GetColorU32(ImGuiCol.Border));
		ImGui.Dummy(new Vector2(side));
		if (chosen.Shapes.Count == 0) {
			ImGui.TextWrapped("Nothing stands in this zone.");
			return;
		}

		var least = new Vector2(chosen.Shapes.Min(shape => shape.X), chosen.Shapes.Min(shape => shape.Y));
		var greatest = new Vector2(chosen.Shapes.Max(shape => shape.X), chosen.Shapes.Max(shape => shape.Y));
		float across = Math.Max(Math.Max(greatest.X - least.X, greatest.Y - least.Y), 1f);
		float scale = (side - 2f * ScaledImGui.Scaled(PictureMargin)) / across;
		var middle = (least + greatest) / 2f;
		foreach (var (x, y) in chosen.Shapes) {
			var at = corner + new Vector2(side / 2f) + new Vector2(x - middle.X, middle.Y - y) * scale;
			draw.AddCircleFilled(at, ScaledImGui.Scaled(DotRadius), ImGui.GetColorU32(ImGuiCol.Text));
		}

		string kilometers = (across / WorldScale.WorldUnitsPerMeter / 1000f).ToString("0.0", CultureInfo.InvariantCulture);
		ImGui.TextWrapped($"The zone from above, {kilometers} km across. Each dot is a shape that stands on the ground.");
	}
}
