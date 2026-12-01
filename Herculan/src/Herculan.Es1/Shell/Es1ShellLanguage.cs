using Herculan.Engine.Content;

namespace Herculan.Es1.Shell;

/// <summary>
/// The expansion shell's choice of names by its language: each reader of <c>Shell_Language</c> (<c>ES1XGO 00077c44</c>)
/// picks one of three names (docs/es1/formats/bst-battle-sets.md#the-expansions-languages). The base game's shell runs in
/// English, whose names are the base's, so its readers pick the same way.
/// </summary>
public static class Es1ShellLanguage {
	/// <summary>The English, French or German value for the language.</summary>
	/// <typeparam name="T">The value's type.</typeparam>
	/// <param name="language">The shell's language.</param>
	/// <param name="english">The English value.</param>
	/// <param name="french">The French value.</param>
	/// <param name="german">The German value.</param>
	public static T Pick<T>(GameLanguage language, T english, T french, T german) => language switch {
		GameLanguage.French => french,
		GameLanguage.German => german,
		_ => english,
	};

	/// <summary>
	/// The folder of the shell text, the menus' text and the talking heads' text, <c>eng</c>, <c>fre</c> or <c>ger</c>;
	/// also the mission text's extension.
	/// </summary>
	/// <param name="language">The shell's language.</param>
	public static string TextFolder(GameLanguage language) => Pick(language, "eng", "fre", "ger");
}
