using HercWorks.Core.Data.File;

namespace Herculan.Es1.Messages;

/// <summary>A string of a loaded <c>.STR</c>, the text pointer a slot holds.</summary>
/// <param name="Group">The string's group.</param>
/// <param name="Entry">Its place in the group.</param>
public readonly record struct Es1StringRef(int Group, int Entry);

/// <summary>
/// An index slot, which <c>SystemMessages_Index</c> fills for one message id
/// (docs/es1/simulation/cockpit-messages.md#the-string-files).
/// </summary>
/// <param name="Text">The first string with the id, or none.</param>
/// <param name="Count">How many strings carry the id, the variants a post rolls between.</param>
/// <param name="Attributes">The text's attribute bytes, or none.</param>
public readonly record struct Es1MessageSlot(Es1StringRef? Text, byte Count, byte[]? Attributes);

/// <summary>
/// One of the message boxes' string tables and the index <c>SystemMessages_Index</c> (<c>ES1DBSIM 0002f1ec</c>) fills
/// from it (docs/es1/simulation/cockpit-messages.md#the-string-files).
///
/// <para>The index has a slot for every byte id, an engine guard: retail's indexes are shorter and lie back to back, so
/// an id past the end of one reaches into the next.</para>
/// </summary>
public sealed class Es1MessageTable {
	private readonly Es1MessageSlot[] _index = new Es1MessageSlot[256];
	private StringFile? _file;

	/// <summary>Whether a file is loaded, retail's <c>StrTable_FirstString</c> (<c>00045114</c>) test.</summary>
	public bool Loaded => _file != null;

	/// <summary>The index slot of a message id.</summary>
	/// <param name="id">The message id.</param>
	public Es1MessageSlot this[byte id] => _index[id];

	/// <summary>The text of a string reference, or none.</summary>
	/// <param name="text">The string reference, or null.</param>
	public string? Text(Es1StringRef? text) => text is { } at ? _file?.Group(at.Group)[at.Entry].Text : null;

	/// <summary>
	/// <c>SystemMessages_Index</c>'s load and walk for this table
	/// (docs/es1/simulation/cockpit-messages.md#the-string-files). Only the file's first group is indexed, as retail's.
	/// A file that is missing or does not parse leaves the table as it was.
	///
	/// <para>An entry with no attribute bytes is indexed under id 0 here; retail reads the next entry's first byte. No
	/// retail entry has none.</para>
	/// </summary>
	/// <param name="file">The string file, or null.</param>
	public void Index(StringFile? file) {
		if (file == null) {
			return;
		}

		_file = file;
		var group = file.Group(0);
		for (int entry = 0; entry < group.Count; entry++) {
			var attributes = group[entry].Attributes;
			byte id = attributes.Length > 0 ? attributes[0] : (byte)0;
			var slot = _index[id];
			if (slot.Count == 0) {
				slot = slot with { Text = new Es1StringRef(0, entry), Attributes = attributes };
			}

			_index[id] = slot with { Count = (byte)(slot.Count + 1) };
		}
	}

	/// <summary>
	/// <c>MessagePort_StepToVariant</c> (<c>0002f31c</c>) (docs/es1/simulation/cockpit-messages.md#posting): the slot
	/// for a variant of a message. As retail's, every variant from 1 on is the string after the slot's first.
	///
	/// <para>Past its group's last string this gives none; retail's walk reads the next group's header as a string, and
	/// past the file's end answers 0.</para>
	/// </summary>
	/// <param name="slot">The message's index slot.</param>
	/// <param name="variant">The variant.</param>
	public Es1MessageSlot StepToVariant(Es1MessageSlot slot, byte variant) {
		if (variant == 0) {
			return slot;
		}

		Es1StringRef? next = slot.Text is { } at && _file != null && at.Entry + 1 < _file.Group(at.Group).Count
			? at with { Entry = at.Entry + 1 }
			: null;
		var attributes = next is { } n ? _file!.Group(n.Group)[n.Entry].Attributes : null;
		return new Es1MessageSlot(next, 0, attributes is { Length: > 0 } ? attributes : null);
	}
}

/// <summary>
/// The message boxes' string tables, which <c>MessagePort_StaticInit</c> (<c>0002fe00</c>) builds empty and
/// <c>SystemMessages_Index</c> fills (docs/es1/simulation/cockpit-messages.md#the-string-files): the system table when
/// the first port is built, the pilot and command tables as the squadmates' pilots are set. In retail they are
/// globals; here the cockpit owns one set.
/// </summary>
/// <param name="strings">
/// <c>str\&lt;name&gt;.str</c> by its name, the file <c>SystemMessages_Index</c> loads, read through Core; null when it is
/// missing or does not parse. None loads nothing.
/// </param>
public sealed class Es1MessageTables(Func<string, StringFile?>? strings = null) {
	/// <summary>The pilot tables, one for each squadmate slot.</summary>
	public const int PilotSlots = 3;

	/// <summary><c>SystemStringTable</c> (<c>000b0e54</c>), <c>str\system.str</c>, and its index <c>000bd0ec</c>.</summary>
	public Es1MessageTable System { get; } = new();

	/// <summary><c>CommandStringTable</c> (<c>000b0e44</c>), <c>str\commandr.str</c>, and its index <c>000bd0ac</c>.</summary>
	public Es1MessageTable Command { get; } = new();

	/// <summary>
	/// <c>PilotStringTables</c> (<c>000b0e14</c>), each squadmate slot's <c>str\pilot&lt;v&gt;.str</c>, and their
	/// indexes from <c>PilotMessageIndex</c> (<c>000bcc22</c>).
	/// </summary>
	public IReadOnlyList<Es1MessageTable> Pilots { get; } = [new(), new(), new()];

	/// <summary><c>str\&lt;name&gt;.str</c>, or null.</summary>
	/// <param name="name">The file's name.</param>
	public StringFile? Load(string name) => strings?.Invoke(name);
}
