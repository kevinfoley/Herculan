using Herculan.Engine.Content;
using Herculan.Engine.Install;
using Herculan.Engine.Localization;
using Herculan.Es1.Install;
using HercWorks.Core.Io.Transform;
using ImGuiNET;

namespace Herculan.Es1.Host.Install;

/// <summary>
/// Metaltech: Earthsiege's side of the <see cref="InstallPanel"/>, which takes either of its discs.
/// The base game's disc is told by its <c>INSTALL.SCR</c> and
/// <c>GO.EXE</c> (<see cref="Es1Installer"/>), and the one choice is the size, the full install first chosen. The
/// expansion's disc is told by its <c>INSTALL\ENGLISH\INSTALL.SCR</c> and <c>VOL\PZONES1.VOL</c>
/// (<see cref="Es1ExpansionInstaller"/>), and it goes over the Metaltech: Earthsiege install at the destination, in the
/// layout the script takes by that install, as retail's <c>INSTALL.BAT</c> asks for the folder EarthSiege was installed
/// to. A finished install keeps its source as the disc the movies play from (<see cref="Es1Disc"/>), and a minimum or
/// medium one its programs and archives, as <c>ES.BAT</c> records the CD it came from. Retail's installers are the
/// discs' scripts under <c>COPYFILZ.EXE</c>.
/// </summary>
/// <param name="localization">The host's strings.</param>
/// <param name="expansionOnly">Whether only the expansion's disc is taken, as Settings' "Install the expansion" takes it.</param>
sealed class Es1DiscInstaller(LocalizationTable localization, bool expansionOnly = false) : IDiscInstaller {
	private const string ExpansionKeyPrefix = "es1_expansion_install";

	private static readonly Es1Installer.Size[] Sizes = [Es1Installer.Size.Minimum, Es1Installer.Size.Medium, Es1Installer.Size.Full];

	private Es1Installer? _installer;
	private Es1ExpansionInstaller? _expansion;
	private string? _disc;
	private Es1Installer.Size _size = Es1Installer.Size.Full;
	private long[]? _sizeBytes;

	// The destination the expansion's layout and size were last worked out for, and what they were; refreshed when the
	// field's text changes.
	private string? _overFor;
	private Es1ExpansionInstaller.Layout? _overLayout;
	private long _overBytes;

	public string KeyPrefix => "es1_install";

	public string MessageKey => (expansionOnly ? ExpansionKeyPrefix : KeyPrefix) + ".message";

	public string GameName => _expansion != null ? "the Metaltech: Earthsiege expansion" : "Metaltech: Earthsiege";

	public string DiscKeyPrefix => _expansion != null ? ExpansionKeyPrefix : KeyPrefix;

	public bool InstallsOver => _expansion != null;

	public long Bytes => _expansion != null ? _overBytes : _sizeBytes?[(int)_size] ?? 0;

	public bool Open(GameDisc disc, string location, out string message) {
		if (Es1ExpansionInstaller.Identify(disc) is { } expansion) {
			_expansion = expansion;
			_disc = disc.Location;
			_overFor = null;
			message = localization.GetStringOrKey(ExpansionKeyPrefix + ".found");
			return true;
		}

		if (expansionOnly || Es1Installer.Identify(disc) is not { } installer) {
			message = expansionOnly
				? string.Format(localization.GetStringOrKey(ExpansionKeyPrefix + ".not_expansion"), location,
					Es1ExpansionInstaller.ScriptPath, $@"VOL\{Es1Build.ExpansionArchiveName}")
				: string.Format(localization.GetStringOrKey("es1_install.not_es1"), location,
					Es1Installer.ScriptPath, RetailGameDetector.Es1Marker);
			return false;
		}

		_installer = installer;
		_disc = disc.Location;
		_sizeBytes = Sizes.Select(installer.PlanBytes).ToArray();
		message = localization.GetStringOrKey("es1_install.found");
		return true;
	}

	public void Close() {
		_installer = null;
		_expansion = null;
		_disc = null;
		_sizeBytes = null;
		_overFor = null;
	}

	public void DrawChoices() {
		if (_expansion != null) {
			ImGui.SeparatorText(localization.GetStringOrKey("install.size"));
			ImGui.PushTextWrapPos(0f);
			ImGui.TextDisabled(localization.GetStringOrKey(ExpansionKeyPrefix + ".layout_note"));
			ImGui.PopTextWrapPos();
			return;
		}

		ImGui.BeginDisabled(_installer == null);
		ImGui.SeparatorText(localization.GetStringOrKey("install.size"));
		foreach (var size in Sizes) {
			long megabytes = _sizeBytes is { } bytes ? InstallPanel.Megabytes(bytes[(int)size]) : 0;
			if (ImGui.RadioButton(string.Format(localization.GetStringOrKey(SizeKey(size)), megabytes), _size == size)) {
				_size = size;
			}
		}

		ImGui.PushTextWrapPos(0f);
		ImGui.TextDisabled(localization.GetStringOrKey("es1_install.size_note"));
		ImGui.PopTextWrapPos();
		ImGui.EndDisabled();
	}

	/// <summary>
	/// For the expansion's disc, the layout the script takes for the destination and its size, or why it refuses the
	/// folder.
	/// </summary>
	/// <param name="destination">The destination folder.</param>
	public void DrawDestination(string destination) {
		if (_expansion == null || destination.Length == 0) {
			return;
		}

		WorkOutOver(destination);
		ImGui.PushTextWrapPos(0f);
		if (_overLayout is { } layout) {
			ImGui.TextUnformatted(string.Format(localization.GetStringOrKey(LayoutKey(layout)), InstallPanel.Megabytes(_overBytes)));
		} else {
			ImGui.TextDisabled(OverRefusal(destination));
		}

		ImGui.PopTextWrapPos();
	}

	/// <summary>The script's <c>NoGame</c>: a folder without <c>vol\simsound.vol</c>.</summary>
	public string? OverRefusal(string destination) {
		WorkOutOver(destination);
		return _overLayout != null ? null
			: string.Format(localization.GetStringOrKey(ExpansionKeyPrefix + ".no_game"), destination, Es1ExpansionInstaller.GameArchivePath);
	}

	public Action<IProgress<InstallProgress>, CancellationToken> Copy(string destination) {
		string disc = _disc ?? throw new InvalidOperationException("No disc is open.");
		if (_expansion is { } expansion) {
			return (progress, cancellation) => {
				expansion.Install(destination, progress, cancellation);
				KeepDisc(disc, destination);
			};
		}

		var installer = _installer!;
		var size = _size;
		return (progress, cancellation) => {
			installer.Install(destination, size, progress, cancellation);
			KeepDisc(disc, destination);
		};
	}

	// The disc kept for the movies, and for a minimum or medium install the programs and archives left on it; a failed
	// write is logged, and the install stands without it, asking for the disc when it next starts.
	private static void KeepDisc(string disc, string installRoot) {
		if (Es1Disc.Check(disc, installRoot, out _) == null) {
			Es1Disc.Remember(installRoot, disc);
		}
	}

	private void WorkOutOver(string destination) {
		if (_expansion == null || destination == _overFor) {
			return;
		}

		_overFor = destination;
		_overLayout = null;
		_overBytes = 0;
		try {
			if (Directory.Exists(destination) && Es1ExpansionInstaller.LayoutOf(destination) is { } layout) {
				_overLayout = layout;
				_overBytes = _expansion.PlanBytes(destination);
			}
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) {
			_overLayout = null;
		}
	}

	private static string SizeKey(Es1Installer.Size size) => size switch {
		Es1Installer.Size.Minimum => "install.size_minimum",
		Es1Installer.Size.Medium => "install.size_medium",
		_ => "es1_install.size_full",
	};

	private static string LayoutKey(Es1ExpansionInstaller.Layout layout) => layout switch {
		Es1ExpansionInstaller.Layout.Minimum => ExpansionKeyPrefix + ".layout_minimum",
		Es1ExpansionInstaller.Layout.Medium => ExpansionKeyPrefix + ".layout_medium",
		_ => ExpansionKeyPrefix + ".layout_maximum",
	};
}
