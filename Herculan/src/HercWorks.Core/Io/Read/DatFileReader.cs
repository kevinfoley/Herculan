using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.Struct;
using HercWorks.Core.Data.Struct.Vshell.Hercs;
using HercWorks.Core.Util;
using HercWorks.Vol;

namespace HercWorks.Core.Io.Read;

/// <summary>
/// Reads .DAT files. The extension covers unrelated formats, so the file name or folder decides which one a file holds.
/// </summary>
public static class DatFileReader {
	public static InitHerc ParseIniHercDatStats(byte[]? volByte, DataFile file) {
		if (volByte == null || volByte.Length == 0) {
			throw new Exception("ERROR: vol data bytes array was empty.");
		}

		var iniStats = new InitHerc(file.FileName!, file.FilePath!);

		if (file.RawBytes == null || file.RawBytes.Length == 0) {
			throw new Exception($"ERROR: file({file.FileName}) raw bytes was null or empty.");
		}

		iniStats.RawBytes = file.RawBytes;

		byte[] data = iniStats.RawBytes;
		int cursor = 0;

		iniStats.Data = new ShellHercData {
			HercId = EndianOps.ToShort(data, cursor, ByteOrder.LittleEndian)
		};
		cursor += 2;

		iniStats.Data.BuildPercent = EndianOps.ToShort(data, cursor, ByteOrder.LittleEndian);
		cursor += 2;

		iniStats.Data.BuildMissionsLeft = EndianOps.ToShort(data, cursor, ByteOrder.LittleEndian);
		cursor += 2;

		// The stored count can differ from the number of records that follow, so the loop below runs to the end of the file.
		short activeHardpoints = EndianOps.ToShort(data, cursor, ByteOrder.LittleEndian);
		cursor += 2;

		iniStats.Data.Hardpoints = new Dictionary<short, UiWeaponEntry>();

		for (int i = cursor; i < iniStats.RawBytes.Length; i += 2) {
			short id = EndianOps.ToShort(data, i, ByteOrder.LittleEndian);
			var hardpoint = new UiWeaponEntry();
			i += 2;

			hardpoint.WeaponId = EndianOps.ToShort(data, i, ByteOrder.LittleEndian);
			i += 2;

			hardpoint.Condition = EndianOps.ToShort(data, i, ByteOrder.LittleEndian);
			i += 2;

			short mslType = EndianOps.ToShort(data, i, ByteOrder.LittleEndian);
			hardpoint.Guidance = MissileType.GetById(mslType);

			iniStats.Data.Hardpoints[id] = hardpoint;
		}

		return iniStats;
	}

	/// <summary>Replaces a file's content with new data, keeping its existing header prefix.</summary>
	/// <param name="newData">The new content.</param>
	/// <param name="targetFile">The file to replace the content of.</param>
	public static VolEntry ReplaceDatBytes(byte[] newData, DataFile targetFile) {
		if (targetFile is not VolEntry entry) {
			throw new Exception($"ERROR: file({targetFile.FileName}) was not a <VolEntry> object.");
		}

		var spliceData = new List<byte>();
		if (targetFile.Header != null) {
			spliceData.AddRange(targetFile.Header);
		}
		spliceData.AddRange(newData);

		targetFile.RawBytes = spliceData.ToArray();

		return entry;
	}
}
