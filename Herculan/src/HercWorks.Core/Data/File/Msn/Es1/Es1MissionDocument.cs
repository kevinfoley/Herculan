using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>An ES1 mission's document: its <c>.MSN</c> with its <c>.ENG</c>.</summary>
public sealed class Es1MissionDocument : MissionDocument {
	/// <param name="mission">The <c>.MSN</c>.</param>
	/// <param name="text">The <c>.ENG</c>, or null for none.</param>
	/// <exception cref="InvalidDataException">The mission is in the layout ES1's own load misreads
	/// (docs/es1/formats/msn-mission-file.md#a-file-in-another-layout).</exception>
	public Es1MissionDocument(Es1MissionFile mission, Es1MissionText? text) : base(Es1MissionSchema.Instance, mission) {
		if (mission.HeaderWords != null) {
			throw new InvalidDataException("This mission file has a layout that Metaltech: Earthsiege cannot load, so it cannot be opened.");
		}

		Text = text;
		Rebuild();
	}

	/// <summary>A document over a <c>.MSN</c> and its <c>.ENG</c>, or none.</summary>
	/// <param name="msn">The <c>.MSN</c> file's bytes.</param>
	/// <param name="text">The <c>.ENG</c> file's bytes, or null for none.</param>
	/// <inheritdoc cref="Es1MissionDocument(Es1MissionFile, Es1MissionText)" path="/exception"/>
	public static Es1MissionDocument Read(byte[] msn, byte[]? text) =>
		new(new Es1MissionFileTransformer().Parse(msn) ?? throw new InvalidDataException("Not a mission file."),
			text == null ? null : new Es1MissionTextTransformer().Parse(text));

	/// <inheritdoc cref="MissionDocument.Mission"/>
	public new Es1MissionFile Mission => (Es1MissionFile)base.Mission;

	/// <inheritdoc cref="MissionDocument.Layout"/>
	public new Es1MissionLayout Layout => (Es1MissionLayout)base.Layout;

	/// <summary>The <c>.ENG</c>, or null when the mission has none.</summary>
	public Es1MissionText? Text { get; }

	/// <inheritdoc/>
	private protected override MissionLayout BuildLayout() => Es1MissionLayout.Build(Mission);

	/// <inheritdoc/>
	/// <remarks>Nothing: an ES1 mission's document derives no more than its layout from the records.</remarks>
	private protected override void Rebuilt() {
	}
}
