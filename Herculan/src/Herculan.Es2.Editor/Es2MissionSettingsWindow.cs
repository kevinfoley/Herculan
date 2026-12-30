using System.Numerics;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// The floating "Mission Settings" window, opened from Mission Settings &gt; General: the mission's name, then the theater it
/// is played on and the time of day, changed through <see cref="TheaterChanger"/>, then how the player's squad's order target is handled
/// (<see cref="SquadTargetHandlingField"/>), then whether it is meant for HERCULAN alone
/// (<see cref="PlayableInSettingEditor"/>), then its about file (<see cref="MissionAboutEditor"/>), then its text (<see cref="MissionTextView"/>), with the briefing,
/// intelligence report and debrief (<see cref="DebriefView"/>) under "Campaign Only".
/// </summary>
internal sealed class Es2MissionSettingsWindow {
	// Where it first opens and how big, in pixels on a 100% display (ScaledImGui.Scaled).
	private const float StartWidth = 460f;
	private const float StartHeight = 640f;

	private readonly Func<string> _name;
	private const string VanillaLabel = "Vanilla and HERCULAN";
	private const string HerculanOnlyLabel = "HERCULAN only";

	private readonly TheaterChanger _theaters;
	private readonly IReadOnlyList<string> _labels;
	private readonly SquadTargetHandlingField _squadTargetHandling;
	private readonly PlayableInSettingEditor _playableIn;
	private readonly MissionAboutEditor _about;
	private readonly MissionAboutFields _aboutFields = new();
	private readonly MissionTextView _text;
	private readonly DebriefView _debrief;
	private bool _open;

	/// <param name="name">What the window title calls the mission, which a Save As changes.</param>
	/// <param name="labels">Each theater's label, in theater order (<see cref="TheaterNames.Labels"/>).</param>
	public Es2MissionSettingsWindow(Func<string> name, TheaterChanger theaters, IReadOnlyList<string> labels,
			SquadTargetHandlingField squadTargetHandling, PlayableInSettingEditor playableIn, MissionAboutEditor about, MissionTextView text,
			DebriefView debrief) {
		_name = name;
		_theaters = theaters;
		_labels = labels;
		_squadTargetHandling = squadTargetHandling;
		_playableIn = playableIn;
		_about = about;
		_text = text;
		_debrief = debrief;
	}

	public void Open() => _open = true;

	/// <summary>Draws the window, if it is open. Call once per frame, inside the ImGui frame.</summary>
	public void Draw() {
		if (!_open) {
			return;
		}

		ImGui.SetNextWindowSize(new Vector2(ScaledImGui.Scaled(StartWidth), ScaledImGui.Scaled(StartHeight)), ImGuiCond.FirstUseEver);
		ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
		if (ImGui.Begin("Mission Settings", ref _open, ImGuiWindowFlags.NoCollapse)) {
			DrawContents();
		}

		ImGui.End();
	}

	private void DrawContents() {
		ImGui.TextWrapped($"Mission {_name()}");
		ImGui.Separator();

		int theater = _theaters.Theater;
		string? theaterFixed = _theaters.WhyTheaterFixed;
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Theater:");
		ImGui.SameLine();
		ImGui.BeginDisabled(theaterFixed != null);
		ImGui.SetNextItemWidth(-1f);
		if (EditorText.BeginCombo("##theater", Label(theater))) {
			for (int choice = 0; choice < _labels.Count; choice++) {
				if (ImGui.Selectable(_labels[choice], choice == theater) && choice != theater) {
					_theaters.RequestTheater(choice);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		EditorText.Reason(theaterFixed);

		bool night = _theaters.Night;
		string? timeFixed = _theaters.WhyTimeFixed;
		ImGui.BeginDisabled(timeFixed != null);
		if (ImGui.RadioButton("Day", !night) && night) {
			_theaters.RequestNight(false);
		}

		ImGui.SameLine();
		if (ImGui.RadioButton("Night", night) && !night) {
			_theaters.RequestNight(true);
		}

		ImGui.EndDisabled();
		if (timeFixed != null && timeFixed != theaterFixed) {
			EditorText.Reason(timeFixed);
		}

		if (_theaters.Failure is { } failure) {
			EditorText.Note(failure);
		}

		_squadTargetHandling.Draw();
		DrawPlayableIn();
		_aboutFields.DrawSection(_about);
		_text.Draw();
		ImGui.SeparatorText("Campaign Only");
		_text.DrawCampaignOnly();
		_debrief.Draw();
	}

	// Whether the mission is meant for vanilla too or for HERCULAN alone (PlayableInSettingEditor).
	private void DrawPlayableIn() {
		bool herculanOnly = _playableIn.HerculanOnly;
		string? why = _playableIn.WhyFixed;
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Playable in:");
		EditorText.Tooltip("With \"HERCULAN only\" selected, the limits shown in the lower-left corner of the viewport " +
			"are not enforced. Vanilla can still load the mission, but will crash if a limit is exceeded.");
		ImGui.SameLine();
		ImGui.BeginDisabled(why != null);
		ImGui.SetNextItemWidth(-1f);
		if (EditorText.BeginCombo("##playableIn", herculanOnly ? HerculanOnlyLabel : VanillaLabel)) {
			if (ImGui.Selectable(VanillaLabel, !herculanOnly) && herculanOnly) {
				_playableIn.Request(false);
			}

			if (ImGui.Selectable(HerculanOnlyLabel, herculanOnly) && !herculanOnly) {
				_playableIn.Request(true);
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		EditorText.Reason(why);
		EditorText.Reason(_playableIn.Failure, "Not changed: ");
	}

	// The combo's label for <theater>: its own, or its number for one past the list.
	private string Label(int theater) => theater >= 0 && theater < _labels.Count ? _labels[theater] : $"{theater}";
}
