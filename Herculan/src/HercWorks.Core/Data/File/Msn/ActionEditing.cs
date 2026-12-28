namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// Creates and deletes a <see cref="MissionDocument"/>'s mission actions, row 10, and sets the trigger areas one tests and how the
/// groups waiting on it arrive, as record edits, by what both games' records have in common (<see cref="MissionSchema"/>). What only ES2's hold is
/// <see cref="Es2ActionEditing"/>'s.
///
/// <list type="bullet">
/// <item>A field is written through the record that supplies it (<see cref="MissionDocument.SetField"/>), and an unset value into
/// every record of the GUID. The areas an edit starts from are the base's (<see cref="MissionDocument.Layout"/>), whose records
/// it writes.</item>
/// <item>The area slots are kept filled from slot 0: ES2's load counts an action's areas up to the first <c>-1</c>, so an area
/// after a gap is never tested (docs/retail/formats/script-dat.md#block-5-in-memory--58-bytes-0x3a). A remove moves every later
/// area up a slot.</item>
/// <item>An action is deleted only while nothing references it: a ref to a GUID with no record resolves to <c>-1</c>, so what
/// waits on it or fires it would lose it.</item>
/// </list>
/// </summary>
public static class ActionEditing {
	/// <summary>
	/// The last of an action's verbs, which run from 0: every row of <c>Group_DeploymentCheck</c>'s arrival table, which the
	/// Expansion Pack's simulator shares with ES2's (docs/retail/simulation/mission-deployment.md#arrival--group_deploymentcheck-004236c4,
	/// docs/es1/simulation/mission-groups.md#the-expansions-arrivals).
	/// </summary>
	public const short LastVerb = 5;

	private const int AreaRow = MissionSchema.AreaRow;

	private const string NoAction = "That trigger is not in the mission.";
	private const string NoArea = "That trigger area is not in the mission.";

	/// <summary>
	/// Appends a new action (<see cref="MissionSchema.NewAction"/>), testing a row-9 area in slot 0, or none for <c>-1</c>.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="area">The row-9 area tested in slot 0, or <c>-1</c> for none.</param>
	/// <param name="guid">Receives the new action's GUID.</param>
	public static MsnEdit Create(MissionDocument document, short area, out short guid) {
		if (area != -1 && document.Layout.Entry(AreaRow, area) == null) {
			throw new InvalidOperationException(NoArea);
		}

		short created = -1;
		var change = document.Change(() => document.Append(MissionSchema.ActionRow, document.Schema.NewAction(area), out created));
		guid = created;
		return change;
	}

	/// <summary>
	/// The row-9 GUIDs in the area slots offered of an action (<see cref="MissionSchema.AreasOffered"/>) as its base names them,
	/// <c>-1</c> for an empty one or one naming no area.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	public static short[] Areas(MissionDocument document, short action) {
		var fields = document.Layout.Entry(MissionSchema.ActionRow, action)?.Fields ?? throw new InvalidOperationException(NoAction);
		var areas = new short[document.Schema.AreasOffered];
		Array.Fill(areas, (short)-1);
		foreach (var named in document.Schema.References(fields)) {
			if (named.Row == AreaRow && named.Slot < areas.Length && document.Layout.Entry(AreaRow, named.Guid) != null) {
				areas[named.Slot] = named.Guid;
			}
		}

		return areas;
	}

	/// <summary>How many area slots are filled before the first empty one, the areas the simulator tests.</summary>
	/// <param name="areas">The action's area slots.</param>
	public static int FilledAreas(short[] areas) => Array.IndexOf(areas, (short)-1) is >= 0 and var gap ? gap : areas.Length;

	/// <summary>Why a row-9 area cannot be added to an action, or null when it can.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	/// <param name="area">The row-9 area.</param>
	public static string? WhyNoAddArea(MissionDocument document, short action, short area) {
		var areas = Areas(document, action);
		return FilledAreas(areas) >= areas.Length ? $"It already tests {areas.Length} areas, the most it can hold."
			: area != -1 && areas.Contains(area) ? "It tests that area already."
			: area != -1 && document.Layout.Entry(AreaRow, area) == null ? NoArea
			: null;
	}

	/// <summary>Adds a row-9 area to an action in the slot after its last filled one.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	/// <param name="area">The row-9 area.</param>
	public static MsnEdit AddArea(MissionDocument document, short action, short area) {
		if ((area == -1 ? "No area was given." : WhyNoAddArea(document, action, area)) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		int slot = FilledAreas(Areas(document, action));
		return document.Change(() => document.SetField(document.Schema.ActionArea(slot), action, area));
	}

	/// <summary>Puts a row-9 area in an action's filled slot.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="area">The row-9 area.</param>
	public static MsnEdit SetArea(MissionDocument document, short action, int slot, short area) {
		var areas = Areas(document, action);
		if (slot < 0 || slot >= FilledAreas(areas)) {
			throw new InvalidOperationException($"There is no area in place {slot + 1}.");
		}

		if (document.Layout.Entry(AreaRow, area) == null) {
			throw new InvalidOperationException(NoArea);
		}

		if (areas.Where((_, at) => at != slot).Contains(area)) {
			throw new InvalidOperationException("It tests that area already.");
		}

		return document.Change(() => document.SetField(document.Schema.ActionArea(slot), action, area));
	}

	/// <summary>Removes the area in an action's slot, moving every later area up a slot.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	/// <param name="slot">The slot.</param>
	public static MsnEdit RemoveArea(MissionDocument document, short action, int slot) {
		var areas = Areas(document, action);
		int last = FilledAreas(areas) - 1;
		if (slot < 0 || slot > last) {
			throw new InvalidOperationException($"There is no area in place {slot + 1}.");
		}

		return document.Change(() => {
			for (int at = slot; at < last; at++) {
				document.SetField(document.Schema.ActionArea(at), action, areas[at + 1]);
			}

			document.SetField(document.Schema.ActionArea(last), action, -1);
		});
	}

	/// <summary>Sets an action's verb, how the groups waiting on it arrive.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	/// <param name="verb">The verb, 0 to <see cref="LastVerb"/>.</param>
	public static MsnEdit SetVerb(MissionDocument document, short action, short verb) {
		if (verb is < 0 or > LastVerb) {
			throw new ArgumentOutOfRangeException(nameof(verb), verb, $"An arrival is 0 to {LastVerb}.");
		}

		if (document.Layout.Entry(MissionSchema.ActionRow, action) == null) {
			throw new InvalidOperationException(NoAction);
		}

		return document.Change(() => document.SetField(document.Schema.ActionVerb, action, verb));
	}

	/// <summary>
	/// Deletes every record of a row-10 GUID, whatever its condition. Throws <see cref="InvalidOperationException"/> while
	/// anything references it (<see cref="MissionDocument.Namers"/>).
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	public static MsnEdit Delete(MissionDocument document, short action) {
		if (document.Namers(MissionSchema.ActionRow, action).Count > 0) {
			throw new InvalidOperationException("Something still references that trigger.");
		}

		return document.Change(() => document.Remove(MissionSchema.ActionRow, action));
	}
}
