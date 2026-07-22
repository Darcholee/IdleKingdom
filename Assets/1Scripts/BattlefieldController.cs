using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class BattlefieldController : MonoBehaviour
{
    #region Enums
    public enum UnitCountMode
    {
        AllUnits,
        SpearerOnly,
        ArcherOnly,
        KnightOnly,
        MageOnly,
        SpearerAndArcher,
        KnightAndMage
    }

    public enum SpawnScalingMode
    {
        PerUnit,        // spawnCount sprites for every single unit
        PerThreshold    // spawnCount sprites for every full multiple of unitThreshold units
    }
    #endregion

    #region Serializable Classes
    [System.Serializable]
    public class SpawnEntry
    {
        public List<Sprite> sprites = new List<Sprite>();
        public UnitCountMode countMode = UnitCountMode.AllUnits;
        public int unitThreshold = 5;
        public SpawnScalingMode scalingMode = SpawnScalingMode.PerUnit;
        public GameObject region;
        public bool randomRotation = false;
        public Vector2 scaleRange = new Vector2(0.8f, 1.2f);
        public int spawnCount = 1;
        public bool stayDuringBattle = false;
    }
    #endregion

    [Header("Spawn Entries")]
    public List<SpawnEntry> spawnEntries = new List<SpawnEntry>();

    [Header("Spawn Spacing")]
    public float minSpriteSpawnSpacing = 0.5f; // min distance kept between sprites spawned in the same region
    public int maxSpawnPositionAttempts = 12;  // tries before falling back to the least-crowded candidate

    [Header("Update Frequency")]
    public float checkInterval = 0.5f;

    [Header("Fade Settings")]
    public float fadeDuration = 0.5f;

    [Header("Debug")]
    public bool enableDebugLogs = true;

    private Dictionary<SpawnEntry, List<GameObject>> spawnedObjects = new Dictionary<SpawnEntry, List<GameObject>>();
    private Dictionary<SpawnEntry, int> lastCounts = new Dictionary<SpawnEntry, int>();

    private bool isBattleApproaching = false;
    private bool isPostBattle = false;
    private string currentDate = "";

    private int frameCounter = 0;

    private void Start()
    {
        if (spawnEntries.Count == 0)
            Debug.LogWarning("BattlefieldController: No spawn entries defined.");

        foreach (SpawnEntry entry in spawnEntries)
        {
            if (entry == null) continue;
            spawnedObjects[entry] = new List<GameObject>();
            lastCounts[entry] = -1;

            if (enableDebugLogs)
                Debug.Log($"[Frame {Time.frameCount}] Entry for region '{entry.region?.name}' has {entry.sprites?.Count ?? 0} sprites, threshold={entry.unitThreshold}, countMode={entry.countMode}");
        }

        currentDate = System.DateTime.Now.ToString("yyyy-MM-dd");
        UpdateSpawns();
        StartCoroutine(UpdateSpawnsRoutine());
        StartCoroutine(DailyResetCheck());

        if (enableDebugLogs)
            Debug.Log($"[Frame {Time.frameCount}] BattlefieldController started. Entries: {spawnEntries.Count}");
    }

    private void OnDestroy()
    {
        foreach (var kvp in spawnedObjects)
        {
            foreach (GameObject obj in kvp.Value)
                if (obj != null) Destroy(obj);
        }
        spawnedObjects.Clear();
    }

    private IEnumerator DailyResetCheck()
    {
        while (true)
        {
            yield return new WaitForSeconds(60f);
            string newDate = System.DateTime.Now.ToString("yyyy-MM-dd");
            if (newDate != currentDate)
            {
                currentDate = newDate;
                isBattleApproaching = false;
                isPostBattle = false;
                ClearAllSpawns();
                if (enableDebugLogs) Debug.Log($"[Frame {Time.frameCount}] BattlefieldController: Daily reset.");
            }
        }
    }

    private IEnumerator UpdateSpawnsRoutine()
    {
        while (true)
        {
            UpdateSpawns();
            yield return new WaitForSeconds(checkInterval);
        }
    }

    private void UpdateSpawns()
    {
        frameCounter++;
        int frame = Time.frameCount;

        bool enemyAtCastle = CheckEnemyAtCastle();
        bool pastTargetHour = IsPastTargetHour();

        string todayStr = System.DateTime.Now.ToString("yyyy-MM-dd");
        bool battleCompletedToday = PrefsManager.LoadBattleCompleted()
            && PrefsManager.LoadCountdownCompletedDate() == todayStr;
        if (enableDebugLogs)
            Debug.Log($"[Frame {frame}] enemyAtCastle={enemyAtCastle}, GameManager.battleActive={GameManager.battleActive}, pastTargetHour={pastTargetHour}");

        // Get unit counts – this is the source of truth for this frame
        List<UnitManager> units = UnitManager.AllUnits;
        int allCount = units?.Count ?? 0;
        int spearerCount = 0, archerCount = 0, knightCount = 0, mageCount = 0;
        if (units != null)
        {
            foreach (UnitManager unit in units)
            {
                if (unit == null) continue;
                switch (unit.GetUnitType())
                {
                    case UnitManager.UnitType.Spearer: spearerCount++; break;
                    case UnitManager.UnitType.Archer: archerCount++; break;
                    case UnitManager.UnitType.Knight: knightCount++; break;
                    case UnitManager.UnitType.Mage: mageCount++; break;
                }
            }
        }

        // Log only when there's a change or when debugging
        if (enableDebugLogs && (allCount != 0 || spearerCount != 0 || archerCount != 0 || knightCount != 0 || mageCount != 0))
        {
            Debug.Log($"[Frame {frame}] Counts: All={allCount}, S={spearerCount}, A={archerCount}, K={knightCount}, M={mageCount}");
        }

        foreach (SpawnEntry entry in spawnEntries)
        {
            if (entry == null)
            {
                Debug.LogWarning("Spawn entry is null.");
                continue;
            }

            // Validate entry
            if (entry.sprites == null || entry.sprites.Count == 0)
            {
                if (enableDebugLogs) Debug.LogWarning($"Entry '{entry.region?.name}' has no sprites. Skipping.");
                continue;
            }

            if (entry.region == null)
            {
                if (enableDebugLogs) Debug.LogWarning("Entry has null region. Skipping.");
                continue;
            }

            // Ensure dictionary contains entry
            if (!spawnedObjects.TryGetValue(entry, out List<GameObject> list))
            {
                spawnedObjects[entry] = new List<GameObject>();
                list = spawnedObjects[entry];
                lastCounts[entry] = -1;
                if (enableDebugLogs) Debug.Log($"Added missing entry for region '{entry.region.name}' to dictionary.");
            }

            list.RemoveAll(obj => obj == null);

            if (pastTargetHour && !entry.stayDuringBattle && !battleCompletedToday)
            {
                if (list.Count > 0)
                {
                    StartCoroutine(FadeAndRemoveList(list));
                }
                continue;
            }

            if (enemyAtCastle && entry.stayDuringBattle)
                continue;

            int effectiveCount = GetEffectiveUnitCount(entry.countMode, allCount, spearerCount, archerCount, knightCount, mageCount);
            bool shouldSpawn = entry.unitThreshold <= 0 || effectiveCount >= entry.unitThreshold;

            if (enableDebugLogs)
                Debug.Log($"[Frame {frame}] Entry '{entry.region.name}': effective={effectiveCount}, threshold={entry.unitThreshold}, shouldSpawn={shouldSpawn}, currentSpawnCount={list.Count}");

            if (shouldSpawn && !enemyAtCastle)
            {
                // One sprite instance per unit, or per full multiple of unitThreshold, depending on scalingMode.
                int targetCount;
                if (entry.scalingMode == SpawnScalingMode.PerThreshold)
                {
                    int thresholdsMet = entry.unitThreshold > 0 ? effectiveCount / entry.unitThreshold : 1;
                    targetCount = thresholdsMet * entry.spawnCount;
                }
                else
                {
                    targetCount = effectiveCount * entry.spawnCount;
                }

                if (list.Count != targetCount && enableDebugLogs)
                    Debug.Log($"[Frame {frame}] Entry {entry.region.name}: targetCount={targetCount}, current={list.Count}");

                while (list.Count < targetCount)
                {
                    GameObject obj = SpawnSprite(entry, list);
                    if (obj != null)
                    {
                        list.Add(obj);
                        if (enableDebugLogs) Debug.Log($"[Frame {frame}] Spawned sprite '{obj.name}' at {obj.transform.position}, parent={obj.transform.parent?.name}");
                    }
                    else
                    {
                        if (enableDebugLogs) Debug.LogWarning($"[Frame {frame}] SpawnSprite returned null for entry '{entry.region.name}'.");
                        break;
                    }
                }

                while (list.Count > targetCount)
                {
                    int lastIndex = list.Count - 1;
                    StartCoroutine(FadeAndDestroy(list[lastIndex]));
                    list.RemoveAt(lastIndex);
                }
            }
            else if (!shouldSpawn && list.Count > 0 && !enemyAtCastle)
            {
                if (enableDebugLogs) Debug.Log($"[Frame {frame}] Removing all sprites for {entry.region.name} (count {list.Count}) because effective={effectiveCount} < threshold={entry.unitThreshold}");
                StartCoroutine(FadeAndRemoveList(list));
                list.Clear();
            }
        }

        isBattleApproaching = enemyAtCastle;
    }

    private bool IsPastTargetHour()
    {
        int targetHour = PrefsManager.LoadEventTime();
        return System.DateTime.Now.Hour >= targetHour;
    }

    private bool CheckEnemyAtCastle()
    {
        if (GameManager.battleActive) return true;

        string today = System.DateTime.Now.ToString("yyyy-MM-dd");
        if (PrefsManager.LoadBattleCompleted() && PrefsManager.LoadCountdownCompletedDate() == today)
            return false;

        if (PrefsManager.LoadCountdownCompletedDate() == today && PrefsManager.LoadBattleTriggered())
        {
            if (enableDebugLogs)
                Debug.Log($"[Frame {Time.frameCount}] CheckEnemyAtCastle: TRUE via PrefsManager (countdownDate={PrefsManager.LoadCountdownCompletedDate()}, battleTriggered={PrefsManager.LoadBattleTriggered()})");
            return true;
        }

        return false;
    }

    private Vector3 GetCastlePosition()
    {
        if (GameManager.Instance != null)
        {
            var field = typeof(GameManager).GetField("eveningSpawnPoint",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null)
            {
                Transform eveningPoint = field.GetValue(GameManager.Instance) as Transform;
                if (eveningPoint != null)
                    return eveningPoint.position;
            }
        }
        return Vector3.zero;
    }

    private int GetEffectiveUnitCount(UnitCountMode mode, int all, int spearer, int archer, int knight, int mage)
    {
        switch (mode)
        {
            case UnitCountMode.AllUnits: return all;
            case UnitCountMode.SpearerOnly: return spearer;
            case UnitCountMode.ArcherOnly: return archer;
            case UnitCountMode.KnightOnly: return knight;
            case UnitCountMode.MageOnly: return mage;
            case UnitCountMode.SpearerAndArcher: return spearer + archer;
            case UnitCountMode.KnightAndMage: return knight + mage;
            default: return all;
        }
    }

    private GameObject SpawnSprite(SpawnEntry entry, List<GameObject> existingInRegion)
    {
        BoxCollider2D box = entry.region.GetComponent<BoxCollider2D>();
        Vector3 spawnPos;
        if (box == null)
        {
            Debug.LogWarning($"Region '{entry.region.name}' has no BoxCollider2D. Spawning at region position.");
            spawnPos = entry.region.transform.position;
        }
        else
        {
            spawnPos = GetSpacedRandomPositionInBox(box, existingInRegion);
        }

        return CreateSpriteGameObject(entry, spawnPos);
    }

    private GameObject CreateSpriteGameObject(SpawnEntry entry, Vector3 position)
    {
        if (entry.sprites == null || entry.sprites.Count == 0)
        {
            Debug.LogWarning($"Entry '{entry.region.name}' has no sprites.");
            return null;
        }

        Sprite selectedSprite = entry.sprites[Random.Range(0, entry.sprites.Count)];
        if (selectedSprite == null)
        {
            Debug.LogWarning($"Entry '{entry.region.name}': selected sprite is null (missing reference in list).");
            return null;
        }

        Quaternion rotation = Quaternion.identity;
        if (entry.randomRotation)
        {
            int angle = Random.Range(0, 4) * 90;
            rotation = Quaternion.Euler(0, 0, angle);
        }

        GameObject obj = new GameObject(selectedSprite.name);
        obj.transform.position = position;
        obj.transform.rotation = rotation;
        obj.transform.SetParent(entry.region.transform);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = selectedSprite;

        SpriteRenderer regionSR = entry.region.GetComponent<SpriteRenderer>();
        if (regionSR != null)
        {
            sr.sortingLayerName = regionSR.sortingLayerName;
            sr.sortingOrder = regionSR.sortingOrder;
        }
        else
        {
            sr.sortingOrder = Mathf.RoundToInt(-position.y * 100);
        }

        if (entry.scaleRange.x != 1f || entry.scaleRange.y != 1f)
        {
            float scale = Random.Range(entry.scaleRange.x, entry.scaleRange.y);
            obj.transform.localScale = new Vector3(scale, scale, 1f);
        }

        return obj;
    }

    private Vector3 GetRandomPositionInBox(BoxCollider2D box)
    {
        Bounds bounds = box.bounds;
        float x = Random.Range(bounds.min.x, bounds.max.x);
        float y = Random.Range(bounds.min.y, bounds.max.y);
        return new Vector3(x, y, 0f);
    }

    // Retries a few times to find a spot at least minSpriteSpawnSpacing away
    // (checked on both x and y) from sprites already spawned in this region.
    // Falls back to the least-crowded candidate if nothing clears in time,
    // so squarer regions spread out on both axes instead of clumping.
    private Vector3 GetSpacedRandomPositionInBox(BoxCollider2D box, List<GameObject> existingInRegion)
    {
        Vector3 bestPos = GetRandomPositionInBox(box);

        if (existingInRegion == null || existingInRegion.Count == 0 || minSpriteSpawnSpacing <= 0f)
            return bestPos;

        float bestDist = NearestDistance(bestPos, existingInRegion);

        for (int attempt = 1; attempt < maxSpawnPositionAttempts; attempt++)
        {
            Vector3 candidate = GetRandomPositionInBox(box);
            float dist = NearestDistance(candidate, existingInRegion);

            if (dist >= minSpriteSpawnSpacing)
                return candidate;

            if (dist > bestDist)
            {
                bestDist = dist;
                bestPos = candidate;
            }
        }

        return bestPos;
    }

    private float NearestDistance(Vector3 point, List<GameObject> others)
    {
        float nearest = float.MaxValue;
        for (int i = 0; i < others.Count; i++)
        {
            if (others[i] == null) continue;
            float d = Vector3.Distance(point, others[i].transform.position);
            if (d < nearest) nearest = d;
        }
        return nearest;
    }

    private IEnumerator FadeAndDestroy(GameObject obj)
    {
        if (obj == null) yield break;
        SpriteRenderer sr = obj.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            Color c = sr.color;
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);
                sr.color = new Color(c.r, c.g, c.b, alpha);
                yield return null;
            }
        }
        Destroy(obj);
    }

    private IEnumerator FadeAndRemoveList(List<GameObject> list)
    {
        if (list == null || list.Count == 0) yield break;
        List<GameObject> copy = new List<GameObject>(list);
        List<Coroutine> coroutines = new List<Coroutine>();
        foreach (GameObject obj in copy)
            if (obj != null) coroutines.Add(StartCoroutine(FadeAndDestroy(obj)));
        foreach (Coroutine c in coroutines)
            if (c != null) yield return c;
        list.Clear();
    }

    private void RemoveAllSpawnsWithFade()
    {
        foreach (var kvp in spawnedObjects)
        {
            if (kvp.Value.Count > 0)
            {
                StartCoroutine(FadeAndRemoveList(kvp.Value));
                kvp.Value.Clear();
            }
        }
    }

    public void ForceRefresh()
    {
        foreach (var key in new List<SpawnEntry>(lastCounts.Keys))
            lastCounts[key] = -1;
        UpdateSpawns();
    }

    public void RefreshEntry(SpawnEntry entry)
    {
        if (entry != null && lastCounts.ContainsKey(entry))
            lastCounts[entry] = -1;
        UpdateSpawns();
    }

    public void ClearAllSpawns()
    {
        foreach (var kvp in spawnedObjects)
        {
            foreach (GameObject obj in kvp.Value)
                if (obj != null) Destroy(obj);
            kvp.Value.Clear();
        }
    }

    public void OnPostBattleAnimalsSpawned()
    {
        isPostBattle = true;
        StartCoroutine(PostBattleCleanupAfterDelay(10f));
    }

    private IEnumerator PostBattleCleanupAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        RemoveAllSpawnsWithFade();
        isPostBattle = false;
        if (enableDebugLogs) Debug.Log($"[Frame {Time.frameCount}] Post-battle cleanup: faded and removed all spawns after {delay}s delay.");
    }
    public void OnEnemyReachedCastle() { isBattleApproaching = true; UpdateSpawns(); }
    public void ResetForNewDay()
    {
        currentDate = System.DateTime.Now.ToString("yyyy-MM-dd");
        isBattleApproaching = false;
        isPostBattle = false;
        ClearAllSpawns();
    }

    [ContextMenu("Debug Print Status")]
    public void DebugPrintStatus()
    {
        Debug.Log("=== BattlefieldController Status ===");
        Debug.Log($"isBattleApproaching: {isBattleApproaching}");
        Debug.Log($"isPostBattle: {isPostBattle}");
        Debug.Log($"currentDate: {currentDate}");
        int all = UnitManager.AllUnits?.Count ?? 0;
        Debug.Log($"Total units: {all}");
        foreach (var entry in spawnEntries)
        {
            if (entry == null) continue;
            int count = spawnedObjects.TryGetValue(entry, out var list) ? list.Count : 0;
            Debug.Log($"Entry '{entry.region?.name}': threshold={entry.unitThreshold}, countMode={entry.countMode}, stay={entry.stayDuringBattle}, currentSpawns={count}");
        }
        Debug.Log("====================================");
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        foreach (SpawnEntry entry in spawnEntries)
        {
            if (entry?.region == null) continue;
            BoxCollider2D box = entry.region.GetComponent<BoxCollider2D>();
            if (box == null) continue;
            Gizmos.color = entry.stayDuringBattle ? Color.green : Color.cyan;
            Gizmos.DrawWireCube(box.bounds.center, box.bounds.size);
            UnityEditor.Handles.Label(
                box.bounds.center + Vector3.up * (box.bounds.size.y * 0.6f),
                $"Threshold: {entry.unitThreshold}\nMode: {entry.countMode}\nStay: {entry.stayDuringBattle}\nSprites: {entry.sprites?.Count ?? 0}"
            );
        }
    }
#endif
}