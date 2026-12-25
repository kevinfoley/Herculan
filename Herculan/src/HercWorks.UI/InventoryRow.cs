using HercWorks.Core.Data.Struct;

namespace HercWorks.UI;

/// <summary>
/// Editable grid-row shape for one Inventory.InventoryItem. Only the buildable flag and quantity
/// are exposed. The armor health, internal health and missile type of each stocked copy are not shown: when Quantity is
/// edited, CampaignResourcesForm resizes that array on save, truncating it or adding copies with full health and no missile.
/// </summary>
public class InventoryRow {
	public WeaponLUT? WeaponId { get; set; }
	public string WeaponName => WeaponId?.Name ?? "(unknown)";
	public bool Buildable { get; set; }
	public short Quantity { get; set; }
}
