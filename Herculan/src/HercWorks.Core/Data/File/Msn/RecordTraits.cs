namespace HercWorks.Core.Data.File.Msn;

/// <summary>A <c>.MSN</c> record of either game that the load keeps only while a row-1 condition holds.</summary>
public interface IConditioned {
	/// <summary>The condition's row-1 GUID, <c>-1</c> for none.</summary>
	short ConditionRef { get; set; }
}

/// <summary>A <c>.MSN</c> record of either game that can copy its fields from the template a random table picks (docs/retail/formats/msn-mission-file.md#random-tables).</summary>
public interface IRandomPicker {
	/// <summary>The random table key, <c>-1</c> for a record that picks from none.</summary>
	short RandomTableKey { get; set; }
}
