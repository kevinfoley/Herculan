namespace HercWorks.Core.Data.File.Msn;

/// <summary>A record of an <c>.MSN</c>: its row (1 to 17) and its index in that row of <see cref="MissionFile"/>.</summary>
public readonly record struct MsnRecordId(int Row, int Index);

/// <summary>Where one word of a merged record came from.</summary>
/// <param name="Record">The record that supplies the word.</param>
/// <param name="CopiedFrom">The template the record took the word from, or null for one it holds itself.</param>
public readonly record struct WordSource(MsnRecordId Record, MsnRecordId? CopiedFrom);
