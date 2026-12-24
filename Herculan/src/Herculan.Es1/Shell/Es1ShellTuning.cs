using HercWorks.Core.Data.File.Bnd;
using Herculan.Engine.Content;
using Herculan.Es1.Install;

namespace Herculan.Es1.Shell;

/// <summary>
/// The constants the ported code reads from the shell's <c>bnd\</c> files
/// (docs/es1/formats/bnd-notes.md#the-shells-files). <c>IMDEVICE</c>, <c>MAIN</c>, <c>CAL_ALRT</c> and <c>ALERT</c> are
/// read and length-checked as retail does and their bytes let go: the readers of their fields are unported or not found,
/// and <c>MAIN.BND</c>'s heap sizes are tested against a heap this engine does not have.
///
/// <para>An expansion install needs <c>SHELLMAP.BND</c> alone (docs/es1/formats/bnd-notes.md#the-expansions-shell).</para>
/// </summary>
public sealed class Es1ShellTuning {
	/// <summary>The files in the order the phase reads them, each with the bytes the build's loader reads.</summary>
	/// <param name="build">The build the install runs.</param>
	private static (string Name, int Length)[] Files(Es1Build build) => build.IsExpansion
		? [("SHELLMAP.BND", Es1ShellMapBnd.ExpansionLength)]
		: [
			("IMDEVICE.BND", 10), ("MAIN.BND", 20), ("CTL_MGR.BND", Es1CtlMgrBnd.Length), ("SHELLMAP.BND", Es1ShellMapBnd.Length),
			("MAP.BND", Es1MapBnd.Length), ("CAL_ALRT.BND", 70), ("CTL_ALRT.BND", Es1CtlAlertBnd.Length), ("ALERT.BND", 6),
		];

	/// <summary>The expansion's mouse queues' size, a constant of its code.</summary>
	private const int ExpansionMouseQueueSize = 100;

	private Es1ShellTuning() {
	}

	/// <summary>The war map's base class's constants.</summary>
	public required Es1MapNumbers MapNumbers { get; init; }

	/// <summary>The war map's map's constants, <c>BND\SHELLMAP.BND</c>.</summary>
	public required Es1ShellMapBnd ShellMapBnd { get; init; }

	/// <summary>The controls panel's numbers, <c>BND\CTL_ALRT.BND</c>. Null on the expansion (<see cref="Panels.Es1ControlsVariant.ExpansionShell"/>).</summary>
	public Es1CtlAlertBnd? CtlAlertBnd { get; private init; }

	/// <summary>The size of the shell's mouse queues: <c>BND\CTL_MGR.BND</c>'s (<see cref="Es1CtlMgrBnd.QueueSize"/>), or the expansion's.</summary>
	public required int MouseQueueSize { get; init; }

	/// <summary>
	/// Subsystem phase 1 on the content's <c>bnd\</c>. Null when a file does not open or holds fewer bytes than its loader
	/// reads, where retail's fatal assert ends the program; the assert is written to the error stream.
	/// </summary>
	/// <param name="content">The shell's volumes.</param>
	/// <param name="installRoot">The install, named in the assert.</param>
	/// <param name="build">The build the install runs, whose lengths and layout the files are read by.</param>
	public static Es1ShellTuning? Load(GameContent content, string installRoot, Es1Build build) {
		var read = new Dictionary<string, byte[]>();
		foreach (var (name, length) in Files(build)) {
			if (content.Read("bnd", name) is not { } bytes) {
				Console.Error.WriteLine($"bnd\\{name} does not open in {installRoot} (util\\ovl.cpp line 0x15 asserts here).");
				return null;
			}

			if (bytes.Length < length) {
				Console.Error.WriteLine($"bnd\\{name} in {installRoot} holds {bytes.Length} of the {length} bytes its loader reads (util\\ovl.cpp line 0x17 asserts here).");
				return null;
			}

			read[name] = bytes;
		}

		var shellMap = new Es1ShellMapBnd(read["SHELLMAP.BND"], build.IsExpansion);
		if (build.IsExpansion) {
			return new Es1ShellTuning {
				MapNumbers = Es1MapNumbers.Expansion, ShellMapBnd = shellMap, MouseQueueSize = ExpansionMouseQueueSize,
			};
		}

		return new Es1ShellTuning {
			MapNumbers = Es1MapNumbers.Of(new Es1MapBnd(read["MAP.BND"])),
			ShellMapBnd = shellMap,
			CtlAlertBnd = new Es1CtlAlertBnd(read["CTL_ALRT.BND"]),
			MouseQueueSize = new Es1CtlMgrBnd(read["CTL_MGR.BND"]).QueueSize,
		};
	}
}

/// <summary>
/// The war map's base class's constants, which the base game's shell reads from <c>MAP.BND</c> and the expansion's has in
/// its code (docs/es1/formats/bnd-notes.md#bndmapbnd-and-bndshellmapbnd).
/// </summary>
/// <param name="PanStepHigh"><inheritdoc cref="Es1MapBnd.PanStepHigh" path="/summary"/></param>
/// <param name="PanStepLow"><inheritdoc cref="Es1MapBnd.PanStepLow" path="/summary"/></param>
/// <param name="PanLimit">The bound of the camera's position on either axis, either side of 0.</param>
/// <param name="ZoomStep">The altitude's step.</param>
/// <param name="AltitudeLow"><inheritdoc cref="Es1MapBnd.AltitudeLow" path="/summary"/></param>
/// <param name="AltitudeHigh"><inheritdoc cref="Es1MapBnd.AltitudeHigh" path="/summary"/></param>
/// <param name="StartAltitude">The altitude a map starts at.</param>
public sealed record Es1MapNumbers(int PanStepHigh, int PanStepLow, int PanLimit, int ZoomStep, int AltitudeLow, int AltitudeHigh,
		int StartAltitude) {
	/// <summary>The expansion's, constants of its code (docs/es1/formats/bnd-notes.md#the-expansions-shell).</summary>
	public static Es1MapNumbers Expansion { get; } = new(100_000, 5_000, 5_000_000, 50_000, 50_000, 1_000_000, 200_000);

	/// <summary>The base game's, from the file.</summary>
	/// <param name="bnd"><c>MAP.BND</c>.</param>
	public static Es1MapNumbers Of(Es1MapBnd bnd) =>
		new(bnd.PanStepHigh, bnd.PanStepLow, bnd.PanLimit, bnd.ZoomStep, bnd.AltitudeLow, bnd.AltitudeHigh, bnd.StartAltitude);
}
