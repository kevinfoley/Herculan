using HercWorks.Core.Data.File.Dyn;
using Herculan.Es1.Panels;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell.Hangar;

/// <summary>
/// The "Correct HERC Bay aspect ratio" tweak (<see cref="Settings.Es1TweakSettingDefinitions.SquashBayHercs"/>),
/// <b>this engine's own</b>. The HERCs' diagram art (docs/es1/formats/herc-diagrams.md) is drawn for pixels shown square
/// and the bay's other art for a 4:3 screen, so a HERC stands a fifth too tall. With the tweak on, every picture of the
/// diagram is drawn at 5/6 of its height about the chassis' foot line (<see cref="Es1HercDiagrams.FootLine"/>) and
/// <see cref="ShiftX"/> columns to the right, and a press is tested at the point it shows. All sample the same screen rows
/// (<see cref="SourceRow"/>), so they stay aligned. The bay's scripts are left as they are.
/// </summary>
public static class Es1HercSquash {
	/// <summary>Whether the tweak is on.</summary>
	public static bool On =>
		Engine.Settings.TweakSettings.Current.GetSettingValue(Settings.Es1TweakSettingDefinitions.SquashBayHercs);

	/// <summary>The columns of the 320-wide screen every squashed picture is moved to the right by.</summary>
	public const int ShiftX = 3;

	/// <summary>
	/// The row the unsquashed diagram puts at screen row <paramref name="y"/>'s centre: <i>foot</i> − (<i>foot</i> −
	/// <i>y</i> − ½) × 6/5, rounded down. Six rows above the foot line show in five.
	/// </summary>
	/// <param name="y">The screen row.</param>
	/// <param name="foot">The foot line, the row below the feet.</param>
	public static int SourceRow(int y, int foot) {
		// foot − ⌈(6d − 3) / 5⌉ for d = foot − y, the division rounded up for either sign.
		int numerator = 6 * (foot - y) - 3;
		int up = numerator >= 0 ? (numerator + 4) / 5 : -(-numerator / 5);
		return foot - up;
	}

	/// <summary>The screen rows, top included and bottom not, that show the unsquashed rows <paramref name="top"/> to <paramref name="bottom"/> (not included).</summary>
	/// <param name="top">The first unsquashed row.</param>
	/// <param name="bottom">The row after the last.</param>
	/// <param name="foot">The foot line.</param>
	public static (int Top, int Bottom) Rows(int top, int bottom, int foot) {
		int first = foot - (foot - top) * 5 / 6 - 2;
		while (SourceRow(first, foot) < top) {
			first++;
		}

		int last = foot - (foot - bottom) * 5 / 6 + 2;
		while (last > first && SourceRow(last - 1, foot) >= bottom) {
			last--;
		}

		return (first, last);
	}

	/// <summary>
	/// <paramref name="rect"/> squashed: top and bottom moved to the rows <see cref="Rows"/> gives, so a sprite's rect keeps
	/// its form, and the sides moved <see cref="ShiftX"/> to the right.
	/// </summary>
	/// <param name="rect">The unsquashed rect.</param>
	/// <param name="foot">The foot line.</param>
	public static Es1Rect Rect(Es1Rect rect, int foot) {
		var (top, bottom) = Rows(rect.Y0, rect.Y1, foot);
		return new Es1Rect(rect.X0 + ShiftX, top, rect.X1 + ShiftX, bottom);
	}

	/// <summary>
	/// <paramref name="bitmap"/> with its top-left at (<paramref name="x"/>, <paramref name="y"/>) blitted squashed:
	/// each screen row of <see cref="Rows"/> takes the bitmap's row that <see cref="SourceRow"/> gives, as
	/// <see cref="Es1PanelCanvas.BlitRow"/> draws it, <see cref="ShiftX"/> to the right of <paramref name="x"/>.
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="bitmap">The picture, or null.</param>
	/// <param name="x">The x of the top-left.</param>
	/// <param name="y">The y of the top-left.</param>
	/// <param name="foot">The foot line.</param>
	public static void Blit(Es1PanelCanvas canvas, DynamixBitmap? bitmap, int x, int y, int foot) {
		if (bitmap == null) {
			return;
		}

		var (top, bottom) = Rows(y, y + bitmap.Rows, foot);
		for (int row = top; row < bottom; row++) {
			canvas.BlitRow(bitmap, SourceRow(row, foot) - y, x + ShiftX, row);
		}
	}
}
