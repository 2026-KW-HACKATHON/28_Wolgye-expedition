// RoomCapacity.cs
using System;
using UnityEngine;

public static class RoomCapacity
{
    private const string LevelKey = "Dalsu_RoomExpandLevel";
    private const string MaxKey = "Dalsu_RoomMaxDalsu";
    public const int BaseCapacity = 3;   // 아무것도 안 샀을 때 기본 수용량

    public static event Action<int> CapacityChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents() => CapacityChanged = null;

    /// <summary>구매 완료한 최대 단계 (0 = 아무것도 안 샀음)</summary>
    public static int ExpandLevel => PlayerPrefs.GetInt(LevelKey, 0);

    /// <summary>방에 둘 수 있는 최대 달수 수</summary>
    public static int MaxDalsu => PlayerPrefs.GetInt(MaxKey, BaseCapacity);

    public static bool IsPurchased(int step) => step <= ExpandLevel;
    public static bool IsNextStep(int step) => step == ExpandLevel + 1;

    /// <summary>현재 달수가 더 들어갈 수 있는지</summary>
    public static bool CanAddDalsu(int currentCount) => currentCount < MaxDalsu;

    public static void SetLevel(int step, int maxDalsu)
    {
        if (step <= ExpandLevel) return;
        PlayerPrefs.SetInt(LevelKey, step);
        PlayerPrefs.SetInt(MaxKey, maxDalsu);
        PlayerPrefs.Save();
        CapacityChanged?.Invoke(MaxDalsu);
    }
}