using HercWorks.Core.Data.File.Cfg;
using Herculan.Engine.Content;
using Herculan.Es1.Input;
using Herculan.Es1.Install;
using Xunit;

namespace Herculan.Engine.Tests;

/// <summary>
/// The edits of a player's <c>keyjoy.cfg</c>, which must keep its comments and other switches, and the Expansion Pack
/// installer keeping the player's files.
/// </summary>
public class KeyjoyEditTests : IDisposable {
	private const string BaseFile = "TILT = DEFAULT\r\n   # REVERSE: down\r\n\r\nBACKTURN = DEFAULT\r\n   # BACKTURN = REVERSE\r\n\r\nMISSILE = REVERSE\r\n";
	private const string ExpansionFile = "TILT = DEFAULT\r\n   # note\r\nBACKTURN = DEFAULT\r\nMISSILE = DEFAULT\r\nPEDALS = DEFAULT\r\n";

	private readonly string _root = Directory.CreateTempSubdirectory("herculan-keyjoy").FullName;

	public void Dispose() => Directory.Delete(_root, recursive: true);

	[Fact]
	public void Es1EditChangesOnlyTheValue() {
		string reversed = Es1KeyjoyConfig.WithBackturn(BaseFile, reversed: true, expansion: false);

		Assert.Equal(BaseFile.Replace("BACKTURN = DEFAULT", "BACKTURN = REVERSE"), reversed);
		Assert.Equal(BaseFile, Es1KeyjoyConfig.WithBackturn(reversed, reversed: false, expansion: false));
	}

	[Theory]
	[InlineData("")]
	[InlineData("TILT = REVERSE\r\n#")]
	[InlineData("REVERSE\r\nBACKTURN = DEFAULT")]
	public void Es1EditAddsAKeyTheReadDoesNotReach(string text) =>
		Assert.True(Es1KeyjoyConfig.Parse(Es1KeyjoyConfig.WithBackturn(text, reversed: true, expansion: false)).BackturnReversed);

	[Theory]
	[InlineData("[Keyjoy]\r\nTilt = Reverse\r\nBackturn = Default ; mine\r\n;; Backturn = x\r\n", "[Keyjoy]\r\nTilt = Reverse\r\nBackturn = Reverse ; mine\r\n;; Backturn = x\r\n")]
	[InlineData("[Other]\r\nBackturn = 1\r\n[Keyjoy]\r\nTilt = Reverse", "[Other]\r\nBackturn = 1\r\n[Keyjoy]\r\nBackturn = Reverse\r\nTilt = Reverse")]
	[InlineData("[Keyjoy]\r\nBackturn =\r\n", "[Keyjoy]\r\nBackturn = Reverse\r\n")]
	[InlineData("", "[Keyjoy]\r\nBackturn = Reverse\r\n")]
	public void Es2EditChangesOnlyTheValue(string text, string expected) => Assert.Equal(expected, Keyjoy.WithBackturn(text, reversed: true));

	[Fact]
	public void ExpansionInstallTakesItsFileOverAnUntouchedOne() => Assert.Equal(ExpansionFile, InstallOver(BaseFile));

	[Fact]
	public void ExpansionInstallCarriesReversedSwitchesOver() => Assert.Equal(
		ExpansionFile.Replace("BACKTURN = DEFAULT", "BACKTURN = REVERSE"),
		InstallOver(BaseFile.Replace("BACKTURN = DEFAULT", "BACKTURN = REVERSE")));

	[Fact]
	public void ExpansionInstallOverItselfKeepsTheFileAndTheCareers() {
		string players = ExpansionFile.Replace("PEDALS = DEFAULT", "PEDALS = REVERSE");
		Put("game", @"BAR\NAMES.LOG", "careers");

		Assert.Equal(players, InstallOver(players));
		Assert.Equal("careers", File.ReadAllText(Path.Combine(_root, "game", "BAR", "NAMES.LOG")));
	}

	// A minimum install's worth of a disc, installed over a game holding a keyjoy.cfg; the file it leaves.
	private string InstallOver(string keyjoy) {
		foreach (string file in new[] { Es1ExpansionInstaller.ScriptPath, @"VOL\PZONES1.VOL", @"SOS\DRUM32.DIG", @"STUFF\M1", @"TAPES\DEMO1.TAP", @"BAR\NAMES.LOG" }) {
			Put("disc", file, "");
		}

		Put("disc", @"DATA\KEYJOY.CFG", ExpansionFile);
		Put("game", Es1ExpansionInstaller.GameArchivePath, "");
		Put("game", @"DATA\KEYJOY.CFG", keyjoy);
		using var disc = GameDisc.OpenFolder(Path.Combine(_root, "disc"));
		Es1ExpansionInstaller.Identify(disc)!.Install(Path.Combine(_root, "game"));
		Assert.True(File.Exists(Path.Combine(_root, "game", "BAR", "NAMES.LOG")));
		return File.ReadAllText(Path.Combine(_root, "game", "DATA", "KEYJOY.CFG"));
	}

	private void Put(string folder, string path, string text) {
		string file = Path.Combine([_root, folder, .. path.Split('\\')]);
		Directory.CreateDirectory(Path.GetDirectoryName(file)!);
		File.WriteAllText(file, text);
	}
}
