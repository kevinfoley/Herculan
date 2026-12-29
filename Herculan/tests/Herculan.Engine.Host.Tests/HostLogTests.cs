using Xunit;

namespace Herculan.Engine.Host.Tests;

public class HostLogTests {
	private readonly string _folder = TestFolders.Create();
	private readonly string _legacy = TestFolders.Create();

	private string Current => Path.Combine(_folder, "herculan.log");

	private string[] Archives => Directory.GetFiles(_folder, "herculan-*.log");

	private string Run(string text) {
		using var log = HostLog.OpenLog(_folder, _legacy, out string? path);
		log!.Write(text);
		return path!;
	}

	[Fact]
	public void EachRunArchivesTheOneBefore() {
		Assert.Equal(Current, Run("first"));
		Assert.Equal(Current, Run("second"));
		Assert.Equal("second", File.ReadAllText(Current));
		Assert.Equal("first", File.ReadAllText(Assert.Single(Archives)));
	}

	[Fact]
	public void ACopyStartedWhileTheLogIsInUseWritesOneOfItsOwn() {
		// Elsewhere an open file can be renamed, so the first copy's log is archived under it instead.
		if (!OperatingSystem.IsWindows()) {
			return;
		}

		using (var first = HostLog.OpenLog(_folder, _legacy, out string? firstPath)) {
			Assert.Equal(Current, firstPath);
			string second = Run("second");
			string third = Run("third");
			first!.Write("first");
			Assert.Equal(new[] { second, third }.Order(), Archives.Order());
			Assert.Equal("second", File.ReadAllText(second));
			Assert.Equal("third", File.ReadAllText(third));
		}

		Assert.Equal("first", File.ReadAllText(Current));
	}

	[Fact]
	public void OnlyTheNewestRunsAreKept() {
		for (int day = 1; day <= HostLog.KeptRuns + 3; day++) {
			File.WriteAllText(Path.Combine(_folder, $"herculan-2020-01-{day:00}-120000.log"), "");
		}

		Run("");
		Assert.Equal(HostLog.KeptRuns, Archives.Length);
		Assert.DoesNotContain(Archives, path => path.Contains("2020-01-03"));
		Assert.Contains(Archives, path => path.Contains("2020-01-04"));
	}

	[Fact]
	public void OlderBuildsLogsAreMovedIn() {
		File.WriteAllText(Path.Combine(_legacy, "herculan.log"), "last");
		File.WriteAllText(Path.Combine(_legacy, "herculan.previous.log"), "previous");
		File.WriteAllText(Path.Combine(_legacy, "herculan-2020-01-01-120000.log"), "archived");
		Run("");
		Assert.Empty(Directory.GetFiles(_legacy));
		Assert.Equal(["archived", "last", "previous"], Archives.Select(File.ReadAllText).Order());
	}
}
