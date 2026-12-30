using System.Globalization;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Engine.Editor;

/// <summary>Distances, headings, durations and places in a list, as the editor writes them.</summary>
public static class MeasureText {
	/// <summary>A distance in world units, in whole metres alone: "300 m".</summary>
	public static string Metres(int worldUnits) => $"{worldUnits / WorldScale.WorldUnitsPerMeter:F0} m";

	/// <summary>A distance in world units, in meters written in a number format, the same in every culture: "1,536 m".</summary>
	/// <param name="worldUnits">The distance in world units.</param>
	/// <param name="format">The number format.</param>
	public static string Metres(int worldUnits, string format) =>
		(worldUnits / WorldScale.WorldUnitsPerMeter).ToString(format, CultureInfo.InvariantCulture) + " m";

	/// <summary>A distance in world units, in kilometers to one decimal place, without the unit: "12.6".</summary>
	/// <param name="worldUnits">The distance in world units.</param>
	public static string Kilometres(int worldUnits) =>
		(worldUnits / WorldScale.WorldUnitsPerMeter / 1000f).ToString("0.0", CultureInfo.InvariantCulture);

	/// <summary>
	/// How far a waypoint of a route lies from the one before it, along the ground:
	/// "420 m from waypoint 2"; null for the start, which has none before it.
	/// </summary>
	/// <param name="points">The route's points.</param>
	/// <param name="index">The waypoint's index.</param>
	public static string? LegFromPrevious(IReadOnlyList<Vec3i> points, int index) {
		if (index <= 0 || index >= points.Count) {
			return null;
		}

		var (from, to) = (points[index - 1], points[index]);
		double dx = to.X - from.X, dy = to.Y - from.Y;
		return $"{Metres((int)Math.Round(Math.Sqrt(dx * dx + dy * dy)))} from {FeatureMoves.WaypointInSentence(index - 1)}";
	}

	/// <summary>A list position from 1 as an ordinal: "1st", "2nd", "3rd", "4th", "11th".</summary>
	public static string Ordinal(int position) => (position % 100, position % 10) switch {
		(11 or 12 or 13, _) => $"{position}th",
		(_, 1) => $"{position}st",
		(_, 2) => $"{position}nd",
		(_, 3) => $"{position}rd",
		_ => $"{position}th",
	};

	/// <summary>A binary angle as compass degrees.</summary>
	public static string Heading(int binaryAngle) =>
		string.Create(CultureInfo.InvariantCulture, $"{BinaryAngle.ToRadians(binaryAngle) * (180f / MathF.PI):F1} deg");

	/// <summary>A duration in hours, minutes and seconds, leaving out the parts that are 0.</summary>
	/// <param name="seconds">The duration in seconds.</param>
	public static string Duration(int seconds) {
		if (seconds < 60) {
			return $"{seconds} s";
		}

		var parts = new List<string>();
		if (seconds >= 3600) {
			parts.Add($"{seconds / 3600} h");
		}

		if (seconds / 60 % 60 != 0) {
			parts.Add($"{seconds / 60 % 60} min");
		}

		if (seconds % 60 != 0) {
			parts.Add($"{seconds % 60} s");
		}

		return string.Join(" ", parts);
	}

	/// <summary>A distance in world units, with metres beside it.</summary>
	public static string Distance(int worldUnits) =>
		$"{worldUnits} ({worldUnits / WorldScale.WorldUnitsPerMeter:F0} m)";
}
