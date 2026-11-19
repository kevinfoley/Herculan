namespace HercWorks.Core.Data.File.Dat.Sim;

/// <summary>
/// FILE - ES1's dat\BASES.DAT: an <c>int16</c> count, then that many fixed <see cref="Es1BaseTypeRecord"/>s, 54 bytes in
/// SIMVOL0.VOL's and 70 in the expansion's SIMPATCH.VOL's. ES2's (<see cref="BasesDat"/>) are variable-length, with their
/// components inline. Layout: docs/es1/formats/bases-dat.md. Read by <see cref="Io.Transform.Dbsim.Es1BasesDatTransformer"/>.
/// </summary>
public class Es1BasesDat {
	public Es1BaseTypeRecord[] Types { get; set; } = [];
}

/// <summary>
/// One structure type, at the runtime record's offsets: 54 bytes (docs/es1/formats/bases-dat.md#the-type-record), or 70 in
/// the expansion's layout (docs/es1/formats/bases-dat.md#the-expansions-copy), which inserts
/// <see cref="ExtraComponentMaxima"/> after <c>+0x08</c> and appends <see cref="ExpansionCollisionModel"/>. Every other
/// field is named by its offset in the 54-byte layout.
/// </summary>
public class Es1BaseTypeRecord {
	/// <summary>The record's length in the file.</summary>
	public const int Length = 0x36;

	/// <summary>The expansion's record length in the file.</summary>
	public const int ExpansionLength = 0x46;

	/// <summary>The expansion's <c>+0x0a</c>-<c>+0x16</c> word count: components 1 to 7.</summary>
	public const int ExtraComponents = 7;

	/// <summary><c>+0x00</c> — the record's own index in every retail record.</summary>
	public short TypeIndex { get; set; }

	/// <summary><c>+0x02</c> — the shape's index in the shape set <see cref="ShapeSet"/> picks.</summary>
	public short ShapeIndex { get; set; }

	/// <summary><c>+0x04</c> — the wreck type in <c>dgs\BHULKS</c>.</summary>
	public short HulkTypeIndex { get; set; }

	/// <summary>
	/// <c>+0x06</c> — zero puts the type in the first shape set; non-zero puts it in the second and gives it its
	/// <c>BASECOL.DAT</c> model. 1 or 2 on types 5, 6 and 8, where ES2's field at this offset is the animation thread count.
	/// </summary>
	public short ShapeSet { get; set; }

	/// <summary>
	/// <c>+0x08</c>-<c>+0x35</c>, 23 <c>int16</c> the loader does not read (docs/es1/formats/bases-dat.md#open). In the
	/// expansion's layout word 0 stays at <c>+0x08</c> and words 1 to 22 follow <see cref="ExtraComponentMaxima"/> at
	/// <c>+0x18</c>.
	/// </summary>
	public short[] Fields08 { get; set; } = new short[23];

	/// <summary>
	/// The expansion's <c>+0x0a</c>-<c>+0x16</c>: components 1 to 7's maxima, after component 0's at <c>+0x08</c>
	/// (<see cref="Fields08"/> word 0). Null in the 54-byte layout.
	/// </summary>
	public short[]? ExtraComponentMaxima { get; set; }

	/// <summary>The expansion's <c>+0x44</c>: non-zero gives the type its <c>BASECOL.DAT</c> model. 0 in the 54-byte layout.</summary>
	public short ExpansionCollisionModel { get; set; }
}
