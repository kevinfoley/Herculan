using System.Runtime.CompilerServices;
using HercWorks.Core.Data.File;
using Herculan.Engine.Content;
using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Panels;

/// <summary>
/// The objectives panel <c>F11</c> puts up, <c>ObjectivesPanel_Ctor</c> (<c>ES1DBSIM 0004a1b4</c>)
/// (docs/es1/simulation/status-and-objectives-panels.md#the-objectives-panel--objectivespanel_ctor-0004a1b4): a title
/// and one button, both captioned from <c>str\OBJ_ALRT.STR</c>, over the mission's objectives from
/// <c>data\object.str</c>, which the shell writes from the mission's <c>.ENG</c> file
/// (docs/es1/formats/eng-mission-text.md#the-objectives). Its loop answers 1.
/// </summary>
public sealed class Es1ObjectivesPanel : Es1AlertPanel {
	/// <summary>The panel's size, 315 × 109 on the 320 × 200 screen.</summary>
	public const int Width = 315, Height = 109;

	/// <summary>The line labels at <c>+0x382</c>, so the most lines shown.</summary>
	public const int MaxLines = 7;

	/// <summary>The shell's objectives file, file-name entry 6, in the install's <c>data\</c>.</summary>
	public const string ObjectivesName = "object.str";

	/// <summary>The button's rect.</summary>
	public static readonly Es1Rect ButtonRect = new(127, 93, 187, 103);

	/// <summary>The lines' labels: <i>x</i> 20 to 200, rows 10 high from <i>y</i> 17.</summary>
	private const int LineLeft = 20, LineRight = 200, LineTop = 17, LineRow = 10;

	/// <summary>The title's rect: from <i>y</i> 3 to 13, as wide as the title.</summary>
	private const int TitleTop = 3, TitleBottom = 13;

	/// <summary>The title bar's rect, −20 in all four words.</summary>
	private const int TitleBarWord = -20;

	/// <summary>The caption's and the title's vertical margin.</summary>
	private const int MarginY = -1;

	/// <summary>The flags the line labels are placed with: neither 2 nor 4, so left-aligned.</summary>
	private const int LineFlags = 1;

	/// <summary><c>str\obj_alrt</c>'s two groups of one string each.</summary>
	private const int TitleGroup = 0, CaptionGroup = 1;

	private readonly Es1Label[] _lines = new Es1Label[MaxLines];

	/// <summary>
	/// <c>ObjectivesPanel_Ctor</c>: the plate, the strings, the title, the button, which is also the cancel widget, and
	/// the line labels. The title bar's rect lies outside the panel, so the frame
	/// <see cref="Es1AlertPanel.SetTitleText"/> draws is cut away.
	/// </summary>
	/// <param name="globals">The alert globals.</param>
	/// <param name="rect">The panel's rectangle, or null to center it.</param>
	/// <param name="keepsScreen">Whether a buffer keeps the screen under the panel.</param>
	public Es1ObjectivesPanel(Es1AlertGlobals globals, Es1Rect? rect = null, bool keepsScreen = true)
		: base(globals, rect is { } at ? SetRect(Height, Width, at.Y0, at.X0) : CenterRect(globals.Build, Height, Width), keepsScreen) {
		var content = globals.Content;
		var widgets = globals.Widgets;
		Plate = content != null ? Es1WidgetResources.LoadFrames(content, "HST_ALRT")?.FirstOrDefault() : null;

		// str\obj_alrt, through ResourcePath_BuildFolderName, or the expansion's Language_StringFilePath, into the base's
		// string table; base ES1's content is English.
		Strings = content != null ? SimStrings.Load(content, "OBJ_ALRT.STR") : null;
		Title = Strings?.Text(TitleGroup, 0);
		Caption = Strings?.Text(CaptionGroup, 0);
		Objectives = ReadObjectives(globals.InstallRoot);

		TitleLabel = new Es1Label(widgets.Green6x8);
		int titleWidth = widgets.Green6x8?.Measure(Title ?? "") ?? 0;
		int titleLeft = (Width - titleWidth) >> 1;
		TitleLabel.SetRect(Es1Label.Centered, new Es1Rect(titleLeft, TitleTop, titleLeft + titleWidth, TitleBottom), 0, MarginY);
		TitleBar = new Es1Rect(TitleBarWord, TitleBarWord, TitleBarWord, TitleBarWord);

		var button = new Es1PanelButton(0, this, ButtonRect);
		var caption = new Es1Label(widgets.Cpylw);
		caption.SetRect(Es1Label.Centered, ButtonRect, 0, MarginY);
		button.Caption = caption;
		Root.RegisterClickable(button);
		AddWidget(button);

		for (int line = 0; line < MaxLines; line++) {
			_lines[line] = new Es1Label(widgets.Cpylw);
			_lines[line].SetRect(LineFlags, new Es1Rect(LineLeft, LineTop + LineRow * line, LineRight, LineTop + LineRow * (line + 1)));
		}

		Cancel = 0;
	}

	/// <summary><c>+0x328</c>, the title.</summary>
	public string? Title { get; }

	/// <summary><c>+0x32c</c>, the button's caption.</summary>
	public string? Caption { get; }

	/// <summary>
	/// The objectives, the second string table's group 0. Retail has room for 20 and loads as many as the file holds;
	/// the retail <c>.ENG</c> files' blocks hold 12 at most, and here the list holds the file's count.
	/// </summary>
	public IReadOnlyList<string> Objectives { get; }

	/// <summary><c>+0x382</c>: the seven line labels.</summary>
	public IReadOnlyList<Es1Label> LineLabels => _lines;

	/// <summary>
	/// What <c>ObjectivesPanel_Paint</c> puts on the line labels, in their order: each of the objectives that is not
	/// empty, until seven are set, so an empty line leaves no gap and an eighth is not shown.
	/// </summary>
	/// <param name="objectives">The mission's objectives.</param>
	/// <returns>The lines.</returns>
	public static IReadOnlyList<string> LinesShown(IReadOnlyList<string> objectives) =>
		objectives.Where(line => line.Length != 0).Take(MaxLines).ToArray();

	/// <summary>Slot <c>+0xc</c>, <c>ObjectivesPanel_RunModal</c> (<c>0004a4ec</c>): the base's loop.</summary>
	/// <param name="answer">Receives the answer.</param>
	/// <returns>The waits.</returns>
	public override IEnumerable<Es1Wait> Run(StrongBox<int> answer) => RunModal(answer);

	/// <summary><c>ObjectivesPanel_GetButtonCaption</c> (<c>0004a710</c>): <see cref="Caption"/>, whatever the index.</summary>
	/// <param name="index">The button's index.</param>
	/// <returns>The caption.</returns>
	public override string? GetButtonCaption(int index) => Caption;

	/// <summary><c>ObjectivesPanel_OnChildClick</c> (<c>0004a6a0</c>): widget 0 closes the panel, so the loop answers 1.</summary>
	/// <param name="flags">The click's button bits.</param>
	/// <param name="child">The widget clicked.</param>
	public override void OnChildClick(short flags, Es1Widget child) {
		if (IndexOf(child) == 0) {
			Close = 1;
		}
	}

	/// <summary>
	/// <c>ObjectivesPanel_Paint</c> (<c>0004a5a4</c>): the plate, the title, the lines <see cref="LinesShown"/> gives
	/// and each widget.
	/// </summary>
	protected override void Paint() {
		Canvas.Blit(Plate, Region.X0, Region.Y0);
		SetTitleText(Title);
		var shown = LinesShown(Objectives);
		for (int line = 0; line < shown.Count; line++) {
			_lines[line].SetText(Canvas, shown[line]);
		}

		foreach (var widget in Widgets) {
			widget.Paint();
		}
	}

	/// <summary>
	/// Group 0 of <c>data\object.str</c>. With no install, or with the file missing or not a string table, no lines:
	/// what retail shows with the file missing is an item of docs/es1/simulation/status-and-objectives-panels.md#open,
	/// and a file that does not parse is not read there.
	/// </summary>
	/// <param name="installRoot">The install's folder, or null.</param>
	/// <returns>The lines.</returns>
	private static IReadOnlyList<string> ReadObjectives(string? installRoot) {
		if (installRoot == null) {
			return [];
		}

		string path = Es1MissionFiles.DataPath(installRoot, ObjectivesName);
		StringFile? table = File.Exists(path) ? SimStrings.Parse(File.ReadAllBytes(path)) : null;
		return table?.Group(0).Select(entry => entry.Text).ToArray() ?? [];
	}
}
