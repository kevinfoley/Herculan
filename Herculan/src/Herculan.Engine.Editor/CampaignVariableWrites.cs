using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>What a write does to its variable: <see cref="Add"/> or <see cref="Subtract"/> a value, or <see cref="Set"/> it to one.</summary>
public enum WriteKind {
	/// <summary>A code the game has no case for: it writes nothing.</summary>
	Unknown,
	Add,
	Subtract,
	Set,
}

/// <summary>One write's operation, as <see cref="CampaignVariableWrites.Operation"/> reads its code.</summary>
/// <param name="Kind">What it does.</param>
/// <param name="Value">The value it adds, subtracts or sets.</param>
public readonly record struct WriteOperation(WriteKind Kind, short Value) {
	/// <summary>The operation of a code the game has no case for.</summary>
	public static readonly WriteOperation Unknown = new(WriteKind.Unknown, 0);

	/// <summary>Adds 1.</summary>
	public static readonly WriteOperation AddOne = new(WriteKind.Add, 1);

	/// <summary>Subtracts 1.</summary>
	public static readonly WriteOperation SubtractOne = new(WriteKind.Subtract, 1);

	/// <summary>Sets the variable to a value.</summary>
	/// <param name="value">The value.</param>
	public static WriteOperation SetTo(short value) => new(WriteKind.Set, value);

	/// <summary>The operation as a choice names it: "Add 1", "Set to 0".</summary>
	public string Choice => Kind switch {
		WriteKind.Add => $"Add {Value}",
		WriteKind.Subtract => $"Subtract {Value}",
		WriteKind.Set => $"Set to {Value}",
		_ => "Unknown operation (no effect in play)",
	};

	/// <summary>The write to a variable, as a sentence names the variable, as a sentence.</summary>
	/// <param name="variable">The variable's name as a sentence.</param>
	public string Sentence(string variable) => Kind switch {
		WriteKind.Add => $"Add {Value} to {variable}",
		WriteKind.Subtract => $"Subtract {Value} from {variable}",
		WriteKind.Set => $"Set {variable} to {Value}",
		_ => $"Unknown operation on {variable} (no effect in play)",
	};
}

/// <summary>A change a <see cref="CampaignVariableWrites"/> list asks for, which its view makes through its own editor.</summary>
public abstract record WriteRequest;

/// <summary>A request to set a write to a campaign variable and a code.</summary>
/// <param name="Slot">The write's slot.</param>
/// <param name="Variable">The campaign variable.</param>
/// <param name="Op">The operation's code.</param>
public sealed record SetWriteRequest(int Slot, short Variable, short Op) : WriteRequest;

/// <summary>A write after the last.</summary>
public sealed record AddWriteRequest : WriteRequest;

/// <summary>A request to remove a write.</summary>
/// <param name="Slot">The write's slot.</param>
public sealed record RemoveWriteRequest(int Slot) : WriteRequest;

/// <summary>
/// A list of campaign variable writes, each read as a sentence ("Add 1 to campaign variable 30", "Set campaign variable 22 to
/// 1"), the variable's meaning after its number where the game gives it one (<see cref="CampaignVariableLabels.WritePhrase"/>):
/// editable, each write an operation offered and a variable picked from <see cref="CampaignVariablePicker"/>, with
/// Remove, and Add after the last; or read-only, one line per write. The view that draws it makes the change it asks for.
/// The codes differ by the kind of record that holds the writes, so a game's editor has a list for each kind.
/// </summary>
/// <param name="labels">What the game does with each variable.</param>
/// <param name="offered">
/// The codes the game has a case for in such a record, each with its operation, in the order a choice offers them;
/// <see cref="WriteOperation.AddOne"/> is one of them.
/// </param>
/// <param name="most">How many writes a record holds, for one whose Add goes away once it is full.</param>
public sealed class CampaignVariableWrites(CampaignVariableLabels labels, IReadOnlyList<(short Code, WriteOperation Operation)> offered,
		int most = int.MaxValue) {
	// In pixels on a 100% display (ScaledImGui.Scaled): the operation choice's width.
	private const float OperationWidth = 100f;

	private readonly CampaignVariablePicker _picker = new(labels);

	/// <summary>What a code does; <see cref="WriteOperation.Unknown"/> for one the game has no case for.</summary>
	/// <param name="code">The code.</param>
	public WriteOperation Operation(short code) {
		foreach (var (choice, operation) in offered) {
			if (choice == code) {
				return operation;
			}
		}

		return WriteOperation.Unknown;
	}

	/// <summary>A write to a variable, as a sentence; <c>-1</c> for none chosen.</summary>
	/// <param name="variable">The campaign variable.</param>
	/// <param name="code">The operation's code.</param>
	public string Sentence(short variable, short code) {
		if (variable < 0) {
			return "No campaign variable chosen (no effect in play)";
		}

		var operation = Operation(code);
		return operation.Sentence(operation.Kind == WriteKind.Unknown
			? $"campaign variable {variable}"
			: labels.WritePhrase(variable));
	}

	/// <summary>
	/// Draws a record's writes, each (variable, code): each a sentence, an operation choice and a variable choice with
	/// Remove, then Add, disabled with a reason under it when one cannot be added.
	/// Answers the change asked for this frame, or null.
	/// </summary>
	/// <param name="heading">The heading the writes are drawn under.</param>
	/// <param name="writes">The writes, each (variable, code).</param>
	/// <param name="source">The mission, whose uses of each variable the variable choice lists.</param>
	/// <param name="locked">Whether every control is disabled.</param>
	/// <param name="whyNoAdd">Said under Add when one cannot be added, or null.</param>
	public WriteRequest? Draw(string heading, IReadOnlyList<(short Variable, short Op)> writes,
			MissionDocument source, bool locked, string? whyNoAdd) {
		ImGui.Spacing();
		ImGui.TextWrapped($"{heading}:");
		WriteRequest? request = null;
		for (int slot = 0; slot < writes.Count; slot++) {
			var (variable, code) = writes[slot];
			ImGui.PushID($"write{slot}");
			ImGui.Bullet();
			ImGui.TextWrapped(Sentence(variable, code));
			ImGui.BeginDisabled(locked);
			ImGui.SetNextItemWidth(ScaledImGui.Scaled(OperationWidth));
			if (EditorText.BeginCombo("##operation", Operation(code).Choice)) {
				foreach (var (choice, operation) in offered) {
					if (ImGui.Selectable(operation.Choice, choice == code) && choice != code) {
						request = new SetWriteRequest(slot, Math.Max(variable, (short)0), choice);
					}
				}

				ImGui.EndCombo();
			}

			ImGui.SameLine();
			float remove = EditorText.ButtonRoom("Remove");
			if (_picker.Draw("##variable", variable >= 0 ? variable : null, source, forWrite: true, width: -remove) is { } chosen
					&& chosen != variable) {
				request = new SetWriteRequest(slot, chosen, Kept(code));
			}

			ImGui.SameLine();
			if (ImGui.SmallButton("Remove")) {
				request = new RemoveWriteRequest(slot);
			}

			ImGui.EndDisabled();
			ImGui.PopID();
		}

		if (writes.Count == 0) {
			EditorText.Note("It sets no campaign variable.");
		}

		if (writes.Count >= most) {
			return request;
		}

		ImGui.BeginDisabled(locked || whyNoAdd != null);
		if (ImGui.Button("Add")) {
			request = new AddWriteRequest();
		}

		ImGui.EndDisabled();
		EditorText.Reason(whyNoAdd);
		return request;
	}

	/// <summary>A record's writes under a heading, read-only, one line each, or a note when there are none.</summary>
	/// <param name="heading">The heading.</param>
	/// <param name="writes">The writes, each (variable, code).</param>
	public void DrawReadOnly(string heading, IReadOnlyList<(short Variable, short Op)> writes) {
		ImGui.Separator();
		ImGui.TextWrapped($"{heading}:");
		if (!DrawLines(writes)) {
			EditorText.Note("It sets no campaign variable.");
		}
	}

	/// <summary>One line per write that names a variable; whether there was any.</summary>
	/// <param name="writes">The writes, each (variable, code).</param>
	public bool DrawLines(IReadOnlyList<(short Variable, short Op)> writes) {
		bool any = false;
		foreach (var (variable, code) in writes.Where(write => write.Variable >= 0)) {
			ImGui.Bullet();
			ImGui.TextWrapped(Sentence(variable, code));
			any = true;
		}

		return any;
	}

	/// <summary>The (variable, code) pairs of a record's interleaved out-of-action words, as the <c>.MSN</c> holds them.</summary>
	/// <param name="words">The interleaved words.</param>
	public static IReadOnlyList<(short Variable, short Op)> Interleaved(IReadOnlyList<short> words) =>
		Enumerable.Range(0, words.Count / 2).Select(pair => (words[pair * 2], words[pair * 2 + 1])).ToList();

	// The code a variable change keeps: the write's own, or Add 1 for one the game has no case for.
	private short Kept(short code) =>
		Operation(code).Kind != WriteKind.Unknown
			? code
			: offered.First(choice => choice.Operation == WriteOperation.AddOne).Code;
}
