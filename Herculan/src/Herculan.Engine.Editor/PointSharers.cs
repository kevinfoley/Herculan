using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>Something that stands on a point, as a panel lists it.</summary>
/// <param name="Name">What the line says.</param>
/// <param name="Target">What its link selects.</param>
public readonly record struct PointSharer(RecordName Name, EditorSelection Target);

/// <summary>
/// What else stands on a point a drag moves (docs/herculan/editor-design.md#positions), listed for
/// the group, route and trigger area views: "Also on this spot, moving with it:", then each sharer by its identity in the
/// layout as a link, one per line, and how to move the dragged thing alone. The fields come from <see cref="PointMover"/>'s
/// <c>SharersOf</c>, every record whatever its condition; a field of a random table's template (GUID <c>-1</c>) is counted, as
/// nothing selects it. A game's editor adds the kinds only its missions have.
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="index">The mission's index.</param>
/// <param name="links">Draws the links.</param>
/// <param name="tables">Draws which option of a random table a point shows its place from.</param>
public class PointSharers(MissionDocument source, MissionIndex index, PanelLinks links, RandomTableView tables) {
	/// <inheritdoc cref="RandomTableView.DrawPositionTable"/>
	public void DrawTable(MoveTarget target) => tables.DrawPositionTable(target);

	/// <summary>
	/// Draws some sharers under a heading, each once by its identity, then, when asked, that Alt+drag moves the
	/// dragged thing alone; nothing when there are none.
	/// </summary>
	/// <param name="sharers">The fields sharing the point.</param>
	/// <param name="heading">The heading.</param>
	/// <param name="aloneNote">Whether to say that Alt+drag moves the dragged thing alone.</param>
	public void Draw(IReadOnlyList<PointRef> sharers, string heading = "Also on this spot, moving with it:", bool aloneNote = true) {
		if (sharers.Count == 0) {
			return;
		}

		ImGui.PushID(heading);
		ImGui.TextWrapped(heading);
		var drawn = new HashSet<PointSharer>();
		int templates = 0;
		foreach (var sharer in sharers) {
			if (Named(sharer, source.RecordAt(sharer.Record)?.GUID ?? -1) is not { } named) {
				templates++;
				continue;
			}

			foreach (var line in named.Where(drawn.Add)) {
				ImGui.PushID(drawn.Count);
				if (line.Target is ObjectSelection placed) {
					links.Object(new ObjectKey(placed.Row, placed.Guid));
				} else {
					links.Link(line.Name, line.Target);
				}

				ImGui.PopID();
			}
		}

		foreach (string count in ReferrerReader.Counted(templates, "template of a random table", "templates of random tables")
				.Concat(Counts(sharers))) {
			ImGui.TextWrapped(count);
		}

		if (aloneNote) {
			EditorText.Note("Alt+drag to move it alone.");
		}

		ImGui.PopID();
	}

	/// <summary>What a field naming the point is listed as; null for a field of a random table's template.</summary>
	/// <param name="sharer">The field.</param>
	/// <param name="guid">Its record's GUID, or <c>-1</c> for a template or a record of a row without GUIDs.</param>
	protected virtual IReadOnlyList<PointSharer>? Named(PointRef sharer, short guid) => guid == -1 ? null : sharer.Record.Row switch {
		MissionSchema.RouteRow => [WaypointOf(guid, sharer.Field)],
		MissionSchema.AreaRow => [CornerOf(guid, sharer.Field)],
		MissionSchema.MechRow or MissionSchema.FlyerRow or MissionSchema.StructureRow => [
			new PointSharer(links.Names.Object(new ObjectKey(sharer.Record.Row, guid)), new ObjectSelection(sharer.Record.Row, guid)),
		],
		MissionSchema.GroupRow when index.Group(guid) != null => [new PointSharer(links.Names.GroupBrief(guid), new GroupSelection(guid))],
		_ => [],
	};

	/// <summary>The sentences that count what only the game has and no link selects.</summary>
	/// <param name="sharers">The fields sharing the point.</param>
	protected virtual IEnumerable<string> Counts(IReadOnlyList<PointRef> sharers) => [];

	// A route's waypoint, by the route's name and the waypoint as the route view lists it.
	private PointSharer WaypointOf(short route, int entry) {
		var name = links.Names.Route(route);
		int waypoint = Waypoint(route, entry);
		string part = waypoint >= 0 ? FeatureMoves.WaypointInSentence(waypoint) : "a waypoint";
		return new PointSharer(name with { Text = $"{name.Text}: {part}" }, new RouteSelection(route, waypoint));
	}

	// A trigger area's corner, or a circle's center, by the area's name and the corner as the area view labels it.
	private PointSharer CornerOf(short area, int corner) {
		var name = links.Names.Area(area);
		bool circle = index.Area(area)?.Area.Circle == true;
		string part = circle ? "center" : $"corner {corner + 1}";
		return new PointSharer(name with { Text = $"{name.Text}: {part}" }, new AreaSelection(area));
	}

	// Where entry <entry> of row-8 GUID <route>'s list stands among the waypoints the route view lists: a closed route's
	// closing entry is its first waypoint; -1 for an entry naming no point the layout has.
	private int Waypoint(short route, int entry) {
		if (index.Route(route) is not { } placed) {
			return -1;
		}

		int at = -1;
		for (int i = 0; i < placed.Entries.Count; i++) {
			if (placed.Entries[i] == entry) {
				at = i;
				break;
			}
		}

		return placed.Closed && at == placed.Points.Count - 1 ? 0 : at;
	}
}
