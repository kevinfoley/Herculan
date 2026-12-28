namespace Herculan.Es2.Editor;

/// <summary>The ES2 editor's preferences, in a file of their own.</summary>
public sealed class Es2EditorSettings : EditorSettings {
	/// <inheritdoc/>
	protected override string FileName => "editor-settings.json";

	/// <inheritdoc cref="EditorSettings.Load{T}"/>
	public static Es2EditorSettings Load() => Load<Es2EditorSettings>();
}
