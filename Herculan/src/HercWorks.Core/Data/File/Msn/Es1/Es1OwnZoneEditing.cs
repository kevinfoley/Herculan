using HercWorks.Core.Data.File.Dat.Sim;

namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// Changes to a mission's own zone (<see cref="Es1OwnZone"/>). Each puts another zone in place of the one the document holds, which is
/// never written into. A mission without one is given one first (<see cref="Give"/>).
/// </summary>
public static class Es1OwnZoneEditing {
	/// <summary>A 32nd of a turn, which every retail shape's heading is a multiple of (docs/es1/formats/zone-terrain.md#the-retail-files).</summary>
	public const int HeadingStep = 0x800;

	/// <summary>Gives a mission its own zone, a copy of another, under a number.</summary>
	/// <param name="document">The mission.</param>
	/// <param name="number">The number, which no zone of the install has.</param>
	/// <param name="from">The zone to copy.</param>
	/// <exception cref="InvalidOperationException">The zone cannot be a mission's own; the message says why.</exception>
	public static MsnEdit Give(Es1MissionDocument document, short number, Es1ZoneDat from) {
		var copy = Es1OwnZone.Read(Es1OwnZone.Write(from), out string? failure) ?? throw new InvalidOperationException(failure);
		return document.Change(() => {
			document.SetHeaderWord(Es1HeaderWords.Zone, number);
			document.SetOwnZone(copy);
		});
	}

	/// <summary>Why no shape can be added, or null when one can.</summary>
	/// <param name="document">The mission.</param>
	public static string? WhyNoAdd(Es1MissionDocument document) =>
		document.OwnZone == null ? "The mission has no zone of its own."
		: document.OwnZone.Shapes.Length >= Es1OwnZone.MaxShapes ? $"A mission's own zone holds at most {Es1OwnZone.MaxShapes} shapes."
		: null;

	/// <summary>Adds a shape after the others, on the ground and with heading 0.</summary>
	/// <param name="document">The mission.</param>
	/// <param name="kind">Its index in the theater's library.</param>
	/// <param name="x">Its X.</param>
	/// <param name="y">Its Y.</param>
	/// <exception cref="InvalidOperationException"><see cref="WhyNoAdd"/> says why.</exception>
	public static MsnEdit Add(Es1MissionDocument document, short kind, int x, int y) =>
		WhyNoAdd(document) is { } why
			? throw new InvalidOperationException(why)
			: Replace(document, [.. Shapes(document), new Es1ZoneShape { ShapeIndex = kind, X = x, Y = y }]);

	/// <summary>Changes one shape.</summary>
	/// <param name="document">The mission.</param>
	/// <param name="index">Its place in the zone.</param>
	/// <param name="write">Writes the change into a copy of its record.</param>
	/// <exception cref="InvalidOperationException">The mission has no zone of its own.</exception>
	public static MsnEdit Change(Es1MissionDocument document, int index, Action<Es1ZoneShape> write) =>
		Replace(document, With(Shapes(document), index, write));

	/// <summary>Deletes one shape, which moves those after it down one place.</summary>
	/// <param name="document">The mission.</param>
	/// <param name="index">Its place in the zone.</param>
	/// <exception cref="InvalidOperationException">The mission has no zone of its own.</exception>
	public static MsnEdit Delete(Es1MissionDocument document, int index) =>
		Replace(document, Shapes(document).Where((_, at) => at != index).ToArray());

	/// <summary>The shapes with one of them changed, those given left as they are.</summary>
	/// <param name="shapes">The shapes.</param>
	/// <param name="index">The place of the one changed.</param>
	/// <param name="write">Writes the change into a copy of its record.</param>
	public static Es1ZoneShape[] With(IReadOnlyList<Es1ZoneShape> shapes, int index, Action<Es1ZoneShape> write) {
		var changed = shapes.ToArray();
		var from = changed[index];
		var copy = new Es1ZoneShape { ShapeIndex = from.ShapeIndex, X = from.X, Y = from.Y, Z = from.Z, Angles = [.. from.Angles] };
		write(copy);
		changed[index] = copy;
		return changed;
	}

	private static Es1ZoneShape[] Shapes(Es1MissionDocument document) =>
		document.OwnZone?.Shapes ?? throw new InvalidOperationException(WhyNoAdd(document));

	private static MsnEdit Replace(Es1MissionDocument document, Es1ZoneShape[] shapes) =>
		document.SetOwnZone(new Es1ZoneDat { Word00 = document.OwnZone!.Word00, Shapes = shapes });
}
