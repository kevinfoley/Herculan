using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Es2.Content;

namespace Herculan.Es2.Shell;

/// <summary>
/// The missions the shell's Custom Missions window offers (<see cref="CustomMissionStore"/>), and playing one of them. The
/// window, the bundle and this whole path are this engine's: retail plays a mission only through a career.
///
/// <para>An included mission is also found by name where the archives and the install have none of that name
/// (<see cref="FindIncluded"/>), so the mission editor opens it, and Play and the game's command line play it, as they
/// do an archive mission; a mission the editor saves under its name goes into the install and is found first.</para>
///
/// <para>A mission plays as the mission editor's Play plays one, on its own theater and time of day
/// (<see cref="MissionFileLaunch.Write(GameContent, string, string, string, bool, out string?)"/> with its own world): a
/// loose one by its name, read through the shell's mount as any mission is, so one that takes a career mission's name
/// plays as that career mission, on its stage's theater; and a bundle from the bytes it holds, read
/// again as it is played, loaded as a mission <c>gam\career.dat</c> does not list
/// (<see cref="MissionFileLaunch.WriteHeld"/>). A bundle's text is the shell language's, else English, else the first
/// it holds. Its own zone, like a loose mission's, is written into the handoff, which the simulator reads it from.</para>
/// </summary>
/// <param name="installRoot">The install's root.</param>
public sealed class CustomMissions(string installRoot) : CustomMissionStore(installRoot, MissionFileLaunch.MissionFolder,
		CustomMissions.TextExtensions, CustomMissions.IncludedFolder) {
	/// <summary>The extensions a mission's text takes, one per language the shell runs in.</summary>
	public static IReadOnlyList<string> TextExtensions { get; } =
		Enum.GetValues<GameLanguage>().Select(ShellCareerMissions.MissionTextExtension).Distinct().ToList();

	/// <summary>The folder beside the executable that holds the mission bundles HERCULAN comes with.</summary>
	public static string IncludedFolder => Path.Combine(AppContext.BaseDirectory, "Missions");

	/// <summary>The names of the missions HERCULAN comes with, as their bundles name them; those that do not read are left out.</summary>
	public static IReadOnlyList<string> IncludedNames() =>
		Bundles(IncludedFolder).Select(path => ReadBundle(path)?.Name).OfType<string>().ToList();

	/// <summary>The bundle HERCULAN comes with of a mission's name, or null.</summary>
	/// <param name="name">The mission's name (no extension, any case).</param>
	public static MissionBundle? FindIncluded(string name) =>
		Bundles(IncludedFolder).Select(path => ReadBundle(path))
			.FirstOrDefault(bundle => bundle != null && bundle.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

	/// <summary>
	/// What a mission's about file says, from the install's saved files when it has them, else from the
	/// bundle HERCULAN comes with of that name; null with neither.
	/// </summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name.</param>
	public static MissionAbout? About(string installRoot, string name) =>
		SavedMissions.Exists(installRoot, name) ? SavedMissions.ReadAbout(installRoot, name) : FindIncluded(name)?.About;

	/// <summary>
	/// A mission's own zone, from the install's saved files when it has them
	/// (<see cref="SavedMissions.ReadZone"/>, which gives a reason when they do not read), else
	/// from the bundle HERCULAN comes with of that name; null without one.
	/// </summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name.</param>
	/// <param name="failure">The reason the saved files do not read, else null.</param>
	public static ZoneFiles? Zone(string installRoot, string name, out string? failure) {
		failure = null;
		return SavedMissions.Exists(installRoot, name) ? SavedMissions.ReadZone(installRoot, name, out failure) : FindIncluded(name)?.Zone;
	}

	/// <inheritdoc/>
	/// <remarks>
	/// ES2's reader also reads some of ES1's missions, as nonsense. ES1's reader refuses every one of ES2's retail missions, so
	/// it is asked first.
	/// </remarks>
	protected override string? WhyNotMission(byte[] msn) =>
		Reads(() => new Es1MissionFileTransformer().Parse(msn)) ? "It is a mission for Metaltech: Earthsiege."
		: new MissionFileTransformer().Parse(msn) == null ? "The mission file is empty." : null;

	/// <summary>Why a loose mission's own zone cannot be played, when it has one.</summary>
	/// <param name="name">The mission's name.</param>
	protected override string? WhyNotLoose(string name) {
		SavedMissions.ReadZone(InstallRoot, name, out string? failure);
		return failure;
	}

	/// <summary>The header and heightmap of the mission's own zone.</summary>
	protected override IReadOnlyList<string> OtherExtensions => [ZoneFiles.HeaderExtension, ZoneFiles.HeightmapExtension];

	/// <summary>
	/// Writes the handoff for a mission into a directory, on the mission's own theater and
	/// time of day, and returns its <c>script.dat</c>, or null with the reason.
	/// A mission's file is anyone's, so a load it trips up is a failure to report, not the shell's crash.
	/// </summary>
	/// <param name="shellContent">VSHELL's mount of the install.</param>
	/// <param name="mission">The mission.</param>
	/// <param name="directory">The folder the handoff is written into.</param>
	/// <param name="failure">The reason the handoff cannot be written, else null.</param>
	public string? WriteHandoff(GameContent shellContent, CustomMission mission, string directory, out string? failure) {
		try {
			Directory.CreateDirectory(directory);
			MissionFileLaunch.ClearHandoff(directory);
			if (mission.Form == CustomMissionForm.Loose) {
				return MissionFileLaunch.Write(shellContent, InstallRoot, mission.Name, directory, ownWorld: true, out failure);
			}

			if (ReadPlayable(mission, out failure) is not { } bundle) {
				return null;
			}

			return MissionFileLaunch.WriteHeld(shellContent, InstallRoot, bundle.Name, bundle.Msn, Text(bundle, shellContent.Language),
				bundle.Zone, directory, ownWorld: true, out failure);
		} catch (Exception ex) when (IsLoadFailure(ex)) {
			failure = ex.Message;
			return null;
		}
	}

	/// <summary>The text the shell running in a language reads from a bundle: its language's, else English, else the first held.</summary>
	/// <param name="bundle">The bundle.</param>
	/// <param name="language">The shell's language.</param>
	public static byte[]? Text(MissionBundle bundle, GameLanguage language) =>
		bundle.Text(ShellCareerMissions.MissionTextExtension(language))
		?? bundle.Text(ShellCareerMissions.MissionTextExtension(GameLanguage.English))
		?? bundle.TextExtensions.Select(bundle.Text).FirstOrDefault();

	private static MissionBundle? ReadBundle(string path) => MissionBundle.Read(path, TextExtensions, out _);
}
