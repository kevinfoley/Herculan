using Herculan.Es1.Sim;

namespace Herculan.Es1.Messages;

/// <summary>
/// A queued message, one of the queue's ten records (docs/es1/simulation/cockpit-messages.md#the-queue). The records
/// are fixed and filled in place, so a reference to one is the pointer retail keeps to it.
/// </summary>
public sealed class Es1QueuedMessage {
	/// <summary><c>+0</c>, the message id, attribute byte 0 of its string.</summary>
	public short Id { get; internal set; }

	/// <summary><c>+2</c>, the subject, the machine the message is about; none for the computer's own lines.</summary>
	public IEs1SimObject? Subject { get; internal set; }

	/// <summary><c>+0x16</c>, attribute byte 1.</summary>
	public byte Attribute1 { get; internal set; }

	/// <summary><c>+0x17</c>, the text.</summary>
	public string? Text { get; internal set; }

	/// <summary><c>+0x1b</c>, attribute byte 2, the priority: a post goes before the first queued message of a strictly greater one.</summary>
	public byte Priority { get; internal set; }

	/// <summary><c>+0x1c</c>, attribute byte 3 × <c>0x3c</c>: the least time up, a deadline once shown.</summary>
	public uint MinTime { get; internal set; }

	/// <summary><c>+0x20</c>, attribute byte 4 × <c>0x3c</c>: the most time up, a deadline once shown.</summary>
	public uint MaxTime { get; internal set; }

	/// <summary><c>+0x24</c>, the post's time plus attribute byte 5 × <c>0x3c</c>: not due before it.</summary>
	public uint MinWait { get; internal set; }

	/// <summary><c>+0x28</c>, the post's time plus attribute byte 6 × <c>0x3c</c>: dropped unshown after it.</summary>
	public uint MaxWait { get; internal set; }
}

/// <summary>
/// A port's message queue (<c>MessagePort_QueueInit</c>, <c>ES1DBSIM 0002e4e0</c>;
/// docs/es1/simulation/cockpit-messages.md#the-queue): ten fixed records and an order of record indices, front first.
/// </summary>
public sealed class Es1MessageQueue {
	/// <summary>The records the queue holds.</summary>
	public const int Capacity = 10;

	/// <summary>What one unit of an attribute timing is worth in counts of the clock, which runs at 60 a second.</summary>
	public const uint TimingUnit = 0x3c;

	private readonly Es1QueuedMessage[] _records = new Es1QueuedMessage[Capacity];
	private readonly int[] _order = new int[Capacity];
	private readonly bool[] _inUse = new bool[Capacity];

	/// <summary><c>MessagePort_QueueInit</c>: builds the ten records.</summary>
	public Es1MessageQueue() {
		for (int i = 0; i < Capacity; i++) {
			_records[i] = new Es1QueuedMessage();
		}
	}

	/// <summary><c>+0x1ea</c>, the messages queued.</summary>
	public short Count { get; private set; }

	/// <summary>
	/// <c>MessagePort_Enqueue</c> (<c>0002e59c</c>) (docs/es1/simulation/cockpit-messages.md#the-queue): fills a free
	/// record from the post and puts it ahead of the first queued message of a strictly greater priority, or at the
	/// end. With ten queued it runs <see cref="DropLast"/> first, and with no record free it queues nothing.
	///
	/// <para>Retail's bug, kept: an insert ahead of a queued message overwrites the last order entry and leaves a stale
	/// one at the new end.</para>
	///
	/// <para>An attribute byte past the ones the string carries reads 0 here; retail reads on into the file's next
	/// bytes.</para>
	/// </summary>
	/// <param name="text">The message text, or null.</param>
	/// <param name="attributes">The attribute bytes.</param>
	/// <param name="subject">The message's subject, or null.</param>
	/// <param name="now">The clock count now.</param>
	public void Enqueue(string? text, byte[] attributes, IEs1SimObject? subject, uint now) {
		if (Count == Capacity) {
			DropLast();
		}

		int free = Array.IndexOf(_inUse, false);
		if (free < 0) {
			return;
		}

		_inUse[free] = true;
		var record = _records[free];
		record.Subject = subject;
		record.Text = text;
		record.Id = Attribute(0);
		record.Attribute1 = Attribute(1);
		record.Priority = Attribute(2);
		record.MinTime = Attribute(3) * TimingUnit;
		record.MaxTime = Attribute(4) * TimingUnit;
		record.MinWait = Attribute(5) * TimingUnit + now;
		record.MaxWait = Attribute(6) * TimingUnit + now;

		int at = 0;
		for (; at < Count; at++) {
			if (_records[_order[at]].Priority > record.Priority) {
				for (int i = Count - 1; i > at; i--) {
					_order[i] = _order[i - 1];
				}

				break;
			}
		}

		_order[at] = free;
		Count++;

		byte Attribute(int index) => index < attributes.Length ? attributes[index] : (byte)0;
	}

	/// <summary><c>MessagePort_QueueFront</c> (<c>0002e768</c>): the front record, or none with none queued.</summary>
	public Es1QueuedMessage? Front() => Count == 0 ? null : _records[_order[0]];

	/// <summary>
	/// <c>MessagePort_QueueAt</c> (<c>0002e790</c>): the record that the order entry at an index refers to, or none
	/// past the count.
	/// </summary>
	/// <param name="index">The order entry's index.</param>
	public Es1QueuedMessage? At(int index) => index < Count ? _records[_order[index]] : null;

	/// <summary>
	/// <c>MessagePort_RemoveAt</c> (<c>0002e7c8</c>): with any queued, frees the record at an order entry and moves the
	/// later entries down one.
	/// </summary>
	/// <param name="index">The order entry's index.</param>
	public void RemoveAt(int index) {
		if (Count == 0) {
			return;
		}

		_inUse[_order[index]] = false;
		for (int i = index; i < Count - 1; i++) {
			_order[i] = _order[i + 1];
		}

		Count--;
	}

	/// <summary>
	/// <c>MessagePort_QueueDropLast</c> (<c>0002e85c</c>) (docs/es1/simulation/cockpit-messages.md#the-queue): frees a
	/// record and takes 1 from the count. Reached only with ten messages queued.
	///
	/// <para>Retail's bug, kept: the record freed is the one of <c>order[order[9]]</c>, not of the tenth entry, so it
	/// may still be queued and the post that follows can fill it.</para>
	/// </summary>
	public void DropLast() {
		_inUse[_order[_order[Capacity - 1]]] = false;
		Count--;
	}

	/// <summary>
	/// <c>MessagePort_QueueExpire</c> (<c>0002e898</c>): from the last order entry down to entry 1, each whose
	/// <see cref="Es1QueuedMessage.MaxWait"/> is before now removed; the front never is.
	/// </summary>
	/// <param name="now">The clock count now.</param>
	public void Expire(uint now) {
		for (int i = Count - 1; i > 0; i--) {
			if (_records[_order[i]].MaxWait < now) {
				RemoveAt(i);
			}
		}
	}

	/// <summary>
	/// <c>MessagePort_QueueRemoveMatch</c> (<c>0002e908</c>): removes the first queued message with both the id and the
	/// subject; false when none has them.
	/// </summary>
	/// <param name="id">The message id.</param>
	/// <param name="subject">The message's subject, or null.</param>
	public bool RemoveMatch(short id, IEs1SimObject? subject) {
		for (int i = 0; i < Count; i++) {
			var record = _records[_order[i]];
			if (record.Id == id && ReferenceEquals(record.Subject, subject)) {
				RemoveAt(i);
				return true;
			}
		}

		return false;
	}
}
