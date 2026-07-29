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

    private Dictionary<SpawnEntry, List<GameObject>> spawnedObjects = new Dictionary<SpawnEntry, List<GameObject>>();
    private Dictionary<SpawnEntry, int> lastCounts = new Dictionary<SpawnEntry, int>();

    private bool isBattleApproaching = false;
    private bool isPostBattle = false;
    private string currentDate = "";

    private int frameCounter = 0;

    private void Start()
    {
        // --- FIX: Added return if no spawn entries ---
        if (spawnEntries.Count == 0)
        {
            Debug.LogWarning("BattlefieldController: No spawn entries defined. Disabling.");
            return;
        }

        foreach (SpawnEntry entry in spawnEntries)
        {
            if (entry == null) continue;
            spawnedObjects[entry] = new List<GameObject>();
            lastCounts[entry] = -1;
        }

        currentDate = System.DateTime.Now.ToString("yyyy-MM-dd");
        UpdateSpawns();
        StartCoroutine(UpdateSpawnsRoutine());
        StartCoroutine(DailyResetCheck());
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
                ResetForNewDay();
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

        for (int entryIndex = 0; entryIndex < spawnEntries.Count; entryIndex++)
        {
            SpawnEntry entry = spawnEntries[entryIndex];
            if (entry == null)
            {
                continue;
            }

            // Validate entry
            if (entry.sprites == null || entry.sprites.Count == 0)
            {
                continue;
            }

            if (entry.region == null)
            {
                continue;
            }

            // Ensure dictionary contains entry
            if (!spawnedObjects.TryGetValue(entry, out List<GameObject> list))
            {
                spawnedObjects[entry] = new List<GameObject>();
                list = spawnedObjects[entry];
                lastCounts[entry] = -1;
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

                string entryKey = $"{entryIndex}_{entry.region.name}";

                while (list.Count < targetCount)
                {
                    GameObject obj = SpawnSprite(entry, entryKey, list.Count, list);
                    if (obj != null)
                    {
                        list.Add(obj);
                    }
                    else
                    {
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
            return true;
        }

        return false;
    }

    // --- FIX: Use public property instead of reflection ---
    private Vector3 GetCastlePosition()
    {
        if (GameManager.Instance != null && GameManager.Instance.EveningSpawnPoint != null)
        {
            return GameManager.Instance.EveningSpawnPoint.position;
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

    // slotIndex is this sprite's position within the region (existingInRegion.Count before adding it).
    // Slot data (position AND sprite index) is cached in PlayerPrefs so the same slot re-spawns
    // with the same sprite and position for the rest of the day (across app relaunches).
    private GameObject SpawnSprite(SpawnEntry entry, string entryKey, int slotIndex, List<GameObject> existingInRegion)
    {
        BoxCollider2D box = entry.region.GetComponent<BoxCollider2D>();
        Transform regionTransform = entry.region.transform;
        Sprite selectedSprite = null;
        Vector3 spawnPos;

        // Load saved slot data for this entry
        List<SpriteSlotData> savedSlots = PrefsManager.LoadBattlefieldSlotData(entryKey);

        if (slotIndex < savedSlots.Count)
        {
            // Reuse saved position and sprite index
            Vector3 localPos = savedSlots[slotIndex].localPosition;
            spawnPos = regionTransform.TransformPoint(localPos);
            int spriteIdx = savedSlots[slotIndex].spriteIndex;
            if (spriteIdx >= 0 && spriteIdx < entry.sprites.Count)
                selectedSprite = entry.sprites[spriteIdx];
            else
                selectedSprite = entry.sprites[0];
        }
        else
        {
            // New slot: generate random position and pick a random sprite
            if (box == null)
            {
                spawnPos = entry.region.transform.position;
            }
            else
            {
                spawnPos = GetSpacedRandomPositionInBox(box, existingInRegion);
            }

            int spriteIdx = UnityEngine.Random.Range(0, entry.sprites.Count);
            selectedSprite = entry.sprites[spriteIdx];

            // Save the new slot data (position is stored local to the region)
            SpriteSlotData newSlot = new SpriteSlotData
            {
                localPosition = regionTransform.InverseTransformPoint(spawnPos),
                spriteIndex = spriteIdx
            };
            savedSlots.Add(newSlot);
            PrefsManager.SaveBattlefieldSlotData(entryKey, savedSlots);
        }

        return CreateSpriteGameObject(entry, spawnPos, selectedSprite);
    }

    private GameObject CreateSpriteGameObject(SpawnEntry entry, Vector3 position, Sprite selectedSprite)
    {
        if (selectedSprite == null)
        {
            return null;
        }

        Quaternion rotation = Quaternion.identity;
        if (entry.randomRotation)
        {
            int angle = UnityEngine.Random.Range(0, 4) * 90;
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
            float scale = UnityEngine.Random.Range(entry.scaleRange.x, entry.scaleRange.y);
            obj.transform.localScale = new Vector3(scale, scale, 1f);
        }

        return obj;
    }

    private Vector3 GetRandomPositionInBox(BoxCollider2D box)
    {
        Bounds bounds = box.bounds;
        float x = UnityEngine.Random.Range(bounds.min.x, bounds.max.x);
        float y = UnityEngine.Random.Range(bounds.min.y, bounds.max.y);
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
        PrefsManager.ClearAllBattlefieldSlotData();  // <-- clear saved slot data
        isPostBattle = false;
    }

    public void OnEnemyReachedCastle() { isBattleApproaching = true; UpdateSpawns(); }

    public void ResetForNewDay()
    {
        currentDate = System.DateTime.Now.ToString("yyyy-MM-dd");
        isBattleApproaching = false;
        isPostBattle = false;
        ClearAllSpawns();
        PrefsManager.ClearAllBattlefieldSlotData();  // <-- clear saved slot data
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