using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;
using ImGuiNET;
using Es1ActionCode = Herculan.Es1.Sim.Es1Action;

namespace Herculan.Es1.Editor;

/// <summary>
/// ES1's campaign variables: what those the game sets hold, and what it does with one after the mission
/// (docs/es1/campaign-continuity.md#the-flags).
/// </summary>
/// <param name="weaponName">Names a weapon by its id.</param>
/// <param name="expansion">Whether the install is the Expansion Pack's, whose own campaign stocks weapons from four more variables.</param>
internal sealed class Es1CampaignVariableLabels(Func<int, string> weaponName, bool expansion) : CampaignVariableLabels(Es1MissionSchema.Instance) {
	private const int KilogramsPerTon = 1000;

	private static readonly string[] Ordinals = ["First", "Second", "Third"];

	/// <inheritdoc/>
	public override IReadOnlyList<short> Set { get; } = [0, 1, 2, 3, 4, 5, 6];

	/// <inheritdoc/>
	public override IReadOnlyList<short> ReadAfter { get; } = Enumerable.Range(0, Es1MissionSchema.Instance.CampaignVariables)
		.Where(flag => flag == Es1MissionResults.SalvageBonusFlag || Es1CareerAfterMission.StockedWeapon(flag, expansion) != null)
		.Select(flag => (short)flag).ToList();

	/// <inheritdoc/>
	/// <remarks>docs/es1/formats/msn-mission-file.md#the-flags: a single mission has 99 in 1, the player's setting in 3 and draws in 4 to 6.</remarks>
	public override bool ZeroOutsideCampaign(int flag) => flag is not (1 or (>= 3 and <= 6));

	/// <inheritdoc/>
	public override string OutsideCampaign => "outside the campaign campaign variable 1 is 99, and every other is 0 except the time of day "
		+ "setting and the three random numbers";

	/// <inheritdoc/>
	public override string? Label(int flag) => flag switch {
		0 => "Which debriefing the previous mission ended with",
		1 => "Campaign number (99 in a single mission)",
		2 => "Mission index in campaign (first is 0)",
		3 => "Time of day chosen for single missions (0 day, 1 dusk, 2 night)",
		>= 4 and <= 6 => $"{Ordinals[flag - 4]} random number (0 to 11, picked at each load)",
		_ => null,
	};

	/// <inheritdoc/>
	public override string Phrase(int flag, bool atDebrief = false) => flag switch {
		1 => "the campaign number",
		2 => "the mission index in its campaign",
		3 => "the time of day chosen for single missions",
		>= 4 and <= 6 => $"the {Ordinals[flag - 4].ToLowerInvariant()} random number",
		_ => base.Phrase(flag, atDebrief),
	};

	/// <inheritdoc/>
	public override string? Effect(int flag) =>
		flag == Es1MissionResults.SalvageBonusFlag
			? $"Salvage added after the mission: {Es1MissionResults.SalvageBonusPerFlag / KilogramsPerTon} tons for each 1"
		: Es1CareerAfterMission.StockedWeapon(flag, expansion) is { } weapon
			? $"{weaponName(weapon)} units added to the stock after the mission"
				+ (Es1CareerAfterMission.StockedWeapon(flag, expansion: false) == null ? ", in the Expansion Pack's campaign" : "")
		: null;

	/// <inheritdoc/>
	public override string? WriteLabel(int flag) => flag switch {
		0 => "Which debriefing the previous mission ended with; this mission's replaces it",
		1 => "Campaign number; the next mission's load sets it again",
		2 => "Mission index in campaign; the next mission's load sets it again",
		3 => "Time of day chosen for single missions; the next mission's load sets it again",
		>= 4 and <= 6 => $"{Ordinals[flag - 4]} random number; the next mission's load sets it again",
		_ => null,
	};

	/// <inheritdoc/>
	public override IReadOnlyList<CampaignVariableUse> Uses(MissionDocument source) {
		var mission = ((Es1MissionDocument)source).Mission;
		IEnumerable<(short Variable, VariableUse Use)> touches = (mission.Conditions ?? []).Where(condition => condition.Type == ConditionEditing.FlagTest)
			.Select(condition => (Variable: condition.FlagIndexOrRangeLower, Use: VariableUse.Tested))
			.Concat((mission.Actions ?? []).Select(action => (action.Word1A, action.Word1C switch {
				Es1ActionCode.AddOne => VariableUse.TriggerAdds,
				Es1ActionCode.Clear => VariableUse.TriggerClears,
				_ => VariableUse.TriggerNames,
			})))
			.Concat((mission.Mechs ?? []).Select(record => (record.Word4A, VariableUse.OutOfFight)))
			.Concat((mission.Flyers ?? []).Select(record => (record.Word36, VariableUse.OutOfFight)))
			.Concat((mission.Bases ?? []).Select(record => (record.Word0E, VariableUse.OutOfFight)))
			.Concat((mission.Groups ?? []).Select(record => (record.Word54, VariableUse.OutOfFight)))
			.Concat(PassageVariables((Es1MissionDocument)source).Select(variable => (variable, VariableUse.PicksText)));
		return touches.Where(touch => touch.Variable >= 0 && touch.Variable < Schema.CampaignVariables)
			.GroupBy(touch => touch.Variable).OrderBy(uses => uses.Key)
			.Select(uses => new CampaignVariableUse(uses.Key, uses.GroupBy(touch => touch.Use).ToDictionary(use => use.Key, use => use.Count())))
			.ToList();
	}

	// The variable each varying passage of the text follows, in every language: once for a passage that follows the same one in each.
	private static IEnumerable<short> PassageVariables(Es1MissionDocument source) =>
		Enum.GetValues<Es1TextLanguage>().Select(source.TextIn).OfType<Es1MissionText>()
			.SelectMany(text => text.Blocks.GroupBy(block => block.Tag))
			.SelectMany(blocks => blocks.SelectMany((block, ordinal) => Es1TextEditing.Choices(block)
				.Select((choice, index) => (Tag: blocks.Key, Ordinal: ordinal, Index: index, Variable: choice.FlagIndex))))
			.Distinct().Select(passage => passage.Variable);
}

/// <summary>Sets the one campaign variable write a trigger, unit or group holds, each edit one step of the undo history.</summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
internal sealed class Es1VariableWriteEditor(Es1MissionDocument source, EditHistory history, SceneSync sync) : IEditorTool {
	private Func<string?>? _requested;
	private (int Row, short Guid)? _asked;
	private string? _failure;

	/// <summary>Why the last edit run could not be made, when it was of this record; else null.</summary>
	/// <param name="row">The record's row.</param>
	/// <param name="guid">The record's GUID.</param>
	public string? FailureOf(int row, short guid) => _asked == (row, guid) ? _failure : null;

	/// <summary>Why a record's write cannot be changed, or null when it can.</summary>
	/// <param name="row">The record's row.</param>
	/// <param name="guid">The record's GUID.</param>
	public string? WhyFixed(int row, short guid) => source.Layout.Entry(row, guid) == null ? "It is not in the mission."
		: source.SuppliedByTemplate(Es1Field.VariableWrite(row).Variable, guid) ? "A random table supplies it."
		: null;

	/// <summary>Asks for a record's write to be a campaign variable and an operation.</summary>
	/// <param name="row">The record's row.</param>
	/// <param name="guid">The record's GUID.</param>
	/// <param name="variable">The campaign variable, or <c>-1</c> for no write.</param>
	/// <param name="operation">The operation's code, or <c>-1</c>.</param>
	public void Request(int row, short guid, short variable, short operation) {
		_asked = (row, guid);
		_requested = () => WhyFixed(row, guid) ?? Es1Edits.Commit(history, sync, () => source.Change(() => {
			var fields = Es1Field.VariableWrite(row);
			source.SetField(fields.Variable, guid, variable);
			source.SetField(fields.Operation, guid, operation);
		}));
	}

	/// <summary>Makes the edit asked for since the last call, if any.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			_failure = edit();
		}
	}
}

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

		EditorText.Reason(editor.FailureOf(row, guid), "Not changed: ");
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
