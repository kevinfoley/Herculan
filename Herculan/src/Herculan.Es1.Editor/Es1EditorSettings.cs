namespace Herculan.Es1.Editor;

/// <summary>The ES1 editor's preferences, in a file of their own.</summary>
public sealed class Es1EditorSettings : EditorSettings {
	/// <inheritdoc/>
	protected override string FileName => "es1-editor-settings.json";

	/// <inheritdoc cref="EditorSettings.Load{T}"/>
	public static Es1EditorSettings Load() => Load<Es1EditorSettings>();
}
