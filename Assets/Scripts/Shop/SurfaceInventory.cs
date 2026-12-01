// SurfaceInventory.cs
using System;
using System.Collections.Generic;
using UnityEngine;

public static class SurfaceInventory
{
    private const string OwnedKey = "Dalsu_OwnedSurfaces";

    /// <summary>
    /// 처음부터 보유하는 기본 벽지/바닥의 SurfaceOption id (SurfaceData_Default 에셋의 id 값).
    /// 이 옵션의 벽지·바닥은 구매 기록과 상관없이 항상 보유한 것으로 취급한다.
    /// </summary>
    public const string DefaultSurfaceId = "SurfaceData_Default";

    public static event Action InventoryChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents() => InventoryChanged = null;

    /// 보유 저장용 키: 같은 SurfaceOption이라도 벽/바닥을 따로 구분한다.
    public static string MakeKey(SurfaceOption surface, SurfaceSlot slot) =>
        surface == null ? null : MakeKey(surface.Id, slot);

    public static string MakeKey(string surfaceId, SurfaceSlot slot) => $"{surfaceId}_{slot}";

    public static bool IsDefault(string key) =>
        key == MakeKey(DefaultSurfaceId, SurfaceSlot.Wall) ||
        key == MakeKey(DefaultSurfaceId, SurfaceSlot.Floor);

    private static HashSet<string> Load()
    {
        string raw = PlayerPrefs.GetString(OwnedKey, "");
        return string.IsNullOrEmpty(raw) ? new HashSet<string>() : new HashSet<string>(raw.Split(','));
    }

    public static bool Has(string key) => !string.IsNullOrEmpty(key) && (IsDefault(key) || Load().Contains(key));

    public static bool Has(SurfaceOption surface, SurfaceSlot slot) => Has(MakeKey(surface, slot));

    public static bool Add(string key)
    {
        if (string.IsNullOrEmpty(key) || IsDefault(key)) return false; // 기본 벽지/바닥은 이미 보유

        HashSet<string> owned = Load();
        if (!owned.Add(key)) return false;

        PlayerPrefs.SetString(OwnedKey, string.Join(",", owned));
        PlayerPrefs.Save();
        InventoryChanged?.Invoke();
        return true;
    }
}
