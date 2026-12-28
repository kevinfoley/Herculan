using HercWorks.Core.Data.File;
using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// The Properties panel's views of an ES2 mission, one per kind of selection: <see cref="ObjectView"/>, <see cref="GroupView"/>,
/// <see cref="TriggerAreaView"/>, <see cref="TriggerView"/>, <see cref="RouteView"/>, <see cref="ObjectiveView"/>,
/// <see cref="CountdownView"/> and <see cref="ConditionView"/>. Each reads the <c>.MSN</c>'s layout by GUID or row-17 index,
/// every record included, whatever its condition.
/// </summary>
internal static class Es2SelectionViews {
	/// <summary>Builds the views over the mission's tools.</summary>
	public static IReadOnlyList<SelectionView> Build(Es2MissionIndex index, SelectionState selection, Es2MissionDocument source, PointMover mover,
			SideChanger sides, ObjectDeleter deleter, MemberMover members, SquadMachinePanel machine, RosterFitView fit, RouteEditor routes,
			RoutePlacing placing, AreaEditor areas, AreaPlacing areaPlacing, OrderEditor orders, ObjectiveEditor objectives,
			ActionEditor actions, TimerEditor timers, ConditionEditor conditions, PresenceEditor presence, RandomTableEditor tableEditor,
			StartingConditionEditor startingConditions, RadarSettingEditor radarSettings, CruiseSpeedEditor cruiseSpeeds, HeadingEditor headings,
			RandomTables tables, TriggerMessages messages, Es2MissionNames names, UnitTypeCatalog catalog, BaseFormationTable formations,
			RosterTypeEditor types, MachineFitter fitter, StructurePlacer placer, HercPlacer hercs, FlyerPlacer flyers, BasePadEditor pads,
			FormationEditor groupFormations, GroupDeleter groupDeleter, SquadTargetHandlingField targetHandling) {
		var links = new Es2PanelLinks(index, names, selection);
		var sharers = new PointSharers(source, index, links);
		var trigger = new TriggerView(index, actions, selection, links, messages);
		var countdown = new CountdownView(index, timers, links);
		var tableView = new RandomTableView(tableEditor, tables, links);
		var condition = new ConditionView(conditions, links, tableView);
		var presentWhen = new PresentWhenView(presence, links);
		var route = new RouteView(index, names, selection, mover, routes, placing, orders, links, sharers, tableView.DrawRouteTable);
		var area = new TriggerAreaView(index, names, mover, areas, areaPlacing, actions, trigger.DrawSummary,
			namers => links.References(namers), sharers);
		var orderSlots = new OrderSlotsView(index, orders, links, presentWhen, presence, targetHandling);
		var objective = new ObjectiveView(index, objectives, links, presentWhen, presence);
		var team = new TeamField(index, sides);
		var related = new RelatedObjectives(objectives, links);
		var heading = new HeadingField(headings);
		var placed = new ObjectView(index, links, mover, team, deleter, members, machine,
			new LoadoutView(tableEditor, tables, links, fit, tableView), presentWhen, presence, tableView,
			actions, related, new StartingConditionField(startingConditions), new RadarSettingField(radarSettings),
			new CruiseSpeedField(cruiseSpeeds), heading);
		var group = new GroupView(index, links, mover, team, machine, presentWhen, presence, actions, related, orderSlots, sharers,
			heading, new FormationField(groupFormations), new GroupSlotsView(source, index, links, catalog, formations, types, fitter, deleter, placer, hercs, flyers), pads,
			groupDeleter);
		machine.References = namers => links.References(namers);

		return [
			new SelectionView<ObjectSelection>("Object", _ => true, selected => {
				if (index.ObjectOf(selected) is { } found) {
					placed.Draw(found);
				}
			}),
			new SelectionView<GroupSelection>("Group", selected => index.Group(selected.Guid) != null, selected => group.Draw(selected.Guid)),
			new SelectionView<AreaSelection>("Trigger area", selected => index.Layout.Entry(MissionSchema.AreaRow, selected.Guid) != null,
				selected => area.Draw(selected.Guid)),
			new SelectionView<ActionSelection>("Trigger", selected => index.Action(selected.Guid) != null, selected => trigger.Draw(selected.Guid)),
			new SelectionView<RouteSelection>("Route", selected => index.Layout.Entry(MissionSchema.RouteRow, selected.Guid) != null, route.Draw),
			new SelectionView<ObjectiveSelection>("Win or lose condition", selected => objectives.WhyFixed(selected.Record) == null,
				selected => objective.Draw(selected.Record)),
			new SelectionView<TimerSelection>("Countdown", selected => index.Layout.Entry<ActionTimer30>(selected.Guid) != null,
				selected => countdown.Draw(selected.Guid)),
			new SelectionView<ConditionSelection>("Condition", _ => true, selected => condition.Draw(selected.Guid)),
		];
	}
}
