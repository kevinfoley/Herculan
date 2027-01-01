using Herculan.Engine.Editor;
using Herculan.Engine.Numerics;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>
/// ES1's headings: the simulator faces a thing by quarter turns of its value's two low bits
/// (docs/es1/formats/script-dat.md#reading), so there are four facings. The values written for them are multiples of 45, as
/// the retail missions' are.
/// </summary>
internal sealed class Es1HeadingRule : HeadingRule {
	// By quarter turns: each value's two low bits are its index.
	private static readonly short[] Values = [0, 45, 90, 135];

	/// <inheritdoc/>
	public override IReadOnlyList<short> Choices => Values;

	/// <inheritdoc/>
	public override string Limit => "The game can only make it face 0, 90, 180 or 270 degrees.";

	/// <inheritdoc/>
	public override short ValueFor(int binaryAngle) =>
		Values[((binaryAngle + BinaryAngle.QuarterTurn / 2) & (BinaryAngle.FullTurn - 1)) / BinaryAngle.QuarterTurn];

	/// <inheritdoc/>
	public override short DegreesOf(short value) =>
		(short)((Es1MissionScript.DecodeHeading(value) & (BinaryAngle.FullTurn - 1)) / BinaryAngle.QuarterTurn * 90);
}
