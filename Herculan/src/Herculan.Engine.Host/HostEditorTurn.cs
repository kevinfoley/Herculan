using Herculan.Engine.Content;
using Herculan.Engine.Editor;
using Herculan.Engine.Platform;
using Herculan.Es1.Editor;
using Herculan.Es1.Host;
using Herculan.Es2.Editor;
using Herculan.Es2.Host;
using Herculan.Es2.Install;

namespace Herculan.Engine.Host;

/// <summary>
/// The mission editor's turn for each game, handed to its module (<see cref="Es2GameModule"/>, <see cref="Es1GameModule"/>),
/// which gives it to its launcher: a game's editor references the game, so the game cannot call it.
/// </summary>
static class HostEditorTurn {
	/// <inheritdoc cref="EditorTurn"/>
	public static EditorTurnEnd RunEs2(HostSession session, HostWindow window, string? mission) {
		GameContent? shellContent = null;
		var result = Es2MissionEditor.Run(new Es2EditorLaunch(session.InstallRoot,
			GameInstall.MountSimulator(session.InstallRoot, session.Disc),
			() => shellContent ??= GameInstall.MountShell(session.InstallRoot, session.Disc),
			session.ImGuiFontPath) {
			Window = window,
			Mission = mission,
			BoldFontPath = BoldFace(session.ImGuiFontPath),
			ItalicFontPath = session.ImGuiItalicFontPath,
		});

		return result.Exit == EditorExit.Closed ? new EditorTurnEnd.Closed()
			: result.Play is { } play ? new EditorTurnEnd.Play(play.Mission, play.Launch)
			: new EditorTurnEnd.BackToShell();
	}

	/// <inheritdoc cref="Es1EditorTurn"/>
	public static Es1EditorTurnEnd RunEs1(string installRoot, HostWindow window, string fontPath, string italicFontPath, string? mission) {
		var result = Es1MissionEditor.Run(new EditorLaunch(installRoot, fontPath) {
			Window = window,
			Mission = mission,
			BoldFontPath = BoldFace(fontPath),
			ItalicFontPath = italicFontPath,
		});

		return result.Exit == EditorExit.Closed ? new Es1EditorTurnEnd.Closed()
			: result.Play is { } play ? new Es1EditorTurnEnd.Play(play.Mission, play.World)
			: new Es1EditorTurnEnd.BackToShell();
	}

	// The bold face beside the regular one.
	private static string BoldFace(string fontPath) => Path.Combine(Path.GetDirectoryName(fontPath)!, "OpenSans-Bold.ttf");
}
