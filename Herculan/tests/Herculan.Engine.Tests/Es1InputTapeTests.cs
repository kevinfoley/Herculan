using HercWorks.Core.Data.File.Dbsim;
using HercWorks.Core.Io.Transform.Dbsim;
using Xunit;

namespace Herculan.Engine.Tests;

/// <summary>
/// <see cref="Es1InputTapeTransformer"/> over the retail tapes in <c>ES1/TAPES</c> and the expansion's in
/// <c>ES1Expansion/TAPES</c> (docs/es1/formats/tap-input-tape.md#the-frames). The tests pass vacuously for a folder that is
/// absent, so the suite does not depend on the installs.
/// </summary>
public class Es1InputTapeTests {

	/// <summary>
	/// Every retail tape goes through the reader and back to its bytes. Catches a frame field read or written out of order
	/// or at the wrong size, the bundle's read or write changed, and a record dropped or cut short.
	/// </summary>
	[Theory]
	[InlineData("ES1", false)]
	[InlineData("ES1Expansion", true)]
	public void EveryRetailTapeWritesBackByteIdentical(string install, bool expansion) {
		if (Find(install) is not { } tapes) {
			return;
		}

		var transformer = new Es1InputTapeTransformer(expansion);
		foreach (string path in tapes) {
			byte[] bytes = File.ReadAllBytes(path);
			var tape = Assert.IsType<Es1InputTape>(transformer.Parse(bytes));
			Assert.True(bytes.AsSpan().SequenceEqual(transformer.Write(tape)), $"{Path.GetFileName(path)} does not round-trip");
		}
	}

	/// <summary>
	/// Every retail tape's model accounts for each of its bytes: the bundle's sizes and files, then each frame's fixed part
	/// and mouse events, and the expansion's keys, end exactly at the file's end. Catches the trailing-record rule dropping a whole record, and a
	/// fixed part or event size that parses to a different end, independently of the writer.
	/// </summary>
	[Theory]
	[InlineData("ES1", false)]
	[InlineData("ES1Expansion", true)]
	public void EveryRetailTapeParsesToItsLastByte(string install, bool expansion) {
		if (Find(install) is not { } tapes) {
			return;
		}

		int fixedSize = expansion ? Es1InputTapeTransformer.ExpansionFrameFixedSize : Es1InputTapeTransformer.FrameFixedSize;

		foreach (string path in tapes) {
			byte[] bytes = File.ReadAllBytes(path);
			var tape = new Es1InputTapeTransformer(expansion).Parse(bytes)!;
			long length = tape.Bundle.Sum(file => 4L + file.Length)
				+ tape.Frames.Sum(frame => fixedSize + (long)frame.MouseEvents.Count * Es1InputTapeTransformer.MouseEventSize
					+ (long)frame.Keys.Count * Es1InputTapeTransformer.KeySize);
			Assert.True(length == bytes.Length, $"{Path.GetFileName(path)}: the model ends at {length} of {bytes.Length}");
		}
	}

	private static IReadOnlyList<string>? Find(string install) {
		for (var at = new DirectoryInfo(AppContext.BaseDirectory); at != null; at = at.Parent) {
			string folder = Path.Combine(at.FullName, install, "TAPES");
			if (!Directory.Exists(folder)) {
				continue;
			}

			return Directory.EnumerateFiles(folder)
				.Where(file => Path.GetExtension(file).Equals(".TAP", StringComparison.OrdinalIgnoreCase))
				.ToList();
		}

		return null;
	}
}
