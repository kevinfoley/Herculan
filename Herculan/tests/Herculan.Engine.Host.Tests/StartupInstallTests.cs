using Herculan.Engine.Games;
using Herculan.Engine.Install;
using Herculan.Engine.Localization;
using Herculan.Engine.Settings;
using HercWorks.Core.Io.Transform;
using Xunit;

namespace Herculan.Engine.Host.Tests;

// Which install a launch runs, on folders made here and games whose prompts are answered here. The saved game and the
// remembered installs are files in the folder TestFolders redirects the settings to.
public class StartupInstallTests : IDisposable {
	private readonly FakeGame _es2 = new(RetailGame.Earthsiege2, "--two");
	private readonly FakeGame _es1 = new(RetailGame.Earthsiege1, "--one");
	private readonly Queue<(GameIdentity? Game, bool DontAskAgain)> _choices = new();
	private IReadOnlyList<(GameIdentity Game, string? Found)> _offered = [];

	public void Dispose() => StartupGame.Save(null);

	private StartupInstall Startup(params string[] args) {
		IReadOnlyList<IGameModule> games = [_es2, _es1];
		var errors = new List<string>();
		var options = HostOptions.Parse(args, games, errors);
		Assert.Empty(errors);
		return new StartupInstall(games, options, new LocalizationTable(), "", (found, _) => {
			_offered = found;
			return _choices.Dequeue();
		});
	}

	private static string InstallOf(RetailGame game) {
		string root = TestFolders.Create();
		Directory.CreateDirectory(Path.Combine(root, "VOL"));
		if (game == RetailGame.Earthsiege1) {
			File.WriteAllText(Path.Combine(root, RetailGameDetector.Es1Marker), "");
		}

		return root;
	}

	// An install the search finds for the game: the one last used.
	private static string Installed(FakeGame game) {
		string root = InstallOf(game.Identity.Game);
		RetailInstalls.Remember(game.Identity, root);
		return root;
	}

	[Fact]
	public void ANamedInstallRunsWhicheverGameItHolds() {
		Installed(_es2);
		string named = InstallOf(RetailGame.Earthsiege1);
		Assert.Equal(named, Startup(named).Find());
		Assert.Equal([named], _es1.Prepared);
		Assert.Empty(_es2.Prepared);
	}

	[Fact]
	public void ANamedInstallIsNeverSwappedForAnother() {
		Installed(_es2);
		Assert.Null(Startup(TestFolders.Create()).Find());

		string refused = InstallOf(RetailGame.Earthsiege2);
		_es2.Refused = refused;
		Assert.Null(Startup(refused).Find());
		Assert.Empty(_es2.Prompts);
	}

	[Fact]
	public void AGamesOwnOptionGoesBeforeTheSavedGame() {
		string es2 = Installed(_es2);
		string es1 = Installed(_es1);
		StartupGame.Save(RetailGame.Earthsiege1);
		Assert.Equal(es1, Startup().Find());
		Assert.Equal(es2, Startup("--two").Find());
	}

	[Fact]
	public void AnUnwatchedRunTakesTheFirstGameAndAsksNothing() {
		_es2.Answers.Enqueue(InstallOf(RetailGame.Earthsiege2));
		Assert.Null(Startup("--screenshot", "a.png").Find());

		string found = Installed(_es2);
		_es2.CanPrepare = false;
		Assert.Equal(found, Startup("--screenshot", "a.png").Find());

		_es2.Refused = found;
		Assert.Null(Startup("--screenshot", "a.png").Find());
		Assert.Empty(_es2.Prompts);
	}

	[Fact]
	public void AskInstallSkipsTheSearch() {
		Installed(_es2);
		string picked = InstallOf(RetailGame.Earthsiege2);
		_es2.Answers.Enqueue(picked);
		Assert.Equal(picked, Startup("--two", "--ask-install").Find());
		Assert.Equal([(null, "install_prompt.quit")], _es2.Prompts);
	}

	[Fact]
	public void ARefusedInstallIsAskedAbout() {
		string refused = Installed(_es2);
		string picked = InstallOf(RetailGame.Earthsiege2);
		_es2.Refused = refused;
		_es2.Answers.Enqueue(picked);
		Assert.Equal(picked, Startup("--two").Find());
		Assert.Equal([(refused, "install_prompt.quit")], _es2.Prompts);
	}

	[Fact]
	public void GivingUpAPromptGoesBackToTheChooser() {
		string es2 = Installed(_es2);
		_choices.Enqueue((_es1.Identity, true));
		_es1.Answers.Enqueue(null);
		_choices.Enqueue((_es2.Identity, true));
		Assert.Equal(es2, Startup().Find());
		Assert.Equal([es2, null], _offered.Select(each => each.Found));
		Assert.Equal([(null, "install_prompt.back")], _es1.Prompts);
		Assert.Equal(RetailGame.Earthsiege2, StartupGame.Load());
	}

	[Fact]
	public void QuittingTheChooserSavesNoGame() {
		_choices.Enqueue((null, true));
		Assert.Null(Startup().Find());
		Assert.Null(StartupGame.Load());
	}

	[Fact]
	public void GivingUpWhatAnInstallNeedsRunsNothing() {
		string named = InstallOf(RetailGame.Earthsiege1);
		_es1.CanPrepare = false;
		Assert.Null(Startup(named).Find());
	}

	[Fact]
	public void ASwitchClosesTheWindowOnceAndOnlyForAPrompt() {
		int closed = 0;
		var startup = Startup();
		string es2 = Installed(_es2);
		Assert.Equal(es2, startup.ForSwitch(_es2, () => closed++));
		Assert.Equal(0, closed);

		// The game's install prompt opens, then the prompt for what the install needs.
		string picked = InstallOf(RetailGame.Earthsiege1);
		_es1.Answers.Enqueue(picked);
		_es1.PreparePrompts = true;
		Assert.Equal(picked, startup.ForSwitch(_es1, () => closed++));
		Assert.Equal(1, closed);
		Assert.Null(StartupGame.Load());
	}

	// A game whose install the search finds only once remembered, since no variable or folder has its names.
	private sealed class FakeGame : IGameModule {
		private readonly string _option;

		public FakeGame(RetailGame game, string option) {
			string name = "HOSTTEST" + Guid.NewGuid().ToString("N");
			_option = option;
			Identity = new GameIdentity(game, name, name, name, name + ".txt", name,
				(_, root) => root == Refused ? "refused" : null);
		}

		/// <summary>The install the game refuses; null for none.</summary>
		public string? Refused { get; set; }

		/// <summary>What each install prompt answers in turn.</summary>
		public Queue<string?> Answers { get; } = new();

		/// <summary>What each install prompt was opened with.</summary>
		public List<(string? Refused, string DismissKey)> Prompts { get; } = [];

		/// <summary>The installs prepared.</summary>
		public List<string> Prepared { get; } = [];

		/// <summary>Whether the player gives what the install needs.</summary>
		public bool CanPrepare { get; set; } = true;

		/// <summary>Whether preparing an install opens a prompt.</summary>
		public bool PreparePrompts { get; set; }

		public GameIdentity Identity { get; }
		public IReadOnlyList<A11ySettingDefinition<bool>> AccessibilitySettings => [];
		public string? FirstOwnOption { get; private set; }
		public string? ActiveInstall => null;
		public string Usage => "";

		public bool TryParseOption(string[] args, ref int i, List<string> errors) {
			if (args[i] != _option) {
				return false;
			}

			FirstOwnOption = _option;
			return true;
		}

		public void CheckOptions(CommonOptions options, List<string> errors) {
		}

		public string? UnsupportedOption(CommonOptions options) => null;

		public int? RunWithoutInstall() => null;

		public string? AskForInstall(LocalizationTable localization, string fontPath, string? refused, string dismissKey) {
			Prompts.Add((refused, dismissKey));
			return Answers.Dequeue();
		}

		public bool PrepareInstall(LocalizationTable localization, string fontPath, string installRoot, string dismissKey,
				Action? beforePrompt) {
			Prepared.Add(installRoot);
			if (PreparePrompts) {
				beforePrompt?.Invoke();
			}

			return CanPrepare;
		}

		public GameRunResult Run(GameRunContext context) => throw new NotSupportedException();
	}
}
