using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// Edits of an ES1 mission's text (<see cref="Es1MissionText"/>), each one <see cref="MsnEdit"/>.
///
/// <para>A briefing's or debriefing's block is read here as stretches of plain text with a choice between each two: a run of
/// literal pieces is one text, however many pieces the author cut it into, and the first text, the last and the one between
/// two choices that stand together are there though the block has no piece for them. An edit of a text makes its run one
/// piece, and leaves every other run as the file has it.</para>
/// </summary>
public static class Es1TextEditing {
	/// <summary>The most texts a choice takes: the shell reads their offsets and the end's into an array with room for ten
	/// (docs/es1/formats/eng-mission-text.md#reading-a-block).</summary>
	public const int MaxOptions = 9;

	/// <summary>The most objectives a mission takes: the objectives panel has pointers for 20 (docs/es1/simulation/status-and-objectives-panels.md).</summary>
	public const int MaxObjectives = 20;

	private static readonly string[] Tags = [Es1MissionText.BriefingTag, Es1MissionText.ObjectivesTag, Es1MissionText.DebriefingTag];

	/// <summary>A block's choices, in order.</summary>
	/// <param name="block">The block.</param>
	public static IReadOnlyList<Es1TextChoice> Choices(Es1TextBlock block) => block.Pieces.OfType<Es1TextChoice>().ToList();

	/// <summary>A block's texts: the one before each choice, and the one after the last.</summary>
	/// <param name="block">The block.</param>
	public static IReadOnlyList<string> Texts(Es1TextBlock block) =>
		Runs(block).Select(run => string.Concat(block.Pieces.GetRange(run.Start, run.Count).Cast<Es1TextLiteral>().Select(piece => piece.Text))).ToList();

	/// <summary>The mission's objectives, in order; none for a mission without a block of them.</summary>
	/// <param name="source">The mission.</param>
	public static IReadOnlyList<string> Objectives(Es1MissionDocument source) =>
		source.Text?.Find(Es1MissionText.ObjectivesTag, 0)?.Pieces.OfType<Es1TextLiteral>().Select(piece => piece.Text).ToList() ?? [];

	/// <summary>The mission's blocks of a tag, in file order.</summary>
	/// <param name="source">The mission.</param>
	/// <param name="tag">The tag.</param>
	public static IReadOnlyList<Es1TextBlock> Blocks(Es1MissionDocument source, string tag) =>
		source.Text?.Blocks.Where(block => block.Tag == tag).ToList() ?? [];

	/// <summary>Sets one of a block's <see cref="Texts"/>.</summary>
	/// <param name="source">The mission.</param>
	/// <param name="at">The block.</param>
	/// <param name="index">Which of its texts.</param>
	/// <param name="text">The text.</param>
	public static MsnEdit SetText(Es1MissionDocument source, Es1BlockId at, int index, string text) => source.EditText(file => {
		var block = Block(file, at);
		var runs = Runs(block);
		Check(index, runs.Count);
		block.Pieces.RemoveRange(runs[index].Start, runs[index].Count);
		block.Pieces.Insert(runs[index].Start, new Es1TextLiteral { Text = text });
	});

	/// <summary>Puts a choice of one empty text, picked by a value of 0, after one of a block's <see cref="Texts"/>.</summary>
	/// <param name="source">The mission.</param>
	/// <param name="at">The block.</param>
	/// <param name="index">Which of its texts.</param>
	/// <param name="flag">The campaign flag that picks the text.</param>
	public static MsnEdit AddChoice(Es1MissionDocument source, Es1BlockId at, int index, short flag) => source.EditText(file => {
		var block = Block(file, at);
		var runs = Runs(block);
		Check(index, runs.Count);
		block.Pieces.Insert(runs[index].Start + runs[index].Count, new Es1TextChoice { FlagIndex = flag, Options = [new Es1TextOption()] });
		KeepLiteral(block);
	});

	/// <summary>Removes one of a block's <see cref="Choices"/>, so that the texts either side of it become one.</summary>
	/// <param name="source">The mission.</param>
	/// <param name="at">The block.</param>
	/// <param name="index">Which of its choices.</param>
	public static MsnEdit RemoveChoice(Es1MissionDocument source, Es1BlockId at, int index) => source.EditText(file => {
		var block = Block(file, at);
		block.Pieces.Remove(Choice(block, index));
		KeepLiteral(block);
	});

	/// <summary>Rewrites one of a block's <see cref="Choices"/>: its flag, its texts and their ranges.</summary>
	/// <param name="source">The mission.</param>
	/// <param name="at">The block.</param>
	/// <param name="index">Which of its choices.</param>
	/// <param name="write">Writes the change into the choice.</param>
	public static MsnEdit SetChoice(Es1MissionDocument source, Es1BlockId at, int index, Action<Es1TextChoice> write) =>
		source.EditText(file => write(Choice(Block(file, at), index)));

	/// <summary>Adds a text to a choice, picked by the value after the highest any other is.</summary>
	/// <param name="choice">The choice.</param>
	public static void AddOption(Es1TextChoice choice) {
		int next = choice.Options.Count == 0 ? 0 : Math.Min(choice.Options.Max(option => option.High) + 1, short.MaxValue);
		choice.Options.Add(new Es1TextOption { Low = (short)next, High = (short)next });
	}

	/// <summary>
	/// Rewrites the mission's list of objectives, one literal piece each, adding the block after the briefing when there is none.
	/// A list left empty is written as one empty objective, which the objectives panel passes over: for a block of no pieces the
	/// shell frees two pointers it never set (docs/es1/formats/eng-mission-text.md#the-objectives).
	/// </summary>
	/// <param name="source">The mission.</param>
	/// <param name="write">Writes the change into the list.</param>
	public static MsnEdit SetObjectives(Es1MissionDocument source, Action<List<string>> write) => source.EditText(file => {
		var lines = Objectives(source).ToList();
		write(lines);
		if (lines.Count == 0) {
			lines.Add(string.Empty);
		}

		if (file.Find(Es1MissionText.ObjectivesTag, 0) is not { } block) {
			block = new Es1TextBlock { Tag = Es1MissionText.ObjectivesTag };
			file.Blocks.Insert(file.Blocks.FindLastIndex(other => other.Tag == Es1MissionText.BriefingTag) + 1, block);
		}

		block.Pieces = lines.Select(line => (Es1TextPiece)new Es1TextLiteral { Text = line }).ToList();
	});

	/// <summary>Gives the mission a text in its <see cref="Es1MissionDocument.Language"/> that is a copy of its English one.</summary>
	/// <param name="source">The mission.</param>
	public static MsnEdit CopyEnglish(Es1MissionDocument source) => source.CopyText(Es1TextLanguage.English);

	/// <summary>
	/// Adds empty blocks of a tag until there are as many as asked for: a briefing first in the file, a debriefing after the
	/// last one, or last in a file without any.
	/// </summary>
	/// <param name="source">The mission.</param>
	/// <param name="tag">The tag.</param>
	/// <param name="count">How many blocks of it there are to be.</param>
	public static MsnEdit AddBlocks(Es1MissionDocument source, string tag, int count) => source.EditText(file => {
		for (int have = file.Blocks.Count(block => block.Tag == tag); have < count; have++) {
			int last = file.Blocks.FindLastIndex(block => block.Tag == tag);
			int place = last >= 0 ? last + 1 : tag == Es1MissionText.BriefingTag ? 0 : file.Blocks.Count;
			file.Blocks.Insert(place, new Es1TextBlock { Tag = tag, Pieces = [new Es1TextLiteral()] });
		}
	});

	/// <summary>
	/// Why a text file cannot be written so that the game reads it back, or null when it can: the lengths and offsets are
	/// 16-bit, the shell has room for so many of a choice's texts and the simulator for so many objectives, and the shell finds
	/// a block by searching the file for its tag, so no text may hold one.
	/// </summary>
	/// <param name="file">The text file.</param>
	internal static string? WhyNot(Es1MissionText file) {
		foreach (var block in file.Blocks) {
			var literals = block.Pieces.OfType<Es1TextLiteral>().Select(piece => piece.Text).ToList();
			var choices = Choices(block);
			if (literals.Sum(Stored) > short.MaxValue || choices.Any(choice => choice.Options.Sum(option => 2 + Stored(option.Text)) > short.MaxValue)) {
				return "The text is too long.";
			}

			if (choices.Any(choice => choice.Options.Count > MaxOptions)) {
				return $"A varying passage can have at most {MaxOptions} texts.";
			}

			if (block.Tag == Es1MissionText.ObjectivesTag && literals.Count > MaxObjectives) {
				return $"A mission can have at most {MaxObjectives} objectives.";
			}

			var texts = literals.Concat(choices.SelectMany(choice => choice.Options).Select(option => option.Text));
			if (texts.SelectMany(text => Tags.Where(tag => text.Contains(tag, StringComparison.Ordinal))).FirstOrDefault() is { } held) {
				return $"A text cannot have \"{held}\" in it: that marks where another text starts.";
			}
		}

		return null;
	}

	// A text's bytes with its NUL.
	private static int Stored(string text) => text.Length + 1;

	// The runs of literal pieces before each choice and after the last, by their first piece and count, some of no pieces.
	private static List<(int Start, int Count)> Runs(Es1TextBlock block) {
		var runs = new List<(int Start, int Count)>();
		int start = 0;
		for (int i = 0; i <= block.Pieces.Count; i++) {
			if (i == block.Pieces.Count || block.Pieces[i] is Es1TextChoice) {
				runs.Add((start, i - start));
				start = i + 1;
			}
		}

		return runs;
	}

	// Starts a block with a literal, if an empty one, when it has none: where no choice picks a text either, the shell would
	// lay out a buffer nothing was read into.
	private static void KeepLiteral(Es1TextBlock block) {
		if (!block.Pieces.OfType<Es1TextLiteral>().Any()) {
			block.Pieces.Insert(0, new Es1TextLiteral());
		}
	}

	private static Es1TextBlock Block(Es1MissionText file, Es1BlockId at) =>
		file.Blocks.Where(block => block.Tag == at.Tag).ElementAtOrDefault(at.Ordinal)
			?? throw new InvalidOperationException("The mission no longer has that text.");

	private static Es1TextChoice Choice(Es1TextBlock block, int index) =>
		Choices(block).ElementAtOrDefault(index) ?? throw new InvalidOperationException("The text no longer has that passage.");

	private static void Check(int index, int count) {
		if (index < 0 || index >= count) {
			throw new InvalidOperationException("The text no longer has that passage.");
		}
	}
}

/// <summary>A block of an ES1 mission's text.</summary>
/// <param name="Tag">Its tag.</param>
/// <param name="Ordinal">Which of the tag's blocks, in file order.</param>
public readonly record struct Es1BlockId(string Tag, int Ordinal);
