using Herculan.Engine.Settings;
using Herculan.Es2.Sim;

namespace Herculan.Es2.Cockpit;

/// <summary>
/// The names the damage detail's weapons view prints (docs/retail/simulation/heads-down-display.md#damage-detail--page-1):
/// retail's name array (<c>004d1d94</c>), an entry per mount, over the buffer (<c>004d1dbc</c>) each update refills in mount
/// order. It outlives the subject, so an entry an update leaves alone names whatever its buffer slot holds since.
/// </summary>
public sealed class HddWeaponNames {
	/// <summary>An entry that points at no name.</summary>
	private const int Unset = -1;

	private readonly List<string> _buffer = [];
	private readonly List<int> _entries = [];

	/// <summary>
	/// <b>This engine's own:</b> whether an empty hardpoint's entry is cleared, which leaves its row blank. Retail keeps the
	/// entry. From <see cref="TweakSettingDefinitions.FixEmptyHardpointNames"/>.
	/// </summary>
	public static bool BlankEmptyHardpoints =>
		TweakSettings.Current.GetSettingValue(TweakSettingDefinitions.FixEmptyHardpointNames);

	/// <summary>The weapons view's rebuild in <c>HddDamageScreen_Update</c> (<c>00450c54</c>), run each time the view is drawn.</summary>
	/// <param name="machine">The subject.</param>
	public void Update(MechObject machine) {
		var mounts = machine.Weapons.Slots;
		int filled = 0;
		for (int i = 0; i < mounts.Count; i++) {
			if (i == _entries.Count) {
				_entries.Add(Unset);
			}

			if (mounts[i] is { } mount) {
				if (filled == _buffer.Count) {
					_buffer.Add(mount.Name);
				} else {
					_buffer[filled] = mount.Name;
				}

				_entries[i] = filled++;
			} else if (BlankEmptyHardpoints) {
				_entries[i] = Unset;
			}
		}
	}

	/// <summary>The name a row prints: that of the mount whose <c>.GL</c> record carries the row's slot.</summary>
	/// <param name="machine">The subject.</param>
	/// <param name="row">The row, a <c>.GL</c> slot.</param>
	/// <returns>The name, or null for an entry nothing has set and for a slot no record carries.</returns>
	public string? RowName(MechObject machine, int row) {
		int mount = Array.FindIndex(machine.Hardpoints?.Hardpoints ?? [], record => record.LoadoutSlot == row);
		return mount >= 0 && mount < _entries.Count && _entries[mount] != Unset ? _buffer[_entries[mount]] : null;
	}
}
