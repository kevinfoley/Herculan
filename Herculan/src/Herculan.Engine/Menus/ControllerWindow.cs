using System.Numerics;
using Herculan.Engine.Input;
using Herculan.Engine.Localization;
using Herculan.Engine.Platform;
using ImGuiNET;
using Silk.NET.Input;

namespace Herculan.Engine.Menus;

/// <summary>
/// The floating "Controller" window opened from the menu bar: which axes, hat and buttons of a connected controller
/// stand for the stick, throttle, rudder, hat and buttons a game's bindings name, and the rows a game adds of its own
/// (<see cref="ControllerRows"/>). It edits the player's <c>herculan-joystick.cfg</c> (<see cref="JoystickMapFile.PlayerPath"/>;
/// docs/herculan/joystick-config.md), and is this engine's own: retail reads a stick's axes in a fixed order and has
/// nothing to set. For a joystick, "Mode" chooses whether the game's own controls panel says what each control does
/// (<see cref="ControllerMode.Original"/>, this class's rows) or the device's Custom profile does
/// (<see cref="ControllerCustomView"/>); a gamepad has no "Mode" and always shows Custom. Above the device's own settings, and
/// only while a gamepad is connected, "Mouse emulation" chooses the stick, its speed and the triggers a gamepad works the
/// pointer with in the front end, on the Heads-Down Display and in the mission editor (<see cref="JoystickMapFile.Mouse"/>),
/// which serve every gamepad whichever device is being edited. "Steering" shows whatever is connected
/// (<see cref="ControllerBackturn"/>).
///
/// <para>What the player sees and does is docs/herculan/joystick-config.md, "Setting up a stick". Save raises
/// <see cref="Saved"/>, which a mission's stick and the front end read the file through. Cancel, the title-bar close and
/// [Esc] (<see cref="HostMenuBar.BackOut"/>) discard the edit.</para>
/// </summary>
public sealed class ControllerWindow : IDrawnMenuBarPanel {
	// In pixels on a 100% display (ScaledImGui.Scaled): the settings on the left, and the device's own readout in a
	// column on the right.
	private const float SettingsWidth = 600f;
	private const float StateWidth = 220f;
	private const float PanelWidth = SettingsWidth + StateWidth + 24f;

	// How many buttons the readout shows to a line.
	private const int ButtonColumns = 4;

	// How far an axis has to move from where it rested when Detect was pressed to be the one meant: half its
	// travel, so a stick brushed on the way to the throttle is not taken for it.
	private const float DetectTravel = 0.5f;

	// The rows, in the order drawn: the four axes, the hat, the BUTTON rows, then the game's own. The hat row keeps its
	// number in a game without one, which draws nothing there.
	private const int ThrottleRow = 2;
	private const int AxisRows = 4;
	private const int HatRow = AxisRows;
	private const int FirstButtonRow = HatRow + 1;
	private const int NotDetecting = -1;

	private static readonly Vector4 LitColour = new(0.45f, 0.85f, 0.45f, 1f);
	private static readonly Vector4 ErrorColour = new(1f, 0.45f, 0.4f, 1f);

	// The device input a row is filled from, for telling which rows share one: an axis row takes its whole axis (Sign 0),
	// a button row a device button (Axis false, Sign 0) or one direction of an axis.
	private readonly record struct Bound(bool Axis, int Index, int Sign);

	private readonly LocalizationTable _localization;
	private readonly Func<string?> _dataDirectory;
	private readonly ControllerRows _rows;
	private readonly int _buttonRows;
	private readonly int _firstExtraRow;
	private readonly int _rowCount;
	private readonly (string key, Action callback)[] _closeButtons;
	private readonly ControllerCustomView _custom;
	private readonly string[] _modeKeys = ["controller.mode_original", "controller.mode_custom"];

	private IInputContext? _input;
	private string? _error;

	// RefuseMenuBarInput's message, shown until Detect listens again.
	private string? _notice;

	// The file as it will be saved, the device being edited (GLFW's slot), and its map. _loaded is the map as it came out
	// of the file or the defaults, so a device only looked at, and not edited, gets no section of its own.
	private JoystickMapFile _file = new();
	private int _slot = JoystickDeviceMap.Unmapped;
	private JoystickDeviceMap _draft = new();
	private JoystickDeviceMap? _loaded;

	// The Backturn switch as edited, and as the game's file has it.
	private bool _backturn, _loadedBackturn;

	// The row Detect is listening for, and where the device's axes and buttons stood when it started.
	private int _detecting = NotDetecting;
	private float[] _restingAxes = [];
	private bool[] _restingButtons = [];

	/// <param name="dataDirectory">The game's <c>data</c> folder, whose copy of the map file seeds the player's while the
	/// player's is missing (<see cref="JoystickMapFile.LoadForPlayer(string?)"/>), or null when there is none.</param>
	/// <param name="rows">What the game's bindings read, and its own rows and options.</param>
	public ControllerWindow(LocalizationTable localization, Func<string?> dataDirectory, ControllerRows rows) {
		_localization = localization;
		_dataDirectory = dataDirectory;
		_rows = rows;
		_buttonRows = Math.Clamp(rows.ButtonRows, 0, JoystickCapabilities.MaxButtons);
		_firstExtraRow = FirstButtonRow + _buttonRows;
		_rowCount = _firstExtraRow + rows.ExtraButtonRows.Count;
		_closeButtons = [("controller.defaults", ApplyDefaults), ("general.save", Save), ("general.cancel", Cancel)];
		_custom = new ControllerCustomView(localization, rows);
	}

	/// <summary>Whether the window is up.</summary>
	public bool IsOpen { get; private set; }

	/// <summary>Raised by Save with the file it wrote, for a mission's stick and whatever else reads it.</summary>
	public event Action<JoystickMapFile>? Saved;

	/// <summary>Whether Detect is listening for a control to bind.</summary>
	public bool Listening => IsOpen && (_detecting != NotDetecting || _custom.Listening);

	/// <summary>
	/// What the menu bar's own control does while Detect is listening (<see cref="HostMenuBar.RaiseOrBackOut"/>): it stops Detect,
	/// leaves the window up, and says the input opens the menu bar and cannot be rebound, until Detect is
	/// pressed again or the window is opened again.
	/// </summary>
	/// <param name="input">The input that opens the menu bar.</param>
	public void RefuseMenuBarInput(ControllerInput input) {
		_detecting = NotDetecting;
		_custom.StopDetecting();
		_notice = string.Format(Text("controller.menu_bar_input"), _custom.InputLabel(input, CurrentDevice()));
	}

	/// <summary>Takes the window's input context once it exists.</summary>
	public void Attach(IInputContext input) => _input = input;

	/// <summary>
	/// Opens the window on the device a mission reads (<see cref="ControllerDevice.Pick"/>), with its saved map, or its
	/// defaults when the file has none.
	/// </summary>
	public void Open() {
		if (IsOpen) {
			return;
		}

		_file = JoystickMapFile.LoadForPlayer(_dataDirectory());
		Edit(_input == null ? null : ControllerDevice.Pick(_input, _file));
		_backturn = _loadedBackturn = _rows.Backturn?.Read() ?? false;
		_error = null;
		_notice = null;
		_detecting = NotDetecting;
		IsOpen = true;
	}

	/// <summary>Closes the window and discards the edit.</summary>
	public void Cancel() {
		IsOpen = false;
		_detecting = NotDetecting;
		_custom.StopDetecting();
	}

	/// <summary>[Esc]'s step back, which discards the edit as <see cref="Cancel"/> does.</summary>
	void IMenuBarPanel.BackOut() {
		if (IsOpen) {
			Cancel();
		}
	}

	void IDrawnMenuBarPanel.Draw(nint owner, ImGuiCond center) => Draw(center);

	/// <summary>
	/// Draws the window, when it is up. Call once per frame inside the ImGui frame.
	/// </summary>
	/// <param name="center">When the window is centered on the window (<see cref="PanelCentring.Condition"/>).</param>
	public void Draw(ImGuiCond center) {
		if (!IsOpen) {
			return;
		}

		ImGui.SetNextWindowSize(new Vector2(ScaledImGui.Scaled(PanelWidth), 0f));
		ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), center, new Vector2(0.5f, 0.5f));

		bool stayOpen = true;
		if (ImGui.Begin(Text("controller.title") + "###controller", ref stayOpen, ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize)) {
			var device = CurrentDevice();
			DeviceRow(device);
			bool custom = _custom.Mode == ControllerMode.Custom;
			bool columns = device != null && ImGui.BeginTable("##layout", 2, ImGuiTableFlags.None);
			if (columns) {
				ImGui.TableSetupColumn("##settings", ImGuiTableColumnFlags.WidthStretch);
				ImGui.TableSetupColumn("##state", ImGuiTableColumnFlags.WidthFixed, ScaledImGui.Scaled(StateWidth));
				ImGui.TableNextRow();
				ImGui.TableNextColumn();
			}

			if (device != null) {
				if (!device.IsGamepad) {
					ModeRow();
				}

				if (!custom) {
					Detect(device);
				}
			} else {
				ImGui.TextWrapped(Text("controller.none_connected"));
			}

			if (_input != null && ControllerDevice.Connected(_input).Any(connected => connected.IsGamepad)) {
				MouseEmulation();
			}

			if (_rows.Backturn != null) {
				ImGui.SeparatorText(Text("controller.steering"));
				ImGui.Checkbox(Text("controller.backturn") + "###backturn", ref _backturn);
				Tooltip("controller.backturn_tip");
			}

			if (device != null) {
				if (custom) {
					_custom.Draw(device);
				} else {
					ImGui.SeparatorText(Text("controller.controls"));
					ControlRows(device);
					if (_rows.ReadsDeadzone || (_rows.HatLabelKey != null && _rows.HatDiagonalsOption) || _rows.Options.Count > 0) {
						ImGui.SeparatorText(Text("controller.options"));
						Options();
					}
				}
			}

			if (columns) {
				ImGui.TableNextColumn();
				ImGui.SeparatorText(Text("controller.inputs"));
				DeviceState(device!);
				ImGui.EndTable();
			}

			ImGui.Spacing();
			ImGui.PushTextWrapPos(0f);
			ImGui.TextDisabled(Text(custom ? "controller.custom_note" : _rows.NoteKey));
			ImGui.PopTextWrapPos();

			if (Listening) {
				_notice = null;
			}

			foreach (string? message in (string?[])[_notice, _error]) {
				if (message != null) {
					ImGui.PushStyleColor(ImGuiCol.Text, ErrorColour);
					ImGui.TextWrapped(message);
					ImGui.PopStyleColor();
				}
			}

			ImGui.Separator();
			LocalizedImGuiHelpers.DrawButtonRow(_localization, _closeButtons);
		}

		ImGui.End();

		if (!stayOpen && IsOpen) {
			Cancel();
		}
	}

	// The device being edited, as a combo of every connected one, and which devices its map serves. Choosing another
	// keeps the edit made to this one, to be saved with it.
	private void DeviceRow(ControllerDevice? device) {
		int current = device?.Slot ?? JoystickDeviceMap.Unmapped;
		ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X * 0.6f);
		if (ImGui.BeginCombo(Text("controller.device") + "###device",
				device == null ? Text("controller.no_device") : DeviceLabel(device))) {
			if (_input != null) {
				foreach (var connected in ControllerDevice.Connected(_input)) {
					int slot = connected.Slot;
					if (ImGui.Selectable(DeviceLabel(connected) + "###device" + slot, slot == current) && slot != current) {
						Keep(device);
						Edit(connected);
					}
				}
			}

			ImGui.EndCombo();
		}

		if (device?.IsGamepad == true) {
			ImGui.SameLine();
			ImGui.TextDisabled(Text("controller.gamepad_layout"));
		}

		if (device != null) {
			ImGui.TextDisabled(Text(device.IsGamepad ? "controller.saved_for_gamepads"
				: device.Guid != null ? "controller.saved_for_model"
				: "controller.saved_for_joysticks"));
		}
	}

	// Original or Custom, for the device being edited. Changing it stops Detect, whose row the other mode does not show.
	private void ModeRow() {
		int mode = (int)_custom.Mode;
		ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X * 0.6f);
		if (ImGui.BeginCombo(Text("controller.mode") + "###mode", Text(_modeKeys[mode]))) {
			for (int i = 0; i < _modeKeys.Length; i++) {
				if (ImGui.Selectable(Text(_modeKeys[i]), i == mode) && i != mode) {
					_custom.Mode = (ControllerMode)i;
					_detecting = NotDetecting;
					_custom.StopDetecting();
				}
			}

			ImGui.EndCombo();
		}
		Tooltip("controller.mode_tip");
	}

	// The device in the slot being edited. One unplugged since is replaced by the device a mission would read now.
	private ControllerDevice? CurrentDevice() {
		if (_input == null) {
			return null;
		}

		if (ControllerDevice.At(_input, _slot) is { } device) {
			return device;
		}

		var next = ControllerDevice.Pick(_input, _file);
		if (next != null) {
			Edit(next);
		}

		return next;
	}

	// Starts editing device: its map, mode and profile in the file being edited, else its defaults.
	private void Edit(ControllerDevice? device) {
		_detecting = NotDetecting;
		_slot = device?.Slot ?? JoystickDeviceMap.Unmapped;
		_draft = device?.MapIn(_file) ?? device?.Defaults() ?? new JoystickDeviceMap();
		_loaded = _draft;
		_custom.Load(_file, device);
	}

	// Puts the edit made to device into the file being edited, unless nothing was changed.
	private void Keep(ControllerDevice? device) {
		if (device == null) {
			return;
		}

		if (!ReferenceEquals(_draft, _loaded)) {
			_file.Set(device.IsGamepad, device.Guid, device.Name, _draft);
			_loaded = _draft;
		}

		if (_custom.Changed) {
			_custom.Store(_file, device);
		}
	}

	// Which stick moves the pointer and how fast, and which trigger is the left button while a gamepad works as the mouse.
	private void MouseEmulation() {
		ImGui.SeparatorText(Text("controller.mouse_emulation"));
		ImGui.PushTextWrapPos(0f);
		ImGui.TextDisabled(Text("controller.mouse_emulation_note"));
		ImGui.PopTextWrapPos();

		var mouse = _file.Mouse;
		if (SideCombo("controller.cursor_control", "###cursor", mouse.CursorStick,
				(GamepadSide.Left, "controller.left_stick"), (GamepadSide.Right, "controller.right_stick")) is { } stick) {
			_file.Mouse = mouse with { CursorStick = stick };
		}

		int speed = mouse.CursorSpeed;
		ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X * 0.6f);
		if (ImGui.SliderInt(Text("controller.cursor_speed") + "###cursorSpeed", ref speed,
				GamepadMouseSettings.MinCursorSpeed, GamepadMouseSettings.MaxCursorSpeed, "%d%%", ImGuiSliderFlags.AlwaysClamp)) {
			_file.Mouse = _file.Mouse with { CursorSpeed = speed };
		}
		Tooltip("controller.cursor_speed_tip");

		mouse = _file.Mouse;
		if (SideCombo("controller.clicking", "###clicking", mouse.LeftClickTrigger,
				(GamepadSide.Right, "controller.right_trigger_clicks"), (GamepadSide.Left, "controller.left_trigger_clicks")) is { } trigger) {
			_file.Mouse = mouse with { LeftClickTrigger = trigger };
		}
	}

	// A combo of two choices; the one chosen, or null when nothing new was.
	private GamepadSide? SideCombo(string labelKey, string id, GamepadSide current,
			(GamepadSide Side, string Key) first, (GamepadSide Side, string Key) second) {
		GamepadSide? chosen = null;
		ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X * 0.6f);
		if (ImGui.BeginCombo(Text(labelKey) + id, Text(current == first.Side ? first.Key : second.Key))) {
			foreach (var (side, key) in (ReadOnlySpan<(GamepadSide, string)>)[first, second]) {
				if (ImGui.Selectable(Text(key), side == current)) {
					chosen = side;
				}
			}

			ImGui.EndCombo();
		}

		return chosen == current ? null : chosen;
	}

	// Every axis, button and hat the device reports, as it reports them: one bar per axis, the buttons in a grid lit while
	// held, and each hat's direction. A known gamepad's controls go by their names (GamepadControlNames), and a gamepad's
	// d-pad buttons are left to its hat 0, which they also are.
	private void DeviceState(ControllerDevice device) {
		for (int i = 0; i < device.AxisCount; i++) {
			float position = device.Axis(i);
			ImGui.ProgressBar((Math.Clamp(position, -1f, 1f) + 1f) / 2f, new Vector2(-1f, 0f),
				$"{GamepadControlNames.AxisLabel(device, i, Text)}  {position:+0.00;-0.00}");
		}

		var buttons = Enumerable.Range(0, device.ButtonCount)
			.Where(i => !(device.IsGamepad && i is >= ControllerDevice.GamepadDPadUp and <= ControllerDevice.GamepadDPadLeft))
			.ToList();
		if (buttons.Count > 0) {
			ImGui.Spacing();
			ImGui.TextUnformatted(Text("controller.buttons"));
			if (ImGui.BeginTable("##buttons", ButtonColumns, ImGuiTableFlags.SizingStretchSame)) {
				foreach (int i in buttons) {
					ImGui.TableNextColumn();
					Lit(device.Button(i), GamepadControlNames.PrintedName(device, i, Text)
						?? i.ToString(System.Globalization.CultureInfo.InvariantCulture));
				}

				ImGui.EndTable();
			}
		}

		if (device.HatCount > 0) {
			ImGui.Spacing();
		}

		for (int i = 0; i < device.HatCount; i++) {
			var hat = device.Hat(i);
			Lit(hat != JoystickHat.None, GamepadControlNames.HatState(device, i, HatText(hat), Text));
		}
	}

	// One row per control the bindings name: which device input fills it, its invert, Detect, and what the game reads
	// from it through the map being edited.
	private void ControlRows(ControllerDevice device) {
		var reading = _rows.Reads(device, _draft);
		var clashes = Clashes();
		if (!ImGui.BeginTable("##controls", 5, ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.RowBg)) {
			return;
		}

		ImGui.TableSetupColumn(Text("controller.control"), ImGuiTableColumnFlags.WidthStretch, 1.1f);
		ImGui.TableSetupColumn(Text("controller.input"), ImGuiTableColumnFlags.WidthStretch, 1.2f);
		ImGui.TableSetupColumn(Text("controller.invert"), ImGuiTableColumnFlags.WidthFixed);
		ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed);
		ImGui.TableSetupColumn(Text("controller.reads"), ImGuiTableColumnFlags.WidthStretch, 1f);
		ImGui.TableHeadersRow();

		for (int row = 0; row < AxisRows; row++) {
			ImGui.PushID(row);
			ImGui.TableNextRow();
			ImGui.TableNextColumn();
			ImGui.TextUnformatted(RowLabel(row));

			ImGui.TableNextColumn();
			if (InputCombo(AxisOf(row), device.AxisCount, "controller.axis", clashes[row]) is { } axis) {
				_draft = WithAxis(row, axis);
			}

			ImGui.TableNextColumn();
			bool invert = InvertOf(row);
			if (ImGui.Checkbox("##invert", ref invert)) {
				_draft = WithInvert(row, invert);
			}
			if (row == ThrottleRow && _rows.ThrottleInvertTipKey is { } tip) {
				Tooltip(tip);
			}

			ImGui.TableNextColumn();
			DetectButton(row, device);

			ImGui.TableNextColumn();
			int value = ValueOf(reading, row);
			ImGui.ProgressBar((Math.Clamp((float)value / _rows.ReadsFull, -1f, 1f) + 1f) / 2f, new Vector2(-1f, 0f),
				value.ToString(System.Globalization.CultureInfo.InvariantCulture));
			ImGui.PopID();
		}

		if (_rows.HatLabelKey != null) {
			ImGui.PushID(HatRow);
			ImGui.TableNextRow();
			ImGui.TableNextColumn();
			ImGui.TextUnformatted(RowLabel(HatRow));
			ImGui.TableNextColumn();
			if (InputCombo(_draft.HatIndex, device.HatCount, "controller.hat", clash: null) is { } hatIndex) {
				_draft = _draft with { HatIndex = hatIndex };
			}
			ImGui.TableNextColumn();
			ImGui.TableNextColumn();
			DetectButton(HatRow, device);
			ImGui.TableNextColumn();
			Lit(reading.Hat != JoystickHat.None, HatText(reading.Hat));
			ImGui.PopID();
		}

		for (int i = 0; i < _buttonRows; i++) {
			int row = FirstButtonRow + i;
			bool pressed = (reading.Buttons & (1 << i)) != 0;
			ImGui.PushID(row);
			ImGui.TableNextRow();
			ImGui.TableNextColumn();
			ImGui.TextUnformatted(Format("controller.button_row", i + 1));
			ImGui.TableNextColumn();
			if (ButtonCombo(ButtonOf(i), device, clashes[row]) is { } button) {
				_draft = WithButton(i, button);
			}
			ImGui.TableNextColumn();
			ImGui.TableNextColumn();
			DetectButton(row, device);
			ImGui.TableNextColumn();
			Lit(pressed, Text(pressed ? "controller.pressed" : "controller.released"));
			ImGui.PopID();
		}

		for (int i = 0; i < _rows.ExtraButtonRows.Count; i++) {
			var extra = _rows.ExtraButtonRows[i];
			int row = _firstExtraRow + i;
			ImGui.PushID(row);
			ImGui.TableNextRow();
			ImGui.TableNextColumn();
			ImGui.TextUnformatted(Text(extra.LabelKey));
			Tooltip(extra.TipKey);
			ImGui.TableNextColumn();
			if (ButtonCombo(extra.Get(_draft), device, clashes[row]) is { } source) {
				_draft = extra.Set(_draft, source);
			}
			ImGui.TableNextColumn();
			ImGui.TableNextColumn();
			DetectButton(row, device);
			ImGui.TableNextColumn();
			bool held = device.Held(extra.Get(_draft));
			Lit(held, Text(held ? "controller.pressed" : "controller.released"));
			ImGui.PopID();
		}

		ImGui.EndTable();
	}

	// The map's options that are not a choice of input: the deadzone and hat diagonals where the game reads them, then the
	// game's own.
	private void Options() {
		if (_rows.ReadsDeadzone) {
			int deadzone = _draft.Deadzone;
			ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X * 0.5f);
			if (ImGui.SliderInt(Text("controller.deadzone") + "###deadzone", ref deadzone, 0, JoystickReading.RawFull - 1)) {
				_draft = _draft with { Deadzone = deadzone };
			}
			Tooltip("controller.deadzone_tip");
		}

		if (_rows.HatLabelKey != null && _rows.HatDiagonalsOption) {
			bool diagonals = _draft.HatDiagonals;
			if (ImGui.Checkbox(Text("controller.hat_diagonals") + "###diagonals", ref diagonals)) {
				_draft = _draft with { HatDiagonals = diagonals };
			}
			Tooltip("controller.hat_diagonals_tip");
		}

		for (int i = 0; i < _rows.Options.Count; i++) {
			var option = _rows.Options[i];
			bool value = option.Get(_draft);
			if (ImGui.Checkbox(Text(option.LabelKey) + "###option" + i, ref value)) {
				_draft = option.Set(_draft, value);
			}
			Tooltip(option.TipKey);
		}
	}

	// For each row, which other rows its device input also fills, as a sentence naming them, or null where it fills only
	// its own. Two button rows on an axis's opposite directions do not share it; an axis row and a button row on either
	// direction of its axis do, since moving the axis presses the button.
	private string?[] Clashes() {
		var bound = new Bound?[_rowCount];
		for (int row = 0; row < AxisRows; row++) {
			bound[row] = AxisOf(row) is var axis && axis != JoystickDeviceMap.Unmapped ? new Bound(true, axis, 0) : null;
		}

		for (int i = 0; i < _buttonRows; i++) {
			bound[FirstButtonRow + i] = BoundOf(ButtonOf(i));
		}

		for (int i = 0; i < _rows.ExtraButtonRows.Count; i++) {
			bound[_firstExtraRow + i] = BoundOf(_rows.ExtraButtonRows[i].Get(_draft));
		}

		var clashes = new string?[bound.Length];
		for (int row = 0; row < bound.Length; row++) {
			if (bound[row] is not { } input) {
				continue;
			}

			var others = new List<string>();
			for (int other = 0; other < bound.Length; other++) {
				if (other != row && bound[other] is { } shared && shared.Axis == input.Axis && shared.Index == input.Index
						&& (shared.Sign == 0 || input.Sign == 0 || shared.Sign == input.Sign)) {
					others.Add(RowLabel(other));
				}
			}

			if (others.Count > 0) {
				clashes[row] = string.Format(Text("controller.also_drives"), string.Join(", ", others));
			}
		}

		return clashes;
	}

	private static Bound? BoundOf(JoystickButtonSource source) =>
		source.IsMapped ? new Bound(source.IsAxis, source.Index, source.AxisSign) : null;

	private string RowLabel(int row) =>
		row < AxisRows ? Text(_rows.AxisLabelKeys[row])
		: row == HatRow ? Text(_rows.HatLabelKey ?? "controller.hat_row")
		: row >= _firstExtraRow ? Text(_rows.ExtraButtonRows[row - _firstExtraRow].LabelKey)
		: Format("controller.button_row", row - FirstButtonRow + 1);

	// Opens a Device input combo on preview. While clash names other rows the same input fills, the preview is red and
	// hovering it says which.
	private static bool BeginInputCombo(string preview, string? clash) {
		ImGui.SetNextItemWidth(-1f);
		if (clash != null) {
			ImGui.PushStyleColor(ImGuiCol.Text, ErrorColour);
		}

		bool open = ImGui.BeginCombo("##input", preview);
		if (clash != null) {
			ImGui.PopStyleColor();
			if (!open && ImGui.IsItemHovered()) {
				ScaledImGui.Tooltip(clash);
			}
		}

		return open;
	}

	// A combo of "none" and each of the device's count inputs; the input chosen, or null when nothing was. An index the
	// device does not have, from a file written for another one, shows as itself until it is changed.
	private int? InputCombo(int current, int count, string labelKey, string? clash) {
		int? chosen = null;
		if (BeginInputCombo(current == JoystickDeviceMap.Unmapped ? Text("controller.unmapped") : Format(labelKey, current), clash)) {
			if (ImGui.Selectable(Text("controller.unmapped"), current == JoystickDeviceMap.Unmapped)) {
				chosen = JoystickDeviceMap.Unmapped;
			}

			for (int i = 0; i < count; i++) {
				if (ImGui.Selectable(Format(labelKey, i), i == current)) {
					chosen = i;
				}
			}

			ImGui.EndCombo();
		}

		return chosen == current ? null : chosen;
	}

	// InputCombo for a button row, which takes each device button and then each axis in either direction.
	private JoystickButtonSource? ButtonCombo(JoystickButtonSource current, ControllerDevice device, string? clash) {
		JoystickButtonSource? chosen = null;
		if (BeginInputCombo(SourceLabel(current, device), clash)) {
			if (ImGui.Selectable(Text("controller.unmapped"), !current.IsMapped)) {
				chosen = JoystickButtonSource.Unmapped;
			}

			for (int i = 0; i < device.ButtonCount; i++) {
				var button = JoystickButtonSource.Button(i);
				if (!device.Reserved(i) && ImGui.Selectable(SourceLabel(button, device), button == current)) {
					chosen = button;
				}
			}

			for (int i = 0; i < device.AxisCount; i++) {
				foreach (int sign in (ReadOnlySpan<int>)[1, -1]) {
					var axis = JoystickButtonSource.Axis(i, sign);
					if (ImGui.Selectable(SourceLabel(axis, device), axis == current)) {
						chosen = axis;
					}
				}
			}

			ImGui.EndCombo();
		}

		return chosen == current ? null : chosen;
	}

	private string SourceLabel(JoystickButtonSource source, ControllerDevice? device) =>
		!source.IsMapped ? Text("controller.unmapped")
		: source.IsAxis ? GamepadControlNames.AxisDirectionLabel(device, source.Index, source.AxisSign, Text)
		: GamepadControlNames.Label(device, source.Index, Text);

	// Detect, or Cancel while this row is listening. Pressing it notes where everything rests, so Detect takes what
	// moves from there and not what is already held or off-center, such as a trigger that rests at one end.
	private void DetectButton(int row, ControllerDevice device) {
		bool listening = _detecting == row;
		if (ImGui.Button(Text(listening ? "controller.detecting" : "controller.detect") + "##detect")) {
			if (listening) {
				_detecting = NotDetecting;
				return;
			}

			_detecting = row;
			_restingAxes = Enumerable.Range(0, device.AxisCount).Select(device.Axis).ToArray();
			_restingButtons = Enumerable.Range(0, device.ButtonCount).Select(device.Button).ToArray();
		}

		if (listening && ImGui.IsItemHovered()) {
			ScaledImGui.Tooltip(Text(row < AxisRows ? "controller.detect_axis" : row == HatRow ? "controller.detect_hat" : "controller.detect_button"));
		}
	}

	// Binds the listening row to whatever has moved since Detect was pressed.
	private void Detect(ControllerDevice device) {
		if (_detecting == NotDetecting) {
			return;
		}

		if (_detecting < AxisRows) {
			for (int i = 0; i < device.AxisCount && i < _restingAxes.Length; i++) {
				if (MathF.Abs(device.Axis(i) - _restingAxes[i]) > DetectTravel) {
					_draft = WithAxis(_detecting, i);
					_detecting = NotDetecting;
					return;
				}
			}
		} else if (_detecting == HatRow) {
			for (int i = 0; i < device.HatCount; i++) {
				if (device.Hat(i) != JoystickHat.None) {
					_draft = _draft with { HatIndex = i };
					_detecting = NotDetecting;
					return;
				}
			}
		} else {
			// A button row, or a row of the game's own, takes a new button press, or an axis moved far enough, toward the
			// end it moved to.
			for (int i = 0; i < device.ButtonCount && i < _restingButtons.Length; i++) {
				if (device.Button(i) && !_restingButtons[i] && !device.Reserved(i)) {
					_draft = WithSource(_detecting, JoystickButtonSource.Button(i));
					_detecting = NotDetecting;
					return;
				}
			}

			for (int i = 0; i < device.AxisCount && i < _restingAxes.Length; i++) {
				float moved = device.Axis(i) - _restingAxes[i];
				if (MathF.Abs(moved) > DetectTravel) {
					_draft = WithSource(_detecting, JoystickButtonSource.Axis(i, moved > 0 ? 1 : -1));
					_detecting = NotDetecting;
					return;
				}
			}
		}
	}

	// The settings of the mode on screen go back to the device's defaults, and Mouse emulation and Steering to their own; the other
	// mode's settings and the mode itself are kept.
	private void ApplyDefaults() {
		_detecting = NotDetecting;
		if (_custom.Mode == ControllerMode.Custom) {
			_custom.Defaults(CurrentDevice());
		} else {
			_draft = CurrentDevice()?.Defaults() ?? new JoystickDeviceMap();
		}

		_file.Mouse = new GamepadMouseSettings();
		_backturn = false;
	}

	private void Save() {
		// The device on screen is saved as shown, even unedited, since Save is pressed for it.
		if (CurrentDevice() is { } device) {
			_file.Set(device.IsGamepad, device.Guid, device.Name, _draft);
			_custom.Store(_file, device);
		}

		if (!_file.Save(JoystickMapFile.PlayerPath, out string? error)) {
			_error = string.Format(Text("settings.write_failed"), JoystickMapFile.PlayerPath, error);
			return;
		}

		// Before Saved, whose handlers read the switch again.
		if (_backturn != _loadedBackturn) {
			if (_rows.Backturn?.Write(_backturn) is { } failure) {
				_error = string.Format(Text("settings.write_failed"), failure.Path, failure.Error);
				return;
			}

			_loadedBackturn = _backturn;
		}

		Saved?.Invoke(_file);
		Cancel();
	}

	private int AxisOf(int row) => row switch {
		0 => _draft.StickXAxis,
		1 => _draft.StickYAxis,
		2 => _draft.ThrottleAxis,
		_ => _draft.RudderAxis,
	};

	private JoystickDeviceMap WithAxis(int row, int axis) => row switch {
		0 => _draft with { StickXAxis = axis },
		1 => _draft with { StickYAxis = axis },
		2 => _draft with { ThrottleAxis = axis },
		_ => _draft with { RudderAxis = axis },
	};

	private bool InvertOf(int row) => row switch {
		0 => _draft.InvertStickX,
		1 => _draft.InvertStickY,
		2 => _draft.InvertThrottle,
		_ => _draft.InvertRudder,
	};

	private JoystickDeviceMap WithInvert(int row, bool invert) => row switch {
		0 => _draft with { InvertStickX = invert },
		1 => _draft with { InvertStickY = invert },
		2 => _draft with { InvertThrottle = invert },
		_ => _draft with { InvertRudder = invert },
	};

	private static int ValueOf(ControllerReads reading, int row) => row switch {
		0 => reading.StickX,
		1 => reading.StickY,
		2 => reading.Throttle,
		_ => reading.Rudder,
	};

	private JoystickButtonSource ButtonOf(int index) =>
		index < _draft.Buttons.Count ? _draft.Buttons[index] : JoystickButtonSource.Unmapped;

	// The map with row's button source changed: a BUTTON row, or a row of the game's own.
	private JoystickDeviceMap WithSource(int row, JoystickButtonSource source) =>
		row >= _firstExtraRow ? _rows.ExtraButtonRows[row - _firstExtraRow].Set(_draft, source)
		: WithButton(row - FirstButtonRow, source);

	// The map with one BUTTON row changed. The rows a game does not show keep what the file has, for the other game.
	private JoystickDeviceMap WithButton(int index, JoystickButtonSource button) {
		var buttons = new JoystickButtonSource[JoystickCapabilities.MaxButtons];
		for (int i = 0; i < buttons.Length; i++) {
			buttons[i] = i == index ? button : ButtonOf(i);
		}

		return _draft with { Buttons = buttons };
	}

	// The hat's directions as words, or "centered".
	private string HatText(JoystickHat hat) {
		if (hat == JoystickHat.None) {
			return Text("controller.centered");
		}

		var parts = new List<string>(2);
		if (hat.HasFlag(JoystickHat.North)) {
			parts.Add(Text("controller.up"));
		}
		if (hat.HasFlag(JoystickHat.South)) {
			parts.Add(Text("controller.down"));
		}
		if (hat.HasFlag(JoystickHat.West)) {
			parts.Add(Text("controller.left"));
		}
		if (hat.HasFlag(JoystickHat.East)) {
			parts.Add(Text("controller.right"));
		}

		return string.Join(" + ", parts);
	}

	private static string DeviceLabel(ControllerDevice device) => $"{device.Slot}: {device.Name}";

	private static void Lit(bool lit, string text) {
		if (lit) {
			ImGui.TextColored(LitColour, text);
		} else {
			ImGui.TextDisabled(text);
		}
	}

	// Shown over a greyed item too, whose tooltip says why it is greyed.
	private void Tooltip(string key) {
		if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
			ScaledImGui.Tooltip(Text(key));
		}
	}

	private string Text(string key) => _localization.GetStringOrKey(key);

	private string Format(string key, int value) => string.Format(Text(key), value);
}
