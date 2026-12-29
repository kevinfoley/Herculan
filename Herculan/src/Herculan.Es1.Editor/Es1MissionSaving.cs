namespace Herculan.Es1.Editor;

/// <summary>ES1's saves, of which there are none yet: every way to save says so, and unsaved changes can only be discarded.</summary>
internal sealed class Es1MissionSaving : MissionSaving {
	private const string NotYet = "The editor cannot save Earthsiege missions yet.";

	/// <inheritdoc/>
	public override string? WhyNoSave => base.WhyNoSave ?? NotYet;

	/// <inheritdoc/>
	protected override string NameRules => NotYet;

	/// <inheritdoc/>
	protected override string? WhyNotName(string name) => NotYet;

	/// <inheritdoc/>
	protected override bool InArchive(string name) => false;

	/// <inheritdoc/>
	protected override bool Included(string name) => false;

	/// <inheritdoc/>
	public override bool HasSaved(string name) => false;

	/// <inheritdoc/>
	protected override IReadOnlyList<string> FilesOf(string name) => [];

	/// <inheritdoc/>
	protected override string BackupOf(string name) => name;

	/// <inheritdoc/>
	protected override IReadOnlyList<string> Check() => [];

	/// <summary>Refuses, which the prompt for unsaved changes reports when its Save is chosen.</summary>
	/// <param name="name"><inheritdoc cref="MissionSaving.Write(string)" path="/param[@name='name']/node()"/></param>
	protected override IReadOnlyList<string> Write(string name) => throw new InvalidOperationException(NotYet);
}
