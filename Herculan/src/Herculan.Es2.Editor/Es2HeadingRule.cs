using Herculan.Engine.Editor;

namespace Herculan.Es2.Editor;

/// <summary>ES2's headings: whole degrees, 0 to 359 (docs/retail/formats/script-dat.md#the-13-block-structure).</summary>
public sealed class Es2HeadingRule : HeadingRule {
	/// <inheritdoc/>
	public override short ValueFor(int binaryAngle) => (short)((int)Math.Round((binaryAngle & 0xFFFF) * 360.0 / 65536.0) % 360);

	/// <inheritdoc/>
	public override short DegreesOf(short value) => value;
}
