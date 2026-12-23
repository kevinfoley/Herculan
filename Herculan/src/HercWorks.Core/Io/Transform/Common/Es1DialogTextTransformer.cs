using HercWorks.Core.Data.File;

namespace HercWorks.Core.Io.Transform.Common;

/// <summary>
/// Reads and writes ES1's talking-head text files (<see cref="Es1DialogText"/>;
/// docs/es1/formats/bin-string-tables.md#the-dialog-text-files): the version word, then the table
/// <see cref="BinStringFileTransformer"/> reads; or the table alone, as in the expansion's <c>fre\D4_TEXT.BIN</c>. The file
/// has a version word when its table ends at the file's last byte read from offset 2, and none when it does read from
/// offset 0; a file both fit is read with it. Writing a parsed file gives back its bytes.
///
/// <para>A file neither fits (8 + 2 × its count + its pool size, after any version word) throws
/// <see cref="InvalidDataException"/>, so a file this model would not give back whole is rejected.</para>
/// </summary>
public class Es1DialogTextTransformer : ByteTransformer<Es1DialogText> {
	/// <exception cref="InvalidDataException">The table does not end at the file's last byte, read from offset 2 or 0.</exception>
	public override Es1DialogText? Parse(byte[]? inputArray) {
		if (inputArray == null || inputArray.Length <= 0) {
			return null;
		}

		if (TableFits(inputArray, 2)) {
			var table = new BinStringFileTransformer().Parse(inputArray[2..])!;
			return new Es1DialogText { Version = BitConverter.ToInt16(inputArray, 0), Lines = table.Values! };
		}

		if (TableFits(inputArray, 0)) {
			return new Es1DialogText { Version = null, Lines = new BinStringFileTransformer().Parse(inputArray)!.Values! };
		}

		throw new InvalidDataException($"The file is {inputArray.Length} bytes, and its table, read from offset 2 or 0, does not end at its last byte.");
	}

	public override byte[]? Write(Es1DialogText source) {
		byte[] table = new BinStringFileTransformer().Write(new StringBinaryFile { Values = source.Lines })!;
		return source.Version is { } version ? [.. BitConverter.GetBytes(version), .. table] : table;
	}

	/// <summary>Whether a table ends at the file's last byte: 8 + 2 × its count + its pool.</summary>
	/// <param name="bytes">The file.</param>
	/// <param name="start">The table's offset in <paramref name="bytes"/>.</param>
	private static bool TableFits(byte[] bytes, int start) {
		if (bytes.Length < start + 8) {
			return false;
		}

		int count = BitConverter.ToInt32(bytes, start);
		int pool = BitConverter.ToInt32(bytes, start + 4);
		return count >= 0 && pool >= 0 && start + 8L + 2L * count + pool == bytes.Length;
	}
}
