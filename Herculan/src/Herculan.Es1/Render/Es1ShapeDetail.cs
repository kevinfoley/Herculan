using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Engine.Settings;
using Herculan.Es1.Input;
using Herculan.Es1.Settings;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Render;

/// <summary>
/// What preferences option 6 sets, as <c>ShapeDetail_ApplyDetailSetting</c> (<c>ES1DBSIM 00057c08</c>) copies it from the
/// normal tables (docs/es1/simulation/object-classes.md#the-detail-setting--shapedetail_applydetailsetting-00057c08): the
/// LOD scale, the first LOD root, the fitted weapons' detail-part bias and the flyers' and structures'. The low-memory
/// tables are not taken: the engine runs as a machine with the memory <c>g_LowMemory</c> asks for (see
/// <see cref="Es1MechType"/>).
/// </summary>
/// <param name="SizeScaleQ10"><c>g_ShapeDetailSizeScaleQ10</c> (<c>000903e0</c>).</param>
/// <param name="RootBias"><c>g_ShapeDetailBias</c> (<c>000903e2</c>).</param>
/// <param name="MountBias"><c>g_TSDetailBiasForMounts</c> (<c>000bc2b8</c>).</param>
/// <param name="ObjectBias">
/// <c>g_TSDetailBiasForFlyers</c> (<c>000bc460</c>), which <c>Flyer_Draw</c> sets around a flyer's draw, and
/// <c>g_TSDetailBiasForStructures</c> (<c>000bc198</c>), the same value.
/// </param>
public readonly record struct Es1DetailSetting(int SizeScaleQ10, int RootBias, int MountBias, int ObjectBias) {
	/// <summary>
	/// Root 0 and every <c>TSDetailPart</c>'s finest level at any distance: the mission editor's, as ES2's editor draws, the user's
	/// choice. No option value sets it.
	/// </summary>
	public static Es1DetailSetting Finest => FromOption(byte.MaxValue) with { AlwaysFinest = true };

	/// <summary>Whether distance picks nothing (<see cref="Finest"/>).</summary>
	public bool AlwaysFinest { get; init; }

	/// <summary><c>ShapeDetail_ScaleKeys</c> (<c>00096bc4</c>) and <c>ShapeDetail_BiasKeys</c> (<c>00096bdc</c>), which hold the same five.</summary>
	private static readonly int[] Keys = [50, 100, 150, 200, 300];

	/// <summary><c>ShapeDetail_ScaleValues</c> (<c>00096bd0</c>).</summary>
	private static readonly int[] ScaleValues = [2000, 2000, 2000, 2000, 2000];

	/// <summary><c>ShapeDetail_RootBiasValues</c> (<c>00096be8</c>).</summary>
	private static readonly int[] RootBiasValues = [4, 3, 2, 1, 0];

	/// <summary><c>ShapeDetail_MountBiasValues</c> (<c>00096bf4</c>).</summary>
	private static readonly int[] MountBiasValues = [2, 2, 1, 1, 0];

	/// <summary><c>ShapeDetail_ObjectBiasValues</c> (<c>00096c00</c>).</summary>
	private static readonly int[] ObjectBiasValues = [2, 2, 1, 1, 0];

	/// <summary>
	/// The outputs for an option value: the first key it is at most picks the slot. A byte is never
	/// above the last key, 300, so every value picks one.
	/// </summary>
	/// <param name="value">The option's value.</param>
	public static Es1DetailSetting FromOption(byte value) {
		int slot = Array.FindIndex(Keys, key => value <= key);
		return new Es1DetailSetting(ScaleValues[slot], RootBiasValues[slot], MountBiasValues[slot], ObjectBiasValues[slot]);
	}
}

/// <summary>
/// The detail setting as the simulator keeps it applied from preferences option 6
/// (docs/es1/simulation/object-classes.md#the-detail-setting--shapedetail_applydetailsetting-00057c08):
/// <c>Sim_StartMission</c> stores the option in <c>000b5b72</c> and <c>000b5b74</c> and applies it, and
/// <c>Sim_RenderFrame</c> (<c>ES1DBSIM 00059c08</c>) copies it into <c>000b5b72</c> each frame and, when that differs
/// from <c>000b5b74</c>, applies it and copies it into <c>000b5b74</c> (<see cref="Refresh"/>). So a change the
/// preferences panel's SHAPES row makes shows on the next frame drawn.
/// </summary>
public sealed class Es1AppliedDetail {
	private readonly Es1Preferences _options;

	/// <summary><c>000b5b74</c>: the option as last applied.</summary>
	private byte _applied;

	/// <summary><c>Sim_StartMission</c>'s apply, on the option as the preferences holds it now.</summary>
	/// <param name="options">The simulator's options, which the preferences panel writes.</param>
	public Es1AppliedDetail(Es1Preferences options) {
		_options = options;
		_applied = options[Es1Preferences.DetailOption];
		Setting = Es1DetailSetting.FromOption(_applied);
	}

	/// <summary>What <c>ShapeDetail_ApplyDetailSetting</c> last set.</summary>
	public Es1DetailSetting Setting { get; private set; }

	/// <summary><c>Sim_RenderFrame</c>'s step: the setting applied again when option 6 differs from its last apply.</summary>
	public void Refresh() {
		byte option = _options[Es1Preferences.DetailOption];
		if (option != _applied) {
			Setting = Es1DetailSetting.FromOption(option);
			_applied = option;
		}
	}
}

/// <summary>
/// <c>Shape_DrawAtDetailLevel</c>'s (<c>ES1DBSIM 00002b30</c>) root choice, by the steps of
/// docs/es1/simulation/object-classes.md#the-lod-root--shape_drawatdetaillevel-00002b30.
/// </summary>
public static class Es1ShapeDetail {
	/// <summary>The main view's <c>Raster_FocalShift</c>.</summary>
	public const int FocalShift = 8;

	/// <summary>
	/// How many times further out every LOD switch lies: 3 while <see cref="Es1TweakSettingDefinitions.ExtendedDetailRange"/>
	/// is on, else 1, retail's. This engine's invention. Read on each pick, so a change shows mid-mission. Both size scales
	/// are multiplied by it, <c>g_ShapeDetailSizeScaleQ10</c> in <see cref="SelectRoot"/> and
	/// <see cref="PartDetail.SizeScaleQ10"/> in <see cref="SelectLevel"/>. The projected size falls as one over the distance,
	/// so each threshold is crossed at that many times its distance. The biases are untouched, so the finest level the
	/// SHAPES setting allows stays the same.
	/// </summary>
	public static int RangeFactor =>
		TweakSettings.Current.GetSettingValue(Es1TweakSettingDefinitions.ExtendedDetailRange) ? 3 : 1;

	/// <summary>
	/// The root drawn for a shape of root-0 radius radius whose eye is distance
	/// away (<see cref="EyeDistance"/> in the model's frame): the projected size, ES1's rounding multiply by the scale, and
	/// the walk from the bias down the thresholds. The threshold cursor is also bounded by the table, which retail's is
	/// not; no retail root count reaches past it.
	/// </summary>
	/// <param name="rootCount">The number of roots.</param>
	/// <param name="radius">The root-0 radius.</param>
	/// <param name="distance">The eye's distance.</param>
	/// <param name="setting">The detail setting.</param>
	/// <param name="thresholds">The switch thresholds.</param>
	/// <param name="focalShift">The installed projection's <c>Raster_FocalShift</c>, the main view's unless given.</param>
	/// <param name="rangeFactor">The scale's multiplier, <see cref="RangeFactor"/> for a drawn frame.</param>
	public static int SelectRoot(int rootCount, int radius, int distance, Es1DetailSetting setting,
			IReadOnlyList<int> thresholds, int focalShift = FocalShift, int rangeFactor = 1) {
		if (rootCount <= 0 || setting.AlwaysFinest) {
			return 0;
		}

		int size = ShapeDetail.ProjectedSize(radius, distance, 1 << focalShift);
		// g_ShapeDetailSizeScaleQ10 is a word; retail's 2000 tripled still fits one.
		int scaled = SimMath.Q10MultiplyRounded(size, (short)(setting.SizeScaleQ10 * rangeFactor));
		int root = Math.Min(setting.RootBias, rootCount - 1);
		for (int j = 0; root < rootCount - 1 && j < thresholds.Count && scaled < thresholds[j]; j++) {
			root++;
		}

		return root;
	}

	/// <summary>
	/// The level the detail draws with the bias for an eye distance away in its
	/// node (<see cref="EyeDistance"/>) under a focal length of 2^focalShift, its switches moved out by
	/// <see cref="RangeFactor"/>.
	/// </summary>
	/// <param name="detail">The detail part.</param>
	/// <param name="eye">The eye's distance in the part's node.</param>
	/// <param name="focalShift">The focal length's shift.</param>
	/// <param name="bias">The detail bias.</param>
	/// <param name="finest">Whether it is the finest level at any distance (<see cref="Es1DetailSetting.AlwaysFinest"/>).</param>
	public static int SelectLevel(PartDetail detail, int eye, int focalShift, int bias, bool finest = false) =>
		finest ? detail.LevelCount - 1 : detail.Select(eye, 1 << focalShift, bias, PartDetail.SizeScaleQ10 * RangeFactor);

	/// <summary>
	/// <c>Math_FastMagnitude3D</c> of the eye in the space the node places in the world: what the LOD root
	/// measures in the model's frame, and a <c>TSDetailPart</c> in its own node's
	/// (docs/retail/rendering/dts-texture-binding.md#tsdetailpart-level-selection-and-structure-detail, which ES1's
	/// <c>TSDetailPart_Render</c>, <c>000530b0</c>, follows).
	/// </summary>
	/// <param name="node">The node's transform.</param>
	/// <param name="eye">The eye's position.</param>
	public static int EyeDistance(in Transform3 node, Vec3i eye) {
		var local = node.Inverted().TransformPoint(eye.X, eye.Y, eye.Z);
		return SimMath.FastMagnitude3D(local.X, local.Y, local.Z);
	}
}
