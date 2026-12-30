using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;

namespace Herculan.Es1.Editor;

/// <summary>
/// The "Problems" list's sentence for a finding of <see cref="Es1MissionCheck"/>: the record it names as the views name it, what is
/// wrong in play, and what to change, a control by its label. Save's warning lists the same sentences.
/// </summary>
internal static class Es1ProblemText {
	/// <summary>A finding's sentence.</summary>
	/// <param name="found">The finding.</param>
	/// <param name="names">The mission's names.</param>
	/// <param name="layout">The layout.</param>
	/// <param name="weaponName">Names a weapon by its id.</param>
	/// <param name="expansion">Whether the check was made for the Expansion Pack's simulator.</param>
	public static string Of(MissionCheckFinding found, Es1MissionNames names, MissionLayout layout, Func<int, string> weaponName, bool expansion) {
		string named = Who(found, names, layout);
		string who = named + (found.InSomeVersions ? " (in some loads)" : "");
		return found.Kind switch {
			MissionCheckKind.MissingRecord when found.RefersTo == MissionSchema.ConditionRow => MissingCondition(found, named),
			MissionCheckKind.MissingRecord => $"{who} references a missing {Thing(found.RefersTo)}.",
			MissionCheckKind.AreaAfterGap =>
				$"{who} never tests an area listed after an empty slot: remove that area and add it again.",
			MissionCheckKind.RosterFull =>
				$"Over maximum {RosterLimits.Noun(found.Row)} limit ({Es1UnitGroups.Cap(found.Row)}) by {found.Value - Es1UnitGroups.Cap(found.Row)}.",
			MissionCheckKind.UnknownRoster =>
				$"{who} is of a kind of group the mission has no case for ({found.Value}): only HERC, flyer and structure groups exist.",
			MissionCheckKind.HercGroupNoOrder =>
				$"{who} has no order its HERCs can follow, so they stand still: choose one under \"Order\".",
			MissionCheckKind.EmptyInSomeStates =>
				$"{who} is a group's target and has no members in the loads where they are absent, which the mission does not handle and "
				+ "can crash on. Set \"Present when\" on the group instead of its members.",
			MissionCheckKind.PodCarriesLeaderOnly =>
				$"{who} arrives by drop pod with {found.Value} members, and the pod brings in only the first: the others come in "
				+ "where the mission placed them instead. Keep one member and place each other in a new group with "
				+ "\"Waits on\" set to the same trigger, or choose another arrival under \"Arrives\" in the trigger.",
			MissionCheckKind.SkipArrayFull => OverLimit(found, who),
			MissionCheckKind.ObjectsFull =>
				$"Over maximum object limit ({Es1ObjectLimits.ObjectCap}) by {found.Value - Es1ObjectLimits.ObjectCap}, so in vanilla, units can "
				+ "lose track of each other and the mission can crash: remove HERCs, flyers or structures.",
			MissionCheckKind.MapMarkersFull =>
				$"Over maximum map marker limit ({Es1ObjectLimits.MarkerCap(expansion)}) by {found.Value - Es1ObjectLimits.MarkerCap(expansion)}, "
				+ "so in vanilla the mission can crash when the command screen's map is first drawn: remove HERCs, flyers or structures, or waypoints from "
				+ "the squad's route.",
			MissionCheckKind.SquadNoTarget =>
				$"{who} has no target, and the mission's type or the squad's order asks about it, so the mission has nothing to be won "
				+ "by: choose one under \"Target\", or another type in Mission Settings > General.",
			MissionCheckKind.TargetLater =>
				$"{who} loses its target, {names.GroupInSentence((short)found.Value)}, which comes later in the mission file than the "
				+ "group does: choose it again under \"Target\".",
			MissionCheckKind.RepeatMisplaced =>
				$"{who} is set by two records, and in play the second changes another {Thing(found.Row)} instead, so both differ from "
				+ "what the editor shows.",
			MissionCheckKind.ExpansionTheater when Es1SettingsWindow.Theaters.ElementAtOrDefault(found.Value) is { } theater =>
				$"{who} use the {theater} theater, which only the Expansion Pack has.",
			MissionCheckKind.ExpansionZone => $"{who} use zone {found.Value}, which only the Expansion Pack has.",
			MissionCheckKind.ExpansionType => $"{who} is a {Thing(found.Row)} that only the Expansion Pack has: {names.TypeNamed(found.Row, found.Value)}.",
			MissionCheckKind.ExpansionWeapon => $"{who} carries a weapon that only the Expansion Pack has: {weaponName(found.Value)}.",
			MissionCheckKind.ExpansionArrival =>
				$"{who} brings its groups in {Es1Arrivals.Kind((short)found.Value)}, which only the Expansion Pack does.",
			_ => found.Message,
		};
	}

	private static string OverLimit(MissionCheckFinding found, string who) {
		int cap = found.Row == MissionSchema.ActionRow ? Es1MissionCheck.TriggerCap : SkipArrayLimits.Cap(found.Row);
		if (found.Row == MissionSchema.RouteRow) {
			return $"{who} is over maximum waypoint limit ({cap}) by {found.Value - cap}, so in vanilla the mission crashes as it loads: "
				+ "remove waypoints.";
		}

		string fewer = found.Row switch {
			MissionSchema.PointRow => "choose Edit > \"Remove unused positions\", or remove waypoints, trigger areas, or positions of their own from groups "
				+ "and objects",
			MissionSchema.HeadingRow => "remove headings of their own from groups and objects",
			MissionSchema.ActionRow => "remove triggers",
			_ => "remove trigger areas",
		};
		return $"Over maximum {Thing(found.Row)} limit ({cap}) by {found.Value - cap}, so in vanilla the mission crashes as it loads: {fewer}.";
	}

	// A condition no record carries drops the record that depends on it, as one that never holds would.
	private static string MissingCondition(MissionCheckFinding found, string who) => found.Row switch {
		MissionSchema.ConditionRow => $"{who} depends on a missing condition, so it never holds.",
		_ when found.InSomeVersions => $"{who} changes under a missing condition, so that change never appears.",
		>= MissionSchema.RouteRow => $"{who} depends on a missing condition, so it never appears: choose another under \"Present when\".",
		_ => $"{who} depends on a missing condition, so it never appears.",
	};

	// The record a finding names, as a sentence's subject.
	private static string Who(MissionCheckFinding found, Es1MissionNames names, MissionLayout layout) {
		short guid = (short)found.Key;
		return found.Row switch {
			MissionSchema.ConditionRow => $"Condition {guid}",
			MissionSchema.HeaderRow => "The mission's settings",
			MissionSchema.PointRow => "A position",
			MissionSchema.HeadingRow => "A heading",
			MissionSchema.RouteRow => RecordName.NumberIn(layout, found.Row, guid) is { } route ? $"Route {route}" : "A route",
			MissionSchema.AreaRow => RecordName.NumberIn(layout, found.Row, guid) is { } area ? $"Trigger area {area}" : "A trigger area",
			MissionSchema.ActionRow => RecordName.NumberIn(layout, found.Row, guid) is { } trigger ? $"Trigger {trigger}" : "A trigger",
			>= MissionSchema.MechRow and <= MissionSchema.StructureRow when guid != -1 => names.Object(new ObjectKey(found.Row, guid)).Full,
			MissionSchema.GroupRow when names.GroupInSentence(guid) is { Length: > 0 } group => char.ToUpperInvariant(group[0]) + group[1..],
			>= MissionSchema.MechRow and <= MissionSchema.StructureRow when found.Kind is MissionCheckKind.ExpansionType or MissionCheckKind.ExpansionWeapon =>
				"One of the random choices",
			_ => "The mission",
		};
	}

	// What a row holds.
	private static string Thing(int? row) => row switch {
		MissionSchema.PointRow => "position",
		MissionSchema.HeadingRow => "heading",
		MissionSchema.RouteRow => "route",
		MissionSchema.AreaRow => "trigger area",
		MissionSchema.ActionRow => "trigger",
		MissionSchema.MechRow => "HERC",
		MissionSchema.FlyerRow => "flyer",
		MissionSchema.StructureRow => "structure",
		MissionSchema.GroupRow => "group",
		_ => "target",
	};
}
