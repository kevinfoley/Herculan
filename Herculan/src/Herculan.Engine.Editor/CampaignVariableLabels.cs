using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// What a campaign variable the game sets holds, and what the game does with one a mission sets, for the campaign variable
/// picker's lists, the Present when sentence (<see cref="PresenceSentences"/>) and the sentences of the writes. The UI calls a
/// campaign flag a campaign variable. Each game's editor derives its own, which names the variables whose meaning is known.
/// </summary>
/// <param name="schema">The game's mission schema.</param>
public abstract class CampaignVariableLabels(MissionSchema schema) {
	/// <summary>The game's mission schema.</summary>
	public MissionSchema Schema { get; } = schema;

	/// <summary>Every campaign variable a mission touches, in number order, with how many of its records touch it each way.</summary>
	/// <param name="source">The mission.</param>
	public abstract IReadOnlyList<CampaignVariableUse> Uses(MissionDocument source);

	/// <summary>The variables the game sets, in number order: those <see cref="Label"/> names.</summary>
	public abstract IReadOnlyList<short> Set { get; }

	/// <summary>
	/// The variables the game reads after the mission to pay or grant something, in number order: those <see cref="Effect"/>
	/// names.
	/// </summary>
	public abstract IReadOnlyList<short> ReadAfter { get; }

	/// <summary>Whether a variable is always 0 in a mission loaded outside the campaign.</summary>
	/// <param name="flag">The campaign variable.</param>
	public abstract bool ZeroOutsideCampaign(int flag);

	/// <summary>Which variables are 0 outside the campaign, as a clause ("outside the campaign every campaign variable is 0").</summary>
	public abstract string OutsideCampaign { get; }

	/// <summary>What a variable holds, as a list entry names it, for one the game sets; null for any other.</summary>
	/// <param name="flag">The campaign variable.</param>
	public abstract string? Label(int flag);

	/// <summary>What the game does with a variable as the mission left it, in a campaign; null for one it does not read.</summary>
	/// <param name="flag">The campaign variable.</param>
	public abstract string? Effect(int flag);

	/// <summary>
	/// What a mission's write to a variable amounts to, for one the game sets: what it holds and what replaces the value
	/// written; null for any other.
	/// </summary>
	/// <param name="flag">The campaign variable.</param>
	public abstract string? WriteLabel(int flag);

	/// <summary>
	/// A variable as a sentence names it: what it holds where <see cref="Label"/> says, else "campaign variable N", with what
	/// the game does with it after (<see cref="Effect"/>) where it reads it.
	/// </summary>
	/// <param name="flag">The campaign variable.</param>
	/// <param name="atDebrief">Whether the sentence reads as the debrief's conditions read it, just after the mission.</param>
	public virtual string Phrase(int flag, bool atDebrief = false) => Phrase(flag, Effect(flag));

	/// <summary>A variable as a picker shows it chosen: its label, else "Campaign variable N", with its <see cref="Effect"/>.</summary>
	/// <param name="flag">The campaign variable.</param>
	public string Name(int flag) => Label(flag) ?? Numbered(flag, Effect(flag));

	/// <summary>A variable as a write's sentence names it: "campaign variable N", with what a write to it amounts to where the game sets or reads it.</summary>
	/// <param name="flag">The campaign variable.</param>
	public string WritePhrase(int flag) => Phrase(flag, WriteLabel(flag) ?? Effect(flag));

	/// <summary>A variable as the picker for a write shows it chosen: its <see cref="WriteLabel"/>, else as <see cref="Name"/>.</summary>
	/// <param name="flag">The campaign variable.</param>
	public string WriteName(int flag) => WriteLabel(flag) ?? Numbered(flag, Effect(flag));

	/// <summary>The values of a variable that have a meaning, each with the test written for it; empty for a number.</summary>
	/// <param name="flag">The campaign variable.</param>
	/// <param name="atDebrief">Whether the sentences read as the debrief's conditions do (<see cref="Phrase(int, bool)"/>).</param>
	public virtual IReadOnlyList<VariableMeaning> Meanings(int flag, bool atDebrief = false) => [];

	/// <summary>
	/// The meaning a clause tests for: the one of its variable's <see cref="Meanings"/> whose value alone of
	/// theirs the test holds for (<c>&gt; 0</c>, <c>= 1</c> and <c>&gt;= 1</c> all test for 1 of 0 and 1); null when there is none.
	/// </summary>
	/// <param name="clause">The clause.</param>
	/// <param name="atDebrief">Whether the meanings read as the debrief's conditions do.</param>
	public VariableMeaning? MeaningOf(VariableClause clause, bool atDebrief = false) {
		var held = Meanings(clause.Variable, atDebrief).Where(meaning => Schema.Holds(clause, meaning.Value)).ToList();
		return held.Count == 1 ? held[0] : null;
	}

	// "campaign variable N", with <meaning> in brackets when there is one.
	private static string Phrase(int flag, string? meaning) =>
		meaning == null ? $"campaign variable {flag}" : $"campaign variable {flag} ({Lower(meaning)})";

	// "Campaign variable N", with <meaning> after a colon when there is one.
	private static string Numbered(int flag, string? meaning) =>
		meaning == null ? $"Campaign variable {flag}" : $"Campaign variable {flag}: {meaning}";

	// <text> with its first letter lower case, for the middle of a sentence; a leading acronym ("ECM", "HERC") is kept.
	private static string Lower(string text) =>
		text.Length > 1 && char.IsUpper(text[0]) && char.IsLower(text[1]) ? char.ToLowerInvariant(text[0]) + text[1..] : text;
}

/// <summary>
/// A value of a campaign variable that has a meaning (<see cref="CampaignVariableLabels.Meanings"/>).
/// </summary>
/// <param name="Value">The value.</param>
/// <param name="Name">The meaning's name in a choice.</param>
/// <param name="Sentence">The sentence saying the variable holds the value.</param>
/// <param name="Operator">The operator of the test written for it.</param>
/// <param name="Operand">The operand of the test written for it.</param>
public sealed record VariableMeaning(short Value, string Name, string Sentence, short Operator, short Operand);
