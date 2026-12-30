using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;
using ImGuiNET;
using Es1ActionCode = Herculan.Es1.Sim.Es1Action;

namespace Herculan.Es1.Editor;

/// <summary>Draws the campaign variable a trigger changes when it activates, or a unit or group when it goes out of the fight.</summary>
/// <param name="source">The mission.</param>
/// <param name="editor">Sets the write.</param>
/// <param name="labels">What the game does with each variable.</param>
internal sealed class Es1VariableWriteView(Es1MissionDocument source, Es1VariableWriteEditor editor, Es1CampaignVariableLabels labels) {
	// The first variable the game neither sets nor reads, in either build: what a mission leaves there lasts the career.
	private const short FirstFree = 19;

	// An action's codes (docs/es1/simulation/mission-groups.md#actions).
	private readonly CampaignVariableWrites _trigger = new(labels, [
		(Es1ActionCode.AddOne, WriteOperation.AddOne),
		(Es1ActionCode.Clear, WriteOperation.SetTo(0)),
	], most: 1);

	// An out-of-action report's (docs/es1/simulation/mission-groups.md#going-out-of-the-fight).
	private readonly CampaignVariableWrites _loss = new(labels, [
		(Es1MissionGroup.Clear, WriteOperation.SetTo(0)),
		(Es1MissionGroup.AddOne, WriteOperation.AddOne),
		.. Enumerable.Range(Es1MissionGroup.FirstStore, Es1MissionGroup.LastStore - Es1MissionGroup.FirstStore + 1)
			.Select(code => ((short)code, WriteOperation.SetTo((short)(code - Es1MissionGroup.StoreBase)))),
	], most: 1);

	/// <summary>Draws a trigger's write as an entry of its Then list; answers whether it has one.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="locked">Whether every control is disabled.</param>
	public bool DrawTrigger(short guid, bool locked) {
		if (Writes(MissionSchema.ActionRow, guid).Count == 0) {
			return false;
		}

		Draw(_trigger, MissionSchema.ActionRow, guid, "Sets a campaign variable", locked);
		return true;
	}

	/// <summary>Draws a trigger's write as one line; answers whether it has one.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	public bool DrawTriggerLine(short guid) => _trigger.DrawLines(Writes(MissionSchema.ActionRow, guid));

	/// <summary>Draws the write a unit or group makes when it goes out of the fight.</summary>
	/// <param name="row">The record's row.</param>
	/// <param name="guid">The record's GUID.</param>
	/// <param name="heading">When it happens, as the section's heading.</param>
	public void DrawLoss(int row, short guid, string heading) => Draw(_loss, row, guid, heading, locked: false);

	/// <summary>Why a trigger cannot be given a write, or null when it can.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	public string? WhyNoAdd(short guid) => editor.WhyFixed(MissionSchema.ActionRow, guid)
		?? (Writes(MissionSchema.ActionRow, guid).Count > 0 ? "It sets one already, the most a trigger can." : null);

	/// <summary>Asks for a record's write to add 1 to the first campaign variable that is free and that nothing in the mission touches.</summary>
	/// <param name="row">The record's row.</param>
	/// <param name="guid">The record's GUID.</param>
	public void RequestAdd(int row, short guid) {
		var used = labels.Uses(source).Select(use => use.Variable).ToHashSet();
		short variable = Enumerable.Range(FirstFree, labels.Schema.CampaignVariables - FirstFree).Select(flag => (short)flag)
			.FirstOrDefault(flag => !used.Contains(flag), FirstFree);
		editor.Request(row, guid, variable, row == MissionSchema.ActionRow ? Es1ActionCode.AddOne : Es1MissionGroup.AddOne);
	}

	private void Draw(CampaignVariableWrites list, int row, short guid, string heading, bool locked) {
		string? why = editor.WhyFixed(row, guid);
		ImGui.PushID($"write{row}.{guid}");
		switch (list.Draw(heading, Writes(row, guid), source, locked || why != null, why)) {
			case SetWriteRequest set:
				editor.Request(row, guid, set.Variable, set.Op);
				break;
			case AddWriteRequest:
				RequestAdd(row, guid);
				break;
			case RemoveWriteRequest:
				editor.Request(row, guid, -1, -1);
				break;
		}

		EditorText.Reason(editor.Failure, "Not changed: ");
		ImGui.PopID();
	}

	// The record's write as a list of none or one, as its base sets it.
	private IReadOnlyList<(short Variable, short Op)> Writes(int row, short guid) {
		if (source.Layout.Entry(row, guid) is not { } entry) {
			return [];
		}

		var fields = Es1Field.VariableWrite(row);
		short variable = fields.Variable.Get(entry.Fields);
		return variable < 0 ? [] : [(variable, fields.Operation.Get(entry.Fields))];
	}
}
