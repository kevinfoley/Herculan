using HercWorks.Core.Data.File;
using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// The Properties panel's views of an ES2 mission, one per kind of selection: <see cref="Es2ObjectView"/>, <see cref="Es2GroupView"/>,
/// <see cref="TriggerAreaView"/>, <see cref="Es2TriggerView"/>, <see cref="Es2RouteView"/>, <see cref="ObjectiveView"/>,
/// <see cref="CountdownView"/> and <see cref="ConditionView"/>. Each reads the <c>.MSN</c>'s layout by GUID or row-17 index,
/// every record included, whatever its condition.
/// </summary>
internal static class Es2SelectionViews {
	/// <summary>Builds the views over the mission's tools.</summary>
	public static IReadOnlyList<SelectionView> Build(Es2MissionIndex index, SceneRules rules, SelectionState selection, Es2MissionDocument source, PointMover mover,
			SideChanger sides, ObjectDeleter deleter, MemberMover members, SquadMachinePanel machine, RosterFitView fit, RouteEditor routes,
			RoutePlacing placing, AreaEditor areas, AreaPlacing areaPlacing, OrderEditor orders, ObjectiveEditor objectives,
			Es2ActionEditor actions, TimerEditor timers, ConditionEditor conditions, PresenceEditor presence, RandomTableEditor tableEditor,
			StartingConditionEditor startingConditions, RadarSettingEditor radarSettings, CruiseSpeedEditor cruiseSpeeds, HeadingEditor headings,
			RandomTables tables, TriggerMessages messages, Es2MissionNames names, UnitTypeCatalog catalog, BaseFormationTable formations,
			RosterTypeEditor types, Es2MachineFitter fitter, StructurePlacer placer, HercPlacer hercs, FlyerPlacer flyers, BasePadEditor pads,
			Es2FormationEditor groupFormations, GroupDeleter groupDeleter, SquadTargetHandlingField targetHandling) {
		var links = new Es2PanelLinks(index, names, selection);
		var tableView = new RandomTableView(tableEditor, tables, links, mover, rules);
		var sharers = new Es2PointSharers(source, index, links, tableView);
		var trigger = new Es2TriggerView(index, actions, selection, links, messages);
		var countdown = new CountdownView(index, timers, links);
		var condition = new ConditionView(conditions, links, tableView, Es2CampaignVariableLabels.Instance);
		var presentWhen = new Es2PresentWhenView(presence, links);
		var route = new Es2RouteView(index, rules, selection, mover, routes, placing, orders, links, sharers, tableView.DrawRouteTable);
		var area = new TriggerAreaView(index, rules, mover, areas, areaPlacing, actions, trigger.DrawSummary, links, sharers);
		var orderSlots = new OrderSlotsView(index, orders, links, presentWhen, targetHandling);
		var objective = new ObjectiveView(index, objectives, links, presentWhen);
		var team = new TeamField(index, sides);
		var related = new RelatedObjectives(objectives, links);
		var heading = new HeadingField(headings, Es2CampaignVariableLabels.Sentences);
		var placed = new Es2ObjectView(index, rules, links, mover, team, deleter, members, presentWhen, presence, tableView, actions,
			new StartingConditionField(startingConditions, Es2CampaignVariableLabels.Sentences), heading, machine,
			new Es2LoadoutView(tableEditor, tables, links, fit, tableView), related, new Es2RadarSettingField(radarSettings),
			new Es2CruiseSpeedField(cruiseSpeeds));
		var group = new Es2GroupView(index, rules, links, mover, team, presentWhen, presence, actions, sharers, heading,
			new Es2FormationField(groupFormations),
			new Es2GroupSlotsView(source, index, links, catalog, formations, types, fitter, deleter, placer, hercs, flyers), groupDeleter,
			machine, related, orderSlots, pads);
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
