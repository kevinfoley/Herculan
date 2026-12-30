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
			.Concat((mission.Actions ?? []).Select(action => (action.Flag, action.Operation switch {
				Es1ActionCode.AddOne => VariableUse.TriggerAdds,
				Es1ActionCode.Clear => VariableUse.TriggerClears,
				_ => VariableUse.TriggerNames,
			})))
			.Concat((mission.Mechs ?? []).Select(record => (record.OutOfActionFlag, VariableUse.OutOfFight)))
			.Concat((mission.Flyers ?? []).Select(record => (record.OutOfActionFlag, VariableUse.OutOfFight)))
			.Concat((mission.Bases ?? []).Select(record => (record.OutOfActionFlag, VariableUse.OutOfFight)))
			.Concat((mission.Groups ?? []).Select(record => (record.OutOfActionFlag, VariableUse.OutOfFight)))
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
