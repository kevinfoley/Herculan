
namespace Herculan.Engine.Settings;

public interface ISettingDefinition<T> {
	public string ID { get; }
	public string DisplayNameKey { get; }
	public string DescriptionKey { get; }
	public T DefaultValue { get; }
	public T RecommendedValue { get; }
	public bool Hidden { get; }
}

public class SettingDefinition<T> : ISettingDefinition<T> {
	private readonly Func<bool>? _disabledWhen;

	/// <param name="id">The setting's identifier (<see cref="ID"/>).</param>
	/// <param name="defaultValue">The value it takes with none stored.</param>
	/// <param name="recommendedValue">The value the "Recommended" preset applies.</param>
	/// <param name="hidden">Whether the settings UI leaves it out.</param>
	/// <param name="disabledWhen">
	/// The game's test of whether the setting is disabled, or null for one that never is (<see cref="IsDisabled"/>).
	/// </param>
	/// <param name="disabledReasonKey">
	/// The localization key of why it is disabled, which the settings UI shows as its tooltip; required with
	/// <paramref name="disabledWhen"/>.
	/// </param>
	public SettingDefinition(string id, T defaultValue, T recommendedValue, bool hidden = false,
			Func<bool>? disabledWhen = null, string? disabledReasonKey = null) {
		if ((disabledWhen == null) != (disabledReasonKey == null)) {
			throw new ArgumentException("A disabled test needs a reason key, and a reason key a test.", nameof(disabledReasonKey));
		}

		_disabledWhen = disabledWhen;
		DisabledReasonKey = disabledReasonKey;
		ID = id;
		DisplayNameKey = $"{id}.display_name";
		DescriptionKey = $"{id}.description";
		DefaultValue = defaultValue;
		RecommendedValue = recommendedValue;
		Hidden = hidden;
	}

	/// <summary>
	/// Unique identifier, used for saving and loading the setting, and
	/// also as a prefix for localization keys.
	/// </summary>
	public string ID { get; }

	/// <summary>
	/// Key for the display name in localized strings.
	/// </summary>
	public string DisplayNameKey { get; }

	/// <summary>
	/// Key for the description in localized strings.
	/// </summary>
	public string DescriptionKey { get; }

	public T DefaultValue { get; }

	/// <summary>
	/// The value the settings UI's "Recommended" preset applies. Independent of
	/// <see cref="DefaultValue"/>, which follows the retail-by-default rule.
	/// </summary>
	public T RecommendedValue { get; }

	/// <summary>
	/// If true, this setting is not rendered in the settings UI. Use for
	/// future settings that have not been implemented in code yet.
	/// </summary>
	public bool Hidden { get; }

	/// <summary>
	/// Whether the setting does nothing in the running game, by the test the game supplied: the Tweaks window greys it and
	/// leaves it out of its presets, and its stored value is kept. The game's code takes its own path then, whatever the
	/// value; the test only tells the window.
	/// </summary>
	public bool IsDisabled => _disabledWhen?.Invoke() == true;

	/// <summary>The localization key of why <see cref="IsDisabled"/>, or null for a setting that is never disabled.</summary>
	public string? DisabledReasonKey { get; }
}