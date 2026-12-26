using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.Struct.Vshell.Hercs;
using HercWorks.Vol;

namespace HercWorks.Core.Io.Transform.Shell;

/// <summary>
/// Transforms byte[] data to and from a chassis' armory layout (<see cref="ArmHerc"/>).
///
/// <para><c>WriteUiImage</c> matches on the runtime type because <c>ArmHerc.HercTopImg</c> and <c>HercBotImg</c> are declared
/// as <see cref="UiImageDBA"/> but hold <see cref="UiHardpointGraphic"/>s, whose outline the base type does not have.</para>
/// </summary>
public class ArmHercTransformer : ByteTransformer<ArmHerc> {
	public override ArmHerc? Parse(byte[]? inputArray) {
		if (inputArray == null || inputArray.Length == 0) {
			return null;
		}
		SetBytes(inputArray);

		var armData = new ArmHerc();

		var topHercImg = new UiHardpointGraphic();
		armData.TopImgPartId = IndexShortLE();
		topHercImg.OriginX = IndexIntLE();
		topHercImg.OriginY = IndexIntLE();
		topHercImg.OutlineX = IndexIntLE();
		topHercImg.OutlineY = IndexIntLE();
		topHercImg.FrameId = IndexShortLE();
		topHercImg.BlitFlags = UiImageDBA.BlitFlag.Get(IndexShortLE());
		armData.HercTopImg = topHercImg;

		var bottomHercImg = new UiHardpointGraphic();
		armData.BottomImgPartId = IndexShortLE();
		bottomHercImg.OriginX = IndexIntLE();
		bottomHercImg.OriginY = IndexIntLE();
		bottomHercImg.OutlineX = IndexIntLE();
		bottomHercImg.OutlineY = IndexIntLE();
		bottomHercImg.FrameId = IndexShortLE();
		bottomHercImg.BlitFlags = UiImageDBA.BlitFlag.Get(IndexShortLE());
		armData.HercBotImg = bottomHercImg;

		armData.TotalWeapons = IndexShortLE();

		// Begun Weapon-Id-Hardpoint map
		var weaponHardpoints = new Dictionary<short, UiHardpointGraphic[]>();
		for (int i = 0; i < armData.TotalWeapons; i++) {
			short weaponId = IndexShortLE();
			short pointTotal = IndexShortLE();

			var graphics = new UiHardpointGraphic[pointTotal];

			for (int h = 0; h < pointTotal; h++) {
				var hardpoint = new UiHardpointGraphic();
				hardpoint.Id = IndexShortLE();
				hardpoint.OriginX = IndexIntLE();
				hardpoint.OriginY = IndexIntLE();
				hardpoint.OutlineX = IndexIntLE();
				hardpoint.OutlineY = IndexIntLE();
				hardpoint.FrameId = IndexShortLE();
				hardpoint.BlitFlags = UiImageDBA.BlitFlag.Get(IndexShortLE());
				graphics[h] = hardpoint;
			}
			weaponHardpoints[weaponId] = graphics;
		}
		armData.WeaponHardpoints = weaponHardpoints;

		return armData;
	}

	public override byte[]? Write(ArmHerc data) {

		using var objectBytes = new MemoryStream();

		WriteToStream(objectBytes, WriteShortLE(data.TopImgPartId));
		WriteUiImage(data.HercTopImg!, objectBytes);

		WriteToStream(objectBytes, WriteShortLE(data.BottomImgPartId));
		WriteUiImage(data.HercBotImg!, objectBytes);

		WriteToStream(objectBytes, WriteShortLE(data.TotalWeapons));

		// Begun Weapon-Id-Hardpoint map
		foreach (var id in data.WeaponHardpoints!.Keys) {
			var items = data.WeaponHardpoints[id];

			WriteToStream(objectBytes, WriteShortLE(id));
			WriteToStream(objectBytes, WriteShortLE((short)items.Length));

			foreach (var graphic in items) {
				WriteToStream(objectBytes, WriteShortLE(graphic.Id));
				WriteUiHardpoint(graphic, objectBytes);
			}
		}

		return objectBytes.ToArray();
	}

	private void WriteUiImage(UiImageDBA img, MemoryStream targ) {
		WriteToStream(targ, WriteIntLE(img.OriginX));
		WriteToStream(targ, WriteIntLE(img.OriginY));

		if (img is UiHardpointGraphic hardpointImg) {
			WriteToStream(targ, WriteIntLE(hardpointImg.OutlineX));
			WriteToStream(targ, WriteIntLE(hardpointImg.OutlineY));
		} else {
			WriteToStream(targ, WriteIntLE(img.OriginX));
			WriteToStream(targ, WriteIntLE(img.OriginY));
		}

		WriteToStream(targ, WriteShortLE(img.FrameId));
		WriteToStream(targ, WriteShortLE(img.BlitFlags!.Val));
	}

	private void WriteUiHardpoint(UiHardpointGraphic img, MemoryStream targ) {
		WriteToStream(targ, WriteIntLE(img.OriginX));
		WriteToStream(targ, WriteIntLE(img.OriginY));
		WriteToStream(targ, WriteIntLE(img.OutlineX));
		WriteToStream(targ, WriteIntLE(img.OutlineY));
		WriteToStream(targ, WriteShortLE(img.FrameId));
		WriteToStream(targ, WriteShortLE(img.BlitFlags!.Val));
	}

	private static void WriteToStream(MemoryStream targ, byte[] bytes) {
		targ.Write(bytes, 0, bytes.Length);
	}
}
