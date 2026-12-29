namespace Herculan.Es1.Editor;

/// <summary>File &gt; New mission's dialog for ES1, which makes no missions yet and says so.</summary>
/// <param name="saving"><inheritdoc cref="NewMissionDialog(MissionSaving)" path="/param[@name='saving']/node()"/></param>
internal sealed class Es1NewMissionDialog(MissionSaving saving) : NewMissionDialog(saving) {
	/// <summary>Why no mission is made.</summary>
	public const string NotYet = "The editor cannot create Earthsiege missions yet.";

	/// <inheritdoc/>
	protected override string NameRules => NotYet;

	/// <inheritdoc/>
	protected override bool CanCreate => false;

	/// <inheritdoc/>
	protected override void LoadChoices() {
	}

	/// <inheritdoc/>
	protected override void DrawChoices(nint owner) {
	}

	/// <inheritdoc/>
	protected override void DrawPicture() {
	}

	/// <inheritdoc/>
	protected override bool ChoicesMade() => false;

	/// <inheritdoc/>
	protected override NewMissionRequest Request(string name) => throw new InvalidOperationException(NotYet);
}
