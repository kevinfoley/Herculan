using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Es2.Scene;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// ES2's mission as its layout places it (<see cref="LayoutPlacement"/>): beside the shared index's objects, groups, routes and
/// areas, each group's pad and orders; what else fires each action and what follows it (<see cref="TriggerWiring"/>); and each
/// objective's subject, its group and the order it reads. A drag's preview (<see cref="Replan"/>) moves nothing the wiring
/// reads.
/// </summary>
internal sealed class Es2MissionIndex : MissionIndex {
	private IReadOnlyList<Es2PlacedObject> _objects = [];
	private List<MissionBasePad> _pads = [];
	private IReadOnlyDictionary<short, TriggerLinks> _links = new Dictionary<short, TriggerLinks>();

	/// <param name="plan">Where the layout places everything.</param>
	/// <param name="objects">The object built for each placed record that has one.</param>
	public Es2MissionIndex(Es2LayoutPlan plan, IEnumerable<Es2PlacedObject> objects) : base(plan, objects) => ReadOwn();

	/// <inheritdoc cref="MissionIndex.Plan"/>
	public new Es2LayoutPlan Plan => (Es2LayoutPlan)base.Plan;

	/// <inheritdoc cref="MissionIndex.Layout"/>
	public new Es2MissionLayout Layout => Plan.Layout;

	/// <inheritdoc cref="MissionIndex.Objects"/>
	public new IReadOnlyList<Es2PlacedObject> Objects => _objects;

	/// <inheritdoc cref="MissionIndex.Groups"/>
	public new IReadOnlyList<Es2PlannedGroup> Groups => Plan.Groups;

	/// <summary>Every pad a group paints, in group order, each by its group's place in row 16 (<see cref="PlannedGroup.Position"/>).</summary>
	public IReadOnlyList<MissionBasePad> BasePads => _pads;

	/// <inheritdoc/>
	public override void Reload(LayoutPlan plan, IEnumerable<PlacedObject> objects) {
		base.Reload(plan, objects);
		ReadOwn();
	}

	/// <inheritdoc/>
	public override void Replan(LayoutPlan plan) {
		base.Replan(plan);
		_pads = PadsOf(Plan);
	}

	/// <inheritdoc cref="MissionIndex.ObjectOf(ObjectKey)"/>
	public new Es2PlacedObject? ObjectOf(ObjectKey key) => (Es2PlacedObject?)base.ObjectOf(key);

	/// <inheritdoc cref="MissionIndex.ObjectOf(ObjectSelection)"/>
	public new Es2PlacedObject? ObjectOf(ObjectSelection selection) => (Es2PlacedObject?)base.ObjectOf(selection);

	/// <inheritdoc cref="MissionIndex.Planned"/>
	public new Es2PlannedObject? Planned(PlacedObject placed) => (Es2PlannedObject?)base.Planned(placed);

	/// <inheritdoc cref="MissionIndex.Group"/>
	public new Es2PlannedGroup? Group(short guid) => Plan.Group(guid);

	/// <inheritdoc cref="MissionIndex.GroupOf"/>
	public new Es2PlannedGroup? GroupOf(PlacedObject placed) => (Es2PlannedGroup?)base.GroupOf(placed);

	/// <summary>Whether an object's group starts the mission asleep (<see cref="Es2LayoutPlan.Asleep"/>).</summary>
	/// <param name="placed">The object.</param>
	public bool Asleep(PlacedObject placed) => Planned(placed) is { } planned && Plan.Asleep(planned.Group);

	/// <summary>The pad a group paints, or null.</summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public MissionBasePad? PadOf(short guid) => Group(guid)?.Pad;

	/// <summary>What fires a row-10 action besides its areas, and what follows it; <see cref="TriggerLinks.None"/> for none.</summary>
	/// <param name="guid">The action's row-10 GUID.</param>
	public TriggerLinks Links(short guid) => _links.GetValueOrDefault(guid) ?? TriggerLinks.None;

	/// <summary>
	/// The roster record an objective's or order's subject names (kind 1 a herc, 2 a flyer, 3 a structure or
	/// ground vehicle); null for a group (kind 0), none or an unknown kind.
	/// </summary>
	/// <param name="kind">The subject's kind.</param>
	/// <param name="guid">The subject's GUID.</param>
	public static ObjectKey? SubjectKey(short kind, short guid) => kind switch {
		1 => new ObjectKey(12, guid),
		2 => new ObjectKey(13, guid),
		3 => new ObjectKey(14, guid),
		_ => null,
	};

	/// <summary>
	/// The row-16 GUID of the group whose orders an objective's condition 0 reads: its subject group, or
	/// the group that places its subject; <c>-1</c> when there is none.
	/// </summary>
	/// <param name="fields">The objective.</param>
	public short SubjectGroup(MissionObjective58 fields) => fields.SubjectKind == 0
		? Group(fields.SubjectRef) != null ? fields.SubjectRef : (short)-1
		: SubjectKey(fields.SubjectKind, fields.SubjectRef) is { } key && Plan.Object(key) is { } planned ? planned.Group : (short)-1;

	/// <summary>The objects an objective is asked of: its subject's object, or every member of its subject group.</summary>
	/// <param name="fields">The objective.</param>
	public IReadOnlyList<PlacedObject> SubjectObjects(MissionObjective58 fields) => fields.SubjectKind == 0
		? MembersOf(fields.SubjectRef)
		: SubjectKey(fields.SubjectKind, fields.SubjectRef) is { } key && ObjectOf(key) is { } placed ? [placed] : [];

	/// <summary>
	/// The order slot of a group whose completion a condition-0 objective on a route reads: the first slot whose order
	/// names that route, as <c>Mission_GroupOrderCompleteOnRoute</c>
	/// (<c>0041324c</c>) scans them (docs/retail/simulation/ai-goals.md#what-else-reads-an-order); <c>-1</c> for none.
	/// </summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="route">The route's row-8 GUID.</param>
	public int SlotOnRoute(short group, short route) {
		if (route == -1 || Group(group) is not { } planned) {
			return -1;
		}

		for (int slot = 0; slot < planned.Orders.Count; slot++) {
			if (planned.Orders[slot] != -1 && Layout.Entry<MissionOrder22>(planned.Orders[slot])?.Fields.RouteRef == route) {
				return slot;
			}
		}

		return -1;
	}

	/// <summary>The group slots whose base names a row-15 order, in layout order.</summary>
	/// <param name="order">The order's row-15 GUID.</param>
	public IReadOnlyList<EndsOrder> OrderSlots(short order) {
		var slots = new List<EndsOrder>();
		if (order == -1) {
			return slots;
		}

		foreach (var group in Groups) {
			for (int slot = 0; slot < group.Orders.Count; slot++) {
				if (group.Orders[slot] == order) {
					slots.Add(new EndsOrder(group.Guid, slot));
				}
			}
		}

		return slots;
	}

	/// <summary>The objectives whose subject is a group, in row-17 order.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public IEnumerable<LayoutObjective> ObjectivesAbout(short group) =>
		Layout.Objectives.Where(objective => objective.Fields.SubjectKind == 0 && objective.Fields.SubjectRef == group);

	/// <summary>The objectives whose subject is a roster record itself, in row-17 order.</summary>
	/// <param name="key">The roster record.</param>
	public IEnumerable<LayoutObjective> ObjectivesAbout(ObjectKey key) =>
		Layout.Objectives.Where(objective => SubjectKey(objective.Fields.SubjectKind, objective.Fields.SubjectRef) == key);

	/// <summary>
	/// The objectives that read the order in a group's slot: those asking
	/// whether the subject's group has finished its order on a route (condition 0) whose group is this one and whose route is
	/// the first this group's orders name in that slot (<see cref="SlotOnRoute"/>), in row-17 order.
	/// </summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The order slot.</param>
	public IReadOnlyList<LayoutObjective> ObjectivesReadingOrder(short group, int slot) => Layout.Objectives
		.Where(objective => objective.Fields.ConditionCode == MissionObjective.ConditionOrderComplete
			&& SubjectGroup(objective.Fields) == group && SlotOnRoute(group, objective.Fields.RouteRef) == slot)
		.ToList();

	private void ReadOwn() {
		_objects = base.Objects.Cast<Es2PlacedObject>().ToList();
		_pads = PadsOf(Plan);
		_links = TriggerWiring.Build(Plan);
	}

	private static List<MissionBasePad> PadsOf(Es2LayoutPlan plan) =>
		plan.Groups.Select(group => group.Pad).OfType<MissionBasePad>().ToList();
}
