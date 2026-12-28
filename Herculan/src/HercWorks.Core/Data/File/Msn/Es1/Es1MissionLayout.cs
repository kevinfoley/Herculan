namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>A <see cref="MissionLayout"/> of an ES1 mission, whose file holds nothing beyond the rows the shared layout covers.</summary>
public sealed class Es1MissionLayout : MissionLayout {
	private Es1MissionLayout(Es1MissionFile file) : base(Es1MissionSchema.Instance, file) {
	}

	/// <summary>The layout of a mission file.</summary>
	/// <param name="file">The mission file, in the loader's layout.</param>
	public static Es1MissionLayout Build(Es1MissionFile file) => new(file);
}
