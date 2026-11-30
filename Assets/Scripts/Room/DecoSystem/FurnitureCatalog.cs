using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임에 존재하는 모든 가구/소품(FurnitureData) 목록.
/// 방(Room 씬)은 이 목록에서 id로 가구를 찾아, furniture_data.json에 기록된 보유 수량만큼 꾸미기 목록에 보여준다.
///
/// 기본 위치: Resources/ScriptableObject/FurnitureCatalog.asset
/// (FurnitureEditController에 따로 연결하지 않으면 이 경로에서 자동으로 불러온다)
///
/// 새 가구를 만들면 이 에셋의 ⋮ 메뉴 > "프로젝트의 모든 FurnitureData 모으기" 를 한 번 눌러주세요.
/// </summary>
[CreateAssetMenu(fileName = "FurnitureCatalog", menuName = "Room/Furniture Catalog")]
public class FurnitureCatalog : ScriptableObject
{
    public const string ResourcesPath = "ScriptableObject/FurnitureCatalog";

    [SerializeField] private List<FurnitureData> items = new List<FurnitureData>();

    public IReadOnlyList<FurnitureData> Items => items;

    public FurnitureData Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        foreach (FurnitureData data in items)
            if (data != null && data.Id == id) return data;
        return null;
    }

#if UNITY_EDITOR
    [ContextMenu("프로젝트의 모든 FurnitureData 모으기")]
    private void CollectAllFromProject()
    {
        items.Clear();
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:FurnitureData"))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            FurnitureData data = UnityEditor.AssetDatabase.LoadAssetAtPath<FurnitureData>(path);
            if (data != null) items.Add(data);
        }

        items.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[FurnitureCatalog] FurnitureData {items.Count}개를 모았습니다.", this);
    }
#endif
}
