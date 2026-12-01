// SurfaceShopItem.cs
using UnityEngine;

[CreateAssetMenu(fileName = "SurfaceShopItem", menuName = "Shop/Surface Shop Item")]
public class SurfaceShopItem : ShopItemBase
{
    [SerializeField] private SurfaceOption surface;   // 기존 SO 참조
    [SerializeField] private SurfaceSlot slot;        // 벽지로 팔지, 바닥으로 팔지

    public SurfaceOption Surface => surface;
    public SurfaceSlot Slot => slot;

    // 보유 저장용 키: 같은 SO라도 벽/바닥을 따로 구분
    public string OwnedKey => SurfaceInventory.MakeKey(surface, slot);

    public override ShopCategory Category => ShopCategory.Furniture;

    // ★ 아이콘: SurfaceOption의 슬롯별 썸네일 사용. 없으면 이 에셋에 직접 넣은 Icon을 사용
    public override Sprite Icon
    {
        get
        {
            Sprite thumbnail = surface != null ? surface.GetThumbnail(slot) : null;
            return thumbnail != null ? thumbnail : base.Icon;
        }
    }

    // ★ 이름: 이 에셋의 Display Name이 비어 있으면 SurfaceOption의 슬롯별 이름 사용
    public override string DisplayName
    {
        get
        {
            string baseName = base.DisplayName;
            if (!string.IsNullOrEmpty(baseName)) return baseName;
            return surface != null ? surface.GetDisplayName(slot) : name;
        }
    }
}