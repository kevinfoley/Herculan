namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// The row-6 points of a mission that nothing uses, and their removal: points no field names
/// (<see cref="MissionDocument.CountPointRefs"/>, every record whatever its condition), which an edit that removed whatever
/// stood on one can leave behind. In ES2, removing them brings the count DBSIM's spawn pass is limited to down
/// (<see cref="SkipArrayLimits"/>). Four kinds of unnamed point stay, since removing them would change the mission, the first
/// three whatever removes a point (<see cref="Removable"/>):
/// <list type="bullet">
/// <item>one a record of its GUID picks from a random table for, since removing it would move every later draw
/// (docs/herculan/editor-design.md#what-moves-the-random-draws);</item>
/// <item>one that is itself an option of a random table, which the points that pick from the table take their place from. ES1's
/// <c>B1_C2_4A</c> has such options;</item>
/// <item>one a sum-flag point names by the low words of its X and Y, unused in retail (<see cref="MapPoint22.SumFlag"/>);</item>
/// <item>one on the play area's edge, the box of block 1's points as the layout has them, with the map's origin where the game's
/// box holds it (<see cref="MissionSchema.MissionBoxHoldsOrigin"/>), since the box frames the
/// heads-down map and sets the mission's boundary (docs/retail/simulation/mission-objectives.md#the-status--mission_status-004135e8),
/// unless the caller asks for those too, which shrinks the box to the points that stay.</item>
/// </list>
/// </summary>
public static class UnusedPoints {
	private const int PointRow = MissionSchema.PointRow;

	/// <summary>
	/// Whether a row-6 GUID has a record and nothing uses it: no field names it, none of its records picks from a random table
	/// or is an option of one, and no sum-flag point names it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="point">The row-6 GUID.</param>
	public static bool Removable(MissionDocument document, short point) {
		if (point == -1 || document.CountPointRefs(point) > 0) {
			return false;
		}

		var records = document.Mission.Points;
		var own = records.Where(record => record.GUID == point).ToList();
		return own.Count > 0
			&& own.All(record => record.RandomTableKey == -1 && RandomTableEditing.TableOfRange(document, record.ConditionRef) == null)
			&& !records.Any(record => record.SumFlag != 0 && ((short)record.X == point || (short)record.Y == point));
	}

	/// <summary>
	/// The GUIDs of a document's row-6 points nothing uses, in layout order; the
	/// ones on the play area's edge too when asked.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="edges">Whether to include the points on the play area's edge.</param>
	public static IReadOnlyList<short> Find(MissionDocument document, bool edges = false) {
		var entries = document.Layout.Entries<MapPoint22>();
		if (entries.Count == 0) {
			return [];
		}

		int minX = entries.Min(entry => entry.Fields.X);
		int maxX = entries.Max(entry => entry.Fields.X);
		int minY = entries.Min(entry => entry.Fields.Y);
		int maxY = entries.Max(entry => entry.Fields.Y);
		if (document.Schema.MissionBoxHoldsOrigin) {
			(minX, maxX, minY, maxY) = (Math.Min(minX, 0), Math.Max(maxX, 0), Math.Min(minY, 0), Math.Max(maxY, 0));
		}

		return entries
			.Where(entry => edges
				|| (entry.Fields.X != minX && entry.Fields.X != maxX && entry.Fields.Y != minY && entry.Fields.Y != maxY))
			.Select(entry => entry.Guid)
			.Where(point => Removable(document, point))
			.ToList();
	}

	/// <summary>
	/// Removes every record of each point <see cref="Find"/> answers, as one
	/// <see cref="MissionDocument.Change"/>. Throws <see cref="InvalidOperationException"/> when it answers none.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="edges">Passed to <see cref="Find"/>.</param>
	public static MsnEdit Remove(MissionDocument document, bool edges = false) {
		var unused = Find(document, edges);
		if (unused.Count == 0) {
			throw new InvalidOperationException("No position is unused.");
		}

		return document.Change(() => {
			foreach (short point in unused) {
				document.Remove(PointRow, point);
			}
		});
	}
}
