using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// Something that waits on a trigger and acts when it fires, one entry of the trigger view's Then list. The record that holds
/// the link names it, and an edit of the link is written there, never in the trigger's own record. A game's editor adds the
/// kinds only its missions have.
/// </summary>
public abstract record TriggerFollower {
	/// <summary>Why it cannot be set to wait on a trigger, or null when it can.</summary>
	/// <param name="document">The mission document.</param>
	public virtual string? WhyNoWait(MissionDocument document) => null;

	/// <summary>Has it wait on a trigger in place of the one it waits on now, or on none.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="trigger">The trigger's row-10 GUID, or <c>-1</c> for none.</param>
	public abstract MsnEdit WaitOn(MissionDocument document, short trigger);
}

/// <summary>
/// A row-16 group is not in the mission until the trigger activates (<see cref="MissionSchema.GroupWaitsOn"/>); waiting on none,
/// it is there from the start.
/// </summary>
/// <param name="Group">The group's row-16 GUID.</param>
public sealed record BringsInGroup(short Group) : TriggerFollower {
	/// <inheritdoc/>
	public override string? WhyNoWait(MissionDocument document) => ActionWiring.WhyNoDeployment(document, Group);

	/// <inheritdoc/>
	public override MsnEdit WaitOn(MissionDocument document, short trigger) => ActionWiring.SetDeployment(document, Group, trigger);
}

/// <summary>
/// What fires one trigger besides its areas, and what follows it. A game's editor derives its own for the kinds of record only
/// its missions have.
/// </summary>
/// <param name="Engaged">The placed objects outside the squad that fire it when engaged.</param>
/// <param name="Defeated">The placed objects outside the squad that fire it when defeated.</param>
/// <param name="Follows">What waits on it, in layout order, the groups first.</param>
public record TriggerLinks(IReadOnlyList<ObjectKey> Engaged, IReadOnlyList<ObjectKey> Defeated, IReadOnlyList<TriggerFollower> Follows) {
	/// <summary>The links of a trigger nothing fires or follows.</summary>
	public static TriggerLinks None { get; } = new([], [], []);

	/// <summary>Whether anything other than its own areas fires it.</summary>
	public virtual bool FiredOtherwise => Engaged.Count > 0 || Defeated.Count > 0;
}

/// <summary>
/// The links between the layout's triggers (row 10) and the objects and groups that fire them or wait on them, by GUID, for
/// <see cref="MissionIndex"/>: every placed HERC, flyer, structure and ground vehicle, and every group, each by its base's
/// fields, a conditional one included. A ref to a trigger the layout has no entry for links nothing, as the load resolves it to
/// none. A squad HERC is left out: it is built from <c>player.mec</c> and fires nothing of its record's
/// (docs/retail/simulation/mission-deployment.md#the-out-of-action-report), and so is a roster record no group places, which the
/// mission never spawns.
/// </summary>
public static class TriggerWiring {
	/// <summary>The links of each trigger of a plan's layout.</summary>
	/// <param name="plan">The plan.</param>
	public static IReadOnlyDictionary<short, TriggerLinks> Build(LayoutPlan plan) {
		var layout = plan.Layout;
		ILookup<short, ObjectKey> FiredWhen(bool defeated) => plan.Objects
			.Where(placed => !placed.Squad && layout.Entry(placed.Key.Row, placed.Key.Guid) != null)
			.ToLookup(placed => layout.Schema.RosterAction(placed.Key.Row, defeated).Get(layout.Entry(placed.Key.Row, placed.Key.Guid)!.Fields),
				placed => placed.Key);

		var engaged = FiredWhen(defeated: false);
		var defeated = FiredWhen(defeated: true);
		var groups = plan.Groups.ToLookup(group => group.DeploymentAction, group => new BringsInGroup(group.Guid));
		return layout.Entries(MissionSchema.ActionRow).ToDictionary(action => action.Guid,
			action => new TriggerLinks([.. engaged[action.Guid]], [.. defeated[action.Guid]], [.. groups[action.Guid]]));
	}
}
