using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// The scene's objects, groups, routes, trigger areas and actions as the <c>.MSN</c>'s layout places them, keyed by GUID,
/// every record included, a conditional one too; what else fires each action and what follows it (<see cref="TriggerWiring"/>); and
/// the mission box. Each game's editor derives its own, which adds what its
/// missions alone have. It is built again after every edit, undo and redo (<see cref="Reload"/>), and placed again, keeping its
/// objects, for a drag's preview (<see cref="Replan"/>), which moves nothing the wiring reads.
/// </summary>
public abstract class MissionIndex : IPlacedFeatures {
	private readonly Dictionary<ObjectKey, PlacedObject> _byKey = new();
	private readonly Dictionary<short, IReadOnlyList<PlacedObject>> _members = new();
	private List<PlacedObject> _objects = new();
	private IReadOnlyDictionary<short, TriggerLinks> _links = new Dictionary<short, TriggerLinks>();

	/// <param name="plan">Where the layout places everything.</param>
	/// <param name="objects">The object built for each placed record that has one.</param>
	protected MissionIndex(LayoutPlan plan, IEnumerable<PlacedObject> objects) {
		Plan = plan;
		Fill(objects);
	}

	/// <summary>Where the layout places everything, as last placed: after the last edit, or by the drag under way.</summary>
	public LayoutPlan Plan { get; private set; }

	/// <inheritdoc/>
	public PlacementOverrides? Dragged { get; internal set; }

	/// <summary>The layout <see cref="Plan"/> places.</summary>
	public MissionLayout Layout => Plan.Layout;

	/// <summary>Every object in the scene, in <see cref="LayoutPlan.Objects"/>' order.</summary>
	public IReadOnlyList<PlacedObject> Objects => _objects;

	/// <summary>Every row-16 group, in layout order.</summary>
	public IReadOnlyList<PlannedGroup> Groups => Plan.Groups;

	/// <inheritdoc cref="LayoutPlan.Routes"/>
	public IReadOnlyList<PlannedRoute> Routes => Plan.Routes;

	/// <inheritdoc cref="LayoutPlan.Areas"/>
	public IReadOnlyList<PlannedArea> Areas => Plan.Areas;

	/// <inheritdoc cref="LayoutPlan.Actions"/>
	public IReadOnlyList<PlannedAction> Actions => Plan.Actions;

	/// <summary>The route the player's squad, group 0, walks, or null.</summary>
	public PlannedRoute? PlayerRoute => Groups.Count > 0 ? Routes.FirstOrDefault(route => route.WalkedBy.Contains(Groups[0].Guid)) : null;

	/// <summary>
	/// The mission box: the extent of every row-6 point, and of the map's origin in a game whose box always holds it
	/// (<see cref="MissionSchema.MissionBoxHoldsOrigin"/>). As of the last edit; a drag's preview does not move it.
	/// </summary>
	public MissionBox Box { get; private set; }

	/// <summary>Builds the index again over a plan and the objects built for the records it places.</summary>
	/// <param name="plan">Where the layout places everything.</param>
	/// <param name="objects">The object built for each placed record that has one.</param>
	public virtual void Reload(LayoutPlan plan, IEnumerable<PlacedObject> objects) {
		Plan = plan;
		Dragged = null;
		Fill(objects);
	}

	/// <summary>
	/// Takes a plan, which places the same records as <see cref="Plan"/> elsewhere, for the groups, routes and areas, keeping
	/// the objects: a drag's preview.
	/// </summary>
	/// <param name="plan">Where the drag places everything.</param>
	public virtual void Replan(LayoutPlan plan) => Plan = plan;

	/// <summary>The object standing for a roster record, or null when the scene has none.</summary>
	/// <param name="key">The roster record.</param>
	public PlacedObject? ObjectOf(ObjectKey key) => _byKey.GetValueOrDefault(key);

	/// <summary>The object a selection names, or null when the scene has none.</summary>
	/// <param name="selection">The selection.</param>
	public PlacedObject? ObjectOf(ObjectSelection selection) => ObjectOf(new ObjectKey(selection.Row, selection.Guid));

	/// <summary>The roster record an object stands for, or null for an object not in the scene.</summary>
	/// <param name="placed">The object.</param>
	public ObjectKey? KeyOf(PlacedObject placed) => ReferenceEquals(ObjectOf(placed.Key), placed) ? placed.Key : null;

	/// <summary>The selection of an object, by the record it stands for; null for an object not in the scene.</summary>
	/// <param name="placed">The object.</param>
	public ObjectSelection? SelectionOf(PlacedObject placed) =>
		KeyOf(placed) is { } key ? new ObjectSelection(key.Row, key.Guid) : null;

	/// <summary>How an object is placed, or null for an object not in the scene.</summary>
	/// <param name="placed">The object.</param>
	public PlannedObject? Planned(PlacedObject placed) => KeyOf(placed) is { } key ? Plan.Object(key) : null;

	/// <inheritdoc cref="LayoutPlan.Group"/>
	public PlannedGroup? Group(short guid) => Plan.Group(guid);

	/// <summary>The group that places an object, or null for an object not in the scene.</summary>
	/// <param name="placed">The object.</param>
	public PlannedGroup? GroupOf(PlacedObject placed) => Planned(placed) is { } planned ? Group(planned.Group) : null;

	/// <summary>The objects a group places, in roster order, the squad's in slot order.</summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public IReadOnlyList<PlacedObject> MembersOf(short guid) => _members.GetValueOrDefault(guid) ?? [];

	/// <summary>Whether an object's group waits on an action before it is in the mission.</summary>
	/// <param name="placed">The object.</param>
	public bool IsWaiting(PlacedObject placed) => GroupOf(placed)?.Waiting == true;

	/// <summary>
	/// Whether an object is in the scene, drawn and picked: false for a member of a group kept out of it
	/// (<see cref="PlannedGroup.OffScene"/>), which is still indexed and selected from the outliner.
	/// </summary>
	/// <param name="placed">The object.</param>
	public bool InScene(PlacedObject placed) => GroupOf(placed)?.OffScene != true;

	/// <inheritdoc/>
	public PlannedRoute? Route(short guid) => Plan.Route(guid);

	/// <inheritdoc/>
	public PlannedArea? Area(short guid) => Plan.Area(guid);

	/// <inheritdoc cref="LayoutPlan.Action"/>
	public PlannedAction? Action(short guid) => Plan.Action(guid);

	/// <summary>What fires a row-10 action besides its areas, and what follows it; <see cref="TriggerLinks.None"/> for none.</summary>
	/// <param name="guid">The action's row-10 GUID.</param>
	public virtual TriggerLinks Links(short guid) => _links.GetValueOrDefault(guid) ?? TriggerLinks.None;

	private void Fill(IEnumerable<PlacedObject> objects) {
		var built = objects.ToDictionary(placed => placed.Key);
		_byKey.Clear();
		_objects = new List<PlacedObject>(built.Count);
		foreach (var planned in Plan.Objects) {
			if (built.TryGetValue(planned.Key, out var placed)) {
				_byKey[planned.Key] = placed;
				_objects.Add(placed);
			}
		}

		_links = TriggerWiring.Build(Plan);
		_members.Clear();
		foreach (var group in Plan.Groups) {
			_members[group.Guid] = group.Members.Select(ObjectOf).OfType<PlacedObject>().ToList();
		}

		var points = Layout.Entries<MapPoint22>().Select(point => new Vec3i(point.Fields.X, point.Fields.Y, point.Fields.Z));
		Box = MissionBox.Of((Layout.Schema.MissionBoxHoldsOrigin ? points.Prepend(Vec3i.Zero) : points).ToList());
	}
}
