using System.Numerics;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// File &gt; Save and Save As, and the prompt that asks to save unsaved changes before the mission is left or played, each an
/// ImGui modal. A Save writes the open mission's files into the install under its own name, which the game then loads in place
/// of an archive's copy; a Save As writes them under a name typed in, which the mission then has. Either runs the game's
/// mission check first (<see cref="Check"/>) and, when it finds anything, lists it and asks before writing; and asks before a
/// save that would first put a loose file over an archive mission or one HERCULAN comes with, or replace a loose file under
/// another mission's name. Whether the mission has changed since it was last saved or opened is its undo history's
/// (<see cref="EditHistory.Dirty"/>).
///
/// <para>Each game's editor derives its own, which supplies the check and the files written, and puts up its exports'
/// prompts through <see cref="Show"/>.</para>
///
/// <para>Every choice is made inside the ImGui frame, and what follows one only writes files or calls back: a
/// continuation that ends the editor sets the host's flag, which closes the window once the frame is rendered.</para>
/// </summary>
public abstract class MissionSaving {
	// In pixels on a 100% display (ScaledImGui.Scaled).
	private const float PanelWidth = 460f;

	// How many of the mission check's findings the prompt lists before saying how many more there are.
	private const int ListedFindings = 6;

	/// <summary>One modal: its title, and what draws its contents, given the native window a file picker belongs to.</summary>
	/// <param name="title">The title.</param>
	/// <param name="draw">Draws the contents.</param>
	protected internal sealed class Prompt(string title, Action<nint> draw) {
		/// <summary>The title.</summary>
		public string Title { get; } = title;

		/// <summary>Draws the contents.</summary>
		public Action<nint> Draw { get; } = draw;
	}

	// One save under way, through the prompts it may need.
	private sealed class SaveRequest(string name, bool saveAs, Action? then) {
		public string Name { get; } = name;
		public bool SaveAs { get; } = saveAs;
		public Action? Then { get; } = then;
		public bool Checked { get; set; }
		public bool NameConfirmed { get; set; }
	}

	private readonly Prompt _unsavedPrompt;
	private readonly Prompt _saveAsPrompt;
	private readonly Prompt _findingsPrompt;
	private readonly Prompt _overridePrompt;
	private readonly Prompt _replacePrompt;
	private readonly Prompt _messagePrompt;
	private readonly BundleExport _bundleExport;
	private OpenMission? _mission;

	private Prompt? _prompt;
	private bool _raised;
	private SaveRequest? _request;
	private Action? _leaving;
	private string _leavingWhat = "";
	private bool _leavingDiscards;
	private IReadOnlyList<string> _findings = [];
	private string _message = "";
	private string _typedName = "";

	protected MissionSaving() {
		_unsavedPrompt = new Prompt("Unsaved changes", _ => DrawUnsaved());
		_saveAsPrompt = new Prompt("Save As", _ => DrawSaveAsName());
		_findingsPrompt = new Prompt("Mission check", _ => DrawFindings());
		_overridePrompt = new Prompt("Save into the install", _ => DrawOverride());
		_replacePrompt = new Prompt("Replace a saved mission", _ => DrawReplace());
		_messagePrompt = new Prompt("Mission editor", _ => DrawMessage());
		_bundleExport = new BundleExport(this);
	}

	/// <summary>What is wrong with what a prompt had typed, shown by <see cref="DrawProblem"/>; null for nothing.</summary>
	protected internal string? TypedProblem { get; set; }

	/// <summary>Where a mission is saved and by what name, "Save As"'s sentence over the name.</summary>
	protected abstract string NameRules { get; }

	/// <summary>Why a mission cannot be saved under a name, or null when it can.</summary>
	/// <param name="name">The name.</param>
	protected abstract string? WhyNotName(string name);

	/// <summary>Whether the install's archives hold a mission of a name.</summary>
	/// <param name="name">The name.</param>
	protected abstract bool InArchive(string name);

	/// <summary>Whether HERCULAN comes with a mission of a name.</summary>
	/// <param name="name">The name.</param>
	protected abstract bool Included(string name);

	/// <summary>Whether the install already has a saved mission of a name, so that saving under that name replaces its files.</summary>
	/// <param name="name">The name.</param>
	public abstract bool HasSaved(string name);

	/// <summary>The files the game reads that saving the open mission under a name writes, as paths in the install.</summary>
	/// <param name="name">The name.</param>
	protected abstract IReadOnlyList<string> FilesOf(string name);

	/// <summary>The file name a replaced mission file is kept under.</summary>
	/// <param name="name">The mission's name.</param>
	protected abstract string BackupOf(string name);

	/// <summary>Whether the game loads the open mission differently under a new name, so that what the editor shows of it is out of date.</summary>
	/// <param name="name">The new name.</param>
	protected virtual bool LoadsDifferentlyAs(string name) => false;

	/// <summary>What the mission check finds in the open mission, one sentence each.</summary>
	protected abstract IReadOnlyList<string> Check();

	/// <summary>
	/// Writes the open mission's files into the install. Throws an <see cref="IOException"/>, an
	/// <see cref="UnauthorizedAccessException"/>, an <see cref="InvalidOperationException"/> or an
	/// <see cref="ArgumentException"/> when it cannot.
	/// </summary>
	/// <param name="name">The name to write them under.</param>
	/// <returns>The paths written.</returns>
	protected abstract IReadOnlyList<string> Write(string name);

	/// <summary>The install's folder that missions are saved into, whose bundles the game's Custom Missions window lists.</summary>
	protected internal abstract string MissionFolder { get; }

	/// <summary>What else the export prompt says of the open mission, or null for nothing.</summary>
	protected internal virtual string? BundleNote => null;

	/// <summary>Whether the open mission has text, which its bundle needs.</summary>
	protected internal abstract bool HasText { get; }

	/// <summary>
	/// The open mission's bundle (<see cref="HercWorks.Core.Data.File.Msn.MissionBundle"/>). Throws an
	/// <see cref="InvalidOperationException"/> when a file of it cannot be written.
	/// </summary>
	protected internal abstract byte[] Bundle();

	/// <summary>Asks for a folder and writes the mission's bundle into it, after a last look at its about file.</summary>
	public void ExportBundle() {
		if (WhyNoSave == null) {
			_bundleExport.Ask();
		}
	}

	/// <summary>Raised after a Save or a Save As has written the mission.</summary>
	public event Action? Saved;

	/// <summary>
	/// Raised after <see cref="Saved"/>, with the mission's new name, when a Save As gave it one the game loads differently
	/// (<see cref="LoadsDifferentlyAs"/>), so that it has to be opened again.
	/// </summary>
	public event Action<string>? ReopenNeeded;

	/// <summary>The mission saved, or null with none open. Opening one takes it as saved.</summary>
	public OpenMission? Mission {
		get => _mission;
		set {
			_mission = value;
			_mission?.History.MarkSaved();
		}
	}

	/// <summary>Takes a new mission no file holds yet as the one saved, and as unsaved until it is.</summary>
	/// <param name="mission">The new mission.</param>
	public void OpenNew(OpenMission mission) {
		Mission = mission;
		mission.History.MarkNeverSaved();
	}

	/// <summary>Whether a prompt is up, which takes the keyboard.</summary>
	public bool IsOpen => _prompt != null;

	/// <summary>Whether the open mission has changed since it was last saved or opened.</summary>
	public bool Dirty => _mission?.History.Dirty == true;

	/// <summary>Why Save, Save As and Export are unavailable, or null when they are available.</summary>
	public virtual string? WhyNoSave => _mission == null ? "No mission is open." : null;

	/// <summary>Saves the mission under its own name.</summary>
	public void Save() {
		if (WhyNoSave == null) {
			Continue(new SaveRequest(_mission!.Name, saveAs: false, then: null));
		}
	}

	/// <summary>Asks for a name and saves the mission under it.</summary>
	public void SaveAs() {
		if (WhyNoSave == null) {
			_typedName = _mission!.Name;
			TypedProblem = null;
			Show(_saveAsPrompt);
		}
	}

	/// <summary>
	/// Runs a step that leaves the mission, at once when it has no unsaved changes; otherwise asks
	/// first whether to save them, saying the mission is being left for a purpose, and runs it
	/// after a save or a discard, and not on Cancel. Answers whether it ran now.
	/// </summary>
	/// <param name="what">What the mission is being left for, such as "quitting".</param>
	/// <param name="proceed">The step that leaves the mission.</param>
	public bool Leave(string what, Action proceed) => Ask(what, proceed, discards: true);

	/// <summary>
	/// Runs a step that reads the mission's saved files, at once when it has no unsaved changes; otherwise
	/// asks as <see cref="Leave"/> does, except that a new mission no file holds
	/// yet is offered no Discard, since there would be nothing to read. Answers whether it ran now.
	/// </summary>
	/// <param name="what">What the files are being read for, such as "playing it".</param>
	/// <param name="proceed">The step that reads the saved files.</param>
	public bool SaveFirst(string what, Action proceed) =>
		Ask(what, proceed, discards: _mission?.History.NeverSaved != true);

	private bool Ask(string what, Action proceed, bool discards) {
		if (!Dirty) {
			proceed();
			return true;
		}

		_leaving = proceed;
		_leavingWhat = what;
		_leavingDiscards = discards;
		_request = null;
		Show(_unsavedPrompt);
		return false;
	}

	/// <summary>Puts up a message with an OK button.</summary>
	/// <param name="message">The message.</param>
	public void Tell(string message) {
		_message = message;
		_request = null;
		Show(_messagePrompt);
	}

	/// <summary>
	/// Draws the prompt that is up, if one is. Call once per frame, inside the ImGui frame, outside any menu.
	/// </summary>
	/// <param name="owner">The native window the folder picker belongs to, 0 for none.</param>
	public void Draw(nint owner) {
		if (_prompt is not { } shown) {
			return;
		}

		string title = shown.Title + "###mission-saving";
		// Raised over any other modal, which waits for it (EditorModal).
		if (!_raised) {
			ImGui.OpenPopup(title);
			_raised = true;
		}

		ImGui.SetNextWindowSize(new Vector2(ScaledImGui.Scaled(PanelWidth), 0f));
		ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
		if (!ImGui.BeginPopupModal(title, ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove)) {
			// Taken down by something other than a choice: raised again, since the prompt still waits on one.
			_raised = false;
			return;
		}

		shown.Draw(owner);

		// A choice that took this prompt down, or put up the next, closes this one; the next is raised next frame.
		if (_prompt != shown || !_raised) {
			ImGui.CloseCurrentPopup();
			_raised = false;
		}

		ImGui.EndPopup();
	}

	private void DrawMessage() {
		EditorText.Wrapped(_message);
		if (Buttons("OK") == 0 || EditorDialog.EscapePressed) {
			Close();
		}
	}

	private void DrawUnsaved() {
		ImGui.TextWrapped(_leavingDiscards
			? $"{_mission?.Name} has unsaved changes. Save them before {_leavingWhat}?"
			: $"{_mission?.Name} has never been saved. Save it before {_leavingWhat}?");
		Spacer();
		// Without Discard, Cancel is the second button.
		int chosen = _leavingDiscards ? Buttons("Save", "Discard", "Cancel") : Buttons("Save", "Cancel") switch { 1 => 2, var other => other };
		switch (chosen) {
			case 0:
				Continue(new SaveRequest(_mission!.Name, saveAs: false, then: TakeLeaving()));
				break;
			case 1:
				var proceed = TakeLeaving();
				Close();
				proceed?.Invoke();
				break;
			case 2:
				Cancel();
				break;
			default:
				if (EditorDialog.EscapePressed) {
					Cancel();
				}

				break;
		}
	}

	private void DrawSaveAsName() {
		ImGui.TextWrapped(NameRules);
		Spacer();
		if (ImGui.IsWindowAppearing()) {
			ImGui.SetKeyboardFocusHere();
		}

		ImGui.SetNextItemWidth(-1f);
		bool entered = ImGui.InputText("##name", ref _typedName, 32, ImGuiInputTextFlags.EnterReturnsTrue);
		DrawProblem();
		int chosen = Buttons("Save", "Cancel");
		if (chosen == 0 || entered) {
			string name = _typedName.Trim().ToUpperInvariant();
			TypedProblem = WhyNotName(name);
			if (TypedProblem == null) {
				Continue(new SaveRequest(name, saveAs: true, then: null));
			}
		} else if (chosen == 1 || EditorDialog.EscapePressed) {
			Cancel();
		}
	}

	private void DrawFindings() {
		ImGui.TextWrapped($"The mission check found {Count(_findings.Count, "problem")} in this mission:");
		Spacer();
		foreach (string finding in _findings.Take(ListedFindings)) {
			ImGui.Bullet();
			ImGui.SameLine();
			EditorText.Wrapped(finding);
		}

		if (_findings.Count > ListedFindings) {
			ImGui.TextWrapped($"and {_findings.Count - ListedFindings} more.");
		}

		Spacer();
		Confirm("Save anyway");
	}

	private void DrawOverride() {
		string name = _request!.Name;
		var files = FilesOf(name);
		string replaced = InArchive(name) ? $"the archive's {name}" : $"the {name} that comes with HERCULAN";
		ImGui.TextWrapped($"Saving writes {Listed(files)} into the install, which the game then loads instead of {replaced}; "
			+ $"delete {(files.Count > 1 ? "them" : "it")} to go back.");
		Spacer();
		Confirm("Save");
	}

	private void DrawReplace() {
		ImGui.TextWrapped(ReplaceQuestion(_request!.Name));
		Spacer();
		Confirm("Replace");
	}

	/// <summary>
	/// Why a new mission cannot be given a name, or null when it can. The name must pass Save As's rules
	/// (<see cref="WhyNotName"/>) and must not belong to an archive mission or to a mission HERCULAN comes with,
	/// because the game gives a saved mission precedence over a mission of the same name.
	/// </summary>
	/// <param name="name">The name.</param>
	public string? WhyNotNewName(string name) =>
		WhyNotName(name)
		?? (InArchive(name) ? $"The archives already have a mission named {name}. Choose another name."
			: Included(name) ? $"HERCULAN already comes with a mission named {name}. Choose another name."
			: null);

	/// <summary>The question asked before a save replaces a saved mission.</summary>
	/// <param name="name">The saved mission's name.</param>
	public string ReplaceQuestion(string name) =>
		$"The install already has a saved {name}. Replace it? The one there is kept as "
		+ $"{BackupOf(name)}.";

	// Save (or the prompt's own label) and Cancel, for a prompt on the way to a save.
	private void Confirm(string label) {
		switch (Buttons(label, "Cancel")) {
			case 0:
				Continue(_request!);
				break;
			case 1:
				Cancel();
				break;
			default:
				if (EditorDialog.EscapePressed) {
					Cancel();
				}

				break;
		}
	}

	/// <summary>Saves the open mission under its own name, asking what a Save asks, and runs a step once it is saved.</summary>
	/// <param name="then">The step.</param>
	protected internal void SaveThen(Action then) => Continue(new SaveRequest(_mission!.Name, saveAs: false, then));

	// Takes the save on as far as it goes without asking, and puts up the next prompt it needs or writes the files.
	private void Continue(SaveRequest request) {
		_request = request;
		if (!request.Checked) {
			request.Checked = true;
			_findings = Check();
			if (_findings.Count > 0) {
				Show(_findingsPrompt);
				return;
			}
		}

		if (!request.NameConfirmed) {
			request.NameConfirmed = true;
			bool saved = HasSaved(request.Name);
			if (!saved && (InArchive(request.Name) || Included(request.Name))) {
				Show(_overridePrompt);
				return;
			}

			if (saved && request.SaveAs && !request.Name.Equals(_mission!.Name, StringComparison.OrdinalIgnoreCase)) {
				Show(_replacePrompt);
				return;
			}
		}

		Write(request);
	}

	private void Write(SaveRequest request) {
		var mission = _mission!;
		try {
			var written = Write(request.Name);
			Console.WriteLine($"Saved {mission.Name} as {string.Join(" and ", written)}.");
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
				or ArgumentException) {
			Console.Error.WriteLine($"Couldn't save {request.Name}: {ex.Message}");
			Tell($"Couldn't save {request.Name}: {ex.Message}");
			return;
		}

		bool reopen = !request.Name.Equals(mission.Name, StringComparison.OrdinalIgnoreCase) && LoadsDifferentlyAs(request.Name);
		mission.Name = request.Name;
		mission.History.MarkSaved();
		Close();
		Saved?.Invoke();
		if (reopen) {
			ReopenNeeded?.Invoke(request.Name);
		}

		request.Then?.Invoke();
	}

	private Action? TakeLeaving() {
		var proceed = _leaving;
		_leaving = null;
		return proceed;
	}

	/// <summary>Puts up a prompt in place of the one that is up, if any.</summary>
	/// <param name="prompt">The prompt.</param>
	protected internal void Show(Prompt prompt) {
		_prompt = prompt;
		_raised = false;
	}

	private void Close() {
		_prompt = null;
		_raised = false;
	}

	/// <summary>Takes the prompt down, and drops the save or the step it was on the way to.</summary>
	protected internal void Cancel() {
		_request = null;
		_leaving = null;
		Close();
	}

	/// <summary>Draws <see cref="TypedProblem"/>, if there is one.</summary>
	protected internal void DrawProblem() {
		if (TypedProblem != null) {
			EditorText.Problem(TypedProblem);
		}
	}

	/// <inheritdoc cref="EditorDialog.Buttons"/>
	protected static int Buttons(params string[] labels) => EditorDialog.Buttons(labels);

	/// <inheritdoc cref="EditorDialog.Spacer"/>
	protected static void Spacer() => EditorDialog.Spacer();

	private static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

	// Things in a sentence: "a", "a and b", "a, b and c".
	private static string Listed(IReadOnlyList<string> things) => things.Count < 2
		? string.Concat(things)
		: $"{string.Join(", ", things.Take(things.Count - 1))} and {things[^1]}";
}
