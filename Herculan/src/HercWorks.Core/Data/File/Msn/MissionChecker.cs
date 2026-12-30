namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// The part of a mission check both games share: how each version of a record is reached, which <see cref="Es2MissionCheck"/>'s
/// summary describes, and the problems the two games have alike. A game's own check derives from it, reads the fields of its
/// records and adds its own problems.
/// </summary>
/// <param name="layout">The mission layout.</param>
/// <param name="file">The mission file, whose records the options of its random tables are read from.</param>
internal abstract class MissionChecker(MissionLayout layout, MissionRecords file) {
	// The two drop-pod arrivals of an action's verb, the same words in both games
	// (docs/retail/simulation/mission-deployment.md#arrival--group_deploymentcheck-004236c4,
	// docs/es1/simulation/mission-groups.md#the-expansions-arrivals).
	private const short PodWide = 2;
	private const short PodNarrow = 3;

	private readonly HashSet<(MissionCheckKind, int, int, string)> _seen = new();

	/// <summary>What was found so far.</summary>
	public List<MissionCheckFinding> Findings { get; } = new();

	/// <summary>The rows and merge rules of the game's file.</summary>
	protected MissionSchema Schema => layout.Schema;

	/// <summary>The player's squad's group, or <c>-1</c>.</summary>
	protected short Squad { get; } = layout.Squad;

	/// <summary>Checks one version of a record.</summary>
	/// <param name="row">The record's row.</param>
	/// <param name="guid">The record's GUID.</param>
	/// <param name="fields">The record's fields as that version has them.</param>
	/// <param name="some">Whether only some versions of the mission have those fields.</param>
	protected abstract void Record(int row, short guid, MapObject fields, bool some);

	/// <summary>Checks every version of each thing of a row.</summary>
	/// <param name="row">The row.</param>
	public void Row(int row) {
		foreach (var entry in layout.Entries(row)) {
			Entry(entry);
		}
	}

	private void Entry(LayoutEntry entry) {
		int row = entry.Row;
		short guid = entry.Guid;
		Condition(row, guid, Schema.Words(entry.Fields)[MissionSchema.ConditionWord], "ConditionRef", false);
		Record(row, guid, entry.Fields, false);
		foreach (var pick in entry.Presence.Picks) {
			Options(row, guid, entry.Fields, pick);
		}

		foreach (var variation in entry.Variations) {
			Condition(row, guid, variation.Condition, $"record {variation.Record.Index}'s ConditionRef", true);
			var version = Schema.Row(row).Replaces ? variation.Fields : Overlaid(row, entry.Fields, variation.Fields, variation.Words);
			Record(row, guid, version, true);
			if (variation.Pick != null) {
				Options(row, guid, version, variation.Pick);
			}
		}
	}

	// Each option of <pick> other than the one shown, copied into <under> as the load copies a picked option's template.
	private void Options(int row, short guid, MapObject under, LayoutPick pick) {
		foreach (var option in pick.Options.Skip(1)) {
			if (option.Record is { } id && Schema.Row(id.Row).Get(file).GetValue(id.Index) is MapObject record) {
				Record(row, guid, WithOption(row, under, record), true);
			}
		}
	}

	private MapObject Overlaid(int row, MapObject under, MapObject over, IReadOnlyList<int> words) {
		var merged = Schema.Words(under);
		var top = Schema.Words(over);
		foreach (int word in words) {
			merged[word] = top[word];
		}

		return Schema.Record(row, merged);
	}

	private MapObject WithOption(int row, MapObject under, MapObject option) {
		var words = Schema.Words(under);
		var from = Schema.Words(option);
		foreach (var span in Schema.Row(row).TemplateCopy) {
			if (row == MissionSchema.RouteRow) {
				words = [.. words[..span.First], .. from[span.First..]];
			} else {
				Array.Copy(from, span.First, words, span.First, span.Count);
			}
		}

		return Schema.Record(row, words);
	}

	// ---- What both games' records have ------------------------------------------------------------------

	/// <summary>Checks a route: its waypoints, and that the spawn pass holds them all.</summary>
	/// <param name="guid">The route's GUID.</param>
	/// <param name="route">The route.</param>
	/// <param name="some"><inheritdoc cref="Record" path="/param[@name='some']/node()"/></param>
	protected void Route(short guid, WaypointGroup route, bool some) {
		for (int i = 0; i < route.Waypoints.Length; i++) {
			Ref(MissionSchema.RouteRow, guid, $"Waypoints[{i}]", MissionSchema.PointRow, route.Waypoints[i], some);
		}

		int cap = SkipArrayLimits.Cap(MissionSchema.RouteRow);
		if (route.Waypoints.Length > cap) {
			Add(MissionCheckKind.SkipArrayFull, MissionSchema.RouteRow, guid,
				$"Waypoints holds {route.Waypoints.Length}; DBSIM's spawn pass reads {cap}.", route.Waypoints.Length, some: some);
		}
	}

	/// <summary>Checks a trigger area's points.</summary>
	/// <param name="guid">The area's GUID.</param>
	/// <param name="area">The area.</param>
	/// <param name="some"><inheritdoc cref="Record" path="/param[@name='some']/node()"/></param>
	protected void Area(short guid, TriggerArea12 area, bool some) {
		Ref(MissionSchema.AreaRow, guid, "PointRef", MissionSchema.PointRow, area.PointRef, some);
		if (area.Shape == 0) {
			Ref(MissionSchema.AreaRow, guid, "SecondPointOrRadius", MissionSchema.PointRow, area.SecondPointOrRadius, some);
		}
	}

	/// <summary>Checks that each area an action's slots name exists.</summary>
	/// <param name="guid">The action's GUID.</param>
	/// <param name="areas">The slots.</param>
	/// <param name="some"><inheritdoc cref="Record" path="/param[@name='some']/node()"/></param>
	protected void ActionAreas(short guid, short[] areas, bool some) {
		for (int i = 0; i < areas.Length; i++) {
			Ref(MissionSchema.ActionRow, guid, $"AreaRefs[{i}]", MissionSchema.AreaRow, areas[i], some);
		}
	}

	/// <summary>Checks that no area of an action follows a slot that names none.</summary>
	/// <param name="guid">The action's GUID.</param>
	/// <param name="areas">The slots.</param>
	/// <param name="some"><inheritdoc cref="Record" path="/param[@name='some']/node()"/></param>
	protected void AreaGap(short guid, short[] areas, bool some) {
		int gap = Array.FindIndex(areas, area => !Has(MissionSchema.AreaRow, area));
		if (gap >= 0 && areas.Skip(gap).Any(area => Has(MissionSchema.AreaRow, area))) {
			Add(MissionCheckKind.AreaAfterGap, MissionSchema.ActionRow, guid,
				$"AreaRefs names an area after slot {gap}, which names none.", gap, some: some);
		}
	}

	/// <summary>Checks what a HERC, flyer or structure names.</summary>
	/// <param name="row">The roster row.</param>
	/// <param name="guid">The unit's GUID.</param>
	/// <param name="point">Its position.</param>
	/// <param name="heading">Its heading.</param>
	/// <param name="engaged">The action it fires when engaged.</param>
	/// <param name="defeated">The action it fires when defeated.</param>
	/// <param name="some"><inheritdoc cref="Record" path="/param[@name='some']/node()"/></param>
	protected void Unit(int row, short guid, short point, short heading, short engaged, short defeated, bool some) {
		Ref(row, guid, "PositionRef", MissionSchema.PointRow, point, some);
		Ref(row, guid, "HeadingRef", MissionSchema.HeadingRow, heading, some);
		Ref(row, guid, "EngagementActionRef", MissionSchema.ActionRow, engaged, some);
		Ref(row, guid, "DefeatActionRef", MissionSchema.ActionRow, defeated, some);
	}

	/// <summary>Finds a group outside the squad that waits on a drop-pod trigger and places more than one member.</summary>
	/// <param name="guid">The group's GUID.</param>
	/// <param name="group">The group.</param>
	protected void PodGroup(short guid, MapObject group) {
		short waits = Schema.GroupWaitsOn.Get(group);
		if (layout.Entry(MissionSchema.ActionRow, waits)?.Fields is not { } action
				|| Schema.ActionVerb.Get(action) is not (PodWide or PodNarrow) || Schema.MemberRow(group) is null) {
			return;
		}

		int members = Schema.References(group).Count(named => named.Member && Has(named.Row, named.Guid));
		if (members > 1) {
			Add(MissionCheckKind.PodCarriesLeaderOnly, MissionSchema.GroupRow, guid,
				$"DeploymentActionRef {waits} arrives by drop pod (Verb {Schema.ActionVerb.Get(action)}), which puts down the "
				+ $"leader alone, and MemberRefs names {members} members.", members);
		}
	}

	/// <summary>Finds a group whose every member the layout has carries one condition its own presence does not imply.</summary>
	/// <param name="group">The group's GUID.</param>
	protected void Emptied(short group) {
		if (RecordConditions.EmptyUnless(layout, group) is { } condition) {
			Add(MissionCheckKind.EmptyInSomeStates, MissionSchema.GroupRow, group,
				$"every member's ConditionRef is {condition}, which its own presence does not require.", condition);
		}
	}

	/// <summary>Checks the condition each condition depends on.</summary>
	public void Conditions() {
		foreach (var condition in layout.Conditions) {
			Condition(MissionSchema.ConditionRow, condition.Guid, condition.Fields.ConditionRef, "ConditionRef", false);
		}
	}

	/// <summary>Checks the conditions of the header patches.</summary>
	public void Header() {
		if (layout.Header is not { } header) {
			return;
		}

		foreach (short condition in header.Presence.Conditions) {
			Condition(MissionSchema.HeaderRow, -1, condition, $"record {header.Base[0].Index}'s condition", false);
		}

		foreach (var variation in header.Variations) {
			Condition(MissionSchema.HeaderRow, -1, variation.Condition, $"record {variation.Record.Index}'s condition", true);
		}
	}

	/// <summary>Checks that a block the spawn pass reads whole fits its stack array.</summary>
	/// <param name="row">The row the block is written from.</param>
	/// <param name="cap">The records the array holds.</param>
	protected void Skipped(int row, int cap) {
		int count = layout.Entries(row).Count;
		if (count > cap) {
			Add(MissionCheckKind.SkipArrayFull, row, -1, $"its GUIDs number {count}; DBSIM's spawn pass reads {cap}.", count);
		}
	}

	// ---- Findings ---------------------------------------------------------------------------------------

	/// <summary>Whether a ref names a record the layout has.</summary>
	/// <param name="row">The row it names.</param>
	/// <param name="guid">The GUID.</param>
	protected bool Has(int row, short guid) => guid != -1 && layout.Entry(row, guid) != null;

	/// <summary>Adds a finding for a ref to a GUID no record carries.</summary>
	/// <param name="row">The row of the record the ref is in.</param>
	/// <param name="key">That record's key.</param>
	/// <param name="field">The ref's field.</param>
	/// <param name="target">The row it names.</param>
	/// <param name="guid">The GUID it names.</param>
	/// <param name="some"><inheritdoc cref="Record" path="/param[@name='some']/node()"/></param>
	protected void Ref(int row, int key, string field, int target, short guid, bool some) {
		if (guid != -1 && layout.Entry(target, guid) == null) {
			Add(MissionCheckKind.MissingRecord, row, key, $"{field} references row-{target} GUID {guid}, which no record carries.",
				guid, target, some);
		}
	}

	/// <summary>Adds a finding for a condition no record carries.</summary>
	/// <param name="row">The row of the record that has it.</param>
	/// <param name="key">That record's key.</param>
	/// <param name="condition">The condition's GUID.</param>
	/// <param name="field">The field it is in.</param>
	/// <param name="some"><inheritdoc cref="Record" path="/param[@name='some']/node()"/></param>
	protected void Condition(int row, int key, short condition, string field, bool some) {
		if (condition != -1 && layout.Condition(condition) == null) {
			Add(MissionCheckKind.MissingRecord, row, key, $"{field} references row-1 GUID {condition}, which no record carries.",
				condition, MissionSchema.ConditionRow, some);
		}
	}

	/// <summary>Adds a finding, named by its record. One already found, in the base or another version, is not added again.</summary>
	/// <param name="kind">The problem.</param>
	/// <param name="row">The record's row.</param>
	/// <param name="key">The record's key.</param>
	/// <param name="what">What is wrong with it.</param>
	/// <param name="value">The number the kind names.</param>
	/// <param name="refersTo">The row a missing record would be in.</param>
	/// <param name="some"><inheritdoc cref="Record" path="/param[@name='some']/node()"/></param>
	protected void Add(MissionCheckKind kind, int row, int key, string what, int value = 0, int? refersTo = null, bool some = false) {
		string message = $"{Label(row, key)}: {what}";
		if (_seen.Add((kind, row, key, message))) {
			Findings.Add(new MissionCheckFinding(kind, row, key, message, value, refersTo, some));
		}
	}

	/// <summary>A record as a finding's message names it.</summary>
	/// <param name="row">Its row.</param>
	/// <param name="key">Its key.</param>
	protected virtual string Label(int row, int key) => row switch {
		MissionCheckFinding.MissionRow => "The mission",
		MissionCheckFinding.TextRow => $".ENG id {key}",
		MissionSchema.HeaderRow => "Row 2",
		_ when key == -1 => $"Row {row}",
		_ => $"Row {row} GUID {key}",
	};
}
