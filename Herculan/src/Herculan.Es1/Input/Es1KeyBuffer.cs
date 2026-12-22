namespace Herculan.Es1.Input;

/// <summary>
/// The expansion's buffered keys: <c>Input_KeyBuffer</c> (<c>ES1XDBSIM 000b8fa0</c>, 256 words up to the input block) and
/// <c>Input_KeyBufferCount</c> (<c>0009cb38</c>), which a keyboard subscriber (<see cref="Es1AxisKeys.OnBufferedKey"/>) or a
/// tape's frame fills and the input read runs as commands (docs/es1/simulation/input.md#the-expansions-keys). Empty on a base
/// install. Only the count is cleared after a read, so the words stay until they are overwritten.
/// </summary>
internal sealed class Es1KeyBuffer {
	public const int Capacity = 0x100;

	/// <summary>The words, of which the first <see cref="Count"/> are this read's.</summary>
	public ushort[] Keys { get; } = new ushort[Capacity];

	/// <summary><c>Input_KeyBufferCount</c>.</summary>
	public int Count { get; set; }

	/// <summary>Appends a key. Retail does not test the count, so a 257th key goes over the input block; here it is dropped.</summary>
	/// <param name="code">The key's code with the modifiers.</param>
	public void Append(ushort code) {
		if (Count < Capacity) {
			Keys[Count++] = code;
		}
	}
}
