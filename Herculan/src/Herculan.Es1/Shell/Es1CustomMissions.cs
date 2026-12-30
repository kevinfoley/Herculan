using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Es1.Host;
using Herculan.Es1.Install;
using Herculan.Es1.Sim;
using Herculan.Es1.World;

namespace Herculan.Es1.Shell;

/// <summary>A mission loaded into the install's <c>data\</c>, ready for the simulator to run.</summary>
/// <param name="Name">The mission's name, which decides its Battleset (<see cref="Es1SingleMission.BattleSetOf"/>).</param>
/// <param name="World">The mission's own theater, time of day and visibility, which it is played with.</param>
public sealed record Es1LoadedMission(string Name, Es1HeaderOverrides World);

/// <summary>
/// The missions ES1's Custom Missions window offers (<see cref="CustomMissionStore"/>), and loading one of them. HERCULAN comes
/// with none for ES1. A mission plays as the mission editor's Play plays one: loaded as a single mission, in its own theater,
/// time of day and visibility. The load writes the files every single mission does, in the install's <c>data\</c> and career
/// folder.
/// </summary>
/// <param name="installRoot">The install's root.</param>
/// <param name="build">The build the install runs.</param>
public sealed class Es1CustomMissions(string installRoot, Es1Build build) : CustomMissionStore(installRoot, Es1MissionFiles.MissionFolder,
		TextExtensions, includedFolder: null) {
	/// <summary>The extensions a mission's text takes, one per language.</summary>
	public static IReadOnlyList<string> TextExtensions { get; } =
		Enum.GetValues<Es1TextLanguage>().Select(Es1SavedMissions.TextExtension).ToList();

	/// <inheritdoc/>
	protected override string? WhyNotMission(byte[] msn) {
		if (!Reads(() => new Es1MissionFileTransformer().Parse(msn)) && Reads(() => new MissionFileTransformer().Parse(msn))) {
			return "It is a mission for Earthsiege 2.";
		}

		if (new Es1MissionFileTransformer().Parse(msn) is not Es1MissionFile mission) {
			return "The mission file is empty.";
		}

		var layout = Es1MissionLayout.Build(mission);
		return !build.IsExpansion && Es1MissionCheck.ExpansionNeeds(layout, mission).Count > 0 ? "It needs the Expansion Pack."
			: !TheaterOf(layout).IsValidIn(build) ? "Its theater, time of day or visibility is not one the game has."
			: null;
	}

	/// <summary>Why a loose mission's own zone does not read, or null.</summary>
	/// <param name="name">The mission's name.</param>
	protected override string? WhyNotLoose(string name) {
		string path = Es1SavedMissions.ZonePath(InstallRoot, name);
		try {
			if (!File.Exists(path)) {
				return null;
			}

			Es1OwnZone.Read(File.ReadAllBytes(path), out string? failure);
			return failure == null ? null : $"{Path.GetFileName(path)}: {failure}";
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return ex.Message;
		}
	}

	/// <summary>The mission's own zone.</summary>
	protected override IReadOnlyList<string> OtherExtensions => [Es1OwnZone.Extension];

	/// <summary>Loads a mission for the simulator, or answers null with the reason it does not load.</summary>
	/// <param name="shell">The shell's content, whose language picks the text.</param>
	/// <param name="mission">The mission.</param>
	/// <param name="random">The shell's generator.</param>
	/// <param name="failure">The reason, else null.</param>
	public Es1LoadedMission? Load(GameContent shell, CustomMission mission, Es1ShellRandom random, out string? failure) {
		try {
			Es1MissionFile? file;
			byte[]? text;
			Es1ZoneDat? ownZone;
			if (mission.Form == CustomMissionForm.Loose) {
				file = Es1SingleMission.ReadMission(InstallRoot, shell, mission.Name, out ownZone, out failure);
				text = Es1SingleMission.ReadText(shell, mission.Name);
			} else {
				var bundle = ReadPlayable(mission, out failure);
				file = bundle == null ? null : new Es1MissionFileTransformer().Parse(bundle.Msn);
				text = bundle == null ? null : Text(bundle, shell.Language);
				ownZone = bundle?.Es1Zone;
			}

			return file != null && Es1SingleMission.StartHeld(InstallRoot, shell, mission.Name, file, ownZone, text, random, build, out failure) != null
				? new Es1LoadedMission(mission.Name, WorldOf(file))
				: null;
		} catch (Exception ex) when (IsLoadFailure(ex)) {
			failure = ex.Message;
			return null;
		}
	}

	// The text the shell running in <language> reads from <bundle>: its language's, else English, else the first held.
	private static byte[]? Text(MissionBundle bundle, GameLanguage language) =>
		bundle.Text(Es1SavedMissions.TextExtension(language))
		?? bundle.Text(Es1SavedMissions.TextExtension(GameLanguage.English))
		?? bundle.TextExtensions.Select(bundle.Text).FirstOrDefault();

	private static Es1HeaderOverrides WorldOf(Es1MissionFile mission) {
		var theater = TheaterOf(Es1MissionLayout.Build(mission));
		return new Es1HeaderOverrides(theater.Index, theater.WorldVariant, theater.WorldDetail);
	}

	private static Es1Theater TheaterOf(Es1MissionLayout layout) => new(layout.HeaderWords[Es1HeaderWords.Theater],
		layout.HeaderWords[Es1HeaderWords.TimeOfDay], layout.HeaderWords[Es1HeaderWords.Visibility]);
}
