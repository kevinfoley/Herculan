using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// Words a mission check's findings for the "Problems" list and Save's warning, which list the same sentences: the record a finding
/// is about, as the views call it ("Trigger 3"), marked "(in some loads)" when only some loads of the mission have the problem, what
/// is wrong in play, and what to change, a control by its label. The finding's own message, in <c>.MSN</c> terms, is the HercWorks
/// tools'. This words the problems both games have; each game's editor derives its own, which words the rest.
/// </summary>
/// <param name="names">The mission's names.</param>
/// <param name="layout">The layout.</param>
public abstract class MissionProblemText(MissionNames names, MissionLayout layout) {
	/// <summary>A finding's sentence.</summary>
	/// <param name="finding">The finding.</param>
	public string Sentence(EditorFinding finding) {
		var found = finding.Finding;
		string named = Who(finding);
		string who = named + (found.InSomeVersions ? " (in some loads)" : "");
		return Own(found, who) ?? found.Kind switch {
			MissionCheckKind.MissingRecord when found.RefersTo == MissionSchema.ConditionRow => MissingCondition(found, named),
			MissionCheckKind.MissingRecord => $"{who} references a missing {Thing(found.RefersTo)}.",
			MissionCheckKind.AreaAfterGap =>
				$"{who} never tests an area listed after an empty slot: remove that area and add it again.",
			MissionCheckKind.RosterFull =>
				$"Over maximum {RosterLimits.Noun(found.Row)} limit ({RosterCap(found.Row)}) by {found.Value - RosterCap(found.Row)}.",
			MissionCheckKind.UnknownRoster =>
				$"{who} is of a kind of group the mission has no case for ({found.Value}): only HERC, flyer and structure groups exist.",
			MissionCheckKind.PodCarriesLeaderOnly =>
				$"{who} arrives by drop pod with {found.Value} members, and the pod brings in only the first: the others come in "
				+ "where the mission placed them instead. Keep one member and place each other in a new group with "
				+ "\"Waits on\" set to the same trigger, or choose another arrival under \"Arrives\" in the trigger.",
			MissionCheckKind.SkipArrayFull when found.Row == MissionSchema.RouteRow =>
				$"{who} is over maximum waypoint limit ({SkippedCap(found.Row)}) by {found.Value - SkippedCap(found.Row)}, so in vanilla "
				+ "the mission crashes as it loads: remove waypoints.",
			MissionCheckKind.SkipArrayFull =>
				$"Over maximum {Thing(found.Row)} limit ({SkippedCap(found.Row)}) by {found.Value - SkippedCap(found.Row)}, so in vanilla "
				+ $"the mission crashes as it loads: {Fewer(found.Row)}.",
			_ => found.Message,
		};
	}

	/// <summary>The sentence of a problem only the game has, or that it words its own way; null to leave it to the shared ones.</summary>
	/// <param name="found">The finding.</param>
	/// <param name="who">The record it is about, as the sentence's subject.</param>
	protected abstract string? Own(MissionCheckFinding found, string who);

	/// <summary>The slots the game's simulator has for a roster.</summary>
	/// <param name="row">The roster row.</param>
	protected abstract int RosterCap(int row);

	/// <summary>The most records of a row that the simulator reads past as it loads a mission, or for the routes, waypoints of one.</summary>
	/// <param name="row">The row.</param>
	protected virtual int SkippedCap(int row) => SkipArrayLimits.Cap(row);

	/// <summary>The record a finding is about, as a sentence's subject: by the views' names, or by its kind where the layout has no number for it.</summary>
	/// <param name="finding">The finding.</param>
	protected virtual string Who(EditorFinding finding) {
		var found = finding.Finding;
		short guid = (short)found.Key;
		return found.Row switch {
			MissionSchema.ConditionRow => $"Condition {guid}",
			MissionSchema.HeaderRow => "The mission's settings",
			MissionSchema.PointRow => "A position",
			MissionSchema.HeadingRow => "A heading",
			MissionSchema.RouteRow => Numbered("Route", "A route", found.Row, guid),
			MissionSchema.AreaRow => Numbered("Trigger area", "A trigger area", found.Row, guid),
			MissionSchema.ActionRow => Numbered("Trigger", "A trigger", found.Row, guid),
			>= MissionSchema.MechRow and <= MissionSchema.StructureRow when guid != -1 => names.Object(new ObjectKey(found.Row, guid)).Full,
			MissionSchema.GroupRow when names.GroupInSentence(guid) is { Length: > 0 } group => char.ToUpperInvariant(group[0]) + group[1..],
			_ => "The mission",
		};
	}

	/// <summary>A record by its number, or by its kind alone where the layout has none for it.</summary>
	/// <param name="kind">What goes before the number.</param>
	/// <param name="unnumbered">What the record is called without one.</param>
	/// <param name="row">The record's row.</param>
	/// <param name="guid">Its GUID.</param>
	protected string Numbered(string kind, string unnumbered, int row, short guid) =>
		RecordName.NumberIn(layout, row, guid) is { } number ? $"{kind} {number}" : unnumbered;

	/// <summary>What a row holds.</summary>
	/// <param name="row">The row, or null for the target of a kind that names none.</param>
	protected virtual string Thing(int? row) => row switch {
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

	// How to bring a skipped row's count down, by what adds its records.
	private static string Fewer(int row) => row switch {
		MissionSchema.PointRow => "choose Edit > \"Remove unused positions\", or remove waypoints, trigger areas, or positions of their own from groups "
			+ "and objects",
		MissionSchema.HeadingRow => "remove headings of their own from groups and objects",
		MissionSchema.ActionRow => "remove triggers",
		_ => "remove trigger areas",
	};

	// A condition ref no row-1 record carries, which drops the record that carries it as a condition that never holds would: a
	// condition's own, that of a record that changes another, or the record's own, which a view opening with Present when can change.
	private static string MissingCondition(MissionCheckFinding found, string who) => found.Row switch {
		MissionSchema.ConditionRow => $"{who} depends on a missing condition, so it never holds.",
		_ when found.InSomeVersions => $"{who} changes under a missing condition, so that change never appears.",
		>= MissionSchema.RouteRow => $"{who} depends on a missing condition, so it never appears: choose another under \"Present when\".",
		_ => $"{who} depends on a missing condition, so it never appears.",
	};
}
