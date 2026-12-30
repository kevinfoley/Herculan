using System.Numerics;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// A window that floats over the view until its title-bar button or Esc closes it (<see cref="InFront"/>). The window derived
/// from it draws itself between <see cref="Begin"/> and <see cref="End"/>.
/// </summary>
public abstract class FloatingWindow {
	// The ImGui frame the window last had the focus in: the open window that had it last is drawn over the others.
	private int _focusedAt;
	private bool _closeClicked;

	/// <summary>Whether the window is up.</summary>
	public bool IsOpen { get; private set; }

	/// <summary>Whether the user can close it now.</summary>
	public virtual bool CanClose => true;

	/// <summary>Opens the window.</summary>
	public virtual void Open() => IsOpen = true;

	/// <summary>Closes the window.</summary>
	public virtual void Close() => IsOpen = false;

	/// <summary>The open window in front of the others, or null when none is open.</summary>
	/// <param name="windows">The windows.</param>
	public static FloatingWindow? InFront(IEnumerable<FloatingWindow> windows) =>
		windows.Where(window => window.IsOpen).MaxBy(window => window._focusedAt);

	/// <summary>Begins the window, in the middle of the display when it opens. <see cref="End"/> follows, whatever this answers.</summary>
	/// <param name="title">The title, and the window's ImGui id.</param>
	/// <param name="flags">Its flags.</param>
	/// <returns>Whether its contents are to be drawn.</returns>
	protected bool Begin(string title, ImGuiWindowFlags flags = ImGuiWindowFlags.NoCollapse) {
		ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
		bool stayOpen = true;
		bool shown = ImGui.Begin(title, ref stayOpen, flags);
		_closeClicked = !stayOpen;
		if (ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows)) {
			_focusedAt = ImGui.GetFrameCount();
		}

		return shown;
	}

	/// <summary>Ends the window, and closes it when its title-bar button was clicked.</summary>
	protected void End() {
		ImGui.End();
		if (_closeClicked && CanClose) {
			Close();
		}
	}
}
