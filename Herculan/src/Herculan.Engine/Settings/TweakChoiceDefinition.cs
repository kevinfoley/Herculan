namespace Herculan.Engine.Settings;

/// <summary>One entry of a <see cref="TweakChoiceDefinition"/>'s list: the value it stores and how the menu labels it.</summary>
/// <param name="Value">The value the setting stores when this entry is chosen.</param>
/// <param name="LabelKey">The localization key of the entry's label.</param>
/// <param name="LabelArgument">
/// The argument the label's text is formatted with, its <c>{0}</c>, as a frame rate or a height; none for a label with no
/// argument.
/// </param>
public readonly record struct TweakChoice(int Value, string LabelKey, object? LabelArgument = null);

/// <summary>
/// The table the explanation window shows under its text: a row of column headings and the rows of cells under them.
/// </summary>
/// <param name="HeadingKeys">The localization keys of the column headings.</param>
/// <param name="Rows">Each row's cells, as localization keys; a cell with no entry in the table is shown as it is written.</param>
public sealed record TweakExplanationTable(IReadOnlyList<string> HeadingKeys, IReadOnlyList<IReadOnlyList<string>> Rows);

/// <summary>
/// A tweak setting that holds one value from a list, which the Tweaks menu shows as a dropdown in its "Preferences/Balance"
/// section above the checkboxes. Its value is kept in the same file as the <c>bool</c> tweaks (<see cref="TweakSettings"/>).
/// </summary>
public sealed class TweakChoiceDefinition : SettingDefinition<int> {
	private readonly Func<IReadOnlyList<TweakChoice>> _choices;

	/// <param name="id">The setting's ID, also the prefix of its localization keys.</param>
	/// <param name="defaultValue">The value the setting has before the player chooses one, and the Defaults preset's.</param>
	/// <param name="recommendedValue">The Recommended preset's value.</param>
	/// <param name="choices">
	/// The entries the dropdown offers, in the order it lists them, read each time the menu draws, so a list that depends on
	/// the machine, as a list of heights does on the monitor, is current.
	/// </param>
	/// <param name="explanation">
	/// What a "What's this about?" button beside the dropdown opens: the setting's <c>.explanation</c> text and the table under
	/// it; null for no button.
	/// </param>
	/// <param name="legacyId">
	/// The ID of the <c>bool</c> tweak this setting replaces, read when the file holds no value for this one; null for none.
	/// </param>
	/// <param name="fromLegacy">The value a stored <paramref name="legacyId"/> value stands for.</param>
	/// <param name="hidden">Whether the menu leaves the setting out.</param>
	/// <param name="disabledWhen">
	/// The game's test of whether the setting is disabled, or null for one that never is (<see cref="SettingDefinition{T}.IsDisabled"/>).
	/// </param>
	/// <param name="disabledReasonKey">
	/// The localization key of why it is disabled, shown as the dropdown's tooltip; required with <paramref name="disabledWhen"/>.
	/// </param>
	public TweakChoiceDefinition(string id, int defaultValue, int recommendedValue, Func<IReadOnlyList<TweakChoice>> choices,
			TweakExplanationTable? explanation = null, string? legacyId = null, Func<bool, int>? fromLegacy = null, bool hidden = false,
			Func<bool>? disabledWhen = null, string? disabledReasonKey = null)
		: base(id, defaultValue, recommendedValue, hidden, disabledWhen, disabledReasonKey) {
		_choices = choices;
		Explanation = explanation;
		ExplanationKey = $"{id}.explanation";
		LegacyId = legacyId;
		FromLegacy = fromLegacy;
	}

	/// <summary>The entries the dropdown offers, in the order it lists them.</summary>
	public IReadOnlyList<TweakChoice> Choices => _choices();

	/// <summary>The table the explanation window shows under its text; null when the setting has no explanation window.</summary>
	public TweakExplanationTable? Explanation { get; }

	/// <summary>The localization key of the explanation window's text.</summary>
	public string ExplanationKey { get; }

	/// <summary>The ID of the <c>bool</c> tweak this setting replaces; null for none.</summary>
	public string? LegacyId { get; }

	/// <summary>The value a stored <see cref="LegacyId"/> value stands for; null when there is no legacy tweak.</summary>
	public Func<bool, int>? FromLegacy { get; }

	/// <summary>Whether <paramref name="value"/> is one of <see cref="Choices"/>.</summary>
	/// <param name="value">The value.</param>
	public bool Offers(int value) => Choices.Any(c => c.Value == value);
}
