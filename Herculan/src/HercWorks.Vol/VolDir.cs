namespace HercWorks.Vol;

/// <summary>One directory of a VOL, as its header section lists it.</summary>
public class VolDir {
	public string Label { get; set; } = string.Empty;
	public byte DirIdx { get; set; }

	/// <summary>The directory's entries, in file order.</summary>
	public List<VolEntry> Files { get; set; } = new();

	public VolDir() { }

	public VolDir(string label, byte idx) {
		Label = label;
		DirIdx = idx;
	}
}
