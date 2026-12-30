namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// Edits a group's ten order slots in a <see cref="Es2MissionDocument"/>, as record edits: a slot's verb, route, subject and
/// ending action, and adding, removing and moving orders. What each field means is docs/retail/simulation/ai-goals.md's.
///
/// <list type="bullet">
/// <item>The slots stay filled from slot 0 without a gap: <c>Group_OrderTick</c> (<c>00423a74</c>) moves a group on only
/// to a next slot that holds an order, so an order after an empty slot is never reached. An add fills the slot after the
/// last filled one, and a remove moves every later order up a slot.</item>
/// <item>An order is a row-15 record a group's slot names by GUID, and one order can be named by more than one slot: 7 of
/// the 609 order GUIDs the retail groups name are named by two or three groups, each in the same slot of each
/// (<c>HercWorks.Query records</c>, every row-16 record whatever its condition). Editing a slot whose order another slot
/// also names first gives the slot its own copy, every record of the GUID copied under a new GUID
/// (<see cref="Es2MissionDocument.AppendCopy"/>), so the other slots keep the order as it was.</item>
/// <item>A field is written through the record that supplies it (<see cref="Es2MissionDocument.SetField"/>): 5 of the 637
/// retail orders carry a condition. A slot is written in the group's record that supplies it the same way. The slots and
/// fields an edit starts from are the base's (<see cref="Es2MissionDocument.Layout"/>), whose records it writes.</item>
/// <item>Removing an order removes its row-15 records only when no slot of any record of any group names it any more. The slot it
/// empties is unset in every record of the group, so an order that only a record under another condition named there goes the
/// same way.</item>
/// <item>The last order of a group is kept when DBSIM would fault without one (<see cref="WhyNoRemove"/>): a group with no
/// heading of its own, and a HERC group (docs/retail/simulation/ai-goals.md#a-group-with-no-order-at-all). A flyer group
/// keeps its last order too: its AI calls a wild address with none, as with a verb it has no state for
/// (docs/retail/simulation/ai-flyers.md#orders--flyer_aiselectbehaviour-00422d00).</item>
/// <item>Two shapes no retail order has, where a fault is plausible, are not made: a first order naming no route in a group
/// with no point of its own (<see cref="WhyNoFirstRoute"/>), and search/destroy, ramming or following naming no subject
/// (<see cref="NeedsSubject"/>). A third, where the fault is certain, is not made either: guarding, ramming or following in a
/// flyer group (<see cref="WhyNoVerb"/>).</item>
/// <item>A group's own route field (<see cref="MissionGroup164.RouteRef"/>) that names its first order's route follows it
/// when an edit changes which route slot 0 runs (<see cref="FollowFirstRoute"/>), as 377 of the 433 retail HERC group
/// records keep the two the same (<see cref="NewGroups"/>; the editor's choice); no view edits the field, so otherwise the route slot 0 ran
/// before could not be deleted while the field still names it.</item>
/// </list>
/// </summary>
public static class GroupOrders {
	/// <summary>The order slots a group carries.</summary>
	public const int Slots = 10;

	/// <summary>Patrol: the verb of 36 of the 63 slot-0 orders of the retail squad's records, each naming no subject.</summary>
	public const short Patrol = 3;

	private const short Ram = 1;
	private const short Guard = 2;
	private const short Follow = 6;

	/// <summary>The highest verb, of seven (docs/retail/simulation/ai-goals.md#when-an-order-is-finished--group_isordercomplete-004239fc).</summary>
	public const short LastVerb = 6;

	private const int PointRow = MissionSchema.PointRow;
	private const int HeadingRow = MissionSchema.HeadingRow;
	private const int RouteRow = MissionSchema.RouteRow;
	private const int OrderRow = Es2MissionSchema.OrderRow;
	private const int GroupRow = MissionSchema.GroupRow;
	private const short MechRoster = 0;
	private const short FlyerRoster = 1;

	/// <summary>
	/// The row-15 GUID in each of a row-16 group's ten order slots as its base names them, <c>-1</c> for
	/// an empty slot or one naming no order; all <c>-1</c> for a GUID no record carries.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	public static short[] Orders(Es2MissionDocument document, short group) {
		var orders = Enumerable.Repeat((short)-1, Slots).ToArray();
		if (document.Layout.Entry<MissionGroup164>(group) is not { } entry) {
			return orders;
		}

		var refs = entry.Fields.OrderRefs;
		for (int slot = 0; slot < Slots && slot < refs.Length; slot++) {
			orders[slot] = document.Layout.Entry(OrderRow, refs[slot]) != null ? refs[slot] : (short)-1;
		}

		return orders;
	}

	/// <summary>How many order slots are filled, from slot 0 to the last filled one.</summary>
	/// <param name="orders">The group's order slots.</param>
	public static int Filled(short[] orders) => Array.FindLastIndex(orders, order => order != -1) + 1;

	/// <summary>
	/// How many order slots name a row-15 GUID: each group's slot counted once, whichever of its
	/// records name it, whatever their condition.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="order">The order's row-15 GUID.</param>
	public static int SlotsNaming(Es2MissionDocument document, short order) =>
		order == -1 ? 0 : (document.Mission.Groups ?? [])
			.SelectMany(record => record.OrderRefs.Select((named, slot) => (record.GUID, named, slot)))
			.Where(entry => entry.named == order)
			.Select(entry => (entry.GUID, entry.slot))
			.Distinct()
			.Count();

	/// <summary>Whether another order slot names a row-15 GUID too, so an edit made here copies it first.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="order">The order's row-15 GUID.</param>
	public static bool Shared(Es2MissionDocument document, short order) => SlotsNaming(document, order) > 1;

	/// <summary>
	/// The order a new slot of a group gets, this editor's choice of a retail shape: for the player's squad,
	/// patrol (<see cref="Patrol"/>) naming no subject; for a convoy (<see cref="VehicleGroups.IsConvoy(Es2MissionDocument, short, Func{int, bool})"/>, by
	/// the ground-vehicle test), travel (<see cref="VehicleGroups.Travel"/>) naming no subject, the shape of 11 of
	/// the 12 retail convoys' slot-0 orders and of a new convoy's first (<see cref="VehicleGroups"/>); for any other group, a new
	/// HERC group's first order on its side (<see cref="NewGroups.FirstOrder"/>): search/destroy on the player's squad for a
	/// Cybrid group, patrol for a Human one. Each on slot 0's route, or none when the group has no order yet.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="isGroundVehicle">Answers which <c>BASES.DAT</c> types are ground vehicles.</param>
	public static MissionOrder22 NewOrder(Es2MissionDocument document, short group, Func<int, bool> isGroundVehicle) {
		short squad = document.Layout.Squad;
		short route = RouteOf(document, Orders(document, group)[0]);
		if (group == squad || squad == -1) {
			return HercGroups.Order(Patrol, route, -1, -1);
		}

		if (VehicleGroups.IsConvoy(document, group, isGroundVehicle)) {
			return HercGroups.Order(VehicleGroups.Travel, route, -1, -1);
		}

		var (verb, subjectKind, subject) = NewGroups.FirstOrder(document, document.Layout.Entry<MissionGroup164>(group)?.Fields.Side ?? -1);
		return HercGroups.Order(verb, route, subjectKind, subject);
	}

	/// <summary>
	/// Whether an order of a verb needs a subject: search/destroy, ramming and following. Every retail order
	/// of the three names one (385, 17 and 9 of the 637 orders, <c>HercWorks.Query records</c>), and
	/// <c>Group_IsOrderComplete</c> (<c>004239fc</c>) reads search/destroy's subject's condition
	/// (docs/retail/simulation/ai-goals.md#when-an-order-is-finished--group_isordercomplete-004239fc).
	/// </summary>
	/// <param name="verb">The verb.</param>
	public static bool NeedsSubject(short verb) => verb is HercGroups.SearchDestroy or Ram or Follow;

	/// <summary>
	/// Why a group cannot take an order of a verb, or null when it can. A flyer group's AI has
	/// no state for guarding, ramming or following: <c>Flyer_AiSelectBehaviour</c> (<c>00422d00</c>) installs a descriptor read
	/// from its own code, and the same tick's move dispatch calls a wild address
	/// (docs/retail/simulation/ai-flyers.md#orders--flyer_aiselectbehaviour-00422d00). No retail flyer group carries one.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="verb">The verb.</param>
	public static string? WhyNoVerb(Es2MissionDocument document, short group, short verb) =>
		verb is Guard or Ram or Follow && document.Layout.Entry<MissionGroup164>(group)?.Fields.MemberKind == FlyerRoster
			? "Flyers cannot carry out this order: the mission would crash."
			: null;

	/// <summary>
	/// Why a route, a row-8 GUID or <c>-1</c>, cannot be a group's first order's
	/// route, or null when it can: a group with no point of its own stands on its first order's route's first waypoint
	/// (docs/retail/formats/script-dat.md#placement--the-actual-rule, rule 3), so it needs one. Each of the 35 retail group
	/// records whose slot-0 order names no route names a point of its own (8 of them no heading).
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="route">The route's row-8 GUID.</param>
	public static string? WhyNoFirstRoute(Es2MissionDocument document, short group, short route) =>
		route == -1 && document.Layout.Entry<MissionGroup164>(group) is { } entry
			&& document.Layout.Entry(PointRow, entry.Fields.PositionRef) == null
			? "With no position of its own, the group starts on its first order's route, so that order needs one."
			: null;

	/// <summary>Why no order can be added to a group, or null when one can.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	public static string? WhyNoAdd(Es2MissionDocument document, short group) {
		if (document.Layout.Entry(GroupRow, group) == null) {
			return $"The mission has no group {group}.";
		}

		// A first order has no slot-0 route to take (NewOrder), so it runs none.
		int filled = Filled(Orders(document, group));
		return filled >= Slots ? $"All {Slots} order slots are filled."
			: filled == 0 ? WhyNoFirstRoute(document, group, -1)
			: null;
	}

	/// <summary>
	/// Appends an order under a new GUID, and names it in the slot after
	/// a group's last order, as one <see cref="Es2MissionDocument.Change"/>. Throws
	/// <see cref="InvalidOperationException"/> when <see cref="WhyNoAdd"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="order">The order.</param>
	/// <param name="guid">Receives the order's new GUID.</param>
	public static MsnEdit Add(Es2MissionDocument document, short group, MissionOrder22 order, out short guid) {
		if (WhyNoAdd(document, group) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		int slot = Filled(Orders(document, group));
		if ((slot == 0 ? WhyNoFirstRoute(document, group, order.RouteRef) : null) is { } noRoute) {
			throw new InvalidOperationException(noRoute);
		}

		if (NeedsSubject(order.Verb) && order.SubjectKind == -1) {
			throw new InvalidOperationException("That order needs a target.");
		}

		short added = -1;
		var change = document.Change(() => {
			document.Append(OrderRow, order, out added);
			document.SetField(Es2Field.GroupOrder(slot), group, added);
		});
		guid = added;
		return change;
	}

	/// <summary>Why the order in a group's slot cannot be removed, or null when it can.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The order slot.</param>
	public static string? WhyNoRemove(Es2MissionDocument document, short group, int slot) {
		var orders = Orders(document, group);
		if (slot < 0 || slot >= Slots || orders[slot] == -1) {
			return $"The group has no order {slot + 1}.";
		}

		if (Filled(orders) > 1) {
			return slot == 0 ? WhyNoFirstRoute(document, group, RouteOf(document, orders[1])) : null;
		}

		return WhyNeedsFirstOrder(document, group);
	}

	/// <summary>
	/// Why a group cannot be left with no order in slot 0, or null when it can: the mission check's two group
	/// findings, and a flyer group, whose AI crashes DBSIM with none.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	public static string? WhyNeedsFirstOrder(Es2MissionDocument document, short group) {
		if (document.Layout.Entry<MissionGroup164>(group) is not { } entry) {
			return null;
		}

		var record = entry.Fields;
		bool members = document.Schema.MemberRow(record) is { } memberRow
			&& record.MemberRefs.Any(member => document.Layout.Entry(memberRow, member) != null);
		bool squad = group == document.Layout.Squad;
		return document.Layout.Entry(HeadingRow, record.HeadingRef) == null
			? "A group with no heading must have at least one order."
			: record.MemberKind == MechRoster && members && !squad ? "A HERC group must have at least one order."
			: record.MemberKind == FlyerRoster && members ? "A flyer group must have at least one order."
			: null;
	}

	/// <summary>
	/// Removes the order in a group's slot, moving each later order up a slot, and
	/// the records of each order the group named that no slot names any more, as one <see cref="Es2MissionDocument.Change"/>. Throws
	/// <see cref="InvalidOperationException"/> when <see cref="WhyNoRemove"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The order slot.</param>
	public static MsnEdit Remove(Es2MissionDocument document, short group, int slot) {
		if (WhyNoRemove(document, group, slot) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		var orders = Orders(document, group);
		int last = Filled(orders) - 1;
		short removed = orders[slot];
		short own = OwnRoute(document, group);
		var named = (document.Mission.Groups ?? []).Where(record => record.GUID == group).SelectMany(record => record.OrderRefs)
			.Where(order => document.Layout.Entry(OrderRow, order) != null).Distinct().ToList();
		return document.Change(() => {
			for (int at = slot; at < last; at++) {
				document.SetField(Es2Field.GroupOrder(at), group, orders[at + 1]);
			}

			document.SetField(Es2Field.GroupOrder(last), group, -1);
			if (slot == 0) {
				FollowFirstRoute(document, group, own, RouteRefOf(document, removed), RouteRefOf(document, orders[1]));
			}

			foreach (short order in named.Where(order => SlotsNaming(document, order) == 0)) {
				var points = RosterDeletion.PointsOf(document, OrderRow, order);
				document.Remove(OrderRow, order);
				RouteEditing.RemoveLeftBehind(document, points);
			}
		});
	}

	/// <summary>
	/// Why the order in a group's slot cannot trade places with the one in another slot,
	/// the slot before or after it, or null when it can.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The order slot.</param>
	/// <param name="to">The other slot.</param>
	public static string? WhyNoMove(Es2MissionDocument document, short group, int slot, int to) {
		var orders = Orders(document, group);
		if (Math.Abs(to - slot) != 1 || slot < 0 || to < 0 || slot >= Slots || to >= Slots || orders[slot] == -1 || orders[to] == -1) {
			return "There is no order there to trade places with.";
		}

		return slot == 0 || to == 0 ? WhyNoFirstRoute(document, group, RouteOf(document, orders[slot == 0 ? to : slot])) : null;
	}

	/// <summary>
	/// Why the order in a group's slot cannot take a route,
	/// a row-8 GUID or <c>-1</c>, or null when it can (<see cref="WhyNoFirstRoute"/>).
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The order slot.</param>
	/// <param name="route">The route's row-8 GUID.</param>
	public static string? WhyNoRoute(Es2MissionDocument document, short group, int slot, short route) =>
		slot == 0 ? WhyNoFirstRoute(document, group, route) : null;

	/// <summary>
	/// Swaps the orders in two of a group's slots, as one
	/// <see cref="Es2MissionDocument.Change"/>. Throws <see cref="InvalidOperationException"/> when <see cref="WhyNoMove"/>
	/// refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The first slot.</param>
	/// <param name="to">The second slot.</param>
	public static MsnEdit Move(Es2MissionDocument document, short group, int slot, int to) {
		if (WhyNoMove(document, group, slot, to) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		var orders = Orders(document, group);
		short own = OwnRoute(document, group);
		return document.Change(() => {
			document.SetField(Es2Field.GroupOrder(slot), group, orders[to]);
			document.SetField(Es2Field.GroupOrder(to), group, orders[slot]);
			if (slot == 0 || to == 0) {
				FollowFirstRoute(document, group, own, RouteRefOf(document, orders[0]), RouteRefOf(document, orders[slot == 0 ? to : slot]));
			}
		});
	}

	/// <summary>
	/// Sets the verb, 0 to <see cref="LastVerb"/>, of the order in a group's slot. A
	/// verb that <see cref="NeedsSubject"/> on an order naming none takes the player's squad, group 0, as its subject in the
	/// same change, as a new HERC group's first order has it (<see cref="HercGroups"/>). Throws
	/// <see cref="InvalidOperationException"/> when <see cref="WhyNoVerb"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The order slot.</param>
	/// <param name="verb">The verb.</param>
	public static MsnEdit SetVerb(Es2MissionDocument document, short group, int slot, short verb) {
		if (verb is < 0 or > LastVerb) {
			throw new ArgumentOutOfRangeException(nameof(verb), verb, $"A verb is 0 to {LastVerb}.");
		}

		if (WhyNoVerb(document, group, verb) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		bool noSubject = slot is >= 0 and < Slots && Order(document, Orders(document, group)[slot]) is { SubjectKind: -1 };
		short squad = document.Layout.Squad;
		if (NeedsSubject(verb) && noSubject && squad == -1) {
			throw new InvalidOperationException("That order needs a target, and the mission has no player's squad to give it.");
		}

		return document.Change(() => {
			short order = Own(document, group, slot);
			document.SetField(Es2Field.OrderVerb, order, verb);
			if (NeedsSubject(verb) && noSubject) {
				document.SetField(Es2Field.OrderSubjectKind, order, HercGroups.GroupSubject);
				document.SetField(Es2Field.OrderSubject, order, squad);
			}
		});
	}

	/// <summary>
	/// Sets the route, a row-8 GUID or <c>-1</c> for none, of the order in a group's slot.
	/// Throws <see cref="InvalidOperationException"/> when <see cref="WhyNoRoute"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The order slot.</param>
	/// <param name="route">The route's row-8 GUID.</param>
	public static MsnEdit SetRoute(Es2MissionDocument document, short group, int slot, short route) {
		if (WhyNoRoute(document, group, slot, route) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		short own = OwnRoute(document, group);
		short before = slot is >= 0 and < Slots ? RouteRefOf(document, Orders(document, group)[slot]) : (short)-1;
		return document.Change(() => {
			document.SetField(Es2Field.OrderRoute, Own(document, group, slot), route);
			if (slot == 0) {
				FollowFirstRoute(document, group, own, before, route);
			}
		});
	}

	/// <summary>
	/// Writes a new route, a row-8 GUID or <c>-1</c>, into a group's own route field when
	/// that field, as it was before the edit, named the old route, the route slot 0 ran before it; made
	/// inside the caller's <see cref="Es2MissionDocument.Change"/>. A field naming another route, or none, is left as it is.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="own">The group's own route field before the edit.</param>
	/// <param name="before">The route slot 0 ran before the edit.</param>
	/// <param name="after">The new route.</param>
	private static void FollowFirstRoute(Es2MissionDocument document, short group, short own, short before, short after) {
		if (before != -1 && own == before && after != before) {
			document.SetField(Es2Field.GroupRoute, group, after);
		}
	}

	// Row-16 GUID <group>'s own route field as its base names it, or -1 when no record carries the group.
	private static short OwnRoute(Es2MissionDocument document, short group) =>
		document.Layout.Entry<MissionGroup164>(group)?.Fields.RouteRef ?? -1;

	// The route row-15 GUID <order>'s base names, whether or not a record carries it; -1 for no order.
	private static short RouteRefOf(Es2MissionDocument document, short order) => Order(document, order)?.RouteRef ?? -1;

	/// <summary>
	/// Sets the subject of the order in a group's slot: a kind
	/// <c>-1</c> for none, 0 for a row-16 group, 1 for a row-12 HERC or 3 for a row-14 structure. Kind 2,
	/// a flyer, is refused: no retail order names one
	/// (docs/retail/formats/msn-mission-file.md#row-15-field-decode--the-order-record-dat_00470658-22-bytesrecord). None is
	/// refused for a verb that <see cref="NeedsSubject"/>.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The order slot.</param>
	/// <param name="kind">The subject's kind.</param>
	/// <param name="subject">The subject's GUID.</param>
	public static MsnEdit SetSubject(Es2MissionDocument document, short group, int slot, short kind, short subject) {
		if (kind is not (-1 or 0 or 1 or 3)) {
			throw new ArgumentOutOfRangeException(nameof(kind), kind, "A subject is none (-1), a group (0), a HERC (1) or a structure (3).");
		}

		if (kind == -1 && slot is >= 0 and < Slots && Order(document, Orders(document, group)[slot]) is { } current
				&& NeedsSubject(current.Verb)) {
			throw new InvalidOperationException("That order needs a target.");
		}

		return document.Change(() => {
			short order = Own(document, group, slot);
			document.SetField(Es2Field.OrderSubjectKind, order, kind);
			document.SetField(Es2Field.OrderSubject, order, kind == -1 ? (short)-1 : subject);
		});
	}

	/// <summary>
	/// Sets the action that ends the order in a group's slot, moving the group on to
	/// its next order when it fires (docs/retail/simulation/ai-goals.md), to a row-10 GUID, or none for
	/// <c>-1</c>. An order another slot names is copied first, as for its other fields.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The order slot.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	public static MsnEdit SetAction(Es2MissionDocument document, short group, int slot, short action) {
		ActionWiring.CheckAction(document, action);
		return document.Change(() => document.SetField(Es2Field.OrderAction, Own(document, group, slot), action));
	}

	// Row-15 GUID <order>'s base fields, or null when no record carries it.
	private static MissionOrder22? Order(Es2MissionDocument document, short order) => document.Layout.Entry<MissionOrder22>(order)?.Fields;

	// The row-8 GUID of the route row-15 GUID <order>'s base runs, or -1 when it names none a record carries.
	private static short RouteOf(Es2MissionDocument document, short order) =>
		Order(document, order) is { } fields && document.Layout.Entry(RouteRow, fields.RouteRef) != null ? fields.RouteRef : (short)-1;

	// The order in <group>'s slot <slot> for an edit to write: the slot's own, or, when another slot names it too, a copy
	// named in the slot instead. Made inside the caller's change; RecordConditions writes an order's condition through it too.
	internal static short Own(Es2MissionDocument document, short group, int slot) {
		short order = slot is >= 0 and < Slots ? Orders(document, group)[slot] : (short)-1;
		if (order == -1) {
			throw new InvalidOperationException($"The group has no order {slot + 1}.");
		}

		if (!Shared(document, order)) {
			return order;
		}

		document.AppendCopy(OrderRow, order, out short copy);
		document.SetField(Es2Field.GroupOrder(slot), group, copy);
		return copy;
	}
}
