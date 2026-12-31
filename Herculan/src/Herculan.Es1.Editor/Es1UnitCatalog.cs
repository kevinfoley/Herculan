using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Dbsim;
using Herculan.Engine.Content;
using Herculan.Es1.Mfd;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>
/// The HERC, flyer and structure types an install has, each under the name the MFD's status screen prints
/// (docs/es1/simulation/mfd-status-screen.md#the-paint): the base game's from its string table, and the Expansion Pack's HERCs and
/// flyers from their own data files. A HERC type whose data file is missing, or a
/// flyer type with any file missing, is not offered: the Expansion Pack lists two flyers it has no model for.
/// </summary>
internal sealed class Es1UnitCatalog {
	private readonly Dictionary<int, IReadOnlyList<(int Type, string Name)>> _types = new();
	private readonly Es1EditorSettings _settings;

	/// <param name="content">The simulator's volumes.</param>
	/// <param name="builder">What the units are built from.</param>
	/// <param name="settings">Whose <see cref="Es1EditorSettings.BaseGameOnly"/> is followed.</param>
	public Es1UnitCatalog(GameContent content, Es1UnitBuilder builder, Es1EditorSettings settings) {
		_settings = settings;
		bool expansion = builder.Globals.Build.IsExpansion;
		var strings = Es1LanguageStrings.Load(content);
		_types[MissionSchema.MechRow] = Read(content, "MECHS.NAM", (type, data) => expansion
				? Ascii(new Es1HercSimDataTransformer().Parse(data)?.NameBytes)
				: strings?.Text(Es1MfdStatusScreen.ChassisGroup, type))
			.Where(entry => Es1UnitGroups.Knows(MissionSchema.MechRow, entry.Type)).ToList();
		_types[MissionSchema.FlyerRow] = Read(content, "FLYERS.NAM", (type, _) => expansion
			? Ascii(builder.FlyerType((short)type)?.Data.Bytes12)
			: strings?.Text(Es1MfdStatusScreen.FlyerGroup, 0))
			.Where(entry => builder.FlyerType((short)entry.Type) != null).ToList();
		_types[MissionSchema.StructureRow] = builder.StructureTypes.Types
			.Select(type => ((int)type.Type, Label(strings?.Text(Es1MfdStatusScreen.BaseGroup, type.Index), type.Type))).ToList();
	}

	/// <summary>The types the install has for a roster row, in type order. <see cref="Offers"/> says which are offered.</summary>
	/// <param name="row">The roster row.</param>
	public IReadOnlyList<(int Type, string Name)> Of(int row) => _types[row];

	/// <summary>The name of a type, or <c>Type n</c> for one the install has nothing for.</summary>
	/// <param name="row">The roster row.</param>
	/// <param name="type">The type.</param>
	public string NameOf(int row, int type) => Of(row).FirstOrDefault(entry => entry.Type == type).Name ?? $"Type {type}";

	/// <summary>
	/// Whether a type is listed for a team: every type is, but the Cybrids are not offered the chassis the player pilots, this
	/// editor's choice, as in Earthsiege 2, and <see cref="Es1EditorSettings.BaseGameOnly"/> leaves out the Expansion Pack's.
	/// </summary>
	/// <param name="row">The roster row.</param>
	/// <param name="type">The type.</param>
	/// <param name="team">The team.</param>
	public bool Offers(int row, int type, Team team) =>
		(row != MissionSchema.MechRow || team != Team.Cybrid || Es1UnitGroups.IsCybrid(type))
		&& !(_settings.BaseGameOnly && Es1ExpansionContent.IsType(row, (short)type));

	// The types of a name list that have a data file, each named by its number and file.
	private static List<(int Type, string Name)> Read(GameContent content, string list, Func<int, byte[], string?> name) {
		var files = new NameListTransformer().Parse(content.ReadRequired("nam", list))?.Names ?? [];
		var types = new List<(int, string)>();
		for (int i = 0; i < files.Length; i++) {
			if (files[i] is { Length: > 0 } file && content.Read("dat", file + ".DAT") is { } data) {
				types.Add((i, Label(name(i, data), i)));
			}
		}

		return types;
	}

	private static string Label(string? name, int type) => string.IsNullOrWhiteSpace(name) ? $"Type {type}" : $"{name.Trim()} ({type})";

	private static string? Ascii(byte[]? name) => name == null ? null
		: System.Text.Encoding.ASCII.GetString(name.TakeWhile(b => b != 0).ToArray()).ToUpperInvariant();
}
