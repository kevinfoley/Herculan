using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Engine.Editor;

/// <summary>
/// Changes the chassis and the weapon fit of a HERC, any the layout has, as one step of the
/// <see cref="EditHistory">undo history</see> each. A game's editor derives its own, which says which fit slots a chassis has,
/// what each offers, and the fit a new HERC gets.
///
/// <para>Each edit writes its fields through <see cref="RosterFit.Write"/>, all of an edit's in one
/// <see cref="MissionDocument.Change"/>: given the option being edited (<see cref="LoadoutView"/>), a field the HERC picks
/// from an edited table's template goes in that option's template, and every other field goes in the record that supplies
/// it, a field a template supplies that the edit would unset keeping the template's value, except a launcher's guidance,
/// which is written SARH (0). The squad's edits are given no option. Each builds the editor's state again (<see cref="SceneSync"/>).</para>
///
/// <para>The edits run when <see cref="RunRequest"/> is called, once the frame's ImGui is rendered, since the rebuild
/// changes what the panels list.</para>
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
public abstract class MachineFitter(MissionDocument source, EditHistory history, SceneSync sync) : IEditorTool {
	/// <summary>The weapon slots a HERC's record carries.</summary>
	public const int Slots = RosterFit.Slots;

	private readonly MissionDocument _source = source;
	private readonly EditHistory _history = history;
	private readonly SceneSync _sync = sync;
	private Func<string?>? _requested;

	// PartlyFromTemplate's last answer, with the layout and the herc it is for: a view asks every frame, and an edit builds
	// another layout.
	private (MissionLayout Layout, short Guid, bool Partly)? _partly;

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>The weapon id that stands for an empty hardpoint, which a slot the record leaves unset holds too.</summary>
	public abstract short NoWeapon { get; }

	/// <summary>The guidance kinds a launcher offers.</summary>
	public abstract IReadOnlyList<int> GuidanceKinds { get; }

	/// <summary>Whether a chassis is a Cybrid's.</summary>
	/// <param name="chassis">The chassis.</param>
	public abstract bool IsCybrid(int chassis);

	/// <summary>The fit slots a chassis's view edits, ascending.</summary>
	/// <param name="chassis">The chassis.</param>
	public abstract IReadOnlyList<int> Mounts(int chassis);

	/// <summary>The weapons a fit slot of a chassis offers.</summary>
	/// <param name="chassis">The chassis.</param>
	/// <param name="mount">The fit slot.</param>
	public abstract IEnumerable<int> WeaponsFor(int chassis, int mount);

	/// <summary>Why a fit slot of a chassis offers no weapon, so its weapon is not changed in the view, or null when it offers some.</summary>
	/// <param name="chassis">The chassis.</param>
	/// <param name="mount">The fit slot.</param>
	public abstract string? WhyNoWeapons(int chassis, int mount);

	/// <summary>Whether the Cybrid Loadouts setting is Unrestricted, so a Cybrid's hardpoints offer more than retail's fits.</summary>
	public abstract bool CybridUnrestricted { get; }

	/// <summary>The weapons each hardpoint of a Cybrid chassis offers under Unrestricted, whichever choice the setting holds.</summary>
	/// <param name="chassis">The chassis.</param>
	public abstract IEnumerable<int> UnrestrictedWeaponsFor(int chassis);

	/// <summary>Why the hardpoints of a Cybrid chassis do not offer a weapon under Unrestricted, in a few words.</summary>
	/// <param name="chassis">The chassis.</param>
	/// <param name="weapon">The weapon id.</param>
	public abstract string WhyNotOfferedUnrestricted(int chassis, short weapon);

	/// <summary>A weapon's name.</summary>
	/// <param name="weapon">The weapon id, one that is not <see cref="NoWeapon"/>.</param>
	public abstract string WeaponName(int weapon);

	/// <summary>Whether a weapon takes a guidance kind.</summary>
	/// <param name="weapon">The weapon id.</param>
	public abstract bool TakesGuidance(int weapon);

	/// <summary>A guidance kind's name.</summary>
	/// <param name="kind">The guidance kind.</param>
	public abstract string GuidanceName(int kind);

	/// <summary>The weapons and ammunition types a new HERC of a chassis is fitted with, or null when there are none to give.</summary>
	/// <param name="chassis">The chassis.</param>
	public abstract (short[] Weapons, short[] Ammo)? NewHercFit(int chassis);

	/// <summary>Why a chassis has no fit to give (<see cref="NewHercFit"/>).</summary>
	/// <param name="chassis">The chassis.</param>
	protected abstract string NoFit(int chassis);

	/// <summary>The ammunition type a weapon is fitted with in a slot of a chassis.</summary>
	/// <param name="chassis">The chassis.</param>
	/// <param name="mount">The fit slot.</param>
	/// <param name="weapon">The weapon id.</param>
	protected abstract short AmmoFor(int chassis, int mount, int weapon);

	/// <summary>
	/// A HERC's type and its ten slots' weapons and ammunition types, as a load picking
	/// an option, a template of its table, makes them, or as the layout shows them for no option
	/// (<see cref="RosterFit.Current"/>). Null when no record carries it.
	/// </summary>
	/// <param name="guid">The GUID.</param>
	/// <param name="option">The option, or null for none.</param>
	public (int Type, short[] Weapons, short[] Ammo)? Fit(short guid, MsnRecordId? option) {
		if (!Has(guid)) {
			return null;
		}

		short Get(MsnField field) => RosterFit.Current(_source, field, guid, option);
		return (Get(_source.Schema.RosterType(MissionSchema.MechRow)), Enumerable.Range(0, Slots).Select(slot => Get(_source.Schema.HercWeapon(slot))).ToArray(),
			Enumerable.Range(0, Slots).Select(slot => Get(_source.Schema.HercAmmunition(slot))).ToArray());
	}

	/// <summary>Why a herc cannot be edited, or null when it can.</summary>
	/// <param name="guid">The herc's GUID.</param>
	public string? WhyFixed(short guid) => !Has(guid) ? "Its record is not in the mission." : null;

	/// <summary>
	/// The template of the option the layout shows a herc with that its type, or a
	/// weapon or an ammunition type of a mount the view edits, is copied from (<see cref="RosterFit.PickedTemplate"/>); null
	/// when none is, or the herc cannot be edited.
	/// </summary>
	/// <param name="guid">The herc's GUID.</param>
	public MsnRecordId? PickedTemplate(short guid) =>
		WhyFixed(guid) == null ? RosterFit.PickedTemplate(_source, guid, FitFields(guid)) : null;

	/// <summary>Whether some of the fields the herc's view edits are picked from a template and some are its own.</summary>
	/// <param name="guid">The herc's GUID.</param>
	public bool PartlyFromTemplate(short guid) {
		if (_partly is not { } last || last.Guid != guid || !ReferenceEquals(last.Layout, _source.Layout)) {
			_partly = last = (_source.Layout, guid, ReadPartlyFromTemplate(guid));
		}

		return last.Partly;
	}

	private bool ReadPartlyFromTemplate(short guid) {
		if (WhyFixed(guid) != null) {
			return false;
		}

		var fromTemplate = FitFields(guid).Select(field => RandomTableEditing.WhyNoTemplateField(_source, field, guid) == null).ToList();
		return fromTemplate.Contains(true) && fromTemplate.Contains(false);
	}

	/// <summary>
	/// Asks for a herc to become a chassis with the fit a new herc of
	/// it gets, in the template of the option being edited, where a template supplies them.
	/// </summary>
	/// <param name="guid">The herc's GUID.</param>
	/// <param name="chassis">The chassis.</param>
	/// <param name="option">The option being edited, or null.</param>
	public void RequestChassis(short guid, int chassis, MsnRecordId? option = null) =>
		_requested = () => SetChassis(guid, chassis, option);

	/// <summary>
	/// Asks for a weapon in a fit slot of a herc,
	/// in the option's template where a template supplies it.
	/// </summary>
	/// <param name="guid">The herc's GUID.</param>
	/// <param name="mount">The fit slot.</param>
	/// <param name="weapon">The weapon id.</param>
	/// <param name="option">The option being edited, or null.</param>
	public void RequestWeapon(short guid, int mount, int weapon, MsnRecordId? option = null) => _requested = () => Write(guid,
		[(_source.Schema.HercWeapon(mount), (short)weapon), (_source.Schema.HercAmmunition(mount), Ammunition(guid, mount, weapon, option))], option);

	/// <summary>
	/// Asks for a guidance kind in a fit slot of a herc,
	/// in the option's template where a template supplies it.
	/// </summary>
	/// <param name="guid">The herc's GUID.</param>
	/// <param name="mount">The fit slot.</param>
	/// <param name="kind">The guidance kind.</param>
	/// <param name="option">The option being edited, or null.</param>
	public void RequestGuidance(short guid, int mount, int kind, MsnRecordId? option = null) => _requested = () => Write(guid,
		[(_source.Schema.HercAmmunition(mount), (short)kind)], option);

	/// <summary>
	/// Asks for each of some slots' weapon and ammunition type in its fit slot of a herc,
	/// as one change and one step of the history, in the option's template where a template
	/// supplies them: a loadout preset applied. A slot the view does not
	/// edit (<see cref="WhyNoWeapons"/>) is left as it is.
	/// </summary>
	/// <param name="guid">The herc's GUID.</param>
	/// <param name="slots">The slots, each a fit slot with its weapon and ammunition type.</param>
	/// <param name="option">The option being edited, or null.</param>
	public void RequestLoadout(short guid, IReadOnlyList<(int Mount, short Weapon, short Ammo)> slots, MsnRecordId? option = null) =>
		_requested = () => Fit(guid, option) is { } herc
			? Write(guid, slots.Where(slot => WhyNoWeapons(herc.Type, slot.Mount) == null)
				.SelectMany(slot => new[] { (_source.Schema.HercWeapon(slot.Mount), slot.Weapon), (_source.Schema.HercAmmunition(slot.Mount), slot.Ammo) })
				.ToList(), option)
			: WhyFixed(guid);

	/// <summary>Makes the edit asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}

	private bool Has(short guid) => _source.Layout.Entry(MissionSchema.MechRow, guid) != null;

	private short Ammunition(short guid, int mount, int weapon, MsnRecordId? option) => Fit(guid, option) is { } herc
		? AmmoFor(herc.Type, mount, weapon)
		: RosterFit.Filler;

	private string? SetChassis(short guid, int chassis, MsnRecordId? option) => NewHercFit(chassis) is var (weapons, guidance)
		? Write(guid, RosterFit.Chassis(_source.Schema, (short)chassis, weapons, guidance), option)
		: NoFit(chassis);

	// Writes each of <fields> whose value differs, as one change and one step of the history.
	private string? Write(short guid, IReadOnlyList<(MsnField Field, short Value)> fields, MsnRecordId? option) {
		if (WhyFixed(guid) is { } reason) {
			return reason;
		}

		var source = _source;
		if (!RosterFit.Differs(source, guid, fields, option)) {
			return null;
		}

		MsnEdit change;
		try {
			change = _sync.Run(() => RosterFit.Write(source, guid, fields, option, weapon => TakesGuidance(weapon)));
		} catch (InvalidOperationException ex) {
			return ex.Message;
		}

		// Nothing written, when every field that differs is one a template keeps.
		if (change.Rows.Any()) {
			_history.Record(new RecordsEdit(_sync, change));
		}

		return null;
	}

	// The fields the herc's view edits: its type, and each mount's weapon and ammunition type.
	private IEnumerable<MsnField> FitFields(short guid) {
		yield return _source.Schema.RosterType(MissionSchema.MechRow);
		foreach (int mount in Mounts(Fit(guid, null)!.Value.Type)) {
			yield return _source.Schema.HercWeapon(mount);
			yield return _source.Schema.HercAmmunition(mount);
		}
	}
}
