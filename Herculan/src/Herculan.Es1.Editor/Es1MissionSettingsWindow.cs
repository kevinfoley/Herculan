using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Platform;
using Herculan.Es1.World;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary>
/// The floating "Mission Settings" window, opened from Mission Settings &gt; General: the mission's type and what it counts as
/// success (<see cref="Es1Outcomes"/>), then the theater, time of day, visibility and zone it is played in, changed through
/// <see cref="Es1MissionSettingsEditor"/>.
/// </summary>
/// <param name="name">What the window calls the mission, which a Save As changes.</param>
/// <param name="editor">Makes the edits.</param>
/// <param name="zones">The install's zones.</param>
/// <param name="theatersOffered">Answers how many theaters are offered (<see cref="Es1EditorContent.TheatersOffered"/>).</param>
/// <param name="campaign">Whether the mission is one of the campaign's.</param>
/// <param name="baseGameNote">Answers whether the mission suits the base game, in a sentence. Null on an install without the Expansion Pack.</param>
/// <param name="about">The mission's about file, whose fields come last.</param>
internal sealed class Es1MissionSettingsWindow(Func<string> name, Es1MissionSettingsEditor editor, Es1ZoneCatalog zones, Func<int> theatersOffered, Func<bool> campaign, Func<string>? baseGameNote,
		MissionAboutEditor about) : FloatingWindow {
	// Where it first opens and how big, in pixels on a 100% display (ScaledImGui.Scaled).
	private const float StartWidth = 460f, StartHeight = 915f;

	/// <summary>The times of day, in the order of <see cref="Es1HeaderWords.TimeOfDay"/>, as MISSION PARAMS has them (docs/es1/shell/single-mission.md#the-mission-params-menu).</summary>
	public static IReadOnlyList<string> Times { get; } = ["Day", "Dusk", "Night"];

	/// <summary>The visibilities, in the order of <see cref="Es1HeaderWords.Visibility"/>, as MISSION PARAMS has them.</summary>
	public static IReadOnlyList<string> Visibilities { get; } = ["Normal", "Low"];

	/// <summary>The theaters, in the order of <see cref="Es1Theater.Names"/>, whose words these are.</summary>
	public static IReadOnlyList<string> Theaters { get; } = ["Desert", "Temperate", "Ice", "Urban", "Waste", "Ruins"];

	private readonly MissionAboutFields _aboutFields = new();

	/// <summary>Draws the window, if it is open. Call once per frame, inside the ImGui frame.</summary>
	public void Draw() {
		if (!IsOpen) {
			return;
		}

		ImGui.SetNextWindowSize(new Vector2(ScaledImGui.Scaled(StartWidth), ScaledImGui.Scaled(StartHeight)), ImGuiCond.FirstUseEver);
		if (Begin("Mission Settings")) {
			EditorText.Wrapped($"Mission {name()}");
			if (baseGameNote != null) {
				EditorText.Note(baseGameNote());
				EditorText.Note(Es1BattleSets.NameNote);
			}

			EditorText.Reason(editor.Failure, "Not changed: ");
			DrawType();
			DrawWorld();
			DrawZone();
			_aboutFields.DrawSection(about);
		}

		End();
	}

	private void DrawType() {
		ImGui.Separator();
		short type = editor[Es1HeaderWords.Type];
		if (Choose("Mission type:", "##type", Es1Outcomes.Types, type) is { } chosen) {
			editor.RequestType(chosen);
		}

		if (Es1Outcomes.Success(type) is { } success) {
			EditorText.Note(success);
		}

		if (Es1MissionCheck.AsksAboutTarget(type) && !editor.SquadHasTarget) {
			EditorText.Problem("This type needs a target, and the squad has none. Select the squad's group and set its \"Target\" in \"Properties\".");
		}

		NoteVariation(Es1HeaderWords.Type, Es1Outcomes.Types[0]);
	}

	private void DrawWorld() {
		ImGui.Separator();
		if (Choose("Theater:", "##theater", Theaters, editor[Es1HeaderWords.Theater], offered: theatersOffered()) is { } theater) {
			editor.Request(Es1HeaderWords.Theater, theater);
		}

		NoteVariation(Es1HeaderWords.Theater, Theaters[MissionSchema.HeaderUnset(Es1HeaderWords.Theater)]);
		if (Choose("Time of day:", "##time", Times, editor[Es1HeaderWords.TimeOfDay]) is { } time) {
			editor.Request(Es1HeaderWords.TimeOfDay, time);
		}

		NoteVariation(Es1HeaderWords.TimeOfDay, Times[0]);
		if (Choose("Visibility:", "##visibility", Visibilities, editor[Es1HeaderWords.Visibility]) is { } visibility) {
			editor.Request(Es1HeaderWords.Visibility, visibility);
		}

		NoteVariation(Es1HeaderWords.Visibility, Visibilities[0]);
		EditorText.Note(campaign()
			? "The editor's Play uses all three. In a career, the campaign sets the theater."
			: "The editor's Play uses all three. The game's SINGLE MISSION menu picks a theater at random, and takes the time of day and visibility from MISSION PARAMS.");
	}

	private void DrawZone() {
		ImGui.Separator();
		short zone = editor[Es1HeaderWords.Zone];
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted("Zone:");
		ImGui.SameLine();
		ImGui.SetNextItemWidth(-1f);
		if (EditorText.BeginCombo("##zone", editor.OwnShapes != null ? "The mission's own" : $"{zone}")) {
			foreach (var choice in zones.Offered) {
				if (EditorText.WrappedSelectable(choice.Label, $"zone{choice.Zone}", choice.Zone == zone) && choice.Zone != zone) {
					editor.Request(Es1HeaderWords.Zone, choice.Zone);
					ImGui.CloseCurrentPopup();
				}
			}

			ImGui.EndCombo();
		}

		EditorText.Note(editor.OwnShapes is { } shapes
			? $"The mission's own zone ({shapes} shapes). Choosing another zone removes it."
			: zones.Find(zone)?.Label ?? $"The install has no zone {zone}.");
		EditorText.Note("The zone sets which shapes stand on the ground, and where. Units and routes keep their places when it changes.");
		NoteVariation(Es1HeaderWords.Zone, null);
	}

	// What a patch under a condition does to a setting, and which choice takes it out, null where none on offer does.
	private void NoteVariation(int word, string? unset) {
		if (editor.Varies(word)) {
			EditorText.Note("Conditions in the mission can change this in the game."
				+ (unset != null && editor[word] != MissionSchema.HeaderUnset(word) ? $" Choosing {unset} removes those changes." : ""));
		}
	}

	/// <summary>Draws a labeled choice of one of a list. Answers the one picked, or null.</summary>
	/// <param name="label">The label before it.</param>
	/// <param name="id">Its ImGui id.</param>
	/// <param name="choices">The choices, by value.</param>
	/// <param name="current">The value now, which may be none of them.</param>
	/// <param name="width">Its width, or -1 for the rest of the line.</param>
	/// <param name="offered">How many of the choices, from the first, can be picked; null for all.</param>
	public static short? Choose(string label, string id, IReadOnlyList<string> choices, int current, float width = -1f, int? offered = null) {
		short? picked = null;
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted(label);
		ImGui.SameLine();
		ImGui.SetNextItemWidth(width);
		if (EditorText.BeginCombo(id, current >= 0 && current < choices.Count ? choices[current] : $"{current}")) {
			for (int i = 0; i < (offered ?? choices.Count); i++) {
				if (ImGui.Selectable(choices[i], i == current) && i != current) {
					picked = (short)i;
				}
			}

			ImGui.EndCombo();
		}

		return picked;
	}
}
