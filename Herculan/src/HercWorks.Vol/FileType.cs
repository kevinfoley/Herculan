namespace HercWorks.Vol;

/// <summary>The file extensions a VOL holds. Each also names the VOL folder its files are in.</summary>
public enum FileType {
	Bin, Bnd, Col, Cyc, Dat, Db0, Db1, Db2, Dba, Dbm, Dci, Dem, Dfn, Dgs, Dmg, Dpl, Dts,
	Ed0, Ed1, Ed2, Ed3, Edg, Eng, Fm, Fre, Gam, Gau, Ger, Gl, Hb0, Hb1, Hb2, Hba,
	Hd0, Hd1, Hd2, Hd3, Hfn, Hmi, Hmx, Msn, Nam, Ofs, Pdg, Rmp, Sav, Snc, Sos, Str,
	Ttm, Vue, Vol, Wld, Wav
}

public static class FileTypeExtensions {
	/// <summary>The lowercase extension string.</summary>
	/// <param name="type">The file type.</param>
	public static string Val(this FileType type) => type.ToString().ToLowerInvariant();

	/// <summary>The file type of an extension, or null for one that is not listed.</summary>
	/// <param name="ext">The extension, in any case.</param>
	public static FileType? FromExtension(string? ext) {
		if (string.IsNullOrEmpty(ext)) return null;

		foreach (FileType t in Enum.GetValues<FileType>()) {
			if (string.Equals(t.Val(), ext, StringComparison.OrdinalIgnoreCase)) {
				return t;
			}
		}
		return null;
	}
}
