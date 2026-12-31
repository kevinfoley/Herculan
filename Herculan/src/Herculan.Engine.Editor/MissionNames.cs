using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// How the editor names a mission's groups, objects, trigger areas, routes and triggers: by what each
/// is and does, built from the <c>.MSN</c>'s layout (<see cref="MissionIndex"/>), with its number in its row as
/// <see cref="RecordName.Number"/>, or leading the text for a group, route or trigger (docs/herculan/editor-design.md#writing-the-editors-ui). The one source of
/// names for titles, links, pickers, outliner rows, delete blockers and the Toolbox. A name refers to another record by its
/// number alone where naming it in full would loop (an area by the triggers testing it, a trigger by its areas), and a
/// sentence names a group by <see cref="GroupInSentence"/>, its team and roster. Each game's editor derives its own, which
/// supplies the names of its types and what its triggers do, and adds the records only its missions have.
/// </summary>
public abstract class MissionNames {
	private readonly MissionIndex _index;

	/// <param name="index">The mission's index.</param>
	protected MissionNames(MissionIndex index) => _index = index;

	private MissionLayout Layout => _index.Layout;

	// ---- Groups ------------------------------------------------------------------------------------

	/// <summary>
	/// A row-16 group by its number, then its team, roster and members.
	/// </summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public RecordName Group(short guid) {
		if (_index.Group(guid) is not { } group) {
			return new RecordName("A group not in the mission");
		}

		if (IsSquad(group)) {
			return new RecordName("Player's squad");
		}

		return new RecordName($"Group {group.Number}: {Team(group)} {Roster(group)} ({Members(group)})");
	}

	/// <summary>A row-16 group by its team and roster alone.</summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public RecordName GroupBrief(short guid) {
		if (_index.Group(guid) is not { } group) {
			return new RecordName("A group not in the mission");
		}

		return IsSquad(group) ? new RecordName("Player's squad") : new RecordName($"Group {group.Number}: {Team(group)} {Roster(group)}");
	}

	/// <summary>
	/// A row-16 group inside a sentence.
	/// </summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public string GroupInSentence(short guid) =>
		_index.Group(guid) is { } group && IsSquad(group) ? "the player's squad" : GroupBrief(guid).Full;

	/// <summary>Whether a sentence about a group takes a plural verb: every group but the player's squad.</summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public bool GroupPlural(short guid) => _index.Group(guid) is not { } group || !IsSquad(group);

	private static bool IsSquad(PlannedGroup group) => group.IsSquad;

	private static string Team(PlannedGroup group) => group.Team == Editor.Team.Cybrid ? "Cybrid" : "Human";

	// The members' kind when they are all of one, else the kind of the group's roster row.
	private string Roster(PlannedGroup group) =>
		group.Members.Select(Kind).Distinct().ToList() is [var only] ? only : KindOfRow(group.MemberRow);

	/// <summary>What records of a record's kind are called, plural: HERCs, flyers or structures, by its row.</summary>
	/// <param name="key">The roster record.</param>
	protected virtual string Kind(ObjectKey key) => KindOfRow(key.Row);

	private static string KindOfRow(int row) => row switch {
		MissionSchema.MechRow => "HERCs",
		MissionSchema.FlyerRow => "flyers",
		MissionSchema.StructureRow => "structures",
		_ => "group",
	};

	// Each member type once, in member order, counted when there are several.
	private string Members(PlannedGroup group) {
		if (group.Members.Count == 0) {
			return "no members";
		}

		var counts = new List<(string Type, int Count)>();
		foreach (var key in group.Members) {
			string type = TypeName(key);
			int at = counts.FindIndex(entry => entry.Type == type);
			if (at < 0) {
				counts.Add((type, 1));
			} else {
				counts[at] = (type, counts[at].Count + 1);
			}
		}

		return string.Join(", ", counts.Select(entry => entry.Count > 1 ? $"{entry.Type} x{entry.Count}" : entry.Type));
	}

	// ---- Objects -----------------------------------------------------------------------------------

	/// <summary>A roster record's type by name (<see cref="TypeOf"/>).</summary>
	/// <param name="key">The roster record.</param>
	public string TypeName(ObjectKey key) => TypeOf(Layout.Entry(key.Row, key.Guid)?.Fields);

	/// <summary>The name of a roster record's type, or what stands in for one.</summary>
	/// <param name="record">The record, or null for one the layout has not.</param>
	public abstract string TypeOf(MapObject? record);

	/// <summary>
	/// A roster record as its group's outliner row names it: its type, numbered in member order when
	/// its group has more than one of that type; a squad HERC as the player's or a squadmate's, by its slot.
	/// </summary>
	/// <param name="key">The roster record.</param>
	public string MemberName(ObjectKey key) {
		string type = TypeName(key);
		if (_index.Plan.Object(key) is not { } planned) {
			return type;
		}

		if (planned.Squad) {
			return planned.MemberIndex == 0 ? $"{type}, the player's HERC" : $"{type}, squadmate {planned.MemberIndex}'s HERC";
		}

		if (_index.Group(planned.Group) is { } group) {
			var same = group.Members.Where(member => member.Row == key.Row && TypeName(member) == type).ToList();
			if (same.Count > 1) {
				return $"{type} {same.IndexOf(key) + 1} of {same.Count}";
			}
		}

		return type;
	}

	/// <summary>
	/// A roster record by its <see cref="MemberName"/> and its group (<see cref="GroupBrief"/>); a squad
	/// HERC by its <see cref="MemberName"/> alone; a record no group places by its type, saying it is in no group.
	/// </summary>
	/// <param name="key">The roster record.</param>
	public RecordName Object(ObjectKey key) {
		if (_index.Plan.Object(key) is not { } planned) {
			return new RecordName($"{TypeName(key)} in no group");
		}

		if (planned.Squad) {
			return new RecordName(MemberName(key));
		}

		var group = GroupBrief(planned.Group);
		return new RecordName($"{MemberName(key)} in {group.Text}", group.Number);
	}

	/// <summary>A roster record as <see cref="Object"/> names it, but with its group by number alone.</summary>
	/// <param name="key">The roster record.</param>
	public string ObjectBrief(ObjectKey key) =>
		_index.Plan.Object(key) is { Squad: false } planned && _index.Group(planned.Group) is { } group
			? $"{MemberName(key)} in Group {group.Number}"
			: Object(key).Full;

	/// <summary>
	/// The subject of an order, or of an objective: kind 0 a group (<see cref="Group"/>), 1 a herc, 2 a flyer and 3 a structure or ground
	/// vehicle (<see cref="Object"/>), by GUID; none for kind -1.
	/// </summary>
	public RecordName Subject(short kind, short guid) => kind switch {
		-1 => new RecordName("None"),
		0 => Group(guid),
		1 => Object(new ObjectKey(MissionSchema.MechRow, guid)),
		2 => Object(new ObjectKey(MissionSchema.FlyerRow, guid)),
		3 => Object(new ObjectKey(MissionSchema.StructureRow, guid)),
		_ => new RecordName($"An unknown kind of target ({kind})"),
	};

	// ---- Areas and routes --------------------------------------------------------------------------

	/// <summary>
	/// A row-9 area by its shape and who its first testing trigger tests, numbered by its place in row 9.
	/// </summary>
	/// <param name="guid">The area's row-9 GUID.</param>
	public RecordName Area(short guid) {
		if (RecordName.NumberIn(Layout, MissionSchema.AreaRow, guid) is not { } number) {
			return new RecordName("An area not in the mission");
		}

		string shape;
		IReadOnlyList<short> testedBy = [];
		if (_index.Area(guid) is { } area) {
			shape = area.Area.Circle ? "Circle" : "Box";
			testedBy = area.TestedBy;
		} else {
			bool circle = Layout.Entry<TriggerArea12>(guid)?.Fields.Shape is { } stored && stored != 0;
			return new RecordName(circle ? "Circle with its center missing" : "Box with a corner missing", $"(area {number})");
		}

		string who = testedBy.Count > 0 && _index.Action(testedBy[0]) is { } first
			? $"entered by {Who(first)}"
			: "that no trigger tests";
		return new RecordName($"{shape} {who}", $"(area {number})");
	}

	/// <summary>
	/// A row-8 route by its number, then who walks it and whether it loops.
	/// The number leads, so it is the text, with no dimmed <see cref="RecordName.Number"/>.
	/// </summary>
	/// <param name="guid">The route's row-8 GUID.</param>
	public RecordName Route(short guid) {
		if (RecordName.NumberIn(Layout, MissionSchema.RouteRow, guid) is not { } number) {
			return new RecordName("A route not in the mission");
		}

		if (_index.Route(guid) is not { } route) {
			return new RecordName($"Route {number} (no waypoints)");
		}

		string walkedBy = route.WalkedBy.Count switch {
			0 => "not walked",
			1 => _index.Group(route.WalkedBy[0]) is { IsSquad: true } ? "player's squad" : GroupBrief(route.WalkedBy[0]).Text,
			_ => $"{route.WalkedBy.Count} groups",
		};
		return new RecordName($"Route {number} ({walkedBy}{(route.Closed ? ", loop" : "")})");
	}

	/// <summary>A row-8 route inside a sentence, by its number.</summary>
	/// <param name="guid">The route's row-8 GUID.</param>
	public string RouteInSentence(short guid) =>
		RecordName.NumberIn(Layout, MissionSchema.RouteRow, guid) is { } number ? $"route {number}" : "no route";

	// ---- Triggers and countdowns -------------------------------------------------------------------

	/// <summary>
	/// A row-10 trigger by its number, then what fires it (<see cref="Cause"/>) and what it does. The number
	/// leads, so it is the text, with no dimmed <see cref="RecordName.Number"/>.
	/// </summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	public RecordName Trigger(short guid) {
		if (RecordName.NumberIn(Layout, MissionSchema.ActionRow, guid) is not { } number) {
			return new RecordName("A trigger not in the mission");
		}

		string cause = Cause(guid);
		return new RecordName($"Trigger {number}: {char.ToUpperInvariant(cause[0])}{cause[1..]} ({Effect(guid)})");
	}

	/// <summary>
	/// What fires a row-10 trigger, as a clause: who enters its areas, by their numbers, else what else the game has fire it
	/// (<see cref="CauseWithoutAreas"/>), else that nothing does.
	/// </summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	public string Cause(short guid) {
		if (_index.Action(guid) is not { } action) {
			return "a trigger not in the mission";
		}

		if (action.Areas.Count > 0) {
			var numbers = action.Areas.Select(area => RecordName.NumberIn(Layout, MissionSchema.AreaRow, area)).OfType<int>().ToList();
			return $"{Who(action)} enters area {Alternatives(numbers)}";
		}

		return CauseWithoutAreas(guid) ?? "nothing activates it";
	}

	/// <summary>
	/// What fires a trigger that tests no area, as a clause, or null for nothing: the objects firing it when engaged, else when
	/// defeated. A game's editor puts the kinds of record only its missions have before them.
	/// </summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	protected virtual string? CauseWithoutAreas(short guid) {
		var links = _index.Links(guid);
		return links.Engaged.Count > 0 ? $"{AnyOf(links.Engaged)} is engaged"
			: links.Defeated.Count > 0 ? $"{AnyOf(links.Defeated)} is defeated"
			: null;
	}

	/// <summary>Numbers as alternatives, the last joined by "or".</summary>
	/// <param name="numbers">The numbers, at least one.</param>
	protected static string Alternatives(IReadOnlyList<int> numbers) =>
		numbers.Count == 1 ? $"{numbers[0]}" : $"{string.Join(", ", numbers.Take(numbers.Count - 1))} or {numbers[^1]}";

	// Whichever of <keys>, at least one, fires a trigger, as the subject of "is engaged": one by its type; several of one group as
	// any member of it when they are all of its members, else by their count among its members; else by count and kind, or by
	// count alone for mixed kinds.
	private string AnyOf(IReadOnlyList<ObjectKey> keys) {
		if (keys.Count == 1) {
			return TypeName(keys[0]);
		}

		var groups = keys.Select(key => _index.Plan.Object(key)?.Group).Distinct().ToList();
		if (groups is [short only] && _index.Group(only) is { } group) {
			return group.Members.All(keys.Contains)
				? $"a member of {GroupInSentence(only)}"
				: $"one of {keys.Count} members of {GroupInSentence(only)}";
		}

		var kinds = keys.Select(Kind).Distinct().ToList();
		return $"one of {keys.Count} {(kinds.Count == 1 ? kinds[0] : "units")}";
	}

	/// <summary>
	/// Whose position a trigger's areas test, as the subject of "enters": the player or a unit of a kind, by the types both
	/// games have (docs/retail/simulation/mission-deployment.md#trigger-areas--actions_evaluatetriggers-00426b70,
	/// docs/es1/simulation/world.md#trigger-areas--actions_evaluatetriggers-0001f87c).
	/// </summary>
	/// <param name="trigger">The trigger.</param>
	protected virtual string Who(PlannedAction trigger) => trigger.Type switch {
		0 => "the player",
		1 => "the player's squad",
		2 => "a human unit",
		3 => "a Cybrid unit",
		4 => "a HERC",
		5 => "a flyer",
		_ => "something",
	};

	/// <summary>
	/// What a trigger does, a short phrase for each kind of effect, in the order it is said; empty when it does nothing. Here the
	/// groups it brings in, which a game's editor follows with what else its triggers do.
	/// </summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	protected virtual IReadOnlyList<string> Effects(short guid) => _index.Links(guid).Follows.OfType<BringsInGroup>().ToList() switch {
		[] => [],
		[var only] => [$"brings in {GroupInSentence(only.Group)}"],
		var several => [$"brings in {several.Count} groups"],
	};

	// The first kind of effect and whether there are others, or that it does nothing.
	private string Effect(short guid) => Effects(guid) switch {
		[] => "does nothing",
		[var only] => only,
		var several => $"{several[0]}, and more",
	};
}
