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
internal sealed class Es1MissionSettingsEditor(Es1MissionDocument source, EditHistory history, SceneSync sync, Action reload) : IEditorTool {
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

	/// <inheritdoc cref="Es1MissionCheck.SquadHasTarget"/>
	public bool SquadHasTarget => Es1MissionCheck.SquadHasTarget(source.Layout);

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

	/// <inheritdoc/>
	public void ForgetFailure() => Failure = null;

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
