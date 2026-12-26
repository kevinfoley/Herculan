namespace HercWorks.Core.Data.File.Gau;

/// <summary>
/// The front-window HUD's target-indicator area: a rect <c>Gau_RovingGunsightWidget</c> (<c>0043c7d8</c>) shares between the
/// clickable gunsight surface, the target box and a child that never paints. When the selected target does not project
/// inside it, <c>Gunsight_TargetIndicatorPaint</c> (<c>0043b950</c>) replaces the box with an arrow placed on its border, so
/// the rect keeps that arrow clear of the canopy. See docs/retail/simulation/hud-target-indicator.md#the-arrow.
///
/// <para>Read out of <see cref="GAUFile.Remainder"/>, which is what the write path emits.</para>
/// </summary>
public class HGunsightArea : WidgetBase {
}
