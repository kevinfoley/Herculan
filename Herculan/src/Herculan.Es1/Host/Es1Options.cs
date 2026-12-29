using Herculan.Engine.Games;
using Herculan.Es1.World;

namespace Herculan.Es1.Host;

/// <summary>
/// The flags only a Metaltech: Earthsiege install takes (<see cref="IGameModule.TryParseOption"/>).
/// docs/herculan/herculan-command-line.md describes every flag.
/// </summary>
public sealed class Es1Options {
	/// <summary>The flag that runs the simulator on the install's <c>data\</c> files without the shell.</summary>
	public const string SimulatorFlag = "--sim";

	/// <summary>The first of these flags given (<see cref="IGameModule.FirstOwnOption"/>).</summary>
	public string? FirstOwnOption { get; private set; }

	/// <summary>Whether <c>--theater</c> or <c>--world</c> was given, which stage the simulator.</summary>
	public bool Staged { get; set; }

	/// <summary>Whether <see cref="SimulatorFlag"/> was given.</summary>
	public bool Simulator { get; set; }

	/// <summary>
	/// The arguments handed to <c>ESCD.EXE</c>'s launcher, in their order on the command line, which it hands on to the
	/// shell and the simulator (<c>Es1Launcher</c>).
	/// </summary>
	public List<string> ShellArguments { get; } = [];

	/// <summary>
	/// Whether the argument is a switch the shell (docs/es1/shell/startup.md#the-command-line) or the simulator
	/// (docs/es1/simulation/main-loop.md#the-command-line) reads, since <c>ESCD.EXE</c> hands its command line to both:
	/// <c>-</c> and its letter, with a value only after the letters that take one, or <c>/</c> and one of the shell's letters.
	/// Retail reads the letter and passes over the rest of the argument; the host refuses the rest, so that an option of its
	/// own typed with one dash (<c>-mission</c>) is an error and not a switch.
	/// </summary>
	/// <param name="argument">The command-line argument.</param>
	public static bool IsRetailSwitch(string argument) {
		if (argument is "-eggplant" or "-EGGPLANT") {
			return true;
		}

		if (argument.Length < 2 || argument[0] is not ('-' or '/')) {
			return false;
		}

		char letter = argument[1];
		if (argument.Length == 2) {
			return ShellLetters.Contains(char.ToUpperInvariant(letter)) || (argument[0] == '-' && SimulatorLetters.Contains(letter));
		}

		string value = argument[2..];
		return argument[0] == '-' && letter switch {
			// The simulator's chassis or tape, by name.
			'C' or 'p' or 'r' => true,
			// The expansion's shell takes the CD drive's letter.
			'c' => value.Length == 1,
			't' or 'V' or 'W' or 'T' => int.TryParse(value, out _),
			'v' => value is "1" or "2",
			_ => false,
		};
	}

	// GO.EXE's letters, which it reads in either case; F and G are the expansion's.
	private const string ShellLetters = "ACMSXFG";

	// DBSIM.EXE's letters, read as they stand; v and b are the expansion's.
	private const string SimulatorLetters = "BDSmCsPtVWTprdlvb";

	public int? Theater { get; set; }
	public int? WorldVariant { get; set; }
	public int? WorldDetail { get; set; }

	/// <summary>The header words the flags override, null for each one not given.</summary>
	public Es1HeaderOverrides ToOverrides() => new(Theater, WorldVariant, WorldDetail);

	/// <summary>
	/// Whether a launch with these flags and the common options' runs the simulator rather than the launcher: a named
	/// mission, a tape to play, record or demo, <c>--mission</c>, or <see cref="SimulatorFlag"/>.
	/// </summary>
	/// <param name="common">The options common to every game.</param>
	public bool RunsSimulator(CommonOptions common) =>
		common.RunMission || common.RecordTape != null || Simulator;

	/// <summary>Takes the flag at <c>args[i]</c> when it is one of these (<see cref="IGameModule.TryParseOption"/>).</summary>
	public bool TryParse(string[] args, ref int i, List<string> errors) {
		string flag = args[i];
		if (flag == "--theater") {
			// Header word 0, the theater, over the one data\script.dat holds, which a single mission's load draws
			// (docs/es1/formats/msn-mission-file.md#header-patches). An engine aid.
			if (OptionValues.TryReadInt(args, ref i, 0, Es1Theater.Names.Count - 1, errors, out int theater)) {
				Theater = theater;
			}
			Staged = true;
		} else if (flag == "--world") {
			// Header words 9 and 8, which pick the theater's palette and world file
			// (docs/es1/formats/wld-world.md#which-file), over the ones data\script.dat holds. An engine aid.
			if (OptionValues.TryReadInt(args, ref i, 0, Es1Theater.WorldVariants - 1, errors, out int variant)
					&& OptionValues.TryReadInt(args, ref i, 0, Es1Theater.WorldDetails - 1, errors, out int detail, "--world")) {
				WorldVariant = variant;
				WorldDetail = detail;
			}
			Staged = true;
		} else if (flag == SimulatorFlag) {
			// The simulator on the install's data\ files, as DBSIM.EXE runs on what the shell left there, without the
			// shell, which a bare run opens: --mission, and the choice of this game when no install is named. An engine aid.
			Simulator = true;
		} else if (IsRetailSwitch(flag)) {
			// One of retail's own switches, the launcher's command line, which it hands on to the shell
			// (Es1ShellSwitches) and the simulator (Es1Launcher).
			ShellArguments.Add(flag);
		} else {
			return false;
		}

		FirstOwnOption ??= flag;
		return true;
	}

	/// <summary>What the flags cannot do together, once parsing ends (<see cref="IGameModule.CheckOptions"/>).</summary>
	public void Check(CommonOptions common, List<string> errors) {
		bool simulator = RunsSimulator(common);
		if (Staged && !simulator) {
			errors.Add($"--theater and --world stage the simulator: add --mission or {SimulatorFlag}, or name a mission.");
		}
		if (simulator && ShellArguments.Count > 0) {
			errors.Add($"{ShellArguments[0]} is a switch of GO.EXE's shell, which does not run with the simulator.");
		}
	}

	/// <summary>
	/// The common option this game does not support, and why (<see cref="IGameModule.UnsupportedOption"/>):
	/// <c>--screenshot</c> with the simulator, which has no capture (<see cref="Es1MissionHost"/>), so the run would wait for
	/// somebody to close it.
	/// </summary>
	/// <param name="common">The options common to every game.</param>
	public string? Unsupported(CommonOptions common) => common.ScreenshotPath != null && RunsSimulator(common)
		? "--screenshot captures the front end alone in Metaltech: Earthsiege, and not a mission."
		: null;

	/// <summary>Metaltech: Earthsiege's section of <c>--help</c> (<see cref="IGameModule.Usage"/>).</summary>
	public const string Usage = """
		Metaltech: Earthsiege (an install holding GO.EXE runs ESCD.EXE's loop of its shell and simulator, or with a
		named <mission> loads it as a single mission into DATA and runs the simulator alone; an install of it refuses
		Earthsiege 2's options, and --screenshot with a mission)
		  --sim                       --mission, and runs this game when no install is named
		  -A  -C  -M  -S  -X          ESCD.EXE's command line, handed on to its shell and simulator
		  --theater <0-5>             header word 0: desert, temper, ice, urban, waste, ruins, over DATA\script.dat's
		  --world <0-2> <0-1>         header words 9 and 8, the palette and world file, over DATA\script.dat's
		""";
}
