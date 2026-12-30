namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// Wires mission actions into the records that wait on them or fire them, in a <see cref="MissionDocument"/>: a group's
/// deployment action (row 16 <c>0x76</c>) and a roster object's engaged and defeated actions (rows 12 to 14). An order's
/// ending action is <see cref="GroupOrders.SetAction"/>'s. What each does is
/// docs/retail/simulation/mission-deployment.md#the-deployment-gate--group0x14 and
/// docs/retail/simulation/mission-deployment.md#an-objects-own-two-actions--0x1b2-and-0x1b6.
///
/// <list type="bullet">
/// <item>Each is an overlay field whose unset value is <c>-1</c>, written through <see cref="MissionDocument.SetField"/>: in the
/// record supplying it, in an overlay record for a keyed roster record whose template supplies it, and unset in every
/// record of the GUID. An overlay cannot carry the unset value, so an action a template supplies cannot be taken away
/// (<see cref="WhyNoNone"/>).</item>
/// <item>The player's squad is left out: none of the 138 row-16 records of retail squads has a deployment action, and none of
/// the 278 row-12 records they name an engaged or defeated action (<c>HercWorks.Query values --row 16 --field
/// DeploymentActionRef</c> and <c>--row 12 --field EngagementActionRef</c>, <c>DefeatActionRef</c>, with and without
/// <c>--non-squad</c>), and a squad machine is built from <c>player.mec</c>, not its record
/// (docs/retail/formats/script-dat.md#placement--the-actual-rule, rule 6).</item>
/// </list>
/// </summary>
public static class ActionWiring {
	private const int ActionRow = MissionSchema.ActionRow;
	private const int GroupRow = MissionSchema.GroupRow;

	/// <summary>Why a row-16 group's deployment action cannot be set, or null when it can.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	public static string? WhyNoDeployment(MissionDocument document, short group) =>
		document.Layout.Entry(GroupRow, group) == null ? $"The mission has no group {group}."
			: group == document.Layout.Squad ? "The player's squad is in the mission from the start."
			: null;

	/// <summary>Sets a row-16 group's deployment action, a row-10 GUID, or <c>-1</c> for none.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	public static MsnEdit SetDeployment(MissionDocument document, short group, short action) {
		if (WhyNoDeployment(document, group) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		CheckAction(document, action);
		return document.Change(() => document.SetField(document.Schema.GroupWaitsOn, group, action));
	}

	/// <summary>Why a row's (12 to 14) GUID's own actions cannot be set, or null when they can.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The row, 12 to 14.</param>
	/// <param name="guid">The GUID.</param>
	public static string? WhyNoObjectAction(MissionDocument document, int row, short guid) {
		if (row is < MissionSchema.MechRow or > MissionSchema.StructureRow) {
			throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 are the rosters.");
		}

		if (document.Layout.Entry(row, guid) == null) {
			return "It is not in the mission.";
		}

		return document.InSquad(row, guid)
			? "A machine of the player's squad is built from player.mec, not its record."
			: null;
	}

	/// <summary>
	/// Why a field of a GUID cannot be set to none, or null when it can: a template supplies it, and an overlay record cannot
	/// carry an unset value, or would supply it once an overlay's value is unset (<see cref="MissionDocument.TemplateSets"/>).
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="field">The field.</param>
	/// <param name="guid">The GUID.</param>
	public static string? WhyNoNone(MissionDocument document, MsnField field, short guid) =>
		document.Layout.Entry(field.Row, guid) != null
				&& (document.SuppliedByTemplate(field, guid) || document.TemplateSets(field, guid))
			? MissionDocument.TemplateSupplies
			: null;

	/// <summary>
	/// Sets the action a HERC, flyer or structure fires when engaged, or when defeated, to a row-10 GUID, or none for
	/// <c>-1</c>. Throws <see cref="InvalidOperationException"/> where <see cref="WhyNoObjectAction"/> answers, and for none
	/// where <see cref="WhyNoNone"/> does.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The roster row, 12 to 14.</param>
	/// <param name="guid">The roster GUID.</param>
	/// <param name="defeated">Whether the action is the one fired when defeated rather than when engaged.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	public static MsnEdit SetObjectAction(MissionDocument document, int row, short guid, bool defeated, short action) {
		if (WhyNoObjectAction(document, row, guid) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		var field = document.Schema.RosterAction(row, defeated);
		if ((action == -1 ? WhyNoNone(document, field, guid) : null) is { } noNone) {
			throw new InvalidOperationException(noNone);
		}

		CheckAction(document, action);
		return document.Change(() => document.SetField(field, guid, action));
	}

	internal static void CheckAction(MissionDocument document, short action) {
		if (action != -1 && document.Layout.Entry(ActionRow, action) == null) {
			throw new InvalidOperationException("That trigger is not in the mission.");
		}
	}
}
