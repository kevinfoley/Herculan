using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// One roster record a group places. Each game's editor derives its own, which adds what the unit is built from and where it
/// stands before the ground is read.
/// </summary>
/// <param name="Key">The record's key.</param>
/// <param name="TypeName">The type's name, or null.</param>
/// <param name="Group">The row-16 GUID of the group that places it.</param>
/// <param name="MemberIndex">Its member slot in the group, which for a squad herc is its entry in the squad.</param>
/// <param name="Squad">Whether it belongs to the squad.</param>
public abstract record PlannedObject(ObjectKey Key, string? TypeName, short Group, int MemberIndex, bool Squad);

/// <summary>What a group's position comes from.</summary>
public enum GroupStart {
	/// <summary>Nothing: it stands at the map's origin.</summary>
	None,

	/// <summary>A point of its own.</summary>
	OwnPoint,

	/// <summary>The first waypoint of the route it walks.</summary>
	RouteStart,
}

/// <summary>
/// One row-16 group as placed: its place in the layout's row 16 (<see cref="Number"/> is what the editor shows), the action
/// it waits on, where it stands and the records it places. Each game's editor derives its own, which adds what its groups
/// alone have.
/// </summary>
/// <param name="Guid">The group's row-16 GUID.</param>
/// <param name="Position">Its place in the layout's row 16, from 0, the squad's 0.</param>
/// <param name="MemberRow">The roster row its members are records of (12, 13 or 14), or <c>-1</c> for a kind that is none.</param>
/// <param name="Team">The team it fights on.</param>
/// <param name="DeploymentAction">The row-10 GUID it waits on, or <c>-1</c>.</param>
/// <param name="Waiting">Whether that action is in the layout, so the group is not in the mission until it fires.</param>
/// <param name="OwnPoint">The row-6 GUID of its own point when the layout has it, else <c>-1</c>.</param>
/// <param name="StartPoints">
/// The row-6 GUIDs the first waypoint of the route it walks names, and the last's too when the route closes on its start, the
/// point it stands on when it has none of its own; empty for none.
/// </param>
/// <param name="Members">The records it places, in roster order, the squad's in slot order.</param>
public abstract record PlannedGroup(short Guid, int Position, int MemberRow, Team Team, short DeploymentAction, bool Waiting,
		short OwnPoint, IReadOnlyList<short> StartPoints, IReadOnlyList<ObjectKey> Members) {
	/// <summary>Its number as the editor shows it (<see cref="RecordName.NumberAt"/>).</summary>
	public int Number => RecordName.NumberAt(Position);

	/// <summary>Whether it is the player's squad: the layout's first group.</summary>
	public bool IsSquad => Position == 0;

	/// <summary>Where it stands, in world units, which its members spread from.</summary>
	public abstract Vec3i Point { get; }

	/// <summary>The point the mission gives it, which <see cref="Point"/> is unless the ground it lays moves it.</summary>
	public abstract Vec3i AuthoredPoint { get; }

	/// <summary>What <see cref="AuthoredPoint"/> comes from, a drag under way counted.</summary>
	public abstract GroupStart Start { get; }

	/// <summary>The way it faces, as a binary angle.</summary>
	public abstract int Heading { get; }

	/// <summary>
	/// Whether it is kept out of the scene, because it waits on an action that brings it in at a point picked when the action
	/// fires. Its members are still built and indexed, and selected from the outliner; only the scene leaves them out: not
	/// drawn, picked, boxed, labelled, framed or given move handles.
	/// </summary>
	public abstract bool OffScene { get; }
}

/// <summary>
/// Every group, every placed roster record, and every route, trigger area and action of a layout, as its game's editor
/// places them.
/// </summary>
public class LayoutPlan {
	private readonly Dictionary<short, PlannedGroup> _groups;
	private readonly Dictionary<ObjectKey, PlannedObject> _objects;
	private readonly Dictionary<short, PlannedRoute> _routes;
	private readonly Dictionary<short, PlannedArea> _areas;
	private readonly Dictionary<short, PlannedAction> _actions;

	/// <param name="layout">The layout placed.</param>
	/// <param name="groups">Its groups, in layout order.</param>
	/// <param name="objects">The records its groups place.</param>
	/// <param name="routes">Its routes, in layout order.</param>
	/// <param name="areas">Its trigger areas, in layout order.</param>
	/// <param name="actions">Its actions, in layout order.</param>
	public LayoutPlan(MissionLayout layout, IReadOnlyList<PlannedGroup> groups, IReadOnlyList<PlannedObject> objects,
			IReadOnlyList<PlannedRoute> routes, IReadOnlyList<PlannedArea> areas, IReadOnlyList<PlannedAction> actions) {
		Layout = layout;
		Groups = groups;
		Objects = objects;
		Routes = routes;
		Areas = areas;
		Actions = actions;
		_groups = groups.GroupBy(group => group.Guid).ToDictionary(same => same.Key, same => same.First());
		_objects = objects.ToDictionary(placed => placed.Key);
		_routes = routes.ToDictionary(route => route.Guid);
		_areas = areas.ToDictionary(area => area.Guid);
		_actions = actions.ToDictionary(action => action.Guid);
	}

	/// <summary>The layout placed.</summary>
	public MissionLayout Layout { get; }

	/// <summary>Every row-16 entry, in layout order; the first is group 0, the squad's.</summary>
	public IReadOnlyList<PlannedGroup> Groups { get; }

	/// <summary>
	/// Every roster record a group places: the hercs, the flyers, then the structures and ground vehicles, each in layout
	/// order, then the squad's hercs in group 0's slot order.
	/// </summary>
	public IReadOnlyList<PlannedObject> Objects { get; }

	/// <summary>Every row-8 route with a waypoint that stands somewhere, in layout order.</summary>
	public IReadOnlyList<PlannedRoute> Routes { get; }

	/// <summary>Every row-9 trigger area that stands somewhere, in layout order.</summary>
	public IReadOnlyList<PlannedArea> Areas { get; }

	/// <summary>Every row-10 action, in layout order.</summary>
	public IReadOnlyList<PlannedAction> Actions { get; }

	/// <summary>A row-16 group, or null when the layout has none.</summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public PlannedGroup? Group(short guid) => _groups.GetValueOrDefault(guid);

	/// <summary>A roster record as placed, or null when no group places it.</summary>
	/// <param name="key">The roster record.</param>
	public PlannedObject? Object(ObjectKey key) => _objects.GetValueOrDefault(key);

	/// <inheritdoc cref="IPlacedFeatures.Route"/>
	public PlannedRoute? Route(short guid) => _routes.GetValueOrDefault(guid);

	/// <inheritdoc cref="IPlacedFeatures.Area"/>
	public PlannedArea? Area(short guid) => _areas.GetValueOrDefault(guid);

	/// <summary>A row-10 action, or null when the layout has none.</summary>
	/// <param name="guid">The action's row-10 GUID.</param>
	public PlannedAction? Action(short guid) => _actions.GetValueOrDefault(guid);
}
