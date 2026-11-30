using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public enum ShopSubType { Furniture, Prop, Wallpaper, Floor, Hat, SkinColor }   // ★ Hat, SkinColor 추가

public class ShopManager : MonoBehaviour
{
    [System.Serializable]
    public class TabEntry
    {
        public ShopCategory category;
        public Toggle toggle;

        [Header("선택 표시")]
        public Image backgroundImage;
        public Sprite selectedSprite;
        public Sprite normalSprite;
    }

    [System.Serializable]
    public class SubTabEntry
    {
        public ShopSubType subType;
        public Toggle toggle;

        [Header("선택 표시")]
        public Image backgroundImage;
        public Sprite selectedSprite;
        public Sprite normalSprite;
    }

    // ★ 추가: 큰 탭 하나에 딸린 서브탭 묶음
    [System.Serializable]
    public class SubTabGroup
    {
        public ShopCategory category;       // 어느 큰 탭의 서브탭인지
        public GameObject root;             // 서브탭들의 부모 오브젝트
        public List<SubTabEntry> entries;   // 서브탭 항목들
    }

    [Header("탭")]
    [SerializeField] private List<TabEntry> tabs;

    [Header("서브탭 (큰 탭마다 하나씩)")]
    [SerializeField] private List<SubTabGroup> subTabGroups;

    [Header("목록")]
    [SerializeField] private Transform contentRoot;
    [SerializeField] private ShopSlot slotPrefab;

    [Header("목록 여백")]
    [SerializeField] private int paddingTopNormal = 20;      // 서브탭 없는 탭
    [SerializeField] private int paddingTopWithSubTab = 80;  // 서브탭 있는 탭

    [Header("구매")]
    [SerializeField] private PurchasePopup purchasePopup;

    [Header("전체 아이템 데이터")]
    [SerializeField] private List<ShopItemBase> allItems;

    private readonly List<ShopSlot> spawnedSlots = new List<ShopSlot>();
    private ShopCategory currentCategory = ShopCategory.Furniture;
    private ShopSubType currentSubType = ShopSubType.Furniture;

    private void Awake()
    {
        foreach (var tab in tabs)
        {
            var captured = tab;
            captured.toggle.onValueChanged.AddListener(isOn =>
            {
                RefreshTabVisual(captured, isOn);
                if (isOn)
                {
                    // 큰 탭을 바꾸면 서브탭은 그 탭의 첫 항목으로 초기화
                    currentSubType = GetDefaultSubType(captured.category);
                    RefreshSubTabVisual();
                    ShowCategory(captured.category);
                }
            });
        }

        foreach (var group in subTabGroups)
        {
            var capturedGroup = group;
            foreach (var sub in group.entries)
            {
                var captured = sub;
                captured.toggle.onValueChanged.AddListener(isOn =>
                {
                    if (!isOn) return;
                    currentSubType = captured.subType;
                    RefreshSubTabVisual();
                    ShowCategory(capturedGroup.category);
                });
            }
        }
    }

    private void OnEnable()
    {
        SelectCategory(ShopCategory.Furniture);
    }

    /// <summary>탭 선택 상태와 목록을 강제로 맞춘다.</summary>
    private void SelectCategory(ShopCategory category)
    {
        currentSubType = GetDefaultSubType(category);
        RefreshSubTabVisual();

        foreach (var tab in tabs)
        {
            bool isTarget = tab.category == category;
            tab.toggle.SetIsOnWithoutNotify(isTarget);
            RefreshTabVisual(tab, isTarget);
        }

        ShowCategory(category);
    }

    private void RefreshTabVisual(TabEntry tab, bool isOn)
    {
        if (tab.backgroundImage != null)
            tab.backgroundImage.sprite = isOn ? tab.selectedSprite : tab.normalSprite;
    }

    private void RefreshSubTabVisual()
    {
        foreach (var group in subTabGroups)
        {
            foreach (var sub in group.entries)
            {
                bool isOn = sub.subType == currentSubType;
                sub.toggle.SetIsOnWithoutNotify(isOn);

                if (sub.backgroundImage != null)
                    sub.backgroundImage.sprite = isOn ? sub.selectedSprite : sub.normalSprite;
            }
        }
    }

    private bool HasSubTabs(ShopCategory category)
    {
        foreach (var group in subTabGroups)
            if (group.category == category) return true;
        return false;
    }

    // 큰 탭별 기본 서브탭
    private static ShopSubType GetDefaultSubType(ShopCategory category)
    {
        switch (category)
        {
            case ShopCategory.Character: return ShopSubType.Hat;
            default: return ShopSubType.Furniture;
        }
    }

    private void ShowCategory(ShopCategory category)
    {
        currentCategory = category;

        // 해당 큰 탭의 서브탭만 표시
        foreach (var group in subTabGroups)
            if (group.root != null) group.root.SetActive(group.category == category);

        bool hasSubTabs = HasSubTabs(category);

        // 서브탭이 있는 탭만 목록을 아래로 내림
        var grid = contentRoot.GetComponent<GridLayoutGroup>();
        if (grid != null)
        {
            grid.padding.top = hasSubTabs ? paddingTopWithSubTab : paddingTopNormal;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)contentRoot);
        }

        ClearSlots();

        foreach (var item in allItems)
        {
            if (item == null || item.Category != category) continue;

            // 서브탭이 있는 탭이면 선택한 서브탭 종류만 표시
            if (hasSubTabs && GetSubType(item) != currentSubType) continue;

            bool locked = false;
            bool owned = false;

            if (item is RoomExpandData expand)
            {
                owned = RoomCapacity.IsPurchased(expand.Step);
                locked = !owned && !RoomCapacity.IsNextStep(expand.Step);
            }

            ShopSlot slot = Instantiate(slotPrefab, contentRoot);
            slot.Setup(item, OnSlotClicked, locked, owned);
            spawnedSlots.Add(slot);
        }

        var scroll = contentRoot.GetComponentInParent<ScrollRect>();
        if (scroll != null) scroll.verticalNormalizedPosition = 1f;
    }

    private void ClearSlots()
    {
        foreach (var slot in spawnedSlots)
            if (slot != null) Destroy(slot.gameObject);
        spawnedSlots.Clear();
    }

    private void OnSlotClicked(ShopItemBase item)
    {
        if (item is SurfaceShopItem s && SurfaceInventory.Has(s.OwnedKey))
        {
            purchasePopup.OpenNotice("이미 보유한 아이템입니다.");
            return;
        }

        if (item is RoomExpandData expand)
        {
            if (RoomCapacity.IsPurchased(expand.Step))
            {
                purchasePopup.OpenNotice("이미 구매한 확장입니다.");
                return;
            }
            if (!RoomCapacity.IsNextStep(expand.Step))
            {
                purchasePopup.OpenNotice("이전 단계를 먼저 구매해주세요.");
                return;
            }
        }

        if (item.Category == ShopCategory.Character && CharacterInventory.Has(item.Id))
        {
            purchasePopup.OpenNotice("이미 보유한 아이템입니다.");
            return;
        }

        if (!CurrencyManager.CanAfford(item.Price))
        {
            int shortage = item.Price - CurrencyManager.Balance;
            purchasePopup.OpenNotice($"코인이 부족합니다.");
            return;
        }

        purchasePopup.Open(item, () => Purchase(item));
    }

    private void Purchase(ShopItemBase item)
    {
        if (!CurrencyManager.TrySpend(item.Price)) return;

        switch (item.Category)
        {
            case ShopCategory.Furniture:
                if (item is SurfaceShopItem s)
                    SurfaceInventory.Add(s.OwnedKey);
                else
                    FurnitureInventory.Add(item.Id, 1);
                break;

            case ShopCategory.Character:
                CharacterInventory.Add(item.Id);
                break;

            case ShopCategory.RoomExpand:
                var expand = (RoomExpandData)item;
                RoomCapacity.SetLevel(expand.Step, expand.MaxDalsu);
                ShowCategory(ShopCategory.RoomExpand);
                break;
        }

        purchasePopup.OpenNotice($"{item.DisplayName} 구매 완료!", item.Icon);
    }

    private static ShopSubType GetSubType(ShopItemBase item)
    {
        if (item is SurfaceShopItem s)
            return s.Slot == SurfaceSlot.Wall ? ShopSubType.Wallpaper : ShopSubType.Floor;

        if (item is FurnitureData f && f.Kind == FurnitureKind.Prop)
            return ShopSubType.Prop;

        // ★ 추가: 캐릭터 장비는 모자 / 피부색으로 분류
        if (item is EquipmentData e)
            return e.equipmentType == EquipmentType.SkinColor ? ShopSubType.SkinColor : ShopSubType.Hat;

        return ShopSubType.Furniture;
    }
}