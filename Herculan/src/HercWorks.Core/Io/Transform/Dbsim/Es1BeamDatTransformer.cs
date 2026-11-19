using HercWorks.Core.Data.File.Dat.Sim;

namespace HercWorks.Core.Io.Transform.Dbsim;

/// <summary>
/// Reads and writes the ES1 expansion's <c>dat\BEAM.DAT</c> (<see cref="Es1BeamDat"/>; docs/es1/formats/beam-dat.md).
/// Writing a parsed file gives back its bytes.
/// </summary>
public class Es1BeamDatTransformer : Es1CountedTableTransformer<Es1BeamDat, Es1BeamRecord> {
	protected override int RecordLength => Es1BeamRecord.Length;

	protected override Es1BeamRecord ReadRecord() => new() { HalfWidth = IndexShortLE(), ColorIndex = IndexShortLE() };

	protected override void WriteRecord(BinaryWriter w, Es1BeamRecord record) {
		w.Write(record.HalfWidth);
		w.Write(record.ColorIndex);
	}

	protected override Es1BeamDat Create(Es1BeamRecord[] records) => new() { Records = records };

	protected override IReadOnlyList<Es1BeamRecord> RecordsOf(Es1BeamDat file) => file.Records;
}
