using HercWorks.Vol;

namespace HercWorks.Core.Io.Read;

/// <summary>Reads .VOL archives through <see cref="HercWorks.Vol.Io.VolFileReader"/>.</summary>
public static class VolFileReader {
	public static Voln ParseVolFile(string volPath) =>
		HercWorks.Vol.Io.VolFileReader.ParseVolFile(volPath);
}
