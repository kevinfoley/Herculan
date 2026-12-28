using HercWorks.Core.Io;
using Herculan.Engine.Content;
using Herculan.Es2.Editor;
using Herculan.Engine.Install;
using Herculan.Es2.Host;
using Herculan.Es2.Install;

// The mission editor on its own: find the install and run the editor (Es2MissionEditor) over it. The game runs the
// same editor as a turn of its own loop, and is built beside this one for Play to start (PlayInGame). The second
// argument names a mission to open, as File's mission lists name it (C1_05); without one the editor opens the mission
// it last had open.

string? installRoot = GameInstall.Locate(args.Length > 0 ? args[0] : null);
if (installRoot == null) {
	Console.Error.WriteLine(
		"Could not find an Earthsiege 2 installation.\n" +
		$"Pass its path as the first argument, or set {Es2GameModule.Identity.PathVariable}.\n" +
		$"The path should be the folder containing the '{VolumeGroup.ArchiveFolderName}' directory.");
	return 1;
}
if (RetailInstalls.IsOnDisc(installRoot)) {
	Console.Error.WriteLine($"{installRoot}: The CD cannot be used as the install location because save files cannot be written to the CD.");
	return 1;
}
RetailInstalls.Remember(Es2GameModule.Identity, installRoot);

GameContent? shellContent = null;
Es2MissionEditor.Run(new Es2EditorLaunch(installRoot, GameInstall.MountSimulator(installRoot),
	() => shellContent ??= GameInstall.MountShell(installRoot),
	Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "Open_Sans", "static", "OpenSans-Regular.ttf")) {
	Mission = args.Length > 1 ? args[1] : null,
	BoldFontPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "Open_Sans", "static", "OpenSans-Bold.ttf"),
	ItalicFontPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "Open_Sans", "static", "OpenSans-Italic.ttf"),
});

return 0;
