using HercWorks.Core.Data.File.Dbsim;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Transform.Dbsim;
using Herculan.Es1.Install;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Input;

/// <summary>
/// The recording of an input tape: <c>-r</c>'s bundle (<c>Sim_ParseCommandLine</c>, <c>ES1DBSIM 00058e74</c>, its case at
/// <c>000590cb</c>; docs/es1/formats/tap-input-tape.md#the-bundle) and the frame the input read's step 8 appends on every
/// call, a panel's loop included (docs/es1/simulation/input.md#recording-and-playback). <c>TapeRecording</c>
/// (<c>000b5b78</c>) is never cleared, so a recording runs until the simulator ends. HercWorks.Core writes the bytes
/// (<see cref="Es1InputTapeTransformer"/>), on an expansion install in the expansion's layout
/// (docs/es1/formats/tap-input-tape.md#the-expansions-frames).
/// </summary>
public sealed class Es1TapeRecording {
	/// <summary>
	/// The bundle's seven sources under the install, in bundle order: six in <c>data\</c>, <c>prefs.cfg</c> among them,
	/// and <c>keyjoy.cfg</c> in the install folder itself. Playback unpacks the two configuration files into
	/// <c>tapes\</c> rather than back to these paths (<see cref="Es1TapePlayback.BundlePaths"/>).
	/// </summary>
	public static readonly IReadOnlyList<string[]> PackPaths = [
		["data", "script.dat"], ["data", "player.mec"], ["data", "mission.var"], ["data", "prefs.cfg"],
		["data", "restore.dat"], ["data", "object.str"], ["keyjoy.cfg"],
	];

	/// <summary>The <c>appinput.cpp</c> line of the severity-5 assert for a tape that does not open for appending.</summary>
	public const int AppendAssertLine = 0x2bd;

	/// <summary>The expansion's line for <see cref="AppendAssertLine"/>.</summary>
	public const int ExpansionAppendAssertLine = 0x300;

	private readonly Es1Build _build;
	private readonly Es1InputTapeTransformer _transformer;

	private Es1TapeRecording(string path, Es1Build build) {
		FilePath = path;
		_build = build;
		_transformer = new Es1InputTapeTransformer(build.IsExpansion);
	}

	/// <summary>The tape's file, with the extension <see cref="Start"/> gives it.</summary>
	public string FilePath { get; }

	/// <summary>How many frames <see cref="Append"/> has written.</summary>
	public int FrameCount { get; private set; }

	/// <summary>
	/// <c>SimTickDelta</c> (<c>000bdbd0</c>) as it stands when the input read runs, which each frame records. Supplied by
	/// the runner; while null, frames record 0.
	/// </summary>
	public Func<short>? TickDelta { get; set; }

	/// <summary>
	/// <c>-r</c>: creates the tape and packs the files of <see cref="PackPaths"/> into it, found in the install folder
	/// ignoring case. The tape's name is <paramref name="stem"/> with the extension
	/// <see cref="Es1TapePlayback.Extension"/>, which replaces whatever follows the last <c>.</c> of the file name, where
	/// retail's <c>Path_WithExtension</c> cuts at the first <c>.</c>.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="build">The build the install runs, which says how the tape's frames are laid out.</param>
	/// <param name="stem">The tape's name.</param>
	/// <param name="error">The reason the tape did not open, or null.</param>
	/// <returns>
	/// The recording, or null when the tape does not open for writing: an engine guard, since retail packs into a stream
	/// it never checks opened.
	/// </returns>
	public static Es1TapeRecording? Start(string installRoot, Es1Build build, string stem, out string? error) {
		error = null;
		string path = Path.ChangeExtension(stem, Es1TapePlayback.Extension);
		var bundle = PackPaths.Select(parts => Pack(CaseInsensitivePath.Combine(installRoot, parts))).ToArray();
		try {
			File.WriteAllBytes(path, new Es1InputTapeTransformer().WriteBundle(bundle));
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			error = $"Cannot record to {path}: {ex.Message}";
			return null;
		}

		return new Es1TapeRecording(path, build);
	}

	/// <summary>Reads one bundle source as <c>Tape_PackFile</c> (<c>000574a0</c>) packs it.</summary>
	/// <param name="path">The source's path.</param>
	/// <returns>
	/// The file's bytes, or none, which packs as size 0, when it does not open. A file that opens and then fails to read
	/// also gives none, an engine guard.
	/// </returns>
	public static byte[] Pack(string path) {
		try {
			return File.Exists(path) ? File.ReadAllBytes(path) : [];
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return [];
		}
	}

	/// <summary>
	/// The input read's step 8: appends one frame to the tape, opening and closing it
	/// (docs/es1/formats/tap-input-tape.md#the-frames). A tape that does not open raises retail's severity-5 assert
	/// (<see cref="AppendAssertLine"/>) as an <see cref="Es1FatalAssertException"/>. This engine takes no <c>-B</c>, under
	/// which retail's assert returns and the game runs on (docs/es1/simulation/asserts.md#severities).
	/// </summary>
	/// <param name="block">The frame's input block.</param>
	/// <param name="sourceButtons">
	/// The four source buttons the read took: the live block's first four stick buttons, or the playing tape's bits 8–11.
	/// </param>
	/// <param name="mouseEvents">The frame's mouse events.</param>
	/// <param name="keys">The frame's buffered keys, masked; empty on a base install, whose frame has none.</param>
	public void Append(Es1PlayerInputBlock block, IReadOnlyList<byte> sourceButtons, IReadOnlyList<Es1MouseEvent> mouseEvents,
			ReadOnlySpan<ushort> keys) {
		var frame = new Es1InputTape.Frame {
			CommandWord = (short)block.CommandWord,
			Axes = (short[])block.Axes.Clone(),
			TickDelta = TickDelta?.Invoke() ?? 0,
			Buttons = ButtonWord(block.Buttons, sourceButtons),
			ExtraButtons = ExtraButtonWord(block.ExtraButtons),
			Keys = [.. keys],
		};
		foreach (var (record, time) in mouseEvents) {
			frame.MouseEvents.Add(new TapeMouseEvent { X = record.X, Y = record.Y, Buttons = record.Buttons, Time = (int)time });
		}

		byte[] bytes = _transformer.WriteFrame(frame);
		try {
			using var stream = new FileStream(FilePath, FileMode.Append, FileAccess.Write);
			stream.Write(bytes);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			int line = _build.IsExpansion ? ExpansionAppendAssertLine : AppendAssertLine;
			throw new Es1FatalAssertException(
				$"{FilePath} does not open for appending: {ex.Message} (appinput.cpp line 0x{line:x} asserts here).");
		}

		FrameCount++;
	}

	/// <summary>The frame's button word as step 8 builds it.</summary>
	/// <param name="buttons">The block's buttons.</param>
	/// <param name="sourceButtons">The four source buttons.</param>
	/// <returns>
	/// A bit set for each button that is not 0: bits 0–7 for the block's buttons 0–7 and bits 8–11 for the source buttons.
	/// </returns>
	public static Es1InputTape.Button ButtonWord(IReadOnlyList<byte> buttons, IReadOnlyList<byte> sourceButtons) {
		int word = 0;
		for (int i = 0; i < 8; i++) {
			if (buttons[i] != 0) {
				word |= 1 << i;
			}
		}

		for (int i = 0; i < 4; i++) {
			if (sourceButtons[i] != 0) {
				word |= 1 << (8 + i);
			}
		}

		return (Es1InputTape.Button)word;
	}

	/// <summary>The expansion frame's second button word.</summary>
	/// <param name="extraButtons">The block's extra buttons.</param>
	/// <returns>The bit <see cref="ExtraButtonBit"/> gives, set for each button that is not 0.</returns>
	public static Es1InputTape.ExtraButton ExtraButtonWord(IReadOnlyList<byte> extraButtons) {
		int word = 0;
		for (int i = 0; i < extraButtons.Count; i++) {
			if (extraButtons[i] != 0) {
				word |= 1 << ExtraButtonBit(i);
			}
		}

		return (Es1InputTape.ExtraButton)word;
	}

	/// <summary>The bit of the second button word that records an extra button of the block.</summary>
	/// <param name="button">The button's index in <see cref="Es1PlayerInputBlock.ExtraButtons"/>.</param>
	/// <returns>Bits 4–7 for buttons 0–3, and bits 0 and 1 for buttons 4 and 5.</returns>
	public static int ExtraButtonBit(int button) => button < 4 ? 4 + button : button - 4;
}
