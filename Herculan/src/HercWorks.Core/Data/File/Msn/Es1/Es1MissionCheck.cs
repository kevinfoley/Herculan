namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// Checks an ES1 mission's <c>.MSN</c>, every version at once, as <see cref="Es2MissionCheck"/> does an ES2 one. The slot caps, the
/// spawn pass's stack array and what the mission status reads are in docs/es1/formats/script-dat.md and
/// docs/es1/simulation/mission-status.md.
/// </summary>
public static class Es1MissionCheck {
	/// <summary>The most triggers the spawn pass's stack array holds, 24 bytes each (docs/es1/formats/script-dat.md#the-second-pass).</summary>
	public const int TriggerCap = Script.ScriptDatLint.SkipArrayBytes / 24;

	/// <summary>Runs every check over a mission.</summary>
	/// <param name="layout">The mission layout.</param>
	/// <param name="file">The mission file.</param>
	/// <param name="expansion">
	/// Whether the install has the Expansion Pack, whose simulator brings waiting groups in by drop pod and builds more map
	/// markers. Without it, what the mission needs the Expansion Pack for is found too.
	/// </param>
	public static List<MissionCheckFinding> Run(Es1MissionLayout layout, Es1MissionFile file, bool expansion) {
		var check = new Checker(layout, file);
		foreach (var row in layout.Schema.Rows.Where(row => row.Number >= MissionSchema.PointRow)) {
			check.Row(row.Number);
		}

		check.Groups(expansion);
		check.SquadTarget();
		check.LaterTargets();
		check.SquadHercTargets();
		check.Repeats();
		check.Conditions();
		check.Header();
		check.Limits(expansion);
		if (!expansion) {
			check.ExpansionNeeds();
		}

		return check.Findings;
	}

	/// <summary>Finds everything in a mission that needs the Expansion Pack, random choices and versions under a condition included.</summary>
	/// <param name="layout">The mission layout.</param>
	/// <param name="file">The mission file.</param>
	public static List<MissionCheckFinding> ExpansionNeeds(Es1MissionLayout layout, Es1MissionFile file) {
		var check = new Checker(layout, file);
		check.ExpansionNeeds();
		return check.Findings;
	}

	/// <summary>
	/// Finds everything that keeps a mission off the base game: what needs the Expansion Pack (<see cref="ExpansionNeeds"/>), and map
	/// markers past the base game's limit. The markers are apart because this engine plays such a mission without the Expansion Pack
	/// and leaves the markers past the limit out, where the base game can crash.
	/// </summary>
	/// <param name="layout">The mission layout.</param>
	/// <param name="file">The mission file.</param>
	public static List<MissionCheckFinding> NotForBaseGame(Es1MissionLayout layout, Es1MissionFile file) {
		var check = new Checker(layout, file);
		check.ExpansionNeeds();
		check.BaseMarkers();
		return check.Findings;
	}

	/// <summary>
	/// Whether a mission type asks about the squad's target, in the status or in the report the mission ends with
	/// (docs/es1/simulation/mission-status.md#what-the-retail-missions-give-the-tests).
	/// </summary>
	/// <param name="type">Header word 3.</param>
	public static bool AsksAboutTarget(short type) => type is 2 or >= 4 and <= 9;

	/// <summary>Whether a group's record names a target: a record of one of the four kinds a target can be.</summary>
	/// <param name="group">The group's fields.</param>
	public static bool HasTarget(Es1Group group) => MissionSchema.SubjectRow(group.TargetKind) != null && group.TargetRef != -1;

	/// <summary>
	/// Whether a HERC is one of the player's squad's, in no other group. The simulator leaves such a HERC's place in the file empty, so a
	/// group whose target it is gets the first HERC the mission built (docs/es1/formats/script-dat.md#a-target-that-is-one-of-the-squads-hercs).
	/// </summary>
	/// <param name="layout">The mission layout.</param>
	/// <param name="herc">The HERC's GUID.</param>
	public static bool InSquadAlone(MissionLayout layout, short herc) {
		var listing = layout.Entries(MissionSchema.GroupRow)
			.Where(group => group.Fields is Es1Group { MemberKind: 0 } fields && fields.MemberRefs.Contains(herc))
			.Select(group => group.Guid).ToList();
		return listing.Count > 0 && listing.All(group => group == layout.Squad);
	}

	/// <summary>Whether a group's target is a HERC in the player's squad alone (<see cref="InSquadAlone"/>).</summary>
	/// <param name="layout">The mission layout.</param>
	/// <param name="group">The group's fields.</param>
	public static bool TargetsSquadHerc(MissionLayout layout, Es1Group group) =>
		HasTarget(group) && MissionSchema.SubjectRow(group.TargetKind) == MissionSchema.MechRow && InSquadAlone(layout, group.TargetRef);

	/// <summary>Whether the player's squad has a target, in every load or under a condition alone.</summary>
	/// <param name="layout">The mission layout.</param>
	public static bool SquadHasTarget(Es1MissionLayout layout) => layout.Entry<Es1Group>(layout.Squad) is { } squad
		&& (HasTarget(squad.Fields) || squad.Variations.Any(variation => variation.Words.Contains(Es1Group.TargetRefWord)));

	/// <summary>
	/// Whether a group's target can be found by the load, which looks a target group up among the records read so far
	/// (docs/es1/formats/msn-mission-file.md#filtering-random-tables-and-repeats).
	/// </summary>
	/// <param name="groups">The file's groups, in order.</param>
	/// <param name="index">The place of the record that names the target.</param>
	/// <param name="kind">The target's kind.</param>
	/// <param name="target">The target's GUID.</param>
	internal static bool TargetInReach(Es1Group[] groups, int index, short kind, short target) =>
		kind != GroupTarget || target == -1 || groups.Take(index + 1).Any(group => group.GUID == target);

	private const short GroupTarget = 0;

	// The order that makes the mission status ask about the squad's target whatever the mission's type.
	private const short Guard = 6;

	private sealed class Checker(Es1MissionLayout layout, Es1MissionFile file) : MissionChecker(layout, file) {
		/// <inheritdoc/>
		protected override void Record(int row, short guid, MapObject fields, bool some) {
			switch (fields) {
				case WaypointGroup route:
					Route(guid, route, some);
					break;
				case TriggerArea12 area:
					Area(guid, area, some);
					break;
				case Es1Action action:
					ActionAreas(guid, action.AreaRefs, some);
					AreaGap(guid, action.AreaRefs, some);
					break;
				case Es1Mech mech:
					Unit(row, guid, mech.PointRef, mech.HeadingRef, mech.EngagedActionRef, mech.DefeatedActionRef, some);
					break;
				case Es1Flyer flyer:
					Unit(row, guid, flyer.PointRef, flyer.HeadingRef, flyer.EngagedActionRef, flyer.DefeatedActionRef, some);
					break;
				case Es1Base structure:
					Unit(row, guid, structure.PointRef, structure.HeadingRef, structure.EngagedActionRef, structure.DefeatedActionRef, some);
					break;
				case Es1Group group:
					Group(guid, group, some);
					break;
			}
		}

		private void Group(short guid, Es1Group group, bool some) {
			const int row = MissionSchema.GroupRow;
			Ref(row, guid, "PointRef", MissionSchema.PointRow, group.PointRef, some);
			Ref(row, guid, "HeadingRef", MissionSchema.HeadingRow, group.HeadingRef, some);
			Ref(row, guid, "WaypointGroupRef", MissionSchema.RouteRow, group.WaypointGroupRef, some);
			Ref(row, guid, "ActionRef", MissionSchema.ActionRow, group.ActionRef, some);
			if (MissionSchema.SubjectRow(group.TargetKind) is { } target) {
				Ref(row, guid, "TargetRef", target, group.TargetRef, some);
			}

			if (Schema.MemberRow(group) is { } members) {
				for (int slot = 0; slot < group.MemberRefs.Length; slot++) {
					Ref(row, guid, $"MemberRefs[{slot}]", members, group.MemberRefs[slot], some);
				}
			} else if (guid != Squad) {
				Add(MissionCheckKind.UnknownRoster, row, guid, $"MemberKind {group.MemberKind} is none of 0, 1 and 2.",
					group.MemberKind, some: some);
			}
		}

		public void Groups(bool picksArrival) {
			foreach (var entry in layout.Entries<Es1Group>()) {
				var group = entry.Fields;
				// A HERC's AI has no state for any other order. The mission can give the group one under a condition alone.
				if (group.MemberKind == 0 && group.Order is not (1 or 3 or 6 or 7 or 8 or 10 or 11)
						&& !entry.Variations.Any(variation => variation.Words.Contains(Es1Group.OrderWord))) {
					Add(MissionCheckKind.HercGroupNoOrder, MissionSchema.GroupRow, entry.Guid,
						$"it places HERCs, and Order {group.Order} is no order a HERC has a state for.", group.Order);
				}

				if (entry.Guid == Squad) {
					continue;
				}

				// An empty group does no harm by itself, and many retail missions have one. A group that targets it reads its first
				// member with no test (docs/es1/simulation/mission-groups.md#the-groups-target).
				// One that is absent or empty under the same condition never does.
				if (RecordConditions.EmptyUnless(layout, entry.Guid) is { } condition
						&& layout.Entries<Es1Group>().Any(other => other.Fields.TargetKind == GroupTarget && other.Fields.TargetRef == entry.Guid
							&& other.Guid != entry.Guid && !other.Presence.Conditions.Contains(condition)
							&& RecordConditions.EmptyUnless(layout, other.Guid) != condition)) {
					Emptied(entry.Guid);
				}

				if (picksArrival) {
					PodGroup(entry.Guid, group);
				}
			}
		}

		/// <summary>Finds a squad with no target in a mission whose type, or whose squad's order, asks about it.</summary>
		public void SquadTarget() {
			if (layout.Entry<Es1Group>(Squad) is not { } squad || SquadHasTarget(layout)) {
				return;
			}

			short type = layout.HeaderWords[Es1HeaderWords.Type];
			if (AsksAboutTarget(type) || squad.Fields.Order == Guard) {
				Add(MissionCheckKind.SquadNoTarget, MissionSchema.GroupRow, Squad,
					$"header word 3 is {type} and the squad's Order {squad.Fields.Order}, which ask about TargetRef, and it names nothing.", type);
			}
		}

		/// <summary>Finds each group record whose target is a group that only comes later in the file.</summary>
		public void LaterTargets() {
			for (int index = 0; index < file.Groups.Length; index++) {
				var group = file.Groups[index];
				if (group.GUID != -1 && !TargetInReach(file.Groups, index, group.TargetKind, group.TargetRef)
						&& Has(MissionSchema.GroupRow, group.TargetRef)) {
					Add(MissionCheckKind.TargetLater, MissionSchema.GroupRow, group.GUID,
						$"record {index}'s TargetRef names group {group.TargetRef}, whose first record comes later.", group.TargetRef,
						some: group.ConditionRef != -1);
				}
			}
		}

		/// <summary>Finds each group record whose target is a HERC in the player's squad alone (<see cref="TargetsSquadHerc"/>).</summary>
		public void SquadHercTargets() {
			foreach (var group in file.Groups.Where(group => group.GUID != -1 && TargetsSquadHerc(layout, group))) {
				Add(MissionCheckKind.TargetSquadHerc, MissionSchema.GroupRow, group.GUID,
					$"its TargetRef names mech {group.TargetRef}, which only the squad lists, so in play it is the first mech built.", group.TargetRef,
					some: group.ConditionRef != -1);
			}
		}

		/// <summary>
		/// Finds each repeat of a GUID that the load puts on another record, as it does in every row but the rosters where a
		/// record without a GUID comes before the first of that GUID.
		/// </summary>
		public void Repeats() {
			foreach (var row in Schema.Rows.Where(row => row.Number >= MissionSchema.PointRow
					&& row.Number is < MissionSchema.MechRow or > MissionSchema.StructureRow)) {
				var records = row.Get(file).Cast<MapObject>().ToList();
				int blank = records.FindIndex(record => record.GUID == -1);
				if (blank == -1) {
					continue;
				}

				var first = new Dictionary<short, int>();
				for (int index = 0; index < records.Count; index++) {
					short guid = records[index].GUID;
					if (guid != -1 && !first.TryAdd(guid, index) && first[guid] > blank) {
						bool some = new[] { blank, first[guid], index }
							.Any(at => Schema.Words(records[at])[MissionSchema.ConditionWord] != -1);
						Add(MissionCheckKind.RepeatMisplaced, row.Number, guid,
							$"record {index} repeats it after record {blank}, which has no GUID, so the load writes it over another record.",
							some: some);
					}
				}
			}
		}

		/// <summary>Finds each record that uses what only the Expansion Pack has (<see cref="Es1ExpansionContent"/>).</summary>
		public void ExpansionNeeds() {
			foreach (var patch in file.HeaderPatches) {
				bool some = patch.ConditionRef != -1;
				short theater = patch.HeaderWords[Es1HeaderWords.Theater], zone = patch.HeaderWords[Es1HeaderWords.Zone];
				if (theater >= Es1ExpansionContent.FirstTheater) {
					Add(MissionCheckKind.ExpansionTheater, MissionSchema.HeaderRow, -1, $"theater {theater} is the Expansion Pack's.", theater, some: some);
				}

				if (Es1ExpansionContent.Zones.Contains(zone)) {
					Add(MissionCheckKind.ExpansionZone, MissionSchema.HeaderRow, -1, $"zone {zone} is the Expansion Pack's.", zone, some: some);
				}
			}

			foreach (var mech in file.Mechs) {
				Type(MissionSchema.MechRow, mech.GUID, mech.Type, mech.ConditionRef);
				foreach (short weapon in mech.Weapons.Where(weapon => weapon >= Es1ExpansionContent.FirstWeapon).Distinct()) {
					Add(MissionCheckKind.ExpansionWeapon, MissionSchema.MechRow, mech.GUID, $"weapon {weapon} is the Expansion Pack's.", weapon,
						some: mech.ConditionRef != -1);
				}
			}

			foreach (var flyer in file.Flyers) {
				Type(MissionSchema.FlyerRow, flyer.GUID, flyer.Type, flyer.ConditionRef);
			}

			foreach (var structure in file.Bases) {
				Type(MissionSchema.StructureRow, structure.GUID, structure.Type, structure.ConditionRef);
			}

			// A verb does nothing by itself: the base game's missions have none of these on a trigger that a group waits on.
			var awaited = file.Groups.Select(group => group.ActionRef).ToHashSet();
			foreach (var action in file.Actions.Where(action => action.GUID != -1 && awaited.Contains(action.GUID)
					&& Es1ExpansionContent.IsArrival(action.Verb))) {
				Add(MissionCheckKind.ExpansionArrival, MissionSchema.ActionRow, action.GUID, $"verb {action.Verb} is an arrival of the Expansion Pack's.",
					action.Verb, some: action.ConditionRef != -1);
			}
		}

		private void Type(int row, short guid, short type, short condition) {
			if (Es1ExpansionContent.IsType(row, type)) {
				Add(MissionCheckKind.ExpansionType, row, guid, $"type {type} is the Expansion Pack's.", type, some: condition != -1);
			}
		}

		/// <summary>Finds a mission with more markers than the base game's command screen builds.</summary>
		public void BaseMarkers() {
			int markers = Es1ObjectLimits.Markers(layout);
			if (markers > Es1ObjectLimits.BaseMarkerCap) {
				Add(MissionCheckKind.OverBaseMarkers, MissionCheckFinding.MissionRow, -1,
					$"it needs {markers} command screen markers, the squad's included; the base game's DBSIM builds {Es1ObjectLimits.BaseMarkerCap}.", markers);
			}
		}

		public void Limits(bool expansion) {
			foreach (int row in new[] { MissionSchema.MechRow, MissionSchema.FlyerRow, MissionSchema.StructureRow }) {
				int slots = Es1UnitGroups.Slots(layout, row), cap = Es1UnitGroups.Cap(row);
				if (slots > cap) {
					Add(MissionCheckKind.RosterFull, row, -1, $"its GUIDs need {slots} slots, the squad's included; DBSIM holds {cap}.", slots);
				}
			}

			foreach (int row in new[] { MissionSchema.PointRow, MissionSchema.HeadingRow, MissionSchema.AreaRow }) {
				Skipped(row, SkipArrayLimits.Cap(row));
			}

			Skipped(MissionSchema.ActionRow, TriggerCap);

			int objects = Es1ObjectLimits.Objects(layout);
			if (objects > Es1ObjectLimits.ObjectCap) {
				Add(MissionCheckKind.ObjectsFull, MissionCheckFinding.MissionRow, -1,
					$"it puts {objects} objects in the simulation, the squad's included; DBSIM's per-object tables hold {Es1ObjectLimits.ObjectCap}.",
					objects);
			}

			int markers = Es1ObjectLimits.Markers(layout), markerCap = Es1ObjectLimits.MarkerCap(expansion);
			if (markers > markerCap) {
				Add(MissionCheckKind.MapMarkersFull, MissionCheckFinding.MissionRow, -1,
					$"it needs {markers} command screen markers, the squad's included; DBSIM builds {markerCap}.", markers);
			}
		}
	}
}
