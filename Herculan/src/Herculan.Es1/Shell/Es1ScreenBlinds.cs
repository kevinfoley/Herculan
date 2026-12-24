using Herculan.Es1.Panels;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell;

/// <summary>
/// The shell's wipes, <c>Screen_BlindsCopy</c> and <c>Screen_BlindsClear</c>
/// (docs/es1/shell/repair-and-build.md#the-hangars-selection, "The wipes").
/// </summary>
public sealed class Es1ScreenBlinds {
	/// <summary>The rows below which a pass starts a copy.</summary>
	private const int RowCount = Es1VideoMemory.PageHeight - 1;

	private readonly Es1ShellDevices _devices;
	private readonly Func<Es1PanelCanvas> _fullScreenContext;

	/// <param name="devices">The shell's devices.</param>
	/// <param name="fullScreenContext">The render context <c>0007fcd8</c> as it stands (<see cref="Es1ShellScreens.FullScreenContext"/>).</param>
	public Es1ScreenBlinds(Es1ShellDevices devices, Func<Es1PanelCanvas> fullScreenContext) {
		_devices = devices;
		_fullScreenContext = fullScreenContext;
	}

	/// <summary>
	/// <c>Screen_BlindsCopy</c> (<c>0004bc0d</c>): in each pass, two-row bands every <paramref name="passes"/> rows, then a
	/// tick waited. Under the render context as it stands, so an open menu's window keeps what the page had.
	/// </summary>
	/// <param name="passes">The number of passes the rows are interleaved over.</param>
	/// <param name="to">The page copied to.</param>
	/// <param name="from">The page copied from.</param>
	public IEnumerable<Es1ShellWait> Copy(short passes, int to, int from) {
		var display = _devices.Display;
		int keptSource = display.SourcePage, keptDraw = display.DrawPage;
		display.SourcePage = from;
		display.DrawPage = to;
		var canvas = _fullScreenContext();
		for (int pass = 0; pass < passes; pass++) {
			for (int row = pass; row < RowCount; row += passes) {
				canvas.CopyRegion(new Es1Rect(0, row, Es1ShellScreens.FullScreen.X1, row + 1), 0, 0);
			}

			foreach (var wait in _devices.WaitTicks(1)) {
				yield return wait;
			}
		}

		display.SourcePage = keptSource;
		display.DrawPage = keptDraw;
	}

	/// <summary>
	/// <c>Screen_BlindsClear</c> (<c>0004c053</c>): the draw page cleared to the color and blinded over the visible page,
	/// then the background copied back onto the draw page.
	/// </summary>
	/// <param name="passes">The number of passes the rows are interleaved over.</param>
	/// <param name="color">The color the draw page is cleared to.</param>
	public IEnumerable<Es1ShellWait> Clear(short passes, byte color) {
		var display = _devices.Display;
		display.ClearPage(display.DrawPage, color);
		foreach (var wait in Copy(passes, display.VisiblePage, display.DrawPage)) {
			yield return wait;
		}

		int keptSource = display.SourcePage;
		display.SourcePage = Es1ShellBackdrop.BackgroundPage;
		new Es1PanelCanvas(display, Es1ShellScreens.FullScreen).CopyRegion(Es1ShellScreens.FullScreen, 0, 0);
		display.SourcePage = keptSource;
	}
}
