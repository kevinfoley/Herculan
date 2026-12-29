using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es1.Install;
using Herculan.Es1.Scene;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;
using Herculan.Es1.World;

namespace Herculan.Es1.Editor;

/// <summary>
/// An ES1 mission open in the editor: its document, the zone it is played in and the units its layout places, with what draws
/// over them, picks them and moves them. <see cref="Es1SceneView"/> and <see cref="Es1MissionDrawables"/> are its GPU half.
/// </summary>
internal sealed class Es1EditorMission : OpenMission {
	private const string MissionExtension = ".MSN";
	private const string TextExtension = ".ENG";

	/// <summary>How far behind the squad's first machine the view starts, and how high, in world units: about 70 m and 30 m.</summary>
	private const int StartBack = 12000, StartUp = 5000;

	private Es1EditorMission(string name, Es1MissionDocument source, Es1ZoneScene scene, Es1UnitBuilder builder,
			Es1PlacementTables tables) : base(name) {
		Source = source;
		Scene = scene;
		var units = new Es1Units(builder);
		var plan = Es1LayoutPlacement.Place(source.Layout, tables);
		Index = new Es1MissionIndex(plan, plan.Objects.OfType<Es1PlannedObject>().Select(units.Build).OfType<Es1PlacedObject>());
		Ground = GroundOf(Index, scene);

		var drape = new DrapedLines(Ground);
		Rules = new Es1SceneRules(Index);
		Overlay = new MissionOverlay(Index, Rules, drape);
		Picker = new ScenePicker(Ground, Index, Overlay);
		GroupOverlay = new GroupOverlay(Index, Rules, drape, Picker);
		Sync = new Es1SceneSync(source, units, tables, Index, Overlay, Picker, Selection);
		History = new EditHistory(() => { });
		Mover = new Es1PointMover(source, Ground, Index, Sync, History);
		Modes = [new MoveGizmo(Selection, Mover)];
	}

	/// <summary>The mission as its <c>.MSN</c> and <c>.ENG</c>, which every edit writes.</summary>
	public Es1MissionDocument Source { get; }

	/// <summary>The zone's shapes, sky and ground, in the mission's theater and time of day.</summary>
	public Es1ZoneScene Scene { get; }

	/// <inheritdoc/>
	public override short Zone => Scene.Zone;

	/// <inheritdoc/>
	public override Es1MissionIndex Index { get; }

	/// <inheritdoc/>
	public override SceneRules Rules { get; }

	/// <summary>The routes, trigger areas and mission box drawn over the scene.</summary>
	public MissionOverlay Overlay { get; }

	/// <summary>The groups' lines and the marks on their members.</summary>
	public GroupOverlay GroupOverlay { get; }

	/// <inheritdoc/>
	public override ScenePicker Picker { get; }

	/// <inheritdoc/>
	public override EditHistory History { get; }

	/// <summary>Syncs the scene and the index with <see cref="Source"/> after every edit, undo and redo.</summary>
	public Es1SceneSync Sync { get; }

	/// <summary>Moves what stands on a point.</summary>
	public Es1PointMover Mover { get; }

	/// <inheritdoc/>
	public override IReadOnlyList<IEditorTool> Tools { get; } = [];

	/// <inheritdoc/>
	public override IReadOnlyList<IViewportMode> Modes { get; }

	/// <inheritdoc/>
	public override bool HasPrompt => false;

	/// <inheritdoc/>
	public override EditorGround Ground { get; }

	/// <summary>
	/// Behind and above the squad's first machine, facing as it does, or over the origin in a mission without one. A camera turns
	/// the other way from a heading (<see cref="Camera.SimHeading"/>).
	/// </summary>
	public override (Vec3i Position, int Heading) StartView {
		get {
			var first = Index.Objects.FirstOrDefault(unit => Index.Planned(unit)?.Squad == true);
			var at = first?.Position ?? default;
			int heading = first?.Heading ?? 0;
			float turn = heading * MathF.Tau / 65536f;
			return (new Vec3i(at.X + (int)(StartBack * MathF.Sin(turn)), at.Y - (int)(StartBack * MathF.Cos(turn)), StartUp), -heading);
		}
	}

	/// <summary>The file names of every mission in the install's archives.</summary>
	/// <param name="shellContent">The shell's volumes.</param>
	public static IReadOnlyList<string> List(GameContent shellContent) =>
		shellContent.ListFolder(Es1MissionFiles.MissionFolder)
			.Where(name => Path.GetExtension(name).Equals(MissionExtension, StringComparison.OrdinalIgnoreCase))
			.ToList();

	/// <summary>Opens a mission from the install's archives.</summary>
	/// <param name="shellContent">The shell's volumes, which hold the missions and their text.</param>
	/// <param name="simulatorContent">The simulator's volumes, which hold the zones and the units.</param>
	/// <param name="builder">What the units are built from.</param>
	/// <param name="tables">What places them.</param>
	/// <param name="build">The build the install runs.</param>
	/// <param name="file">The <c>.MSN</c> file name, as <see cref="List"/> has it.</param>
	/// <param name="failure">Receives why it did not open.</param>
	/// <returns>The mission, or null when it did not open.</returns>
	public static Es1EditorMission? Open(GameContent shellContent, GameContent simulatorContent, Es1UnitBuilder builder,
			Es1PlacementTables tables, Es1Build build, string file, out string? failure) {
		string name = Path.GetFileNameWithoutExtension(file);
		try {
			if (shellContent.Read(Es1MissionFiles.MissionFolder, name + MissionExtension) is not { } msn) {
				failure = $"{file} is not in the install.";
				return null;
			}

			var source = Es1MissionDocument.Read(msn,
				shellContent.Read(Es1ShellLanguage.TextFolder(GameLanguage.English), name + TextExtension));
			var header = source.Layout.HeaderWords;
			var theater = new Es1Theater(header[0], header[9], header[8]);
			if (!theater.IsValidIn(build)) {
				failure = $"{name} is set in a theater that this install does not have.";
				return null;
			}

			failure = null;
			return new Es1EditorMission(name, source,
				Es1ZoneScene.Load(simulatorContent, theater, header[1], expansion: build.IsExpansion), builder, tables);
		} catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) {
			failure = ex.Message;
			return null;
		}
	}

	// The ground the units and the zone's shapes stand on.
	private static Es1Ground GroundOf(Es1MissionIndex index, Es1ZoneScene scene) {
		var placed = index.Objects.Select(unit => new Vector2(unit.Position.X, unit.Position.Y))
			.Concat(scene.Shapes.Select(shape => new Vector2(shape.Frame.X, shape.Frame.Y)))
			.Append(Vector2.Zero).ToList();
		return new Es1Ground(placed.Aggregate(Vector2.Min), placed.Aggregate(Vector2.Max));
	}
}
