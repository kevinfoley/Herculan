using HercWorks.Vol;

namespace HercWorks.Core.Io.Write;

/// <summary>Writes and unpacks .VOL archives through <see cref="HercWorks.Vol.Io.VolFileWriter"/>.</summary>
public static class VolFileWriter {
	/// <summary>
	/// 'Strict' here means DO NOT calculate new dynamic sizes — write the VOL directly to a file
	/// with all data already assembled and counted. Best case is modifying an existing VOL and
	/// doing simple byte-edit tasks.
	/// </summary>
	public static void PackVolToFileStrict(Voln vol, string destPath) =>
		HercWorks.Vol.Io.VolFileWriter.PackVolToFileStrict(vol, destPath);

	public static void UnpackVol(Voln vol, string destPath) =>
		HercWorks.Vol.Io.VolFileWriter.UnpackVol(vol, destPath);
}
