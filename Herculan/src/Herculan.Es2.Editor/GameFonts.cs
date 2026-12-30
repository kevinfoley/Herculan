namespace Herculan.Es2.Editor;

/// <summary>
/// The characters ES2's fonts draw: every retail <c>.DFN</c> and <c>.HFN</c> starts at code 32, and the smallest holds 217
/// glyphs, so codes 32 to 248 draw in all of them (docs/retail/formats/dfn-hfn-dci.md#layout). Version 1.0's mission screen
/// shows a letter past 127 as a space (docs/retail/shell/mission-screen.md#the-summary-text-box).
/// </summary>
internal static class GameFonts {
	private const char FirstDrawn = (char)32;
	private const char LastDrawn = (char)248;

	/// <summary>A field for the mission's text that keeps only the characters these fonts draw.</summary>
	public static LineField NewLineField() => new(character => character is >= FirstDrawn and <= LastDrawn);
}
