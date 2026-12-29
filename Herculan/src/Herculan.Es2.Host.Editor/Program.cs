using HercWorks.Core.Io;
using Herculan.Engine.Content;
using Herculan.Engine.Editor;
using Herculan.Engine.Games;
using Herculan.Engine.Install;
using Herculan.Es1.Editor;
using Herculan.Es1.Host;
using Herculan.Es2.Editor;
using Herculan.Es2.Host;
using Herculan.Es2.Install;

// The mission editor on its own, for either game: find the install and run its game's editor over it. A path given as the
// first argument opens the editor of the game that install holds; without one it is the first game of the list below whose
// install is found. The game is built beside the editor for Play to start (PlayInGame), and runs ES2's editor as a turn of its
// own loop too. The second argument names a mission to open, as File's mission lists name it (C1_05); without one the editor
// opens the mission it last had open.

(GameIdentity Identity, Action<string> Run)[] editors = [
	(Es2GameModule.Identity, RunEs2),
	(Es1GameModule.Identity, root => Es1MissionEditor.Run(Launch(new EditorLaunch(root, FontPath("Regular"))))),
];

string? named = args.Length > 0 ? args[0] : null;
var (editor, installRoot) = editors
	.Select(each => (Editor: each, Root: RetailInstalls.Locate(each.Identity, named)))
	.FirstOrDefault(found => found.Root != null);
if (installRoot == null) {
	Console.Error.WriteLine(
		"Could not find an Earthsiege or Earthsiege 2 installation.\n" +
		$"Pass its path as the first argument, or set {string.Join(" or ", editors.Select(each => each.Identity.PathVariable))}.\n" +
		$"The path should be the folder containing the '{VolumeGroup.ArchiveFolderName}' directory.");
	return 1;
}
if (RetailInstalls.IsOnDisc(installRoot)) {
	Console.Error.WriteLine($"{installRoot}: The CD cannot be used as the install location because save files cannot be written to the CD.");
	return 1;
}
RetailInstalls.Remember(editor.Identity, installRoot);
editor.Run(installRoot);
return 0;

void RunEs2(string root) {
	GameContent? shellContent = null;
	Es2MissionEditor.Run(Launch(new Es2EditorLaunch(root, GameInstall.MountSimulator(root),
		() => shellContent ??= GameInstall.MountShell(root), FontPath("Regular"))));
}

// What every game's run opens on besides its install.
T Launch<T>(T launch) where T : EditorLaunch => (T)(launch with {
	Mission = args.Length > 1 ? args[1] : null,
	BoldFontPath = FontPath("Bold"),
	ItalicFontPath = FontPath("Italic"),
});

static string FontPath(string style) =>
	Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "Open_Sans", "static", $"OpenSans-{style}.ttf");
