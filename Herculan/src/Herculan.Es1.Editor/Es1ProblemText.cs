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
		MissionCheckKind.OverBaseMarkers =>
			$"Over the base game's map marker limit ({Es1ObjectLimits.BaseMarkerCap}) by {found.Value - Es1ObjectLimits.BaseMarkerCap}, so the "
			+ "mission can crash the vanilla base game: remove HERCs, flyers or structures, or waypoints from the squad's route.",
		_ => null,
	};

	/// <inheritdoc/>
	/// <remarks>A template has no GUID, so it is called by what it is.</remarks>
	protected override string Who(EditorFinding finding) => finding.Finding is { Key: -1, Kind: MissionCheckKind.ExpansionType or MissionCheckKind.ExpansionWeapon }
		? "One of the random choices"
		: base.Who(finding);
}
