using HercWorks.Core.Io;
using Herculan.Engine.Content;

namespace Herculan.Engine.Install;

/// <summary>How far an install has got, for a progress bar.</summary>
public readonly record struct InstallProgress(int FileIndex, int FileCount, string File, long BytesDone, long BytesTotal);

/// <summary>
/// An <see cref="IProgress{T}"/> that runs a callback on the reporting thread itself.
/// <see cref="Progress{T}"/> posts to the creating thread's synchronization context, which neither the console nor
/// the ImGui frame loop has.
/// </summary>
/// <param name="report">The callback.</param>
public sealed class ActionProgress<T>(Action<T> report) : IProgress<T> {
	public void Report(T value) => report(value);
}

/// <summary>
/// What every game's install from a disc (<see cref="GameDisc"/>) shares: the destination's checks, the copy of a plan
/// of (disc path, install path) pairs with progress and cancellation, and the removal of what a failed copy wrote; and
/// the staged copy of a plan over an existing install (<see cref="CopyOver"/>).
/// Each game's installer decides the plan and the files written after it. This engine's own; nothing on the disc is run.
/// </summary>
public static class DiscCopy {
	/// <summary>Why a directory cannot be installed into (<see cref="CheckDestination"/>).</summary>
	public enum DestinationProblem {
		IsAFile,
		NotEmpty,
		InsideDisc,
	}

	/// <summary>
	/// Why a destination cannot be installed into from a source, or null when it can: it
	/// must be a new or empty directory, outside the source when the source is a directory.
	/// </summary>
	/// <param name="source">The disc copied from.</param>
	/// <param name="destination">The directory copied into.</param>
	public static DestinationProblem? CheckDestination(GameDisc source, string destination) {
		string full = Path.GetFullPath(destination);
		if (File.Exists(full)) {
			return DestinationProblem.IsAFile;
		}

		if (Directory.Exists(full) && Directory.EnumerateFileSystemEntries(full).Any()) {
			return DestinationProblem.NotEmpty;
		}

		if (source.Image == null) {
			string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source.Location)) + Path.DirectorySeparatorChar;
			if ((full + Path.DirectorySeparatorChar).StartsWith(root, StringComparison.OrdinalIgnoreCase)) {
				return DestinationProblem.InsideDisc;
			}
		}

		return null;
	}

	/// <summary>The bytes free on the drive holding a destination, or null when that cannot be told.</summary>
	/// <param name="destination">The destination directory.</param>
	public static long? FreeSpace(string destination) {
		try {
			return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(destination))!).AvailableFreeSpace;
		} catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException) {
			return null;
		}
	}

	/// <summary>The bytes a plan copies from a source; a file missing from the disc counts as nothing.</summary>
	/// <param name="source">The disc copied from.</param>
	/// <param name="plan">The files copied, each a source and a destination path.</param>
	public static long PlanBytes(GameDisc source, IReadOnlyList<(string Source, string Destination)> plan) =>
		plan.Sum(file => {
			using var stream = source.OpenRead(file.Source);
			return stream?.Length ?? 0;
		});

	/// <summary>
	/// Copies a plan from a source into a destination, then runs
	/// the write-after callback (install root, the list of files written), which adds each file it writes to the list.
	/// A failure or a cancellation removes what was written and rethrows.
	/// </summary>
	/// <param name="source">The disc copied from.</param>
	/// <param name="destination">The directory copied into.</param>
	/// <param name="plan">The files copied, each a source and a destination path.</param>
	/// <param name="writeAfter">Runs after the copy; adds each file it writes to the list.</param>
	/// <param name="progress">Receives progress reports.</param>
	/// <param name="cancellation">Cancels the copy.</param>
	/// <exception cref="InvalidOperationException">The destination is refused, a file the plan names is not on the
	/// disc, or there is not room for it.</exception>
	public static void Copy(GameDisc source, string destination, IReadOnlyList<(string Source, string Destination)> plan,
			Action<string, List<string>>? writeAfter, IProgress<InstallProgress>? progress, CancellationToken cancellation) {
		string root = Path.GetFullPath(destination);
		if (CheckDestination(source, root) is { } refusal) {
			throw new InvalidOperationException($"{root} cannot be installed into: {refusal}.");
		}

		if (plan.FirstOrDefault(file => !source.FileExists(file.Source)) is { Source: not null } missing) {
			throw new InvalidOperationException($"The disc has no {missing.Source}.");
		}

		long total = PlanBytes(source, plan);
		if (FreeSpace(root) is { } free && free < total) {
			throw new InvalidOperationException($"{root} has {free:N0} bytes free; the install needs {total:N0}.");
		}

		bool created = !Directory.Exists(root);
		var written = new List<string>();
		try {
			Directory.CreateDirectory(root);
			var buffer = new byte[1 << 20];
			long done = 0;
			for (int i = 0; i < plan.Count; i++) {
				var (from, relative) = plan[i];
				string target = Under(root, relative);
				Directory.CreateDirectory(Path.GetDirectoryName(target)!);
				using var input = source.OpenRead(from)
					?? throw new InvalidOperationException($"The disc has no {from}.");
				written.Add(target);
				using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write)) {
					for (int read; (read = input.Read(buffer)) > 0;) {
						cancellation.ThrowIfCancellationRequested();
						output.Write(buffer, 0, read);
						done += read;
						progress?.Report(new InstallProgress(i, plan.Count, relative, done, total));
					}
				}
			}

			writeAfter?.Invoke(root, written);
			progress?.Report(new InstallProgress(plan.Count, plan.Count, "", total, total));
		} catch {
			Undo(root, created, written);
			throw;
		}
	}

	/// <summary>
	/// Puts a plan into an existing install, staged so that a failure or a cancellation leaves the install as it was: each
	/// copy and write goes under a temporary name beside its target, and only once all of them have succeeded is each file
	/// the plan replaces or deletes renamed aside, each new one renamed into place, and the files set aside deleted. A
	/// failure while renaming puts the files set aside back. Each target is the file already there whose path matches it
	/// ignoring case, or a new one named as the plan names it. Cancellation is honored while copying, before anything in
	/// the install has changed. This engine's own.
	/// </summary>
	/// <param name="source">The disc the plan's copies come from.</param>
	/// <param name="root">The install's root folder.</param>
	/// <param name="plan">What to copy, write and delete.</param>
	/// <param name="progress">Told of each block copied, and of the end; null for none.</param>
	/// <param name="cancellation">Honored while copying.</param>
	/// <exception cref="InvalidOperationException">The install is not a folder, a file the plan names is not on the
	/// disc, or there is not room for the copies.</exception>
	public static void CopyOver(GameDisc source, string root, OverPlan plan, IProgress<InstallProgress>? progress,
			CancellationToken cancellation) {
		root = Path.GetFullPath(root);
		if (!Directory.Exists(root)) {
			throw new InvalidOperationException($"{root} is not a folder.");
		}

		if (plan.Copies.FirstOrDefault(file => !source.FileExists(file.Source)) is { Source: not null } missing) {
			throw new InvalidOperationException($"The disc has no {missing.Source}.");
		}

		long total = PlanBytes(source, plan.Copies);
		if (FreeSpace(root) is { } free && free < total) {
			throw new InvalidOperationException($"{root} has {free:N0} bytes free; the install needs {total:N0}.");
		}

		// Each staged file and the target it replaces; the folders this made, to remove should it fail.
		var staged = new List<(string Temporary, string Target)>();
		var madeFolders = new List<string>();
		void MakeFolderFor(string target) {
			string folder = Path.GetDirectoryName(target)!;
			var missingFolders = new List<string>();
			for (string? f = folder; f != null && !Directory.Exists(f); f = Path.GetDirectoryName(f)) {
				missingFolders.Add(f);
			}

			Directory.CreateDirectory(folder);
			madeFolders.AddRange(missingFolders);
		}

		string Stage(string relative) {
			string target = TargetUnder(root, relative);
			MakeFolderFor(target);
			string temporary = target + StagedSuffix;
			staged.Add((temporary, target));
			return temporary;
		}

		try {
			var buffer = new byte[1 << 20];
			long done = 0;
			for (int i = 0; i < plan.Copies.Count; i++) {
				var (from, relative) = plan.Copies[i];
				using var input = source.OpenRead(from) ?? throw new InvalidOperationException($"The disc has no {from}.");
				using var output = new FileStream(Stage(relative), FileMode.Create, FileAccess.Write);
				for (int read; (read = input.Read(buffer)) > 0;) {
					cancellation.ThrowIfCancellationRequested();
					output.Write(buffer, 0, read);
					done += read;
					progress?.Report(new InstallProgress(i, plan.Copies.Count, relative, done, total));
				}
			}

			foreach (var (relative, bytes) in plan.Writes) {
				File.WriteAllBytes(Stage(relative), bytes);
			}

			cancellation.ThrowIfCancellationRequested();
		} catch {
			RemoveStaged(staged, madeFolders);
			throw;
		}

		Commit(root, staged, plan.Deletes, madeFolders);
		progress?.Report(new InstallProgress(plan.Copies.Count, plan.Copies.Count, "", total, total));
	}

	/// <summary>
	/// What <see cref="CopyOver"/> puts into an existing install: the copies from the disc as (disc path, install path)
	/// pairs, the files written, and the install's files deleted, each path relative to the install.
	/// </summary>
	public sealed record OverPlan(IReadOnlyList<(string Source, string Destination)> Copies,
		IReadOnlyList<(string Destination, byte[] Bytes)> Writes, IReadOnlyList<string> Deletes);

	private const string StagedSuffix = ".herculan-new", SetAsideSuffix = ".herculan-old";

	// The file under root that relative names, matched ignoring case (Under's check applied).
	private static string TargetUnder(string root, string relative) {
		string target = CaseInsensitivePath.Combine(root, relative);
		Under(root, Path.GetRelativePath(root, target));
		return target;
	}

	// Renames every staged file into place and deletes the plan's deletes, each replaced or deleted file first set aside;
	// on a failure the new files are removed and those set aside put back, and the failure rethrown.
	private static void Commit(string root, List<(string Temporary, string Target)> staged, IReadOnlyList<string> deletes,
			List<string> madeFolders) {
		var setAside = new List<(string Aside, string Target)>();
		var placed = new List<string>();
		try {
			foreach (string relative in deletes) {
				string target = TargetUnder(root, relative);
				if (File.Exists(target)) {
					File.Move(target, target + SetAsideSuffix, overwrite: true);
					setAside.Add((target + SetAsideSuffix, target));
				}
			}

			foreach (var (temporary, target) in staged) {
				if (File.Exists(target)) {
					File.Move(target, target + SetAsideSuffix, overwrite: true);
					setAside.Add((target + SetAsideSuffix, target));
				}

				File.Move(temporary, target);
				placed.Add(target);
			}
		} catch {
			try {
				foreach (string target in placed) {
					File.Delete(target);
				}

				foreach (var (aside, target) in setAside) {
					File.Move(aside, target, overwrite: true);
				}
			} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
				Console.Error.WriteLine($"Could not put {root} back as it was: {ex.Message}. The files set aside end in {SetAsideSuffix}.");
			}

			RemoveStaged(staged, madeFolders);
			throw;
		}

		foreach (var (aside, _) in setAside) {
			try {
				File.Delete(aside);
			} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
				Console.Error.WriteLine($"Could not delete {aside}: {ex.Message}");
			}
		}
	}

	// Removes the staged files still under their temporary names, then the folders the copy made, deepest first.
	private static void RemoveStaged(List<(string Temporary, string Target)> staged, List<string> madeFolders) {
		try {
			foreach (var (temporary, _) in staged.Where(file => File.Exists(file.Temporary))) {
				File.Delete(temporary);
			}

			foreach (string folder in madeFolders.Distinct().OrderByDescending(path => path.Length)) {
				if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) {
					Directory.Delete(folder);
				}
			}
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Could not remove the staged files: {ex.Message}");
		}
	}

	/// <summary>
	/// A relative path under a root. Every destination is an installer's constant or a disc
	/// file's name; this keeps it so should one ever be wrong.
	/// </summary>
	/// <param name="root">The root folder.</param>
	/// <param name="relative">The relative path.</param>
	/// <exception cref="InvalidOperationException">The path leaves the install.</exception>
	public static string Under(string root, string relative) {
		string full = Path.GetFullPath(Path.Combine(root, relative));
		return full.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
			? full
			: throw new InvalidOperationException($"{relative} is outside the install.");
	}

	// Removes what an install that failed wrote: its files, then the directories left empty, then the
	// destination itself when the install made it.
	private static void Undo(string root, bool created, List<string> written) {
		try {
			foreach (string file in written.Where(File.Exists)) {
				File.Delete(file);
			}

			if (!Directory.Exists(root)) {
				return;
			}

			foreach (string directory in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
					.OrderByDescending(path => path.Length)) {
				if (!Directory.EnumerateFileSystemEntries(directory).Any()) {
					Directory.Delete(directory);
				}
			}

			if (created && !Directory.EnumerateFileSystemEntries(root).Any()) {
				Directory.Delete(root);
			}
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Could not remove the partial install in {root}: {ex.Message}");
		}
	}
}
