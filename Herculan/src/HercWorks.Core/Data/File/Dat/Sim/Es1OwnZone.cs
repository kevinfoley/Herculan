using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Dat.Sim;

/// <summary>
/// An ES1 mission's own zone, which only that mission is played in: a file in the layout of <see cref="Es1ZoneDat"/>, named for
/// its mission, beside its <c>.MSN</c> and in its bundle. The mission's header names it by a number, as it names an archive's
/// zone. <b>This engine's own:</b> retail reads a zone from <c>dat\</c> alone, so it cannot play a mission that has one.
///
/// <para>The extension is not ES2's for a zone (<see cref="ZoneFiles.HeaderExtension"/>), so ES2's reader takes neither game's
/// file for the other's.</para>
/// </summary>
public static class Es1OwnZone {
	/// <summary>The file's extension, after its mission's name.</summary>
	public const string Extension = ".ZON";

	/// <summary>
	/// The most shapes one may have, a limit of this engine's own: the most a retail zone has is 184, and the simulator lists at
	/// most 512 objects a frame, its zone's shapes and its units together (docs/es1/simulation/terrain.md#the-object-list).
	/// </summary>
	public const int MaxShapes = 256;

	/// <summary>How many shapes every theater's library has (docs/es1/formats/zone-terrain.md#dattheater-the-shapes-dividing-lines).</summary>
	public const int LibraryShapes = 13;

	/// <summary>The size of a file of <see cref="MaxShapes"/> shapes, in bytes.</summary>
	public static int MaxSize { get; } =
		new Es1ZoneDatTransformer().Write(new Es1ZoneDat { Shapes = Enumerable.Range(0, MaxShapes).Select(_ => new Es1ZoneShape()).ToArray() })!.Length;

	/// <summary>The zone in a file's bytes, or null with the reason it is not one. It does not throw, since a bundle comes from anyone.</summary>
	/// <param name="bytes">The file's bytes.</param>
	/// <param name="failure">Says why the bytes are not a zone; null on success.</param>
	public static Es1ZoneDat? Read(byte[] bytes, out string? failure) {
		Es1ZoneDat? zone;
		try {
			zone = new Es1ZoneDatTransformer().Parse(bytes);
		} catch (InvalidDataException ex) {
			failure = ex.Message;
			return null;
		}

		failure = zone == null ? "The zone file is empty."
			: zone.Shapes.Length > MaxShapes ? $"The zone has {zone.Shapes.Length} shapes; a mission's own zone has at most {MaxShapes}."
			: zone.Shapes.FirstOrDefault(shape => shape.ShapeIndex is < 0 or >= LibraryShapes) is { } stray
				? $"The zone places shape {stray.ShapeIndex}; a theater's shapes are 0 to {LibraryShapes - 1}."
			: null;
		return failure == null ? zone : null;
	}

	/// <summary>The file's bytes.</summary>
	/// <param name="zone">The zone.</param>
	public static byte[] Write(Es1ZoneDat zone) =>
		new Es1ZoneDatTransformer().Write(zone) ?? throw new InvalidOperationException("Couldn't write the mission's zone.");
}
