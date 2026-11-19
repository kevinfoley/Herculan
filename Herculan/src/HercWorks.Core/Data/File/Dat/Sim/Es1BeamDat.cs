namespace HercWorks.Core.Data.File.Dat.Sim;

/// <summary>
/// FILE - the ES1 expansion's dat\BEAM.DAT, in SIMPATCH.VOL: an <c>int16</c> count, then that many 4-byte
/// <see cref="Es1BeamRecord"/>s indexed by beam subtype. ES2's (<see cref="BeamData"/>) adds a <c>BEAMTEX.DBA</c> frame to
/// each. Layout: docs/es1/formats/beam-dat.md. Read by <see cref="Io.Transform.Dbsim.Es1BeamDatTransformer"/>.
/// </summary>
public class Es1BeamDat {
	public Es1BeamRecord[] Records { get; set; } = [];
}

/// <summary>One beam subtype's tracer appearance (docs/es1/formats/beam-dat.md#the-layout).</summary>
public class Es1BeamRecord {
	/// <summary>The record's length in the file.</summary>
	public const int Length = 4;

	/// <summary><c>+0</c> — the tracer's half-width, in world units.</summary>
	public short HalfWidth { get; set; }

	/// <summary><c>+2</c> — the palette index the tracer is filled with.</summary>
	public short ColorIndex { get; set; }
}
