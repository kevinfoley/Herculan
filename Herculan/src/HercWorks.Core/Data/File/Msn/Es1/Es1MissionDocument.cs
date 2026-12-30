using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>A language ES1 has a mission's text in: <c>.ENG</c>, and in the Expansion Pack <c>.FRE</c> and <c>.GER</c> (docs/es1/formats/eng-mission-text.md#which-file).</summary>
public enum Es1TextLanguage {
	English,
	French,
	German,
}

/// <summary>
/// An ES1 mission's document: its <c>.MSN</c> with its text in each <see cref="Es1TextLanguage"/> it has, and its own zone when it
/// has one.
/// </summary>
public sealed class Es1MissionDocument : MissionDocument {
	private readonly Es1MissionText?[] _texts;

	/// <param name="mission">The <c>.MSN</c>.</param>
	/// <param name="text">The <c>.ENG</c>, or null for none.</param>
	/// <param name="french">The <c>.FRE</c>, or null for none.</param>
	/// <param name="german">The <c>.GER</c>, or null for none.</param>
	/// <exception cref="InvalidDataException">The mission is in the layout ES1's own load misreads
	/// (docs/es1/formats/msn-mission-file.md#a-file-in-another-layout).</exception>
	public Es1MissionDocument(Es1MissionFile mission, Es1MissionText? text, Es1MissionText? french = null, Es1MissionText? german = null) : base(Es1MissionSchema.Instance, mission) {
		if (mission.HeaderWords != null) {
			throw new InvalidDataException("This mission file has a layout that Metaltech: Earthsiege cannot load, so it cannot be opened.");
		}

		_texts = [text, french, german];
		Rebuild();
	}

	/// <summary>A document over a <c>.MSN</c> and its text files.</summary>
	/// <param name="msn">The <c>.MSN</c> file's bytes.</param>
	/// <param name="text">The <c>.ENG</c> file's bytes, or null for none.</param>
	/// <param name="french">The <c>.FRE</c> file's bytes, or null for none.</param>
	/// <param name="german">The <c>.GER</c> file's bytes, or null for none.</param>
	/// <inheritdoc cref="Es1MissionDocument(Es1MissionFile, Es1MissionText, Es1MissionText, Es1MissionText)" path="/exception"/>
	public static Es1MissionDocument Read(byte[] msn, byte[]? text, byte[]? french = null, byte[]? german = null) =>
		new(Parsed(() => new Es1MissionFileTransformer().Parse(msn), "The mission file is damaged or is not an Earthsiege 1 mission."),
			Parse(text), Parse(french), Parse(german));

	private static Es1MissionText? Parse(byte[]? text) =>
		text is not { Length: > 0 } ? null : Parsed(() => new Es1MissionTextTransformer().Parse(text), "The mission's text file is damaged.");

	/// <inheritdoc cref="MissionDocument.Mission"/>
	public new Es1MissionFile Mission => (Es1MissionFile)base.Mission;

	/// <inheritdoc cref="MissionDocument.Layout"/>
	public new Es1MissionLayout Layout => (Es1MissionLayout)base.Layout;

	/// <summary>The language that <see cref="Text"/> is in, which the text edits change: a choice of the editor's, no part of the mission.</summary>
	public Es1TextLanguage Language { get; set; }

	/// <summary>The text in <see cref="Language"/>, or null when the mission has none; the first text edit gives it one.</summary>
	public Es1MissionText? Text => _texts[(int)Language];

	/// <summary>The text in a language, or null when the mission has none.</summary>
	/// <param name="language">The language.</param>
	public Es1MissionText? TextIn(Es1TextLanguage language) => _texts[(int)language];

	/// <summary>
	/// The mission's own zone (<see cref="Es1OwnZone"/>), whose number the header has, or null when it is played in an archive's.
	/// It is never changed in place: an edit puts another in its place (<see cref="SetOwnZone"/>). Setting it here is for opening a
	/// mission, and is no edit.
	/// </summary>
	public Es1ZoneDat? OwnZone { get; set; }

	/// <summary>Gives the mission its own zone, or another in place of the one it has, or takes it away. The header's number is set apart.</summary>
	/// <param name="zone">The zone, or null for none.</param>
	public MsnEdit SetOwnZone(Es1ZoneDat? zone) {
		var before = Begin(new OwnZonePart());
		OwnZone = zone;
		return End(before);
	}

	/// <inheritdoc/>
	private protected override MissionLayout BuildLayout() => Es1MissionLayout.Build(Mission);

	/// <inheritdoc/>
	/// <remarks>Nothing: an ES1 mission's document derives no more than its layout from the records.</remarks>
	private protected override void Rebuilt() {
	}

	/// <summary>
	/// Rewrites <see cref="Text"/>, through a delegate, giving the mission one when it has none. Throws
	/// <see cref="InvalidOperationException"/>, with the text as it was, for a file the game would not read back
	/// (<see cref="Es1TextEditing.WhyNot"/>).
	/// </summary>
	/// <param name="write">Writes the change into the text file.</param>
	internal MsnEdit EditText(Action<Es1MissionText> write) => EditText(Text, write);

	/// <summary>Puts a copy of the text in another language in place of <see cref="Text"/>, to translate.</summary>
	/// <param name="from">The language to copy, which the mission has a text in.</param>
	internal MsnEdit CopyText(Es1TextLanguage from) =>
		EditText(TextIn(from) ?? throw new InvalidOperationException("The mission has no text to copy."), _ => { });

	private MsnEdit EditText(Es1MissionText? from, Action<Es1MissionText> write) {
		var edited = TextPart.Copy(from) ?? new Es1MissionText();
		write(edited);
		if (Es1TextEditing.WhyNot(edited) is { } why) {
			throw new InvalidOperationException(why);
		}

		var before = Begin(new TextPart());
		_texts[(int)Language] = edited;
		return End(before);
	}

	/// <summary>The mission's own zone, which is replaced and never written into, so that the part holds the zone itself.</summary>
	private sealed record OwnZonePart : DocumentPart {
		/// <inheritdoc/>
		public override object? Copy(MissionDocument document) => ((Es1MissionDocument)document).OwnZone;

		/// <inheritdoc/>
		public override void Restore(MissionDocument document, object? state) => ((Es1MissionDocument)document).OwnZone = (Es1ZoneDat?)state;
	}

	/// <summary>The text in every language, null where the mission has none.</summary>
	private sealed record TextPart : DocumentPart {
		/// <inheritdoc/>
		public override object? Copy(MissionDocument document) => ((Es1MissionDocument)document)._texts.Select(Copy).ToArray();

		/// <inheritdoc/>
		public override void Restore(MissionDocument document, object? state) =>
			((Es1MissionText?[])state!).Select(Copy).ToArray().CopyTo(((Es1MissionDocument)document)._texts, 0);

		/// <summary>A copy of a text, or null for none.</summary>
		/// <param name="text">The text, or null.</param>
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
