namespace Herculan.Engine.Editor;

/// <summary>The sizes the editor's panels share.</summary>
public static class EditorPanels {
	/// <summary>
	/// The "Properties" panel's width, which the windows and menus that hold the same views take too, in pixels on a 100%
	/// display (<see cref="Platform.ScaledImGui.Scaled(float)"/>).
	/// </summary>
	public const float Width = 408f;

	/// <summary>The width of the outliner down the view's left side, in pixels on a 100% display.</summary>
	public const float OutlinerWidth = 360f;
}
