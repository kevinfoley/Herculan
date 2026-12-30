using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.Struct;
using HercWorks.Core.Data.Struct.Herc;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Es2.Editor;

/// <summary>
/// ES2's campaign variables: what those the game sets hold, and what the debrief does with one a mission sets.
/// Flag 3 is not named: what writes it is open, and no retail condition tests it
/// (docs/retail/shell/campaign-loop.md#the-campaign-flag-array-is-the-msn-condition-store).
/// </summary>
internal sealed class Es2CampaignVariableLabels : CampaignVariableLabels {
	// The first and last of the flags the debrief reads for its grants (docs/retail/formats/weapons-dat.md#campaign-grants--armory_grantcampaignweapons-004126be
	// and docs/retail/formats/herc-catalogs.md#chassis-unlocks--herc_grantunlocks-004118c5): unit grants from 21, chassis
	// unlocks up to 63.
	private const int FirstGrantFlag = 21;
	private const int LastGrantFlag = 63;

	// The flags every load draws (ShellTrainingLaunch's SeedDrawnFlags), below this bound.
	private const int FirstDrawnFlag = 4;
	private const int DrawnFlagBound = 12;

	// The flag 0 value of a won mission: the results' outcome is whether the last objective check answered success
	// (docs/retail/simulation/mission-objectives.md#what-the-mission-leaves-the-shell--mission_writeresults-0042412c).
	private const short Won = 1;
	private const short NotWon = 0;

	private static readonly string[] Ordinals = ["First", "Second", "Third"];

	private Es2CampaignVariableLabels() : base(Es2MissionSchema.Instance) {
	}

	// After the ordinals, which it reads.
	public static Es2CampaignVariableLabels Instance { get; } = new();

	/// <summary>A Present when in sentences, over these labels.</summary>
	public static PresenceSentences Sentences { get; } = new(Instance);

	/// <inheritdoc/>
	public override IReadOnlyList<CampaignVariableUse> Uses(MissionDocument source) => Es2CampaignVariableUses.Of(((Es2MissionDocument)source).Mission);

	/// <inheritdoc/>
	public override IReadOnlyList<short> Set { get; } = [0, 1, 2, 4, 5, 6, 8, 9, 10];

	/// <inheritdoc/>
	/// <remarks>All but the three random numbers every load picks (ShellTrainingLaunch's SeedDrawnFlags).</remarks>
	public override bool ZeroOutsideCampaign(int flag) => flag is < FirstDrawnFlag or >= FirstDrawnFlag + 3;

	/// <inheritdoc/>
	public override string OutsideCampaign => "outside the campaign (a new mission, or a practice mission) every campaign variable but "
		+ "the three random numbers is 0";

	/// <inheritdoc/>
	public override string? Label(int flag) => flag switch {
		// docs/retail/shell/campaign-loop.md#the-campaign-flag-array-is-the-msn-condition-store: the debrief writes 0, 8 and
		// 9 after each mission, a campaign load writes 1 and 2 from the career position, and every load 4 to 6 from a draw.
		0 => "Outcome of the previous mission",
		1 => "Campaign chapter (0 on practice missions)",
		2 => "Mission index in chapter (first is 0)",
		>= FirstDrawnFlag and < FirstDrawnFlag + 3 =>
			$"{Ordinals[flag - FirstDrawnFlag]} random number (0 to {DrawnFlagBound - 1}, picked at each load)",
		// The debrief's write-offs, a squad HERC back below 30 mean condition; not the Scrap button's
		// (docs/retail/shell/armory.md#scrapping).
		8 => "Squad HERCs written off after the previous mission",
		// Pilots whose condition reached 0 (docs/retail/shell/campaign-loop.md#pilot-progression).
		9 => "Squadmates killed in the previous mission",
		// The player disabling or destroying a machine of its own group, counted during a mission
		// (docs/retail/simulation/mission-deployment.md#the-mission-counters--dat_004a9ef4).
		10 => "Squadmates the player took down in the previous mission",
		_ => null,
	};

	/// <inheritdoc/>
	/// <remarks>The debrief has just written 0, 8 and 9 from the mission flown, and 10 is that mission's count
	/// (docs/retail/shell/campaign-loop.md#the-debrief--game_processmissionresults-0040eae7).</remarks>
	public override string Phrase(int flag, bool atDebrief = false) => (flag, atDebrief) switch {
		(0, true) => "the outcome of the mission",
		(8, true) => "the number of squad HERCs written off after the mission",
		(9, true) => "the number of squadmates killed in the mission",
		(10, true) => "the number of squadmates the player took down in the mission",
		_ => PlainPhrase(flag),
	};

	// What the variable holds as a later mission's conditions read it.
	private string PlainPhrase(int flag) => flag switch {
		0 => "the outcome of the previous mission",
		1 => "the campaign chapter",
		2 => "the mission index in its chapter",
		>= FirstDrawnFlag and < FirstDrawnFlag + 3 => $"the {Ordinals[flag - FirstDrawnFlag].ToLowerInvariant()} random number",
		8 => "the number of squad HERCs written off after the previous mission",
		9 => "the number of squadmates killed in the previous mission",
		10 => "the number of squadmates the player took down in the previous mission",
		_ => base.Phrase(flag),
	};

	/// <inheritdoc/>
	public override IReadOnlyList<short> ReadAfter { get; } = Enumerable.Range(0, LastGrantFlag + 1)
		.Where(flag => EffectOf(flag) != null).Select(flag => (short)flag).ToList();

	/// <inheritdoc/>
	public override string? Effect(int flag) => EffectOf(flag);

	/// <summary>
	/// What the debrief does with a variable as the mission left it, in a campaign: pays the salvage bonus
	/// (<see cref="Es2.Sim.MissionResults.SalvageBonusKilograms"/>), adds units of a weapon to the armory, or unlocks a weapon or a
	/// chassis when it holds a set value (<see cref="Es2.Shell.ShellHangar.UnitGrantWeapon"/>, <see cref="Es2.Shell.ShellHangar.WeaponUnlock"/>,
	/// <see cref="Es2.Shell.ShellHangar.ChassisUnlock"/>); null for a variable it does not read. A weapon is named as the armory
	/// names it, a chassis as the shell does. Flags 43 to 49, which the unit-grant loop reads past its table, are not named:
	/// they name no weapon, and no retail mission writes them.
	/// </summary>
	/// <param name="flag">The campaign variable.</param>
	private static string? EffectOf(int flag) {
		if (flag == Es2.World.MissionLoader.SalvageBonusCounter) {
			return $"Salvage paid at the debrief: {Es2.Sim.MissionResults.SalvageBonusKilograms / KilogramsPerTon} tons for each 1";
		}

		if (flag is < FirstGrantFlag or > LastGrantFlag) {
			return null;
		}

		if (Es2.Shell.ShellHangar.UnitGrantWeapon(flag) is { } weapon) {
			return $"{WeaponName(weapon)} units the debrief adds to the armory";
		}

		if (Es2.Shell.ShellHangar.WeaponUnlock(flag) is { } unlock) {
			return $"Unlocks {WeaponName(unlock.Weapon)} at the debrief when it holds {unlock.Value}";
		}

		return Es2.Shell.ShellHangar.ChassisUnlock(flag) is { } chassis
			? $"Unlocks the {HercLUT.GetById((short)chassis.Chassis)?.Name ?? $"chassis {chassis.Chassis}"} at the debrief when it holds {chassis.Value}"
			: null;
	}

	/// <inheritdoc/>
	/// <remarks>What replaces a value written is docs/retail/shell/campaign-loop.md#the-campaign-flag-array-is-the-msn-condition-store;
	/// 10 counts while the mission runs.</remarks>
	public override string? WriteLabel(int flag) => flag switch {
		0 => "Outcome of the previous mission; the debrief replaces it with this one's",
		1 => "Campaign chapter; the next mission's load sets it again",
		2 => "Mission index in chapter; the next mission's load sets it again",
		>= FirstDrawnFlag and < FirstDrawnFlag + 3 => $"{Ordinals[flag - FirstDrawnFlag]} random number; the next mission's load sets it again",
		8 => "Squad HERCs written off after the previous mission; the debrief replaces it",
		9 => "Squadmates killed in the previous mission; the debrief replaces it",
		Es2.World.MissionLoader.SquadmatesDownedCounter => "Squadmates the player has taken down in this mission",
		_ => null,
	};

	private const int KilogramsPerTon = 1000;

	// Weapon id <weapon> as the armory names it, the shell catalog's code (WeaponLUT).
	private static string WeaponName(int weapon) => WeaponLUT.GetById(weapon)?.Name ?? $"weapon {weapon}";

	/// <inheritdoc/>
	/// <remarks>Won is written <c>&gt; 0</c> and Not won <c>&lt; 1</c>, the two tests of flag 0 retail writes most, 53 and 24 of its
	/// 90 (<c>HercWorks.Query flag 0</c>).</remarks>
	public override IReadOnlyList<VariableMeaning> Meanings(int flag, bool atDebrief = false) {
		if (flag != 0) {
			return [];
		}

		string mission = atDebrief ? "the mission" : "the previous mission";
		return [
			new VariableMeaning(Won, "Won", $"{mission} was won", MissionGenerator.OpGreater, 0),
			new VariableMeaning(NotWon, "Not won", $"{mission} was not won", MissionGenerator.OpLess, 1),
		];
	}
}
