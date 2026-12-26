namespace HercWorks.Core.Util;

/// <summary>
/// One .DPL palette, the file name fragments of the pictures drawn under it, and whether its index 0 is transparent in them.
/// </summary>
public class PaletteBindingEntry {
	public string? FileName { get; set; }
	public List<string> Files { get; set; } = new();
	public bool Index0Alpha { get; set; }

	public PaletteBindingEntry() { }

	public PaletteBindingEntry(string file, List<string> bindings, bool alphaIndex) {
		FileName = file;
		Files = bindings;
		Index0Alpha = alphaIndex;
	}
}
