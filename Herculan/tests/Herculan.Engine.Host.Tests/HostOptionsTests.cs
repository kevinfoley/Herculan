using Herculan.Engine.Games;
using Herculan.Es1.Host;
using Herculan.Es2.Host;
using HercWorks.Core.Io.Transform;
using Xunit;

namespace Herculan.Engine.Host.Tests;

// The command line as docs/herculan/herculan-command-line.md describes it, parsed with both games' real modules, since each
// flag the host does not know goes to them in turn.
public class HostOptionsTests {
	private readonly List<string> _errors = [];

	// The modules hold what they parsed, so each parse has its own.
	private HostOptions Parse(params string[] args) {
		IReadOnlyList<IGameModule> games = [new Es2GameModule((_, _, _) => throw new InvalidOperationException()), new Es1GameModule()];
		return HostOptions.Parse(args, games, _errors);
	}

	// ES1 takes GO.EXE's single-dash switches, so a host option typed with one dash could be read as one of them.
	[Theory]
	[InlineData("--bogus")]
	[InlineData("-bogus")]
	[InlineData("-mission")]
	[InlineData("-demo")]
	[InlineData("--Mission")]
	public void AnUnknownOptionIsAnErrorAndNotAnInstall(string option) {
		var options = Parse(option);
		Assert.Contains(option, Assert.Single(_errors));
		Assert.Null(options.InstallPath);
		Assert.False(options.Common.RunMission);
	}

	[Theory]
	[InlineData("-A")]
	[InlineData("/x")]
	[InlineData("-pdemo1")]
	[InlineData("-eggplant")]
	public void ARetailSwitchIsEarthsiege1s(string option) {
		var options = Parse(option);
		Assert.Empty(_errors);
		Assert.Equal(RetailGame.Earthsiege1, options.FlaggedGame?.Identity.Game);
	}

	[Fact]
	public void EveryProblemIsReported() {
		Parse("--bogus", "--mfd", "9", "install", "mission", "extra");
		Assert.Equal(3, _errors.Count);
	}

	[Fact]
	public void AnOptionIsNotAnotherOnesValue() {
		var options = Parse("--screenshot", "--no-sound");
		Assert.Contains("--screenshot", Assert.Single(_errors));
		Assert.Null(options.Common.ScreenshotPath);
		Assert.True(options.Common.SilentAudio);
	}

	[Fact]
	public void AGamesOwnOptionPicksThatGame() {
		Assert.Equal(RetailGame.Earthsiege2, Parse("--mfd", "2").FlaggedGame?.Identity.Game);
		Assert.Equal(RetailGame.Earthsiege1, Parse("--sim").FlaggedGame?.Identity.Game);
		Assert.Null(Parse("--no-sound", "--mission").FlaggedGame);
		Assert.Empty(_errors);
	}

	[Fact]
	public void OptionsOfTwoGamesAreAnError() {
		var options = Parse("--mfd", "2", "--sim");
		string error = Assert.Single(_errors);
		Assert.Contains("--mfd", error);
		Assert.Contains("--sim", error);
		Assert.Null(options.FlaggedGame);
	}

	[Theory]
	[InlineData("--mission")]
	[InlineData("--demo")]
	[InlineData("--play", "tape")]
	[InlineData("install", "SM_SCR01")]
	public void AMissionIsFlownInPlaceOfTheFrontEnd(params string[] args) {
		Assert.True(Parse(args).Common.RunMission);
		Assert.Empty(_errors);
	}

	// ES1's --theater stages the simulator and GO.EXE's switches are the shell's, so which of them --mission allows shows
	// that ES1 runs the simulator for it.
	[Fact]
	public void MissionRunsEarthsiege1sSimulator() {
		Parse("--mission", "--theater", "2");
		Assert.Empty(_errors);

		Parse("--theater", "2");
		Assert.Contains("--theater", Assert.Single(_errors));
		_errors.Clear();

		Parse("--mission", "-A");
		Assert.Contains("-A", Assert.Single(_errors));
	}

	[Theory]
	[InlineData("--record", "a", "--play", "b")]
	[InlineData("--record", "a", "--demo")]
	[InlineData("--shell-tab", "2", "--mission")]
	[InlineData("--ask-install", "--screenshot", "a.png")]
	public void OptionsThatCannotBeCombinedAreAnError(params string[] args) {
		Parse(args);
		Assert.Single(_errors);
	}

	[Fact]
	public void AskInstallTakesAScreenshotOfANamedInstall() {
		Parse("install", "--ask-install", "--screenshot", "a.png");
		Assert.Empty(_errors);
	}

	[Fact]
	public void HelpEndsParsing() {
		Assert.True(Parse("--help", "--bogus").ShowHelp);
		Assert.Empty(_errors);
	}
}
