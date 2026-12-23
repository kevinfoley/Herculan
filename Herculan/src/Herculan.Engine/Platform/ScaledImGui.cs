using System.Numerics;
using System.Runtime.InteropServices;
using Herculan.Engine.Settings;
using ImGuiNET;
using Silk.NET.Input;
using Silk.NET.OpenGL;
using Silk.NET.OpenGL.Extensions.ImGui;

namespace Herculan.Engine.Platform;

/// <summary>
/// Silk's <see cref="ImGuiController"/> sized for the display its window is on: the font rasterised at the display's
/// scale (<see cref="EngineWindow.ContentScale"/>) and the style's paddings, spacings and roundings scaled to match,
/// so the hosts' menus and panels read the same at Windows' 250% as at 100%. Silk's controller does neither: it gives
/// ImGui the window's size in window coordinates and the framebuffer-to-window ratio as the framebuffer scale, and on
/// Windows, where window coordinates are pixels, that ratio is 1 however dense the display.
///
/// <para>A size the hosts give ImGui in pixels is a 100% display's, and goes through <see cref="Scaled(float)"/>.</para>
///
/// <para>When the window moves to a display of another scale, or the scale setting changes, the controller is built
/// again: Silk bakes the font atlas once, in the constructor, and keeps rebuilding its texture private. Building
/// again forgets ImGui's own state with the old context, such as where a panel was dragged to. So does turning the
/// <see cref="A11ySettingDefinitions.LargerFont"/> setting on or off, which bakes the font at
/// <see cref="LargerFontSize"/>; every size given through <see cref="Scaled(float)"/> grows with it.</para>
/// </summary>
public sealed class ScaledImGui : IDisposable {
	/// <summary>The font's size in pixels on a 100% display, and the size every other size in pixels is given against.</summary>
	public const float FontSize = 20f;

	/// <summary>The font's size in pixels on a 100% display under <see cref="A11ySettingDefinitions.LargerFont"/>.</summary>
	public const float LargerFontSize = 40f;

	/// <summary>Font size multiplier for large font.</summary>
	public const float RadialFontScale = 1.5f;

	// The characters every font is baked with: ImGui's default Basic Latin and Latin-1 Supplement, and General
	// Punctuation for the .lang files' dashes, ellipsis and German quotes, which would otherwise draw as '?'. Pinned for
	// the life of the process, since ImGui keeps the pointer for every rebuild of the atlas.
	private static readonly ushort[] GlyphRanges = [0x0020, 0x00ff, 0x2000, 0x206f, 0];
	private static readonly nint GlyphRangesPointer = GCHandle.Alloc(GlyphRanges, GCHandleType.Pinned).AddrOfPinnedObject();

	private readonly GL _gl;
	private readonly EngineWindow _window;
	private readonly IInputContext _input;
	private readonly string _fontPath;
	private readonly string? _italicFontPath;
	private readonly string? _boldFontPath;
	private ImGuiController _controller;

	// ImGui's clipboard, as the system's through the window's keyboard: ImGui's own reaches the system's on Windows
	// alone, and elsewhere keeps what is copied inside the process. Each context keeps the delegates' pointers, so they
	// are held here, and the text last read stays allocated for ImGui until the next read.
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate nint ClipboardReader(nint userData);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void ClipboardWriter(nint userData, nint text);

	private readonly ClipboardReader _readClipboard;
	private readonly ClipboardWriter _writeClipboard;
	private nint _clipboardText;
	private float _builtContentScale;
	private float _builtClientScale;
	private float _builtFontSize;

	/// <param name="fontPath">The TrueType font every ImGui window draws in.</param>
	/// <param name="italicFontPath">Its italic face, for <see cref="ItalicFont"/>; null for none.</param>
	/// <param name="boldFontPath">Its bold face, for <see cref="BoldFont"/>; null for none.</param>
	public ScaledImGui(GL gl, EngineWindow window, IInputContext input, string fontPath, string? italicFontPath = null,
			string? boldFontPath = null) {
		_gl = gl;
		_window = window;
		_input = input;
		_fontPath = fontPath;
		_italicFontPath = italicFontPath;
		_boldFontPath = boldFontPath;
		_readClipboard = _ => ReadClipboard();
		_writeClipboard = (_, text) => WriteClipboard(text);
		_controller = Build();
	}

	/// <summary>
	/// A size in pixels on a 100% display, in the current ImGui frame's units. Read off the frame's font size, so
	/// only between <see cref="Update"/> and <see cref="Render"/>.
	/// </summary>
	public static float Scaled(float size) => size * ImGui.GetFontSize() / FontSize;

	/// <summary>
	/// The same font rasterised at <see cref="RadialFontScale"/> times the size, for text drawn that large, which the
	/// ordinary font would draw blurred. Drawn at <see cref="RadialFontSize"/>.
	/// </summary>
	public ImFontPtr RadialFont { get; private set; }

	/// <summary>
	/// The font's italic face at the ordinary size, or null when the constructor was given none. Rebuilt with the
	/// controller, so it is read each time it is drawn with rather than kept.
	/// </summary>
	public ImFontPtr? ItalicFont { get; private set; }

	/// <summary>The font's bold face at the ordinary size, or null when the constructor was given none; rebuilt as <see cref="ItalicFont"/> is.</summary>
	public ImFontPtr? BoldFont { get; private set; }

	/// <summary>The size <see cref="RadialFont"/> is drawn at in the current ImGui frame, as <see cref="Scaled(float)"/>.</summary>
	public static float RadialFontSize => ImGui.GetFontSize() * RadialFontScale;

	/// <inheritdoc cref="Scaled(float)"/>
	public static Vector2 Scaled(Vector2 size) => size * (ImGui.GetFontSize() / FontSize);

	/// <summary>
	/// The widest a tooltip may be, in pixels on a 100% display. A longer text is wrapped onto further lines rather
	/// than drawn as one line across the window.
	/// </summary>
	public const float TooltipMaxWidth = 400f;

	/// <summary>
	/// <see cref="ImGui.SetTooltip(string)"/>, wrapped to <see cref="TooltipMaxWidth"/>; a shorter text keeps its own
	/// width. Inside the ImGui frame only, as <see cref="Scaled(float)"/>.
	/// </summary>
	public static void Tooltip(string text) {
		ImGui.BeginTooltip();
		// The wrap position is in the tooltip's own coordinates, so the window's padding comes off it to keep the
		// whole tooltip, not just its text, inside the width.
		ImGui.PushTextWrapPos(Scaled(TooltipMaxWidth) - ImGui.GetStyle().WindowPadding.X);
		ImGui.TextUnformatted(text);
		ImGui.PopTextWrapPos();
		ImGui.EndTooltip();
	}

	/// <summary>
	/// Queues a gamepad's state as ImGui's gamepad keys, once a frame before the frame starts, or null for none. Silk's
	/// controller feeds the keyboard and the mouse only. While one is set ImGui navigates by gamepad.
	/// </summary>
	public Action<ImGuiIOPtr>? GamepadFeed { get; set; }

	/// <summary>
	/// Other controls held as the left and right mouse buttons, such as a <see cref="GamepadPointer"/>'s triggers, or null
	/// for none. Read once a frame before the frame starts, alongside the mouse's own buttons.
	/// </summary>
	public Func<(bool Left, bool Right)>? HeldAsMouseButtons { get; set; }

	/// <summary>
	/// Where the pointer is, in window coordinates, when it is not the mouse's cursor, such as a
	/// <see cref="GamepadPointer.Override"/>; null for the mouse's own. Read once a frame before the frame starts. While it
	/// is set ImGui draws its own arrow there, since the window's cursor is hidden.
	/// </summary>
	public Func<Vector2?>? PointerOverride { get; set; }

	/// <summary>
	/// Starts the next ImGui frame, first building the controller again if the display's scale or the font's size
	/// changed.
	/// </summary>
	public void Update(float deltaSeconds) {
		// Compared loosely: the client scale is a ratio of two sizes, which a resize need not update together.
		if ((_window.ClientScale is { } clientScale
				&& (MathF.Abs(_window.ContentScale - _builtContentScale) > 0.01f
					|| MathF.Abs(clientScale - _builtClientScale) > 0.01f))
				|| ChosenFontSize != _builtFontSize) {
			_controller.Dispose();
			_controller = Build();
		}

		// Before the controller's update, which ends in ImGui's NewFrame, where queued events are taken.
		if (GamepadFeed is { } feed) {
			var io = ImGui.GetIO();
			io.ConfigFlags |= ImGuiConfigFlags.NavEnableGamepad;
			io.BackendFlags |= ImGuiBackendFlags.HasGamepad;
			feed(io);
		}

		FeedModifiers();
		FeedPointer(PointerOverride?.Invoke());
		if (HeldAsMouseButtons is { } held) {
			var (left, right) = held();
			FeedMouseButton(ImGuiMouseButton.Left, MouseButton.Left, left);
			FeedMouseButton(ImGuiMouseButton.Right, MouseButton.Right, right);
		}

		_controller.Update(deltaSeconds);
	}

	/// <summary>
	/// Draws the frame's ImGui windows over the whole framebuffer. Silk's controller leaves the GL viewport as it finds
	/// it, so a window whose host never sets one would draw ImGui into the viewport the context was created with, at
	/// the window's size before <see cref="EngineWindow"/> scaled it or the player resized it, while the pointer still
	/// hits the layout across the whole window.
	///
	/// <para>A frame with no ImGui window on it skips Silk's controller, which reads back some twenty pieces of GL state
	/// before it looks at whether there is anything to draw. Under NVIDIA's threaded optimization the driver's worker
	/// thread waits for the vertical blank, and a read-back spins the calling thread until the worker is through, at up to
	/// a whole core. With no read-back the frame sleeps in the buffer swap instead.</para>
	/// </summary>
	public void Render() {
		var framebuffer = _window.FramebufferSize;
		_gl.Viewport(0, 0, (uint)Math.Max(framebuffer.X, 1), (uint)Math.Max(framebuffer.Y, 1));

		// Ends the ImGui frame and gathers its draw lists, leaving out empty ones. The controller's own Render, or its next
		// Update when this one is skipped, calls it again for the same frame, which ImGui allows.
		ImGui.Render();
		if (ImGui.GetDrawData().CmdListsCount == 0) {
			return;
		}

		_controller.Render();
	}

	public void Dispose() {
		_controller.Dispose();
		Marshal.FreeCoTaskMem(_clipboardText);
		_clipboardText = 0;
	}

	private static float ChosenFontSize =>
		A11ySettings.Current.GetSettingValue(A11ySettingDefinitions.LargerFont) ? LargerFontSize : FontSize;

	/// <summary>
	/// How many times <see cref="FontSize"/> the font is baked at under the current settings: 2 under
	/// <see cref="A11ySettingDefinitions.LargerFont"/>, else 1. Unlike <see cref="Scaled(float)"/> it needs no ImGui frame,
	/// so a window sized for its ImGui content can be opened at it.
	/// </summary>
	public static float FontScale => ChosenFontSize / FontSize;

	/// <summary>
	/// A window size in pixels on a 100% display at <see cref="FontSize"/>, grown by <see cref="FontScale"/>, for a window
	/// whose whole content is ImGui text and widgets that grow with the font.
	/// </summary>
	public static (int Width, int Height) ScaledWindowSize(int width, int height) =>
		((int)MathF.Round(width * FontScale), (int)MathF.Round(height * FontScale));

	// Silk's controller writes io.MouseDown from the mouse alone just before NewFrame, and NewFrame then applies the queued
	// events over it, so the button's state with the other control's goes in as an event. ImGui drops an event that
	// repeats the button's last state, which it reads from io.MouseDown, so that is set to the opposite first; the
	// controller overwrites it before NewFrame either way.
	private void FeedMouseButton(ImGuiMouseButton button, MouseButton mouseButton, bool alsoHeld) {
		bool down = alsoHeld || (_input.Mice.Count > 0 && _input.Mice[0].IsButtonPressed(mouseButton));
		var io = ImGui.GetIO();
		io.MouseDown[(int)button] = !down;
		io.AddMouseButtonEvent((int)button, down);
	}

	// Silk's controller queues each key's own event but sets io.KeyCtrl, io.KeyShift, io.KeyAlt and io.KeySuper straight,
	// and ImGui's NewFrame overwrites those from the modifiers' own events, which the controller never queues: no text
	// field would see Ctrl+A, Ctrl+X, Ctrl+C or Ctrl+V, or Shift with an arrow key. So the modifiers go in as those events,
	// read from the keyboard once a frame; ImGui drops one that repeats the modifier's last state. A key and a modifier
	// pressed in the same frame are taken together, whichever was queued first.
	private void FeedModifiers() {
		if (_input.Keyboards.Count == 0) {
			return;
		}

		var keyboard = _input.Keyboards[0];
		var io = ImGui.GetIO();
		io.AddKeyEvent(ImGuiKey.ModCtrl, keyboard.IsKeyPressed(Key.ControlLeft) || keyboard.IsKeyPressed(Key.ControlRight));
		io.AddKeyEvent(ImGuiKey.ModShift, keyboard.IsKeyPressed(Key.ShiftLeft) || keyboard.IsKeyPressed(Key.ShiftRight));
		io.AddKeyEvent(ImGuiKey.ModAlt, keyboard.IsKeyPressed(Key.AltLeft) || keyboard.IsKeyPressed(Key.AltRight));
		io.AddKeyEvent(ImGuiKey.ModSuper, keyboard.IsKeyPressed(Key.SuperLeft) || keyboard.IsKeyPressed(Key.SuperRight));
	}

	// The controller writes io.MousePos from the mouse just before NewFrame, so a pointer elsewhere goes in as an event, as
	// FeedMouseButton's buttons do, with io.MousePos first set to ImGui's "no pointer" so the event is not dropped as a
	// repeat of the last frame's position. The event has to be taken in the frame it is queued, or that frame keeps the
	// controller's position: ImGui's trickling holds a move queued after a key's or a button's change over to the next
	// frame, and the gamepad's navigation keys change on every frame the stick moves, so the pointer would flick between
	// the two. So trickling is off while the pointer is elsewhere; a press and release within one frame are then missed,
	// which no stick or trigger is quick enough to make.
	private static void FeedPointer(Vector2? pointer) {
		var io = ImGui.GetIO();
		io.MouseDrawCursor = pointer != null;
		io.ConfigInputTrickleEventQueue = pointer == null;
		if (pointer is { } at) {
			io.MousePos = new Vector2(-float.MaxValue, -float.MaxValue);
			io.AddMousePosEvent(at.X, at.Y);
		}
	}

	// The style is a 100% display's until scaled here; the constructor's frame, which has already begun with it, holds
	// nothing and is never drawn. Silk's controller adds no font of its own when given no font config.
	private ImGuiController Build() {
		_builtContentScale = _window.ContentScale;
		_builtClientScale = _window.ClientScale ?? _builtContentScale;
		_builtFontSize = ChosenFontSize;
		var controller = new ImGuiController(_gl, _window.View, _input, null, () => {
			(RadialFont, ItalicFont, BoldFont) = AddFonts(ImGui.GetIO().Fonts, _fontPath, _italicFontPath, _builtFontSize,
				_builtContentScale, _boldFontPath);
		});
		ApplyScale(_builtContentScale, _builtClientScale, _builtFontSize);
		var io = ImGui.GetIO();
		io.GetClipboardTextFn = Marshal.GetFunctionPointerForDelegate(_readClipboard);
		io.SetClipboardTextFn = Marshal.GetFunctionPointerForDelegate(_writeClipboard);
		return controller;
	}

	// The clipboard's text, empty when it holds none. Called from inside ImGui, which an exception must not cross, so a
	// clipboard that cannot be read reads as empty.
	private nint ReadClipboard() {
		string text;
		try {
			text = _input.Keyboards.Count > 0 ? _input.Keyboards[0].ClipboardText ?? "" : "";
		} catch (Exception) {
			text = "";
		}

		Marshal.FreeCoTaskMem(_clipboardText);
		_clipboardText = Marshal.StringToCoTaskMemUTF8(text);
		return _clipboardText;
	}

	// Puts ImGui's UTF-8 <text> on the clipboard; as ReadClipboard, a clipboard that cannot be written is left as it is.
	private void WriteClipboard(nint text) {
		try {
			if (_input.Keyboards.Count > 0) {
				_input.Keyboards[0].ClipboardText = Marshal.PtrToStringUTF8(text) ?? "";
			}
		} catch (Exception) {
			// Left as it is.
		}
	}

	/// <summary>
	/// Adds the fonts every ImGui window is drawn in to an atlas, before the atlas is built:
	/// the main font first so that it is the default, then the <see cref="RadialFont"/>, <see cref="ItalicFont"/>
	/// and <see cref="BoldFont"/> faces, which it returns. The hosts' windows add them through Silk's controller, and a
	/// test that lays the panels out without a window adds them to its own context.
	/// </summary>
	/// <param name="fonts">The font atlas.</param>
	/// <param name="fontPath">The main font's file.</param>
	/// <param name="italicFontPath">The italic font's file, if any.</param>
	/// <param name="fontSize">The font size at a 100% display.</param>
	/// <param name="contentScale">The display's content scale.</param>
	/// <param name="boldFontPath">The bold font's file, if any.</param>
	public static (ImFontPtr Radial, ImFontPtr? Italic, ImFontPtr? Bold) AddFonts(ImFontAtlasPtr fonts, string fontPath,
			string? italicFontPath, float fontSize, float contentScale, string? boldFontPath = null) {
		float pixels = MathF.Round(fontSize * contentScale);
		fonts.AddFontFromFileTTF(fontPath, pixels, default, GlyphRangesPointer);
		var radial = fonts.AddFontFromFileTTF(fontPath, pixels * RadialFontScale, default, GlyphRangesPointer);
		ImFontPtr? italic = italicFontPath != null ? fonts.AddFontFromFileTTF(italicFontPath, pixels, default, GlyphRangesPointer) : null;
		ImFontPtr? bold = boldFontPath != null ? fonts.AddFontFromFileTTF(boldFontPath, pixels, default, GlyphRangesPointer) : null;
		return (radial, italic, bold);
	}

	/// <summary>
	/// Scales the current context's style, which is a 100% display's until then, to the display, once the fonts are
	/// added (<see cref="AddFonts"/>) at the font size. The font is baked at the display's pixel size, and
	/// drawn at the window-coordinate size: on Windows the two are the same; where window coordinates are already scaled
	/// (macOS), FontGlobalScale takes the pixel-sized atlas back down so the text stays sharp. The scroll bars grow with
	/// the font, so <see cref="LargerFontSize"/> doubles their width.
	/// </summary>
	/// <param name="contentScale">The display's content scale.</param>
	/// <param name="clientScale">The window-coordinate scale.</param>
	/// <param name="fontSize">The font size the fonts were added at.</param>
	public static void ApplyScale(float contentScale, float clientScale, float fontSize) {
		var style = ImGui.GetStyle();
		ImGui.GetIO().FontGlobalScale = clientScale / contentScale;
		style.ScaleAllSizes(clientScale);
		style.ScrollbarSize *= fontSize / FontSize;
		style.Colors[(int)ImGuiCol.WindowBg].W = .975f;
	}
}
