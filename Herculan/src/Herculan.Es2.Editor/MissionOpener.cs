using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es2.Shell;

namespace Herculan.Es2.Editor;

/// <summary>
/// Opens a mission for editing: writes its handoff into the editor's scratch directory as the game's launch writes it
/// (<see cref="MissionFileLaunch.Open"/>, <see cref="MissionFileLaunch.OpenNew"/>) and holds it as its <c>.MSN</c>. The
/// editor shows a mission loaded in training mode, a practice mission or one played as <c>INSTANT ACTION</c>, on the theater and by the time
/// of day its own row 2 sets (<see cref="OwnWorld"/>) where the launch writes theater 1 and the practice screen's time of
/// day over them (docs/retail/formats/script-dat.md#the-training-fields): a departure from <c>INSTANT ACTION</c> the user chose, which
/// Play honours (docs/herculan/editor-design.md#saving-and-playing). A campaign mission is
/// shown as the launch loads it, on its stage's theater by its own time of day.
///
/// <para>Every draw of an open is its lowest outcome (<see cref="SimRandom.Lowest"/>), so a mission opens the same way every
/// time, each random table on its first option (docs/herculan/editor-design.md#the-layout): the
/// editor's choice, where the game's load draws from <see cref="ShellTrainingLaunch.StartupRandom"/>.</para>
///
/// <para>The launch is unchanged and its handoff on disk keeps the launch's header until
/// <see cref="Es2EditorMission.Open"/> writes the document's generation over it.</para>
/// </summary>
internal static class MissionOpener {
	/// <summary>
	/// The header words the editor shows as the mission sets them, which a training load writes over: the theater (offset
	/// 0) and its variant, the time of day (offset 18), as <see cref="HercWorks.Core.Data.File.Msn.Script.ScriptDat.TheaterIndex"/>
	/// and <see cref="HercWorks.Core.Data.File.Msn.Script.ScriptDat.TheaterVariant"/> place them.
	/// </summary>
	public const int TheaterWord = 0 / 2;

	public const int VariantWord = 18 / 2;

	/// <summary>
	/// <see cref="MissionFileLaunch.Open"/> drawing the lowest outcomes, the document then showing the mission's own theater
	/// and time of day.
	/// </summary>
	public static string? Open(GameContent shellContent, string installRoot, string name, string directory,
			out Es2MissionDocument? document, out MissionSquad? squad, out string? failure) {
		string? script = MissionFileLaunch.Open(shellContent, installRoot, name, directory, SimRandom.Lowest(), out document,
			out squad, out failure);
		document = OwnWorld(document, squad);
		return script;
	}

	/// <summary>
	/// <see cref="MissionFileLaunch.OpenNew"/> drawing the lowest outcomes, the document then showing the mission's own theater
	/// and time of day.
	/// </summary>
	public static string? OpenNew(GameContent shellContent, string installRoot, string name, byte[] msn, byte[]? text,
			ZoneFiles? zone, string directory, out Es2MissionDocument? document, out MissionSquad? squad, out string? failure) {
		string? script = MissionFileLaunch.OpenNew(shellContent, installRoot, name, msn, text, zone, directory, SimRandom.Lowest(),
			out document, out squad, out failure);
		document = OwnWorld(document, squad);
		return script;
	}

	/// <summary>
	/// A mission document, generated again writing nothing over the theater and time of day when it was loaded in
	/// training mode, which its squad says: a squad that is not the career's.
	/// </summary>
	/// <param name="opened">The mission document.</param>
	/// <param name="squad">The squad the mission was loaded with, or null.</param>
	private static Es2MissionDocument? OwnWorld(Es2MissionDocument? opened, MissionSquad? squad) =>
		opened != null && squad is { PlayerMachine: not PlayerMachineSource.CareerSquad }
			? new Es2MissionDocument(opened.Mission, opened.Text, opened.Generation.WithoutOverwrite(TheaterWord, VariantWord))
			: opened;
}
