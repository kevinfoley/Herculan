using HercWorks.Vol.Util;

namespace HercWorks.Vol.Io;

/// <summary>Writes a loaded .VOL archive back, or unpacks it to loose files.</summary>
public static class VolFileWriter {
	/// <summary>
	/// Writes a loaded VOL to a file with its stored offsets and sizes, recalculating none of them. It suits edits that keep
	/// every file's length.
	/// </summary>
	/// <param name="vol">The archive.</param>
	/// <param name="destPath">The file to write.</param>
	public static void PackVolToFileStrict(Voln vol, string destPath) {
		if (!Directory.Exists(destPath)) {
			Directory.CreateDirectory(destPath);
		}

		string volOutputPath = Path.Combine(destPath, vol.FileName!);

		using var fout = new FileStream(volOutputPath, FileMode.Create, FileAccess.Write);

		Console.WriteLine($"-Dir List={vol.DirCount}");
		Console.WriteLine($"-Dir Byte Size={vol.DirSize}");
		Console.WriteLine($"-File List={vol.ListCount}");
		Console.WriteLine($"-File Byte Size={vol.ListSize}");

		// Header magic + unknown
		fout.Write(Voln.ByteHeader.Voln, 0, Voln.ByteHeader.Voln.Length);

		// Engine use flags
		fout.WriteByte((byte)(vol.DbsimFlag ? 0x01 : 0x00));
		fout.WriteByte((byte)(vol.VshellFlag ? 0x01 : 0x00));

		// Unknown flags
		fout.WriteByte(0x00);
		fout.WriteByte(0x00);

		// Search precedence, see Voln.VolOrderNum.
		fout.WriteByte(vol.VolOrderNum);

		// Directory count
		fout.WriteByte(vol.DirCount);

		// Directory list byte size (little-endian)
		var dirSizeBytes = ByteOps.GetUInt16LEBytes(vol.DirSize);
		fout.Write(dirSizeBytes, 0, dirSizeBytes.Length);

		// Write folder list
		WriteVolDirList(vol.DbsimFlag, vol.DirCount, vol.Folders, fout);

		// Header file list total
		var listCountBytes = ByteOps.GetUInt16LEBytes(vol.ListCount);
		fout.Write(listCountBytes, 0, listCountBytes.Length);

		// Header file list size in bytes
		var listSizeBytes = ByteOps.GetInt32LEBytes(vol.ListSize);
		fout.Write(listSizeBytes, 0, listSizeBytes.Length);
		fout.Flush();

		// Write files list
		WriteKnownVolFileList(vol, fout);

		// Write files
		PackKnownVolFiles(vol, fout);
	}

	private static void WriteVolDirList(bool isSim, int totalDirs, Dictionary<byte, VolDir> directory, FileStream fout) {
		for (int i = 0; i < totalDirs; i++) {
			if (!directory.TryGetValue((byte)i, out var dir)) {
				continue;
			}

			string label = isSim ? dir.Label.ToLowerInvariant() : dir.Label.ToUpperInvariant();
			byte[] labelBytes = System.Text.Encoding.ASCII.GetBytes(label);

			fout.Write(labelBytes, 0, labelBytes.Length);
			fout.WriteByte((byte)'\\');
			fout.WriteByte(0x00);
			fout.Flush();
		}
	}

	/// <summary>Writes the file list exactly as it was loaded.</summary>
	/// <param name="vol">The archive.</param>
	/// <param name="fout">The file being written.</param>
	private static void WriteKnownVolFileList(Voln vol, FileStream fout) {
		foreach (var entry in vol.FilesSet) {
			fout.Write(entry.VolListBytes!, 0, entry.VolListBytes!.Length);
			fout.WriteByte(entry.DirIdx);
			fout.Write(entry.VolOffset!, 0, entry.VolOffset!.Length);
			fout.Flush();
		}
	}

	/// <summary>Writes every file's data exactly as it was loaded.</summary>
	/// <param name="vol">The archive.</param>
	/// <param name="fout">The file being written.</param>
	private static void PackKnownVolFiles(Voln vol, FileStream fout) {
		foreach (var entry in vol.FilesSet) {
			fout.WriteByte(entry.FileCompressionType);
			fout.Write(entry.FileSize!, 0, entry.FileSize!.Length);
			fout.Write(entry.MagicPrefix!, 0, entry.MagicPrefix!.Length);
			fout.Write(entry.RawBytes!, 0, entry.RawBytes!.Length);

			if (entry.Trailer is { Length: > 0 }) {
				fout.Write(entry.Trailer, 0, entry.Trailer.Length);
			}
		}
	}

	public static void UnpackVol(Voln vol, string destPath) {
		if (!Directory.Exists(destPath)) {
			Directory.CreateDirectory(destPath);
		}

		string volDirRoot = Path.Combine(destPath, vol.FileName!.Substring(0, vol.FileName.LastIndexOf('.')));

		if (!Directory.Exists(volDirRoot)) {
			Directory.CreateDirectory(volDirRoot);
		}

		foreach (var idx in vol.Folders.Keys) {
			var folder = vol.Folders[idx];
			string dirPath = Path.Combine(volDirRoot, folder.Label);

			if (!Directory.Exists(dirPath)) {
				Directory.CreateDirectory(dirPath);
			}

			foreach (var entry in folder.Files) {
				if (entry.RawBytes == null || entry.RawBytes.Length == 0) {
					continue;
				}
				WriteVolAssetFile(dirPath, entry);
			}
		}
	}

	/// <summary>
	/// Writes the file with the 9-byte entry prefix and trailing byte the archive holds for it, not just its content
	/// (docs/retail/formats/vol-archive.md#the-per-entry-prefix--fixed-9-bytes).
	/// </summary>
	/// <param name="dirPath">The folder to write into.</param>
	/// <param name="entry">The entry to write.</param>
	private static void WriteVolAssetFile(string dirPath, VolEntry entry) {
		string filePath = Path.Combine(dirPath, entry.FileName!.Trim());

		try {
			using var fout = new FileStream(filePath, FileMode.Create, FileAccess.Write);

			fout.WriteByte(entry.FileCompressionType);
			fout.Write(entry.FileSize!, 0, entry.FileSize!.Length);
			fout.Write(entry.MagicPrefix!, 0, entry.MagicPrefix!.Length);
			fout.Write(entry.RawBytes!, 0, entry.RawBytes!.Length);

			if (entry.Trailer is { Length: > 0 }) {
				fout.Write(entry.Trailer, 0, entry.Trailer.Length);
			}
		} catch (IOException e) {
			Console.WriteLine($"{e.Message}\n file={entry.FilePath}\\{entry.FileName}");
		}
	}
}
