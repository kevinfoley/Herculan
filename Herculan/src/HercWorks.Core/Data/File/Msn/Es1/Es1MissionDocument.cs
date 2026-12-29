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

	/// <summary>The <c>.ENG</c>, or null when the mission has none; the first text edit of such a mission gives it one.</summary>
	public Es1MissionText? Text { get; private set; }

	/// <inheritdoc/>
	private protected override MissionLayout BuildLayout() => Es1MissionLayout.Build(Mission);

	/// <inheritdoc/>
	/// <remarks>Nothing: an ES1 mission's document derives no more than its layout from the records.</remarks>
	private protected override void Rebuilt() {
	}

	/// <summary>
	/// Rewrites the <c>.ENG</c>, through a delegate, giving the mission one when it has none. Throws
	/// <see cref="InvalidOperationException"/>, with the text as it was, for a file the game would not read back
	/// (<see cref="Es1TextEditing.WhyNot"/>).
	/// </summary>
	/// <param name="write">Writes the change into the text file.</param>
	internal MsnEdit EditText(Action<Es1MissionText> write) {
		var edited = TextPart.Copy(Text) ?? new Es1MissionText();
		write(edited);
		if (Es1TextEditing.WhyNot(edited) is { } why) {
			throw new InvalidOperationException(why);
		}

		var before = Begin(new TextPart());
		Text = edited;
		return End(before);
	}

	/// <summary>The <c>.ENG</c>, null where the mission has none.</summary>
	private sealed record TextPart : DocumentPart {
		/// <inheritdoc/>
		public override bool IsText => true;

		/// <inheritdoc/>
		public override object? Copy(MissionDocument document) => Copy(((Es1MissionDocument)document).Text);

		/// <inheritdoc/>
		public override void Restore(MissionDocument document, object? state) =>
			((Es1MissionDocument)document).Text = Copy((Es1MissionText?)state);

		/// <summary>A copy of a <c>.ENG</c>, or null for none.</summary>
		/// <param name="text">The <c>.ENG</c>, or null.</param>
		public static Es1MissionText? Copy(Es1MissionText? text) => text == null ? null : new Es1MissionText {
			Version = text.Version,
			Blocks = text.Blocks.Select(block => new Es1TextBlock { Tag = block.Tag, Pieces = block.Pieces.Select(Copy).ToList() }).ToList(),
		};

		private static Es1TextPiece Copy(Es1TextPiece piece) => piece switch {
			Es1TextLiteral literal => new Es1TextLiteral { Text = literal.Text },
			Es1TextChoice choice => new Es1TextChoice {
				FlagIndex = choice.FlagIndex, UntestedLow = choice.UntestedLow, UntestedHigh = choice.UntestedHigh,
				Options = choice.Options.Select(option => new Es1TextOption { Low = option.Low, High = option.High, Text = option.Text }).ToList(),
			},
			_ => throw new InvalidOperationException($"A {piece.GetType().Name} is no piece of a text."),
		};
	}
}
