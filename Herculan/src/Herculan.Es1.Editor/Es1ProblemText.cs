using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;

namespace Herculan.Es1.Editor;

/// <summary><see cref="MissionProblemText"/> for ES1 (<see cref="Es1MissionCheck"/>), which adds what a mission needs the Expansion Pack for.</summary>
internal sealed class Es1ProblemText : MissionProblemText {
	private readonly Es1MissionNames _names;
	private readonly Func<int, string> _weaponName;
	private readonly bool _expansion;

	private Es1ProblemText(Es1MissionNames names, MissionLayout layout, Func<int, string> weaponName, bool expansion) : base(names, layout) {
		_names = names;
		_weaponName = weaponName;
		_expansion = expansion;
	}

	/// <summary>A finding's sentence.</summary>
	/// <param name="finding">The finding.</param>
	/// <param name="names">The mission's names.</param>
	/// <param name="layout">The layout.</param>
	/// <param name="weaponName">Names a weapon by its id.</param>
	/// <param name="expansion">Whether the check was made for the Expansion Pack's simulator.</param>
	public static string Of(EditorFinding finding, Es1MissionNames names, MissionLayout layout, Func<int, string> weaponName, bool expansion) =>
		new Es1ProblemText(names, layout, weaponName, expansion).Sentence(finding);

	/// <summary>
	/// A finding as the "Needs the Expansion Pack" list shows it, whose heading says what is the matter: the record, and what it
	/// uses where its name does not say.
	/// </summary>
	/// <param name="finding">The finding, one of <see cref="Es1MissionCheck.NotForBaseGame"/>'s.</param>
	/// <param name="names">The mission's names.</param>
	/// <param name="layout">The layout.</param>
	/// <param name="weaponName">Names a weapon by its id.</param>
	public static string Need(EditorFinding finding, Es1MissionNames names, MissionLayout layout, Func<int, string> weaponName) {
		var found = finding.Finding;
		var key = new ObjectKey(found.Row, (short)found.Key);
		string unit = found.Key == -1 ? "Random choice" : names.ObjectBrief(key);
		switch (found.Kind) {
			case MissionCheckKind.ExpansionTheater:
				return $"Theater: {Es1MissionSettingsWindow.Theaters.ElementAtOrDefault(found.Value) ?? $"{found.Value}"}";
			case MissionCheckKind.ExpansionZone:
				return $"Zone: {found.Value}";
			case MissionCheckKind.ExpansionType:
				// A variation or random choice can give the unit another type than the one it is named by.
				string type = names.TypeNamed(found.Row, found.Value);
				return found.Key != -1 && names.TypeName(key) == type ? unit : $"{unit}: {type}";
			case MissionCheckKind.ExpansionWeapon:
				return $"{unit}: {weaponName(found.Value)}";
			case MissionCheckKind.ExpansionArrival:
				string trigger = RecordName.NumberIn(layout, found.Row, key.Guid) is { } number ? $"Trigger {number}" : "Trigger";
				return $"{trigger}: arrival {Es1Arrivals.Kind((short)found.Value)}";
			case MissionCheckKind.OverBaseMarkers:
				return $"Map markers: {found.Value} (base game limit {Es1ObjectLimits.BaseMarkerCap})";
			default:
				return found.Message;
		}
	}

	/// <inheritdoc/>
	protected override int RosterCap(int row) => Es1UnitGroups.Cap(row);

	/// <inheritdoc/>
	/// <remarks>ES1's simulator reads past the triggers too.</remarks>
	protected override int SkippedCap(int row) => row == MissionSchema.ActionRow ? Es1MissionCheck.TriggerCap : base.SkippedCap(row);

	/// <inheritdoc/>
	protected override string? Own(MissionCheckFinding found, string who) => found.Kind switch {
		MissionCheckKind.HercGroupNoOrder =>
			$"{who} has no order its HERCs can follow, so they stand still: choose one under \"Order\".",
		MissionCheckKind.EmptyInSomeStates =>
			$"{who} is a group's target and has no members when they are absent, which the mission does not handle and "
			+ "can crash on. Set \"Present when\" on the group instead of its members.",
		MissionCheckKind.ObjectsFull =>
			$"Over maximum object limit ({Es1ObjectLimits.ObjectCap}) by {found.Value - Es1ObjectLimits.ObjectCap}, so in vanilla, units can "
			+ "lose track of each other and the mission can crash: remove HERCs, flyers or structures.",
		MissionCheckKind.MapMarkersFull =>
			$"Over maximum map marker limit ({Es1ObjectLimits.MarkerCap(_expansion)}) by {found.Value - Es1ObjectLimits.MarkerCap(_expansion)}, "
			+ "so in vanilla the mission can crash when the command screen's map is first drawn: remove HERCs, flyers or structures, or waypoints from "
			+ "the squad's route.",
		MissionCheckKind.SquadNoTarget =>
			$"{who} has no target, and the mission's type or the squad's order asks about it, so the mission has nothing to be won "
			+ "by: choose one under \"Target\", or another type in Mission Settings > General.",
		MissionCheckKind.TargetLater =>
			$"{who} loses its target, {_names.GroupInSentence((short)found.Value)}, which comes later in the mission file than the "
			+ "group does: choose it again under \"Target\".",
		MissionCheckKind.TargetSquadHerc =>
			$"{who} has a target in the player's squad, and in play its target is the first HERC the mission places instead: choose "
			+ "the squad's group under \"Target\".",
		MissionCheckKind.RepeatMisplaced =>
			$"{who} is set by two records, and in play the second changes another {Thing(found.Row)} instead, so both differ from "
			+ "what the editor shows.",
		MissionCheckKind.ExpansionTheater when Es1MissionSettingsWindow.Theaters.ElementAtOrDefault(found.Value) is { } theater =>
			$"{who} use the {theater} theater, which only the Expansion Pack has.",
		MissionCheckKind.ExpansionZone => $"{who} use zone {found.Value}, which only the Expansion Pack has.",
		MissionCheckKind.ExpansionType => $"{who} is a {Thing(found.Row)} that only the Expansion Pack has: {_names.TypeNamed(found.Row, found.Value)}.",
		MissionCheckKind.ExpansionWeapon => $"{who} carries a weapon that only the Expansion Pack has: {_weaponName(found.Value)}.",
		MissionCheckKind.ExpansionArrival =>
			$"{who} brings its groups in {Es1Arrivals.Kind((short)found.Value)}, which only the Expansion Pack does.",
		_ => null,
	};

	/// <inheritdoc/>
	/// <remarks>A template has no GUID, so it is called by what it is.</remarks>
	protected override string Who(EditorFinding finding) => finding.Finding is { Key: -1, Kind: MissionCheckKind.ExpansionType or MissionCheckKind.ExpansionWeapon }
		? "One of the random choices"
		: base.Who(finding);
}
