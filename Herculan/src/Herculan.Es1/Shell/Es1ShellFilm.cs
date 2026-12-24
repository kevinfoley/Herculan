using HercWorks.Core.Data.File;
using HercWorks.Core.Io.Transform.Shell;
using Herculan.Es1.Flic;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell;

/// <summary>
/// The expansion shell's <c>Shell_PlayFlic</c> (<c>ES1XGO 0000033c</c>)
/// (docs/es1/formats/dfl-flic.md#the-player-in-the-expansions-shell). The frames are decoded on host time as the shell's
/// work, and shown on the shell's visible page, which stands in for mode <c>0x13</c>'s screen.
///
/// <para>Retail also plays no film when the heap's largest free block is below 2,750,000 bytes, which this engine's memory
/// never is.</para>
/// </summary>
/// <param name="devices">The shell's devices.</param>
/// <param name="frame">The shell's frame, whose host time the film runs on.</param>
public sealed class Es1ShellFilm(Es1ShellDevices devices, Es1ShellFrame frame) {
	/// <summary>The milliseconds a frame both callers give, <c>0x43</c>, over the header's.</summary>
	private const int FrameMilliseconds = 67;

	/// <summary>The volume of the sound object a load makes, which the manager's master volume scales.</summary>
	private const int SoundVolume = 100;

	/// <summary>Reads a film by its path from the CD's root; null when it does not open.</summary>
	public required Func<string, byte[]?> ReadFilm { get; init; }

	/// <summary>Reads a film's sound by its DOS path; null when it does not open.</summary>
	public required Func<string, byte[]?> ReadSound { get; init; }

	/// <summary><c>RESOURCE.CFG</c>'s <c>[FlicPlayer]</c> <c>pathFlic</c>, read as a film opens.</summary>
	public required Func<string> ReadPathFlic { get; init; }

	/// <summary>
	/// The film's playing, to run as the shell's work, or null when the film does not open, retail's answer 0, for the
	/// caller to play its script. A file that opens and is no flic plays nothing and still counts as played, as in retail.
	/// </summary>
	/// <param name="path">The film's path, from the CD's root.</param>
	public IEnumerable<Es1ShellWait>? Play(string path) => ReadFilm(path) is { } bytes ? Play(path, bytes) : null;

	/// <summary>
	/// <c>Flic_PlayFile</c> (<c>ES1XGO 000027a8</c>) and what follows it in <c>Shell_PlayFlic</c>. Where retail's mode set
	/// and new display leave video memory cleared, the four pages and the whole palette are cleared here.
	/// </summary>
	private IEnumerable<Es1ShellWait> Play(string path, byte[] bytes) {
		var display = devices.Display;
		ClearScreen();
		display.DrawPage = display.VisiblePage;

		// The host frame the file was read in ends here, so its time does not count toward the film's clock.
		yield return Es1ShellWait.NextHostFrame;

		if (Parse(path, bytes) is { } flic) {
			using var sound = OpenSound();
			var player = new Es1FlicPlayer(flic, new Es1FlicSwitches(FrameMilliseconds, 0, devices.Sound.Manager == null), sound,
				Es1FlicTiming.Shell, ReadKey);
			var cells = new ushort[Es1FlicDecoder.ScreenWidth * Es1FlicDecoder.ScreenHeight];
			int screenShown = player.Decoder.ScreenVersion, dacShown = player.Decoder.DacVersion;
			player.Advance(0);
			while (true) {
				Show();
				if (player.Ended) {
					break;
				}

				yield return Es1ShellWait.NextHostFrame;
				player.Advance(frame.HostFrameElapsed.TotalSeconds);
			}

			void Show() {
				var decoder = player.Decoder;
				if (decoder.ScreenVersion != screenShown) {
					for (int i = 0; i < cells.Length; i++) {
						cells[i] = decoder.Screen[i];
					}

					display.WriteRect(0, 0, Es1FlicDecoder.ScreenWidth - 1, Es1FlicDecoder.ScreenHeight - 1, cells);
					screenShown = decoder.ScreenVersion;
				}

				if (decoder.DacVersion != dacShown) {
					frame.UploadPalette?.Invoke(Es1FlicHost.Palette(decoder.Dac));
					dacShown = decoder.DacVersion;
				}
			}
		}

		// Machine_Close (ES1XGO 00001020) stops every other sound the manager plays; the film's own ended with its list above.
		if (devices.Sound.Manager is { } manager) {
			for (int slot = 0; slot < Sound.Es1SoundManager.ObjectSlots; slot++) {
				manager.GetObject(slot)?.Stop();
			}
		}

		ClearScreen();
		devices.CreateDisplay();
		frame.RepollInputBlock();
	}

	/// <summary>The four pages cleared to color 0 and the palette to black.</summary>
	private void ClearScreen() {
		for (int page = 0; page < Es1VideoMemory.PageCount; page++) {
			devices.Display.ClearPage(page, 0);
		}

		frame.UploadPalette?.Invoke(Es1FlicHost.Palette(new byte[256 * 3]));
	}

	/// <summary>
	/// The film's sounds, on the sound manager's device and at its master volume; with no manager the film is quiet. Retail
	/// loads each sound as the manager's sample 14. This list leaves that sample alone, and the one track played as sample 14
	/// has its file set just before it plays (<see cref="Es1ShellScreens.PlayBattleSetOpening"/>).
	/// </summary>
	private Es1FlicSound OpenSound() {
		var manager = devices.Sound.Manager;
		return new Es1FlicSound(manager?.Driver.Backend ?? new Engine.Audio.NullAudioBackend(), ReadPathFlic(), ReadSound,
			manager?.Driver.Volumes, SoundVolume * (manager?.MasterVolume ?? 0) / 10000f, stopUnloads: true);
	}

	/// <summary><c>Dos_KeyAvailable</c> and <c>Dos_ReadKeyNoEcho</c>: whether a key no subscriber claimed was waiting, read.</summary>
	private bool ReadKey() => devices.BiosKeys.KeyAvailable && devices.BiosKeys.Read() != 0;

	/// <summary>
	/// The film's file as a flic, or null when it is none, which retail reports nothing for. Engine guard: retail plays a
	/// damaged flic up to the frame it cannot read; the reader refuses the whole file, and the host's error output says so.
	/// </summary>
	private static Es1Flic? Parse(string path, byte[] bytes) {
		try {
			return new Es1FlicTransformer().Parse(bytes) is { Magic: Es1Flic.FlcMagic or Es1Flic.FliMagic } flic ? flic : null;
		} catch (InvalidDataException ex) {
			Console.Error.WriteLine($"{path} is not played: {ex.Message}");
			return null;
		}
	}
}
