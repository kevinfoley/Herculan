using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Platform;
using Herculan.Es1.World;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary>
/// Changes the mission's header words (<see cref="Es1HeaderWords"/>), each change one step of the undo history. After a change
/// of the zone, the theater, the time of day or the visibility, and after its undo and redo, the scene is loaded again. A value
/// that a patch cannot hold, theater 1 and 0 for the rest, is written into every patch, which takes the word out of those under a
/// condition too (<see cref="MissionDocument.SetHeaderWord"/>).
///
/// <para>The edits run when <see cref="RunRequest"/> is called, once the frame's ImGui is rendered, since loading the scene again
/// replaces what the frame draws with.</para>
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
/// <param name="reload">Loads the scene the header now picks. It throws, with the scene as it was, when the install lacks a file of it.</param>
internal sealed class Es1SettingsEditor(Es1MissionDocument source, EditHistory history, SceneSync sync, Action reload) : IEditorTool {
	/// <summary>
	/// The talking head's line for each mission type, as the retail missions pair them. No retail mission has type 8 (Convoy raid),
	/// whose line is taken from what line 6 says ("Destroy the enemy supply convoy."), which no retail mission uses.
	/// </summary>
	private static readonly short[] BriefingLines = [0, 1, 1, 2, 3, 4, 5, 7, 6, 5];

	private (int Word, short Value)[]? _requested;

	/// <summary>Why the last change asked for could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>A header word as the mission has it, before any patch under a condition.</summary>
	/// <param name="word">The word, one of <see cref="Es1HeaderWords"/>.</param>
	public short this[int word] => source.Layout.HeaderWords[word];

	/// <summary>How many shapes the mission's own zone has, or null when it is played in one of the install's.</summary>
	public int? OwnShapes => source.OwnZone?.Shapes.Length;

	/// <summary>Whether a patch under a condition sets a header word.</summary>
	/// <param name="word">The word, one of <see cref="Es1HeaderWords"/>.</param>
	public bool Varies(int word) => source.Layout.Header?.Variations.Any(variation => variation.Words.Contains(word)) == true;

	/// <summary>Whether the player's squad has a target (docs/es1/simulation/mission-groups.md#the-group-record).</summary>
	public bool SquadHasTarget =>
		source.Layout.Entry<Es1Group>(source.Layout.Squad)?.Fields is { } squad && squad.Ref4E != -1 && squad.Ref4ERow is >= 0 and <= 3;

	/// <summary>Asks for a header word to have a value.</summary>
	/// <param name="word">The word, one of <see cref="Es1HeaderWords"/>.</param>
	/// <param name="value">The value.</param>
	public void Request(int word, short value) => _requested = [(word, value)];

	/// <summary>
	/// Asks for a mission type, with the talking head's line that goes with it. A mission with line 8, a "special
	/// assignment" of any type, whose number the expansion also gives a meaning (<see cref="Es1HeaderWords.NotCompleteStatus"/>), keeps it.
	/// </summary>
	/// <param name="type">The type.</param>
	public void RequestType(short type) => _requested = this[Es1HeaderWords.BriefingLine] == Es1HeaderWords.NotCompleteStatus
		? [(Es1HeaderWords.Type, type)]
		: [(Es1HeaderWords.Type, type), (Es1HeaderWords.BriefingLine, BriefingLines[type])];

	/// <summary>Makes the change asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } words) {
			_requested = null;
			Failure = Set(words);
		}
	}

	private string? Set((int Word, short Value)[] words) {
		if (words.All(word => this[word.Word] == word.Value)) {
			return null;
		}

		bool scene = words.Any(word => word.Word is Es1HeaderWords.Theater or Es1HeaderWords.Zone or Es1HeaderWords.TimeOfDay or Es1HeaderWords.Visibility);
		var change = source.Change(() => {
			foreach (var (word, value) in words) {
				source.SetHeaderWord(word, value);
			}

			// Another zone takes the place of the mission's own.
			if (source.OwnZone != null && words.Any(word => word.Word == Es1HeaderWords.Zone)) {
				source.SetOwnZone(null);
			}
		});

		if (scene) {
			try {
				reload();
			} catch (Exception ex) when (ex is IOException or InvalidDataException) {
				source.Undo(change);
				return ex.Message;
			}
		}

		sync.Sync();
		history.Record(new HeaderEdit(source, sync, change, scene ? reload : null));
		return null;
	}

	// Puts the patches back as the step found or left them, loads the scene the header then picks, and syncs.
	private sealed record HeaderEdit(Es1MissionDocument Source, SceneSync Sync, MsnEdit Change, Action? Reload) : IEditorEdit {
		public void Undo() {
			Source.Undo(Change);
			Reload?.Invoke();
			Sync.Sync();
		}

		public void Redo() {
			Source.Redo(Change);
			Reload?.Invoke();
			Sync.Sync();
		}
	}
}

/// <summary>
/// The floating "Mission Settings" window, opened from Mission Settings &gt; General: the mission's type and what it counts as
/// success (<see cref="Es1Outcomes"/>), then the theater, time of day, visibility and zone it is played in, changed through
/// <see cref="Es1SettingsEditor"/>.
/// </summary>
/// <param name="name">What the window calls the mission, which a Save As changes.</param>
/// <param name="editor">Makes the edits.</param>
/// <param name="zones">The install's zones.</param>
/// <param name="theaterCount">How many theaters the install's build has.</param>
/// <param name="campaign">Whether the mission is one of the campaign's.</param>
/// <param name="expansion">Whether the install has the Expansion Pack, and so a second Battleset.</param>
/// <param name="about">The mission's about file, whose fields come last.</param>
internal sealed class Es1SettingsWindow(Func<string> name, Es1SettingsEditor editor, Es1ZoneCatalog zones, int theaterCount, Func<bool> campaign, bool expansion,
		MissionAboutEditor about) {
	// Where it first opens and how big, in pixels on a 100% display (ScaledImGui.Scaled).
	private const float StartWidth = 460f, StartHeight = 915f;

	/// <summary>The times of day, in the order of <see cref="Es1HeaderWords.TimeOfDay"/>, as MISSION PARAMS has them (docs/es1/shell/single-mission.md#the-mission-params-menu).</summary>
	public static IReadOnlyList<string> Times { get; } = ["Day", "Dusk", "Night"];

	/// <summary>The visibilities, in the order of <see cref="Es1HeaderWords.Visibility"/>, as MISSION PARAMS has them.</summary>
	public static IReadOnlyList<string> Visibilities { get; } = ["Normal", "Low"];

	/// <summary>The theaters, in the order of <see cref="Es1Theater.Names"/>, whose words these are.</summary>
	public static IReadOnlyList<string> Theaters { get; } = ["Desert", "Temperate", "Ice", "Urban", "Waste", "Ruins"];

	private readonly MissionAboutFields _aboutFields = new();
	private bool _open;

	/// <summary>Opens the window.</summary>
	public void Open() => _open = true;

	/// <summary>Draws the window, if it is open. Call once per frame, inside the ImGui frame.</summary>
	public void Draw() {
		if (!_open) {
			return;
		}

		ImGui.SetNextWindowSize(new Vector2(ScaledImGui.Scaled(StartWidth), ScaledImGui.Scaled(StartHeight)), ImGuiCond.FirstUseEver);
		ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
		if (ImGui.Begin("Mission Settings", ref _open, ImGuiWindowFlags.NoCollapse)) {
			EditorText.Wrapped($"Mission {name()}");
			if (expansion) {
				EditorText.Note($"It plays in {Es1BattleSets.Of(name())}. {Es1BattleSets.NameNote}");
			}

			EditorText.Reason(editor.Failure, "Not changed: ");
			DrawType();
			DrawWorld();
			DrawZone();
			_aboutFields.DrawSection(about);
		}

		ImGui.End();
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

		if (Es1Outcomes.NeedsTarget(type) && !editor.SquadHasTarget) {
			EditorText.Problem("This type needs a target, and the squad has none. Select the squad's group and set its \"Target\" in \"Properties\".");
		}

		NoteVariation(Es1HeaderWords.Type, Es1Outcomes.Types[0]);
	}

	private void DrawWorld() {
		ImGui.Separator();
		if (Choose("Theater:", "##theater", Theaters.Take(theaterCount).ToList(), editor[Es1HeaderWords.Theater]) is { } theater) {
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
			foreach (var choice in zones.Zones) {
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
	public static short? Choose(string label, string id, IReadOnlyList<string> choices, int current, float width = -1f) {
		short? picked = null;
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted(label);
		ImGui.SameLine();
		ImGui.SetNextItemWidth(width);
		if (EditorText.BeginCombo(id, current >= 0 && current < choices.Count ? choices[current] : $"{current}")) {
			for (int i = 0; i < choices.Count; i++) {
				if (ImGui.Selectable(choices[i], i == current) && i != current) {
					picked = (short)i;
				}
			}

			ImGui.EndCombo();
		}

		return picked;
	}
}
