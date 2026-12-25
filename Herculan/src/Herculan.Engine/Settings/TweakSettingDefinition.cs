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
	/// <param name="iD">The setting's identifier (<see cref="SettingDefinition{T}.ID"/>).</param>
	/// <param name="category">The Tweaks window's heading it is listed under.</param>
	/// <param name="defaultValue">The value it takes with none stored.</param>
	/// <param name="recommendedValue">The value the "Recommended" preset applies.</param>
	/// <param name="hidden">Whether the Tweaks window leaves it out.</param>
	/// <param name="disabledWhen">
	/// The game's test of whether the tweak is disabled, or null for one that never is (<see cref="SettingDefinition{T}.IsDisabled"/>).
	/// </param>
	/// <param name="disabledReasonKey">
	/// The localization key of why it is disabled, which the Tweaks window shows as its tooltip; required with
	/// <paramref name="disabledWhen"/>.
	/// </param>
	public TweakSettingDefinition(string iD, TweakCategory category, T defaultValue, T recommendedValue, bool hidden = false,
			Func<bool>? disabledWhen = null, string? disabledReasonKey = null) : base(iD, defaultValue, recommendedValue, hidden, disabledWhen, disabledReasonKey) {
		Category = category;
	}

	public TweakCategory Category { get; }
}
