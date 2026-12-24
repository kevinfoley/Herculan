using HercWorks.Core.Data.File.Gau;
using Herculan.Engine.Content;
using Herculan.Es1.Ttm;
using Herculan.Es1.View;

namespace Herculan.Es1.Panels;

/// <summary>
/// The cockpit clock, <c>CockpitClock_Ctor</c> (<c>ES1DBSIM 000433cc</c>) (docs/es1/simulation/cockpit-clock.md): a
/// display of hours and minutes that starts at 00:00 and gains a minute a second, its colon lit every other half
/// second. Making it opens the HERC's <c>.TTM</c> script.
///
/// <para>The digits and the colon's toggle are globals in retail. A mission builds one clock, so they are its own
/// here.</para>
/// </summary>
public sealed class Es1CockpitClock {
	/// <summary>The counts of the clock <c>000981c4</c>, 60 a second, between two advances: half a second.</summary>
	public const uint AdvanceInterval = 30;

	/// <summary>The hour label's fill colour, which clears the clock's rect under each redraw.</summary>
	private const int HourFill = 0x3f;

	private readonly Es1Cockpit _cockpit;
	private readonly char[] _hours = ['0', '0'];
	private readonly char[] _minutes = ['0', '0'];

	/// <summary>
	/// <c>CockpitClock_Ctor</c>: opens the script named for the machine's cockpit, playing and not looping, on the
	/// cockpit's canvas context, and places the hour, minute and colon labels on the block's rect.
	///
	/// <para>A failed open leaves no script. Retail then reads the dword before the handle table as the script and
	/// stores the context through it when it is not 0 (docs/es1/simulation/cockpit-clock.md); here nothing is
	/// stored.</para>
	/// </summary>
	/// <param name="cockpit">The cockpit. One without a machine opens no script, an engine guard.</param>
	/// <param name="block">The clock's <c>.GAU</c> block.</param>
	/// <param name="scripts">The script manager.</param>
	/// <param name="font"><c>ColorSchemePanels</c>' first font, <c>cpblue</c>.</param>
	/// <param name="now">The clock count now.</param>
	internal Es1CockpitClock(Es1Cockpit cockpit, Es1GauClockBlock block, Es1TtmManager scripts, HudFont? font, uint now) {
		_cockpit = cockpit;
		Rect = Es1Rect.From(block.Rect);
		var instance = cockpit.Globals.CockpitViewInstance ?? cockpit;
		if (instance.Machine?.Type.CockpitName is { } cockpitName) {
			string name = cockpitName.Length > 8 ? cockpitName[..8] : cockpitName;
			byte handle = scripts.Open(Es1TtmPlayer.Playing, 0, name + ".ttm");
			if (scripts.Script(handle) is { } script) {
				script.Context = instance.PushCanvasContext;
				Script = script;
			}
		}

		Hour = new Es1Label(font);
		Hour.SetRect(1, Rect, 1, 0);
		Hour.FillColor = HourFill;
		Minute = new Es1Label(font);
		Minute.SetRect(Es1Label.RightAligned, Rect, 1, 0);
		Colon = new Es1Label(font);
		Colon.SetRect(Es1Label.Centered, Rect);
		NextAdvance = now + AdvanceInterval;
	}

	/// <summary><c>+0</c>–<c>+0xc</c>, the gauge base's rect.</summary>
	public Es1Rect Rect { get; }

	/// <summary>The script the constructor opened, or none.</summary>
	public Es1TtmPlayer? Script { get; }

	/// <summary><c>+0x7a</c>, <c>+0x7e</c>, <c>+0x82</c>: the hour, minute and colon labels.</summary>
	public Es1Label Hour { get; }

	/// <inheritdoc cref="Hour"/>
	public Es1Label Minute { get; }

	/// <inheritdoc cref="Hour"/>
	public Es1Label Colon { get; }

	/// <summary><c>+0x75</c>: nonzero while the clock's rect is to be copied to the other page.</summary>
	public byte Mark { get; private set; }

	/// <summary><c>+0x86</c>, the count of the clock <c>000981c4</c> past which the next advance comes.</summary>
	public uint NextAdvance { get; private set; }

	/// <summary><c>00094b56</c>: set on every other advance, when the minute goes on and the colon is drawn.</summary>
	public bool ColonLit { get; private set; }

	/// <summary>The time shown: the hour digits, a colon and the minute digits.</summary>
	public string Time => $"{new string(_hours)}:{new string(_minutes)}";

	/// <summary>
	/// <c>CockpitClock_Tick</c> (<c>000435c0</c>), each frame: copies a marked clock to the page being drawn, and
	/// advances it once <see cref="NextAdvance"/> has passed.
	/// </summary>
	/// <param name="now">The clock count now.</param>
	public void Tick(uint now) {
		if (_cockpit.ViewChangeStaged) {
			Mark = 2;
		}

		if (Mark != 0) {
			_cockpit.DrawToCockpit(new Es1Rect(Hour.Rect.X0, Hour.Rect.Y0, Minute.Rect.X1, Minute.Rect.Y1), 0);
			Mark = 0;
		}

		if (NextAdvance < now) {
			Advance();
			NextAdvance = now + AdvanceInterval;
			Mark = 1;
		}
	}

	/// <summary>Slot <c>+8</c>, <c>CockpitClock_Update</c> (<c>000435b0</c>), from <c>CockpitView_InvalidateWidgets</c>: <see cref="Advance"/>.</summary>
	public void Update() => Advance();

	/// <summary>
	/// <c>CockpitClock_Advance</c> (<c>00043658</c>): toggles <see cref="ColonLit"/>, adds a minute when it comes on
	/// and redraws the clock. The time wraps to 00:00 after 24:59, or in the expansion (<c>ES1XDBSIM 00047bd0</c>)
	/// after 99:59.
	/// </summary>
	public void Advance() {
		ColonLit = !ColonLit;
		if (ColonLit && ++_minutes[1] > '9') {
			_minutes[1] = '0';
			if (++_minutes[0] > '5') {
				_minutes[0] = '0';
				++_hours[1];
				var (tens, pastOnes) = _cockpit.Globals.Build.IsExpansion ? ('9', (char)('9' + 1)) : ('2', '5');
				if (_hours[1] < pastOnes || _hours[0] != tens) {
					if (_hours[1] > '9') {
						_hours[1] = '0';
						_hours[0]++;
					}
				} else {
					_hours[0] = _hours[1] = _minutes[0] = _minutes[1] = '0';
				}
			}
		}

		PaintText();
	}

	/// <summary>
	/// <see cref="Advance"/>'s drawing alone, from its visibility test on: this engine's own split, so view 0's clock can be
	/// repainted during a glance without advancing it (<see cref="Es1Cockpit.RepaintForward"/>).
	/// </summary>
	internal void PaintText() {
		if (!_cockpit.RectCornerVisible(Hour.Rect)) {
			return;
		}

		var canvas = _cockpit.PushCanvasContext();
		Hour.SetText(canvas, new string(_hours));
		Minute.SetText(canvas, new string(_minutes));
		if (ColonLit) {
			Colon.SetText(canvas, ":");
		}
	}
}
