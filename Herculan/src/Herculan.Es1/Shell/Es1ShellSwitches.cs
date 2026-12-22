using Herculan.Engine.Content;
using Herculan.Es1.Install;

namespace Herculan.Es1.Shell;

/// <summary>
/// The switches <c>Shell_ParseCommandLine</c> (<c>ES1GO 0001272d</c>) reads (docs/es1/shell/startup.md#the-command-line):
/// <c>-A</c>, <c>-C</c>, <c>-M</c>, <c>-S</c> and <c>-X</c>, each also written with <c>/</c> and in either case. The
/// expansion's twin (<c>ES1XGO 00012e1c</c>) adds <c>-F</c> and <c>-G</c>, taken the same way
/// (docs/es1/shell/startup.md#the-expansions-switches).
///
/// <para><b>This engine's own:</b> <c>-eggplant</c> is read but not required. Without it retail's shell prints its
/// message and ends, since it expects <c>ES.BAT</c> to have started it; this engine starts the shell itself, as ES2's host
/// runs VSHELL's turn without <c>ES.EXE</c>, so a run without it goes on.</para>
/// </summary>
public sealed class Es1ShellSwitches {
	/// <summary><c>-eggplant</c>, compared whole and case-sensitively, which only <c>-</c> introduces.</summary>
	public const string Eggplant = "-eggplant";

	/// <summary>Whether <c>-eggplant</c> was given.</summary>
	public bool EggplantGiven { get; private set; }

	/// <summary><c>Shell_PlayIntro</c> (<c>0007fd0a</c>), 1 in the image; <c>-A</c> clears it.</summary>
	public bool PlayIntro { get; private set; } = true;

	/// <summary><c>Shell_AltDriveAllowed</c> (<c>0007fd0b</c>), which <c>-C</c> sets, so that <c>ALT_DRIVE</c> is honored.</summary>
	public bool AltDriveAllowed { get; private set; }

	/// <summary>
	/// The expansion's drive letter, the string at <c>ES1XGO 0007658a</c>, which <c>-C</c> sets to what follows it, the
	/// letter its launcher appends; null while that is empty, as it always is in the base game's shell. The film player's
	/// alone (<see cref="Es1ShellFilm"/>).
	/// </summary>
	public char? CdDrive { get; private set; }

	/// <summary><c>Shell_MSwitchGiven</c> (<c>0007fd04</c>), which <c>-M</c> sets; startup.md's Open has no reader of it.</summary>
	public bool MSwitchGiven { get; private set; }

	/// <summary>
	/// <c>-S</c>: <c>Shell_MusicOption</c> (<c>0007fcb8</c>) and <c>Shell_SoundOption</c> (<c>0007fcb9</c>) set to 1,
	/// which <c>Shell_LoadData</c> then overwrites with options 0 and 1 (<see cref="Es1ShellData.MusicOption"/>,
	/// <see cref="Es1ShellData.SoundOption"/>).
	/// </summary>
	public bool SoundSwitch { get; private set; }

	/// <summary><c>Shell_DebugMode</c> (<c>0007fd08</c>), which <c>-X</c> sets.</summary>
	public bool DebugMode { get; private set; }

	/// <summary>
	/// The expansion's <c>Shell_Language</c> (<c>ES1XGO 00077c44</c>), 0, English, in the image; <c>-F</c> sets 1,
	/// French, and <c>-G</c> 2, German. Always English in the base game's shell, which has no such switch.
	/// </summary>
	public GameLanguage Language { get; private set; } = GameLanguage.English;

	/// <summary>
	/// <c>Shell_ParseCommandLine</c> on the arguments after the program's path, which retail
	/// does not look at: from the last to the first, an argument opening with <c>/</c> or <c>-</c> is <c>-eggplant</c> when
	/// it is that exactly, and is otherwise looked up by its second character, upper-cased, among the five dwords at
	/// <c>0007e76c</c>; an argument matching none is passed over.
	/// </summary>
	/// <param name="arguments">The arguments after the program's path.</param>
	/// <param name="build">The build the install runs, whose shell alone takes <c>-F</c> and <c>-G</c>.</param>
	public static Es1ShellSwitches Parse(IReadOnlyList<string> arguments, Es1Build build) {
		var switches = new Es1ShellSwitches();
		for (int i = arguments.Count - 1; i >= 0; i--) {
			string argument = arguments[i];
			if (argument.Length == 0 || (argument[0] != '/' && argument[0] != '-')) {
				continue;
			}

			if (argument == Eggplant) {
				switches.EggplantGiven = true;
			}

			// The second character is the string's NUL for a lone "-", which matches no switch.
			char letter = argument.Length > 1 ? char.ToUpperInvariant(argument[1]) : '\0';
			switch (letter) {
				case 'A':
					switches.PlayIntro = false;
					break;
				case 'C':
					switches.AltDriveAllowed = true;
					if (build.IsExpansion) {
						// A later -C on the line is read first, and an earlier one's copy, empty or not, replaces it. The buffer
						// holds one character, all the launcher sends; what a longer argument overruns is not reproduced.
						switches.CdDrive = argument.Length > 2 ? argument[2] : null;
					}

					break;
				case 'M':
					switches.MSwitchGiven = true;
					break;
				case 'S':
					switches.SoundSwitch = true;
					break;
				case 'X':
					switches.DebugMode = true;
					break;
				case 'F' when build.IsExpansion:
					switches.Language = GameLanguage.French;
					break;
				case 'G' when build.IsExpansion:
					switches.Language = GameLanguage.German;
					break;
			}
		}

		return switches;
	}
}
