namespace Herculan.Es1.Editor;

/// <summary>The ES1 editor's preferences, in a file of their own.</summary>
public sealed class Es1EditorSettings : EditorSettings {
	/// <summary>
	/// Whether the editor leaves out what only the Expansion Pack has, on an install that has it, and checks missions against the
	/// base game. Off by default. It changes no mission: what one already has of the Expansion Pack's is found as a problem.
	/// </summary>
	public bool BaseGameOnly { get; set; }

	/// <inheritdoc/>
	protected override string FileName => "es1-editor-settings.json";

	/// <inheritdoc cref="EditorSettings.Load{T}"/>
	public static Es1EditorSettings Load() => Load<Es1EditorSettings>();

	private sealed record OwnValues(CybridLoadouts CybridLoadouts, bool BaseGameOnly) : PanelValues(CybridLoadouts);

	/// <inheritdoc/>
	public override PanelValues EditedValues() => new OwnValues(CybridLoadouts, BaseGameOnly);

	/// <inheritdoc/>
	public override void Restore(PanelValues values) {
		base.Restore(values);
		BaseGameOnly = ((OwnValues)values).BaseGameOnly;
	}
}
