using Mapbox.BaseModule.Data.Vector2d;
using Mapbox.BaseModule.Map;
using Mapbox.Example.Scripts.Map;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DalsuSpawner : MonoBehaviour
{
    [Header("Map")]
    [SerializeField]
    private MapboxMapBehaviour _mapBehaviour;


    [Header("Dalsu Spawn Areas")]
    [SerializeField]
    private List<DalsuSpawnArea> _spawnAreas = new();


    [Header("Default Dalsu")]
    [SerializeField]
    private DalsuData _defaultDalsu;


    [Header("Spawn Trigger Distance")]
    [Tooltip("다음 Dalsu Spawn까지 필요한 이동 거리의 최소값")]
    [SerializeField]
    private float _minSpawnTriggerDistance = 20f;

    [Tooltip("다음 Dalsu Spawn까지 필요한 이동 거리의 최대값")]
    [SerializeField]
    private float _maxSpawnTriggerDistance = 40f;


    [Header("Spawn Position")]
    [Tooltip("플레이어 주변에서 Dalsu가 생성될 최대 거리")]
    [SerializeField]
    private float _spawnRadius = 30f;

    [Tooltip("생성된 Dalsu끼리 유지해야 하는 최소 거리")]
    [SerializeField]
    private float _minSpawnDistance = 10f;

    [Tooltip("랜덤 위치를 찾기 위해 시도하는 최대 횟수")]
    [SerializeField]
    private int _maxPositionAttempts = 30;


    [Header("Dalsu Despawn")]
    [Tooltip("플레이어와 이 거리보다 멀어지면 Dalsu를 Despawn한다.")]
    [SerializeField]
    private float _despawnDistance = 50f;


    [Header("Dalsu Marker")]
    [SerializeField]
    private GameObject _dalsuMarker;


    [Header("Test Spawn")]
    [SerializeField]
    private bool _spawnTestDalsuOnFirstLocation = true;

    [SerializeField]
    private float _testSpawnDistance = 2f;


    // ★ 추가
    [Header("Room Full Notice")]
    [Tooltip("방이 가득 찼을 때 표시할 안내 UI (선택). 비워두면 로그만 출력")]
    [SerializeField]
    private GameObject _roomFullNoticeUI;

    [SerializeField]
    private float _noticeDuration = 2f;


    // =========================================================
    // Runtime State
    // =========================================================

    private readonly Dictionary<string, GameObject> _spawnedInstances = new();


    // 현재 GPS 위치
    private LatitudeLongitude _currentLocation;


    // 마지막으로 Dalsu Spawn을 발생시킨 위치
    private LatitudeLongitude _lastSpawnLocation;


    // 현재 Spawn까지 필요한 랜덤 이동 거리
    private float _currentSpawnTriggerDistance;


    private bool _hasLocation;
    private bool _hasSpawnLocation;


    private DalsuSpawnStateManager StateManager
    {
        get
        {
            return DalsuSpawnStateManager.Instance;
        }
    }


    // =========================================================
    // Location
    // =========================================================

    public void UpdateLocation(
        LatitudeLongitude location)
    {
        _currentLocation = location;
        _hasLocation = true;


        if (!_hasSpawnLocation)
        {
            _lastSpawnLocation = location;

            SetNextSpawnTriggerDistance();

            _hasSpawnLocation = true;

            Debug.Log(
                "[DalsuSpawner] 최초 위치 저장 / " +
                $"다음 Spawn까지 {_currentSpawnTriggerDistance:F2}m");

            RestoreSpawnedDalsu();

            CheckDalsuDespawn();

            if (_spawnTestDalsuOnFirstLocation &&
                StateManager != null &&
                StateManager.SpawnedDalsu.Count == 0)
            {
                SpawnTestDalsuNearPlayer();
            }

            return;
        }

        CheckDalsuDespawn();

        CheckDalsuSpawn();
    }


    // =========================================================
    // Spawn Check
    // =========================================================

    private void CheckDalsuSpawn()
    {
        if (!_hasLocation)
            return;

        if (!_hasSpawnLocation)
            return;

        if (_mapBehaviour == null)
        {
            Debug.LogWarning(
                "[DalsuSpawner] MapBehaviour가 없습니다.");

            return;
        }

        if (_mapBehaviour.MapboxMap == null)
        {
            Debug.LogWarning(
                "[DalsuSpawner] MapboxMap이 없습니다.");

            return;
        }

        if (StateManager == null)
        {
            Debug.LogError(
                "[DalsuSpawner] " +
                "DalsuSpawnStateManager가 없습니다.");

            return;
        }

        float distance =
            CalculateDistance(
                _lastSpawnLocation,
                _currentLocation);

        if (distance < _currentSpawnTriggerDistance)
            return;

        Debug.Log(
            "[DalsuSpawner] Spawn 거리 도달 / " +
            $"distance = {distance:F2}m / " +
            $"required = {_currentSpawnTriggerDistance:F2}m");

        TrySpawnDalsu();

        _lastSpawnLocation = _currentLocation;

        SetNextSpawnTriggerDistance();
    }


    // =========================================================
    // Next Spawn Distance
    // =========================================================

    private void SetNextSpawnTriggerDistance()
    {
        float min =
            Mathf.Min(
                _minSpawnTriggerDistance,
                _maxSpawnTriggerDistance);

        float max =
            Mathf.Max(
                _minSpawnTriggerDistance,
                _maxSpawnTriggerDistance);

        _currentSpawnTriggerDistance =
            UnityEngine.Random.Range(
                min,
                max);

        Debug.Log(
            "[DalsuSpawner] " +
            $"다음 Spawn 거리 결정 / " +
            $"{_currentSpawnTriggerDistance:F2}m");
    }


    // =========================================================
    // Dalsu Spawn
    // =========================================================

    private void TrySpawnDalsu()
    {
        DalsuSpawnArea currentArea =
            FindCurrentSpawnArea();

        DalsuData selectedDalsu = null;

        if (currentArea != null)
        {
            selectedDalsu =
                SelectRandomDalsu(currentArea);

            Debug.Log(
                $"[DalsuSpawner] 현재 SpawnArea / " +
                $"area = {currentArea.areaName}");
        }
        else
        {
            selectedDalsu = _defaultDalsu;

            Debug.Log(
                "[DalsuSpawner] SpawnArea가 없습니다. " +
                "기본 Dalsu를 사용합니다.");
        }

        if (selectedDalsu == null)
        {
            Debug.LogWarning(
                "[DalsuSpawner] 생성할 DalsuData가 없습니다.");

            return;
        }

        if (!TryGetRandomSpawnLocation(
                _currentLocation,
                out LatitudeLongitude spawnLocation))
        {
            Debug.LogWarning(
                "[DalsuSpawner] " +
                "Dalsu Spawn 위치를 찾지 못했습니다.");

            return;
        }

        string instanceId =
            Guid.NewGuid().ToString();

        string areaId = null;

        if (currentArea != null)
        {
            areaId = currentArea.areaId;
        }

        DalsuSpawnStateManager.SpawnedDalsuData spawnedDalsu =
            new DalsuSpawnStateManager.SpawnedDalsuData
            {
                instanceId = instanceId,
                data = selectedDalsu,
                areaId = areaId,
                location = spawnLocation
            };

        StateManager.AddDalsu(
            spawnedDalsu);

        SpawnDalsu(
            spawnedDalsu);

        Debug.Log(
            $"[DalsuSpawner] Dalsu Spawn 완료 / " +
            $"name = {selectedDalsu.dalsuName} / " +
            $"instanceId = {instanceId} / " +
            $"area = {areaId ?? "DEFAULT"} / " +
            $"lat = {spawnLocation.Latitude:F6} / " +
            $"lon = {spawnLocation.Longitude:F6}");
    }


    // =========================================================
    // Test Spawn
    // =========================================================

    private void SpawnTestDalsuNearPlayer()
    {
        if (StateManager == null)
        {
            Debug.LogError(
                "[DalsuSpawner] " +
                "DalsuSpawnStateManager가 없습니다.");

            return;
        }

        if (_defaultDalsu == null)
        {
            Debug.LogWarning(
                "[DalsuSpawner] " +
                "테스트 Spawn할 Default Dalsu가 없습니다.");

            return;
        }

        double testDistance =
            Math.Max(
                0.0,
                _testSpawnDistance);

        const double metersPerDegreeLatitude =
            111320.0;

        double latitude =
            _currentLocation.Latitude +
            testDistance /
            metersPerDegreeLatitude;

        double longitude =
            _currentLocation.Longitude;

        LatitudeLongitude spawnLocation =
            new LatitudeLongitude(
                latitude,
                longitude);

        string instanceId =
            Guid.NewGuid().ToString();

        DalsuSpawnStateManager.SpawnedDalsuData spawnedDalsu =
            new DalsuSpawnStateManager.SpawnedDalsuData
            {
                instanceId = instanceId,
                data = _defaultDalsu,
                areaId = null,
                location = spawnLocation
            };

        StateManager.AddDalsu(
            spawnedDalsu);

        SpawnDalsu(
            spawnedDalsu);

        Debug.Log(
            "[DalsuSpawner] 테스트 Dalsu Spawn 완료 / " +
            $"name = {_defaultDalsu.dalsuName} / " +
            $"distance = {testDistance:F2}m / " +
            $"lat = {spawnLocation.Latitude:F6} / " +
            $"lon = {spawnLocation.Longitude:F6}");
    }


    // =========================================================
    // Find Current Spawn Area
    // =========================================================

    private DalsuSpawnArea FindCurrentSpawnArea()
    {
        if (_spawnAreas == null ||
            _spawnAreas.Count == 0)
        {
            return null;
        }

        DalsuSpawnArea closestArea = null;
        float closestDistance = float.MaxValue;

        foreach (DalsuSpawnArea area in _spawnAreas)
        {
            if (area == null)
                continue;

            LatitudeLongitude areaLocation =
                new LatitudeLongitude(
                    area.latitude,
                    area.longitude);

            float distance =
                CalculateDistance(
                    _currentLocation,
                    areaLocation);

            if (distance > area.radius)
                continue;

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestArea = area;
            }
        }

        return closestArea;
    }


    // =========================================================
    // Select Dalsu
    // =========================================================

    private DalsuData SelectRandomDalsu(
        DalsuSpawnArea area)
    {
        if (area == null)
            return null;

        if (area.spawnEntries == null ||
            area.spawnEntries.Count == 0)
        {
            Debug.LogWarning(
                $"[DalsuSpawner] SpawnEntry가 없습니다. " +
                $"area = {area.areaId}");

            return null;
        }

        float totalWeight = 0f;

        foreach (DalsuSpawnEntry entry in area.spawnEntries)
        {
            if (entry == null)
                continue;

            if (entry.dalsuData == null)
                continue;

            if (entry.weight <= 0f)
                continue;

            totalWeight += entry.weight;
        }

        if (totalWeight <= 0f)
        {
            Debug.LogWarning(
                $"[DalsuSpawner] 유효한 SpawnEntry가 없습니다. " +
                $"area = {area.areaId}");

            return null;
        }

        float randomValue =
            UnityEngine.Random.Range(
                0f,
                totalWeight);

        float currentWeight = 0f;

        foreach (DalsuSpawnEntry entry in area.spawnEntries)
        {
            if (entry == null)
                continue;

            if (entry.dalsuData == null)
                continue;

            if (entry.weight <= 0f)
                continue;

            currentWeight += entry.weight;

            if (randomValue <= currentWeight)
            {
                return entry.dalsuData;
            }
        }

        return null;
    }


    // =========================================================
    // Random Spawn Location
    // =========================================================

    private bool TryGetRandomSpawnLocation(
        LatitudeLongitude center,
        out LatitudeLongitude location)
    {
        const double metersPerDegreeLatitude =
            111320.0;

        for (int i = 0;
             i < _maxPositionAttempts;
             i++)
        {
            float distance =
                Mathf.Sqrt(
                    UnityEngine.Random.value) *
                _spawnRadius;

            float angle =
                UnityEngine.Random.Range(
                    0f,
                    Mathf.PI * 2f);

            float northMeters =
                Mathf.Cos(angle) *
                distance;

            float eastMeters =
                Mathf.Sin(angle) *
                distance;

            double latitude =
                center.Latitude +
                northMeters /
                metersPerDegreeLatitude;

            double metersPerDegreeLongitude =
                metersPerDegreeLatitude *
                Math.Cos(
                    center.Latitude *
                    Mathf.Deg2Rad);

            double longitude =
                center.Longitude +
                eastMeters /
                metersPerDegreeLongitude;

            location =
                new LatitudeLongitude(
                    latitude,
                    longitude);

            if (IsValidSpawnPosition(location))
            {
                return true;
            }
        }

        location = default;
        return false;
    }


    // =========================================================
    // Spawn Position Validation
    // =========================================================

    private bool IsValidSpawnPosition(
        LatitudeLongitude location)
    {
        if (StateManager == null)
            return false;

        foreach (
            DalsuSpawnStateManager.SpawnedDalsuData spawnedDalsu
            in StateManager.SpawnedDalsu.Values)
        {
            if (spawnedDalsu == null)
                continue;

            float distance =
                CalculateDistance(
                    spawnedDalsu.location,
                    location);

            if (distance < _minSpawnDistance)
            {
                return false;
            }
        }

        return true;
    }


    // =========================================================
    // Restore Spawned Dalsu
    // =========================================================

    private void RestoreSpawnedDalsu()
    {
        if (StateManager == null)
        {
            Debug.LogError(
                "[DalsuSpawner] " +
                "DalsuSpawnStateManager가 없습니다.");

            return;
        }

        if (_mapBehaviour == null ||
            _mapBehaviour.MapboxMap == null)
        {
            Debug.LogWarning(
                "[DalsuSpawner] " +
                "Map이 준비되지 않아 Dalsu 복원을 할 수 없습니다.");

            return;
        }

        int restoreCount = 0;

        foreach (
            DalsuSpawnStateManager.SpawnedDalsuData spawnedDalsu
            in StateManager.SpawnedDalsu.Values)
        {
            if (spawnedDalsu == null)
                continue;

            if (string.IsNullOrEmpty(
                    spawnedDalsu.instanceId))
            {
                continue;
            }

            if (_spawnedInstances.ContainsKey(
                    spawnedDalsu.instanceId))
            {
                continue;
            }

            SpawnDalsu(
                spawnedDalsu);

            restoreCount++;
        }

        Debug.Log(
            "[DalsuSpawner] 기존 Dalsu 복원 완료 / " +
            $"restoreCount = {restoreCount} / " +
            $"stateCount = {StateManager.SpawnedDalsu.Count}");
    }


    // =========================================================
    // Dalsu Despawn
    // =========================================================

    private void CheckDalsuDespawn()
    {
        if (!_hasLocation)
            return;

        if (StateManager == null)
            return;

        List<string> removeIds =
            new();

        foreach (
            DalsuSpawnStateManager.SpawnedDalsuData spawnedDalsu
            in StateManager.SpawnedDalsu.Values)
        {
            if (spawnedDalsu == null)
                continue;

            float distance =
                CalculateDistance(
                    _currentLocation,
                    spawnedDalsu.location);

            if (distance > _despawnDistance)
            {
                removeIds.Add(
                    spawnedDalsu.instanceId);

                Debug.Log(
                    "[DalsuSpawner] " +
                    "Dalsu Despawn 대상 / " +
                    $"instanceId = {spawnedDalsu.instanceId} / " +
                    $"distance = {distance:F2}m / " +
                    $"limit = {_despawnDistance:F2}m");
            }
        }

        foreach (string instanceId in removeIds)
        {
            if (_spawnedInstances.TryGetValue(
                    instanceId,
                    out GameObject instance))
            {
                if (instance != null)
                {
                    Destroy(instance);
                }

                _spawnedInstances.Remove(
                    instanceId);
            }

            StateManager.RemoveDalsu(
                instanceId);
        }
    }


    // =========================================================
    // Spawn GameObject
    // =========================================================

    private void SpawnDalsu(
        DalsuSpawnStateManager.SpawnedDalsuData spawnedDalsu)
    {
        if (spawnedDalsu == null)
            return;

        if (spawnedDalsu.data == null)
        {
            Debug.LogError(
                "[DalsuSpawner] DalsuData가 null입니다.");

            return;
        }

        if (spawnedDalsu.data.prefab == null)
        {
            Debug.LogError(
                $"[DalsuSpawner] Prefab이 없습니다. " +
                $"dalsu = {spawnedDalsu.data.dalsuName}");

            return;
        }

        if (_dalsuMarker == null)
        {
            Debug.LogError(
                "[DalsuSpawner] DalsuMarker가 없습니다.");

            return;
        }

        if (_mapBehaviour == null ||
            _mapBehaviour.MapboxMap == null)
        {
            Debug.LogError(
                "[DalsuSpawner] MapboxMap이 준비되지 않았습니다.");

            return;
        }

        if (_spawnedInstances.ContainsKey(
                spawnedDalsu.instanceId))
        {
            return;
        }

        Vector3 localPosition =
            _mapBehaviour.MapboxMap.MapInformation
                .ConvertLatLngToPosition(
                    spawnedDalsu.location);

        GameObject marker =
            Instantiate(
                _dalsuMarker,
                _mapBehaviour.MapboxMap
                    .UnityContext
                    .MapRoot,
                false);

        marker.transform.localPosition =
            localPosition;

        GameObject dalsu =
            Instantiate(
                spawnedDalsu.data.prefab,
                marker.transform,
                false);

        dalsu.transform.localPosition =
            Vector3.zero;

        dalsu.transform.localRotation =
            Quaternion.Euler(
                0f,
                UnityEngine.Random.Range(
                    0f,
                    360f),
                0f);

        dalsu.transform.localScale =
            Vector3.one;

        DalsuController controller =
            marker.GetComponent<DalsuController>();

        if (controller == null)
        {
            Debug.LogError(
                $"[DalsuSpawner] " +
                $"DalsuMarker에 DalsuController가 없습니다. " +
                $"{marker.name}");

            Destroy(marker);
            return;
        }

        controller.Initialize(
            spawnedDalsu.instanceId,
            this);

        _spawnedInstances.Add(
            spawnedDalsu.instanceId,
            marker);

        controller.SetCanCatch(true);
    }


    // =========================================================
    // Capacity (★ 추가)
    // =========================================================

    /// <summary>방에 달수를 더 들일 수 있는지</summary>
    public bool CanCatchMore()
    {
        return RoomCapacity.CanAddDalsu(GetOwnedDalsuCount());
    }

    // ★ 이 함수 안을 실제 보유 달수 저장 구조에 맞게 채우세요.
    // 예) return 보유 달수 리스트.Count;
    private int GetOwnedDalsuCount()
    {
        return DalsuSaveManager.GetTotalOwnedCount();
    }

    /// <summary>방이 가득 찼다는 안내를 잠깐 띄운다.</summary>
    public void ShowRoomFullNotice()
    {
        Debug.Log(
            $"[DalsuSpawner] 방이 가득 찼습니다. " +
            $"({GetOwnedDalsuCount()}/{RoomCapacity.MaxDalsu})");

        if (_roomFullNoticeUI == null)
            return;

        StopAllCoroutines();
        StartCoroutine(NoticeRoutine());
    }

    private IEnumerator NoticeRoutine()
    {
        _roomFullNoticeUI.SetActive(true);
        yield return new WaitForSeconds(_noticeDuration);
        _roomFullNoticeUI.SetActive(false);
    }


    // =========================================================
    // Catch
    // =========================================================

    public void OnDalsuCaught(
        string instanceId)
    {
        // ★ 추가: 다른 경로로 들어와도 가득 찼으면 막는다.
        if (!CanCatchMore())
        {
            ShowRoomFullNotice();
            return;
        }

        if (StateManager == null)
        {
            Debug.LogError(
                "[DalsuSpawner] " +
                "DalsuSpawnStateManager가 없습니다.");

            return;
        }

        if (!StateManager.TryGetDalsu(
                instanceId,
                out DalsuSpawnStateManager.SpawnedDalsuData spawnedDalsu))
        {
            Debug.LogWarning(
                $"[DalsuSpawner] 잡힌 Dalsu를 찾을 수 없습니다. " +
                $"instanceId = {instanceId}");

            return;
        }

        DalsuData caughtDalsu =
            spawnedDalsu.data;

        if (caughtDalsu == null)
        {
            Debug.LogError(
                $"[DalsuSpawner] DalsuData가 null입니다. " +
                $"instanceId = {instanceId}");

            return;
        }

        Debug.Log(
            $"[DalsuSpawner] Dalsu Catch! " +
            $"name = {caughtDalsu.dalsuName} / " +
            $"instanceId = {instanceId}");

        if (_spawnedInstances.TryGetValue(
                instanceId,
                out GameObject instance))
        {
            Destroy(instance);

            _spawnedInstances.Remove(
                instanceId);
        }

        StateManager.RemoveDalsu(
            instanceId);

        DalsuSceneContext.SelectedDalsuId =
            caughtDalsu.id;

        SceneManager.LoadScene("AR");
    }


    // =========================================================
    // Despawn All Visible Dalsu
    // =========================================================

    public void DespawnAllVisibleDalsu()
    {
        List<string> removeIds =
            new();

        foreach (
            KeyValuePair<string, GameObject> pair
            in _spawnedInstances)
        {
            removeIds.Add(
                pair.Key);
        }

        foreach (string instanceId in removeIds)
        {
            if (_spawnedInstances.TryGetValue(
                    instanceId,
                    out GameObject instance))
            {
                if (instance != null)
                {
                    Destroy(instance);
                }

                _spawnedInstances.Remove(
                    instanceId);
            }
        }
    }


    // =========================================================
    // Refresh
    // =========================================================

    public void RefreshSpawnedPositions()
    {
        if (_mapBehaviour == null ||
            _mapBehaviour.MapboxMap == null)
        {
            return;
        }

        if (StateManager == null)
            return;

        foreach (
            KeyValuePair<string, GameObject> pair
            in _spawnedInstances)
        {
            string instanceId =
                pair.Key;

            GameObject instance =
                pair.Value;

            if (instance == null)
                continue;

            if (!StateManager.TryGetDalsu(
                    instanceId,
                    out DalsuSpawnStateManager.SpawnedDalsuData spawnedDalsu))
            {
                continue;
            }

            Vector3 localPosition =
                _mapBehaviour.MapboxMap.MapInformation
                    .ConvertLatLngToPosition(
                        spawnedDalsu.location);

            instance.transform.localPosition =
                localPosition;
        }
    }


    // =========================================================
    // Distance
    // =========================================================

    private float CalculateDistance(
        LatitudeLongitude a,
        LatitudeLongitude b)
    {
        const float EarthRadius =
            6371000f;

        float lat1 =
            Mathf.Deg2Rad *
            (float)a.Latitude;

        float lat2 =
            Mathf.Deg2Rad *
            (float)b.Latitude;

        float deltaLat =
            Mathf.Deg2Rad *
            (float)(
                b.Latitude -
                a.Latitude);

        float deltaLon =
            Mathf.Deg2Rad *
            (float)(
                b.Longitude -
                a.Longitude);

        float sinLat =
            Mathf.Sin(
                deltaLat / 2f);

        float sinLon =
            Mathf.Sin(
                deltaLon / 2f);

        float h =
            sinLat * sinLat +
            Mathf.Cos(lat1) *
            Mathf.Cos(lat2) *
            sinLon * sinLon;

        return
            2f *
            EarthRadius *
            Mathf.Asin(
                Mathf.Sqrt(h));
    }
}