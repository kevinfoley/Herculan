using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>
/// ES1's saves: the open mission's <c>.MSN</c> and text as loose files in the install (<see cref="Es1SavedMissions"/>). Its
/// check is <see cref="Es1MissionCheck"/>'s, worded as the "Problems" list words it (<see cref="Es1ProblemText"/>).
/// </summary>
/// <param name="installRoot">The install the missions are saved into.</param>
/// <param name="shellContent">The shell's volumes, which hold the archives' missions.</param>
/// <param name="expansion">Whether the install has the Expansion Pack.</param>
internal sealed class Es1MissionSaving(string installRoot, GameContent shellContent, bool expansion) : MissionSaving {
	// The open mission, which the saves are only reached with.
	private Es1EditorMission Current => (Es1EditorMission)Mission!;

	/// <inheritdoc/>
	protected override string NameRules =>
		$@"Saved into the install as {Es1MissionFiles.MissionFolder.ToUpperInvariant()}\<name>{Es1SavedMissions.MissionExtension}: "
		+ $"up to {LooseMissionFiles.MaxNameLength} letters, digits or _."
		+ (expansion ? " " + Es1BattleSets.NameNote : "")
		+ (expansion && Mission is Es1EditorMission { NeedsExpansion: true } ? " This mission needs the Expansion Pack to play." : "");

	/// <inheritdoc/>
	protected override string? WhyNotName(string name) => LooseMissionFiles.WhyNotName(name);

	/// <inheritdoc/>
	protected override bool InArchive(string name) =>
		shellContent.ReadArchived(Es1MissionFiles.MissionFolder, name + Es1SavedMissions.MissionExtension) != null;

	/// <summary>Never: HERCULAN comes with no ES1 missions.</summary>
	/// <param name="name"><inheritdoc cref="MissionSaving.Included" path="/param[@name='name']/node()"/></param>
	protected override bool Included(string name) => false;

	/// <inheritdoc/>
	public override bool HasSaved(string name) => Es1SavedMissions.Exists(installRoot, name);

	/// <inheritdoc/>
	protected override IReadOnlyList<string> FilesOf(string name) => [
		Relative(Es1SavedMissions.MissionPath(installRoot, name)),
		.. Languages.Select(language => Relative(Es1SavedMissions.TextPath(installRoot, name, language))),
	];

	// The languages the open mission has a text in.
	private IEnumerable<Es1TextLanguage> Languages => Enum.GetValues<Es1TextLanguage>().Where(language => Current.Source.TextIn(language) != null);

	/// <inheritdoc/>
	protected override string BackupOf(string name) =>
		Path.GetFileName(Es1SavedMissions.MissionPath(installRoot, name)) + LooseMissionFiles.BackupExtension;

	/// <inheritdoc/>
	protected override IReadOnlyList<string> Check() => Current.Problems();

	/// <inheritdoc/>
	protected override IReadOnlyList<string> Write(string name) {
		var document = Current.Source;
		byte[] msn = new Es1MissionFileTransformer().Write(document.Mission)
			?? throw new InvalidOperationException("Couldn't write the mission file.");
		var texts = Languages.ToDictionary(language => language, language => new Es1MissionTextTransformer().Write(document.TextIn(language)!)
			?? throw new InvalidOperationException("Couldn't write the mission's text."));
		return Es1SavedMissions.Write(installRoot, name, msn, texts);
	}

	// A path in the install, as the game names it.
	private string Relative(string path) => Path.GetRelativePath(installRoot, path);
}
