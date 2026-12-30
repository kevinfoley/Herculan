using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.Struct;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Es2.Shell;

namespace Herculan.Es2.Editor;

/// <summary>
/// What ES2 adds to the random tables: a herc option told apart by its weapons, a structure option titled as its view titles it,
/// ground vehicles told from structures, the records only ES2 has, and when the launch gives the squad other HERCs.
/// </summary>
internal sealed class Es2RandomTables : RandomTables {
	// A campaign mission's squad pilots the career's HERCs.
	private static readonly RandomTableUnused CareerSquad = new("Not used: campaign missions use the career's HERCs.",
		"No effect in play: campaign missions use the career's HERCs.");

	// On practice rows 4 to 7 the player pilots the practice screen's Herc Type.
	private static readonly RandomTableUnused HercType = new("Not used: the player pilots the Herc Type chosen on the practice screen.",
		"No effect in play: the player pilots the Herc Type chosen on the practice screen.");

	// A practice or demo mission's load leaves the last squadmate listed behind (a retail bug).
	private static readonly RandomTableUnused LeftBehind = new("Not used: the last squadmate listed stays behind (a vanilla bug).");

	// A squadmate past a gap in group 0's member slots, which no squad build reads.
	private static readonly RandomTableUnused AfterGap = new("Not used: it comes after a gap in the squad's list.");

	private readonly Es2MissionIndex _index;
	private readonly Es2MissionNames _names;
	private readonly MissionSquad _squad;

	/// <param name="names">What the records picking from a table are named by.</param>
	/// <param name="squad">Which Hercs the mission's squad pilots, which says when a squad HERC's pick has no effect.</param>
	public Es2RandomTables(Es2MissionDocument source, Es2MissionIndex index, Es2MissionNames names, MissionSquad squad) : base(source, index, names) {
		_index = index;
		_names = names;
		_squad = squad;
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A herc's chassis, and its weapons when another option has that chassis; a structure's or ground vehicle's kind and the name
	/// the MFD prints (<see cref="RosterTypeNames.StructureTitle"/>).
	/// </remarks>
	protected override string Detailed(MapObject record, IReadOnlyList<MapObject?> others) => record switch {
		MechRosterEntry144 herc when others.OfType<MechRosterEntry144>().Any(other => other.TypeIndex == herc.TypeIndex) =>
			$"{_names.TypeOf(herc)}: {Weapons(herc)}",
		BaseRosterEntry62 structure => _names.Types.StructureTitle(structure),
		_ => base.Detailed(record, others),
	};

	/// <inheritdoc/>
	protected override string StructureNoun(MapObject? first) =>
		first is BaseRosterEntry62 structure && _names.Types.IsVehicle(structure) ? "ground vehicle" : base.StructureNoun(first);

	/// <inheritdoc/>
	protected override (string Label, EditorSelection? Target)? OwnReference(MsnRecordId record) => record.Row switch {
		Es2MissionSchema.MovieRow => ("A briefing movie", null),
		Es2MissionSchema.TextRow => ("The mission text", null),
		Es2MissionSchema.DebriefRow => ("The debrief", null),
		Es2MissionSchema.ObjectiveRow => (_names.Objective(record.Index).Full, new ObjectiveSelection(record.Index)),
		_ => base.OwnReference(record),
	};

	/// <inheritdoc/>
	protected override (string Label, EditorSelection? Target) Named(int row, short guid) => row switch {
		Es2MissionSchema.TimerRow => (_names.Countdown(guid).Full, new TimerSelection(guid)),
		Es2MissionSchema.OrderRow => ("An order", null),
		_ => base.Named(row, guid),
	};

	/// <inheritdoc/>
	/// <remarks>
	/// By the launch's rule (<see cref="MissionSquad"/>) and the squad build's list: group 0's members in the unbroken run from its
	/// second slot, the last of which a practice or demo mission's load leaves behind.
	/// </remarks>
	protected override RandomTableUnused? SquadUnused(PlannedObject planned) {
		if (_squad.PlayerMachine == PlayerMachineSource.CareerSquad) {
			return CareerSquad;
		}

		if (planned.MemberIndex == 0) {
			return _squad.PlayerMachine == PlayerMachineSource.HercType ? HercType : null;
		}

		var members = _index.Plan.Objects.Where(placed => placed.Squad).Select(placed => placed.MemberIndex).ToHashSet();
		int run = 0;
		while (members.Contains(run + 1)) {
			run++;
		}

		return planned.MemberIndex > run ? AfterGap
			: planned.MemberIndex == run && _squad.LeavesLastSquadmate ? LeftBehind
			: null;
	}

	// A herc's weapons by name, its empty mounts and the slots past its capacity left out.
	private static string Weapons(MechRosterEntry144 herc) {
		var names = herc.WeaponRefs.Where(weapon => weapon > 0).Select(weapon => WeaponLUT.GetById(weapon)?.Name ?? $"weapon {weapon}").ToList();
		return names.Count > 0 ? string.Join(", ", names) : "no weapons";
	}
}
