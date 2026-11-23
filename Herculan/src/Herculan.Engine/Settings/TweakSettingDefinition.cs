namespace Herculan.Engine.Settings;

public enum TweakCategory {
	Cosmetic, AI, Functional, Input
}

public interface ITweakSettingDefinition<T> : ISettingDefinition<T> {
	public TweakCategory Category { get; }
}

/// <summary>
/// The schema for one tweak setting — see <see cref="TweakSettingDefinitions"/> for the
/// full catalog and <see cref="TweakSettings"/> for where the chosen values live. A definition
/// carries no state of its own beyond its identity, its default and recommended values and the game's test of whether it is
/// disabled, so a single static instance is shared by every <see cref="TweakSettings"/> instance and doubles as the
/// dictionary key those instances store their value under.
/// </summary>
public class TweakSettingDefinition<T> : SettingDefinition<T>, ITweakSettingDefinition<T> {
	private readonly Func<bool>? _disabledWhen;

	/// <param name="iD">The setting's identifier (<see cref="SettingDefinition{T}.ID"/>).</param>
	/// <param name="category">The Tweaks window's heading it is listed under.</param>
	/// <param name="defaultValue">The value it takes with none stored.</param>
	/// <param name="recommendedValue">The value the "Recommended" preset applies.</param>
	/// <param name="hidden">Whether the Tweaks window leaves it out.</param>
	/// <param name="disabledWhen">
	/// The game's test of whether the tweak is disabled, or null for one that never is (<see cref="IsDisabled"/>).
	/// </param>
	/// <param name="disabledReasonKey">
	/// The localization key of why it is disabled, which the Tweaks window shows as its tooltip; required with
	/// <paramref name="disabledWhen"/>.
	/// </param>
	public TweakSettingDefinition(string iD, TweakCategory category, T defaultValue, T recommendedValue, bool hidden = false,
			Func<bool>? disabledWhen = null, string? disabledReasonKey = null) : base(iD, defaultValue, recommendedValue, hidden) {
		if ((disabledWhen == null) != (disabledReasonKey == null)) {
			throw new ArgumentException("A disabled test needs a reason key, and a reason key a test.", nameof(disabledReasonKey));
		}

		Category = category;
		_disabledWhen = disabledWhen;
		DisabledReasonKey = disabledReasonKey;
	}

	public TweakCategory Category { get; }

	/// <summary>
	/// Whether the running game makes the tweak unnecessary, by the test it supplied: the Tweaks window greys its checkbox
	/// and leaves it out of its presets, and its stored value is kept. The game's code takes its own path then, whatever the
	/// value; the test only tells the window.
	/// </summary>
	public bool IsDisabled => _disabledWhen?.Invoke() == true;

	/// <summary>The localization key of why <see cref="IsDisabled"/>, or null for a tweak that is never disabled.</summary>
	public string? DisabledReasonKey { get; }
}
