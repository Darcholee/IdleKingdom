using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System;

public class TownManager : MonoBehaviour
{
    #region Enums
    public enum TimeOfDay
    {
        Night,
        Morning,
        Afternoon,
        Evening,
        BattleOutcome
    }

    // NEW: Ruler options
    public enum RulerOption
    {
        KingOnly,
        QueenOnly,
        KingAndQueen,
        KingAndKing,
        QueenAndQueen
    }
    #endregion

    #region Serializable Classes
    [System.Serializable]
    public class BuildingData
    {
        public GameObject buildingObject;

        [Header("Time-Based Sprites")]
        public Sprite midnightSprite;
        public Sprite morningSprite;
        public Sprite afternoonSprite;
        public Sprite eveningSprite;

        [Header("Victory")]
        public Sprite victorySprite;
        public GameObject victoryObject;

        [Header("Defeat")]
        public Sprite defeatSprite;
        public GameObject defeatObject;
    }

    [System.Serializable]
    public class SpawnCountByTime
    {
        public int nightCount = 1;
        public int morningCount = 1;
        public int afternoonCount = 1;
        public int eveningCount = 1;
        public int victoryCount = 1;
        public int defeatCount = 1;
    }

    [System.Serializable]
    public class SpawnPointCounts
    {
        public BoxCollider2D spawnPoint;
        public SpawnCountByTime counts;
    }

    [System.Serializable]
    public class NPCData
    {
        public GameObject npcPrefab;
        public List<SpawnPointCounts> spawnPointCounts = new List<SpawnPointCounts>();
    }

    [System.Serializable]
    public class AnimalData
    {
        public GameObject animalPrefab;
        public List<SpawnPointCounts> spawnPointCounts = new List<SpawnPointCounts>();
    }

    [System.Serializable]
    public class TimeBasedAudio
    {
        public AudioClip topClip;
        public AudioClip bottomClip;
    }
    #endregion

    #region Serialized Fields
    [Header("Building Plate Management")]
    [SerializeField] private List<BuildingData> buildings = new List<BuildingData>();

    [Header("Town NPCs")]
    [SerializeField] private List<NPCData> npcs = new List<NPCData>();

    [Header("Field Animals")]
    [SerializeField] private List<AnimalData> animals = new List<AnimalData>();

    [Header("Time-Based Audio")]
    [SerializeField] private TimeBasedAudio nightAudio;
    [SerializeField] private TimeBasedAudio morningAudio;
    [SerializeField] private TimeBasedAudio afternoonAudio;
    [SerializeField] private TimeBasedAudio eveningAudio;

    [Header("Battle Outcome Audio")]
    [SerializeField] private TimeBasedAudio victoryAudio;
    [SerializeField] private TimeBasedAudio defeatAudio;

    [Header("Battle Audio")]
    [SerializeField] private AudioClip battleAudioClip;

    // NEW: Ruler Configuration
    [Header("Ruler Configuration")]
    [SerializeField] private RulerOption currentRulerConfig = RulerOption.KingAndQueen;
    [SerializeField] private GameObject kingRulerObject;   // Left building plate
    [SerializeField] private GameObject queenRulerObject;  // Right building plate

    [Header("Ruler Sprites")]
    [SerializeField] private Sprite kingMorning;
    [SerializeField] private Sprite kingAfternoon;
    [SerializeField] private Sprite kingEvening;
    [SerializeField] private Sprite kingVictory;
    [SerializeField] private Sprite kingDefeat;

    [SerializeField] private Sprite queenMorning;
    [SerializeField] private Sprite queenAfternoon;
    [SerializeField] private Sprite queenEvening;
    [SerializeField] private Sprite queenVictory;
    [SerializeField] private Sprite queenDefeat;
    #endregion

    #region Private Fields
    private TimeOfDay currentTimeOfDay;
    private bool hasProcessedBattleOutcome = false;
    private List<GameObject> spawnedNPCs = new List<GameObject>();
    private List<GameObject> spawnedAnimals = new List<GameObject>();
    #endregion

    #region Singleton
    public static TownManager Instance { get; private set; }
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        Instance = this;
        UpdateTimeOfDay();
    }

    private void Start()
    {
        // 1. Load ruler configuration (fast, no heavy instantiation)
        int savedConfig = PrefsManager.LoadRulerConfig();
        currentRulerConfig = (RulerOption)savedConfig;
        ApplyRulerConfiguration(); // updates ruler objects

        // 2. Update building sprites immediately (just swapping Sprite references)
        UpdateTimeOfDay(); // sets currentTimeOfDay
        UpdateBuildings(currentTimeOfDay); // applies sprites to static buildings

        // 3. Start NPC/Animal spawning only after essential game objects are ready
        StartCoroutine(DelayedTownPopulation());
    }

    private IEnumerator DelayedTownPopulation()
    {
        // Wait for GameManager's essential load signal
        while (GameManager.Instance == null || !GameManager.EssentialLoadComplete)
        {
            yield return null;
        }

        yield return null;

        // Now spawn all NPCs and field animals
        SpawnForTime(currentTimeOfDay);
    }

    private void Update()
    {
        HandleBattleOutcomeProcessing();
        HandleMidnightReset();
        UpdateTimeOfDayIfChanged();
    }

    private void OnDestroy()
    {
        CleanupList(spawnedNPCs);
        CleanupList(spawnedAnimals);
    }
    #endregion

    #region Battle Outcome Management
    private void HandleBattleOutcomeProcessing()
    {
        if (GameManager.battleActive == false && !hasProcessedBattleOutcome)
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            string battleTriggeredDate = PrefsManager.LoadCountdownCompletedDate();

            if (battleTriggeredDate == today && PrefsManager.LoadBattleTriggered())
            {
                hasProcessedBattleOutcome = true;
                SwitchToNightOutcome();
            }
        }
    }

    private void HandleMidnightReset()
    {
        if (DateTime.Now.Hour == 0 && DateTime.Now.Minute == 0)
        {
            hasProcessedBattleOutcome = false;
        }
    }

    public void TriggerOutcomeAnimals()
    {
        bool playerWon = CheckIfPlayerWon();
        StartCoroutine(SpawnAndFadeInAnimals(currentTimeOfDay, playerWon));
    }

    private void SwitchToNightOutcome()
    {
        currentTimeOfDay = TimeOfDay.BattleOutcome;
        UpdateBuildingsWithOutcome();
        ApplyRulerConfiguration(); // update rulers for victory/defeat sprites
        SpawnForTime(TimeOfDay.BattleOutcome);
    }
    #endregion

    #region Time Management
    private void UpdateTimeOfDayIfChanged()
    {
        TimeOfDay newTimeOfDay = GetCurrentTimeOfDay();
        if (newTimeOfDay != currentTimeOfDay)
        {
            currentTimeOfDay = newTimeOfDay;
            ApplyTimeOfDay(currentTimeOfDay);
            ApplyRulerConfiguration(); // update ruler sprites when time changes
        }
    }

    public TimeOfDay GetCurrentTimeOfDay()
    {
        if (GameManager.Instance == null)
            return TimeOfDay.Morning;

        DateTime now = DateTime.Now;
        float currentHour = now.Hour + (now.Minute / 60f);

        float morningTime = GameManager.Instance.GetMorningTime();
        float afternoonTime = GameManager.Instance.GetAfternoonTime();
        float eveningTime = GameManager.Instance.GetEventTime();

        string today = now.ToString("yyyy-MM-dd");
        string battleTriggeredDate = PrefsManager.LoadCountdownCompletedDate();
        bool battleOccurredToday = (battleTriggeredDate == today && PrefsManager.LoadBattleTriggered());

        if (battleOccurredToday && hasProcessedBattleOutcome)
            return TimeOfDay.BattleOutcome;

        if (currentHour >= eveningTime)
            return TimeOfDay.Evening;
        else if (currentHour >= afternoonTime)
            return TimeOfDay.Afternoon;
        else if (currentHour >= morningTime)
            return TimeOfDay.Morning;
        else
            return TimeOfDay.Night;
    }

    private void UpdateTimeOfDay()
    {
        currentTimeOfDay = GetCurrentTimeOfDay();
    }
    #endregion

    #region Time Application (Async Spawning)
    private void ApplyTimeOfDay(TimeOfDay time)
    {
        if (time == TimeOfDay.BattleOutcome)
            UpdateBuildingsWithOutcome();
        else
            UpdateBuildings(time);

        SpawnForTime(time);
    }

    private void SpawnForTime(TimeOfDay time)
    {
        CleanupList(spawnedNPCs);
        CleanupList(spawnedAnimals);

        bool isOutcome = time == TimeOfDay.BattleOutcome;
        bool playerWon = isOutcome && CheckIfPlayerWon();

        StartCoroutine(SpawnEverythingAsync(time, playerWon));
    }

    private IEnumerator SpawnEverythingAsync(TimeOfDay time, bool playerWon)
    {
        foreach (NPCData npc in npcs)
        {
            if (npc.npcPrefab == null) continue;
            yield return SpawnPerPointAsync(npc.npcPrefab, npc.spawnPointCounts, spawnedNPCs, time, playerWon, "town");
        }

        if (time != TimeOfDay.BattleOutcome)
        {
            foreach (AnimalData animal in animals)
            {
                if (animal.animalPrefab == null) continue;
                yield return SpawnPerPointAsync(animal.animalPrefab, animal.spawnPointCounts, spawnedAnimals, time, playerWon, "field");
            }
        }
    }

    private IEnumerator SpawnPerPointAsync(
        GameObject prefab,
        List<SpawnPointCounts> spawnPointCounts,
        List<GameObject> tracker,
        TimeOfDay time,
        bool playerWon,
        string areaLabel)
    {
        if (spawnPointCounts == null) yield break;

        foreach (SpawnPointCounts spc in spawnPointCounts)
        {
            if (spc == null || spc.spawnPoint == null)
            {
                Debug.LogWarning($"TownManager: A {areaLabel} SpawnPointCounts entry has a null spawn point — skipping.");
                continue;
            }

            int count = GetSpawnCount(spc.counts, time, playerWon);
            for (int i = 0; i < count; i++)
            {
                SpawnAt(prefab, spc.spawnPoint, tracker, areaLabel);
                if (i % 2 == 1) yield return null;
            }
            SortChildrenByY(spc.spawnPoint.transform);
            yield return null;
        }
    }

    private void SpawnAt(GameObject prefab, BoxCollider2D spawnPoint, List<GameObject> tracker, string areaLabel)
    {
        if (spawnPoint == null)
        {
            Debug.LogWarning($"TownManager: Null {areaLabel} spawn point passed to SpawnAt.");
            return;
        }

        Vector3 pos = GetRandomPositionInBox(spawnPoint);
        GameObject spawned = Instantiate(prefab, pos, Quaternion.identity, spawnPoint.transform);
        ApplySpawnPointSorting(spawnPoint, spawned);
        tracker.Add(spawned);
    }

    private int GetSpawnCount(SpawnCountByTime counts, TimeOfDay time, bool playerWon)
    {
        if (counts == null) return 0;

        switch (time)
        {
            case TimeOfDay.Night: return counts.nightCount;
            case TimeOfDay.Morning: return counts.morningCount;
            case TimeOfDay.Afternoon: return counts.afternoonCount;
            case TimeOfDay.Evening: return counts.eveningCount;
            case TimeOfDay.BattleOutcome: return playerWon ? counts.victoryCount : counts.defeatCount;
            default: return 0;
        }
    }

    private IEnumerator SpawnAndFadeInAnimals(TimeOfDay time, bool playerWon)
    {
        yield return new WaitForSeconds(10f);

        List<GameObject> newAnimals = new List<GameObject>();
        foreach (AnimalData animal in animals)
        {
            if (animal.animalPrefab == null) continue;

            bool anySpawn = false;
            foreach (SpawnPointCounts spc in animal.spawnPointCounts)
                if (spc.spawnPoint != null && GetSpawnCount(spc.counts, time, playerWon) > 0) { anySpawn = true; break; }

            if (!anySpawn) continue;

            int countBefore = spawnedAnimals.Count;
            yield return SpawnPerPointAsync(animal.animalPrefab, animal.spawnPointCounts, spawnedAnimals, time, playerWon, "field");

            for (int i = countBefore; i < spawnedAnimals.Count; i++)
                newAnimals.Add(spawnedAnimals[i]);
        }

        foreach (GameObject go in newAnimals)
        {
            if (go == null) continue;
            foreach (SpriteRenderer sr in go.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Color c = sr.color;
                c.a = 0f;
                sr.color = c;
            }
        }

        float fadeDuration = 1f;
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Clamp01(elapsed / fadeDuration);
            foreach (GameObject go in newAnimals)
            {
                if (go == null) continue;
                foreach (SpriteRenderer sr in go.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    Color c = sr.color;
                    c.a = alpha;
                    sr.color = c;
                }
            }
            yield return null;
        }
    }

    private void SortChildrenByY(Transform parent)
    {
        List<Transform> children = new List<Transform>();
        for (int i = 0; i < parent.childCount; i++)
            children.Add(parent.GetChild(i));

        children.Sort((a, b) => b.position.y.CompareTo(a.position.y));

        for (int i = 0; i < children.Count; i++)
            children[i].SetSiblingIndex(i);
    }

    private void ApplySpawnPointSorting(BoxCollider2D spawnArea, GameObject spawnedObject)
    {
        SpriteRenderer objRenderer = spawnedObject.GetComponent<SpriteRenderer>();
        SpriteRenderer areaRenderer = spawnArea.GetComponent<SpriteRenderer>();

        if (objRenderer != null && areaRenderer != null)
        {
            objRenderer.sortingLayerName = areaRenderer.sortingLayerName;
            objRenderer.sortingOrder = areaRenderer.sortingOrder;
        }
        else if (objRenderer != null && areaRenderer == null)
        {
            Debug.LogWarning($"Spawn point '{spawnArea.name}' has no SpriteRenderer — cannot apply sorting layer.");
        }
    }

    private Vector3 GetRandomPositionInBox(BoxCollider2D boxCollider)
    {
        Vector2 size = boxCollider.size;
        Vector2 offset = boxCollider.offset;
        Vector2 localMin = offset - (size * 0.5f);
        Vector2 localMax = offset + (size * 0.5f);

        float randomX = UnityEngine.Random.Range(localMin.x, localMax.x);
        float randomY = UnityEngine.Random.Range(localMin.y, localMax.y);
        return boxCollider.transform.TransformPoint(new Vector3(randomX, randomY, 0f));
    }

    private void CleanupList(List<GameObject> list)
    {
        foreach (GameObject obj in list)
        {
            if (obj != null)
                Destroy(obj);
        }
        list.Clear();
    }
    #endregion

    #region Audio Public API
    public void GetCurrentAudioClips(out AudioClip topClip, out AudioClip bottomClip)
    {
        TimeBasedAudio audio = GetAudioForTime(GetCurrentTimeOfDay());

        if (audio != null)
        {
            topClip = audio.topClip;
            bottomClip = audio.bottomClip;
        }
        else
        {
            topClip = null;
            bottomClip = null;
        }
    }

    private TimeBasedAudio GetAudioForTime(TimeOfDay time)
    {
        switch (time)
        {
            case TimeOfDay.Night: return nightAudio;
            case TimeOfDay.Morning: return morningAudio;
            case TimeOfDay.Afternoon: return afternoonAudio;
            case TimeOfDay.Evening: return eveningAudio;
            case TimeOfDay.BattleOutcome:
                return CheckIfPlayerWon() ? victoryAudio : defeatAudio;
            default:
                return null;
        }
    }

    public AudioClip GetBattleAudioClip() => battleAudioClip;
    #endregion

    #region Building Management
    private void UpdateBuildings(TimeOfDay time)
    {
        foreach (BuildingData building in buildings)
        {
            if (building.buildingObject == null) continue;

            SpriteRenderer spriteRenderer = building.buildingObject.GetComponent<SpriteRenderer>();
            if (spriteRenderer == null) continue;

            if (building.victoryObject != null) building.victoryObject.SetActive(false);
            if (building.defeatObject != null) building.defeatObject.SetActive(false);

            Sprite timeSprite = GetTimeBasedSprite(building, time);
            if (timeSprite != null)
                spriteRenderer.sprite = timeSprite;
        }
    }

    private Sprite GetTimeBasedSprite(BuildingData building, TimeOfDay time)
    {
        switch (time)
        {
            case TimeOfDay.Night: return building.midnightSprite;
            case TimeOfDay.Morning: return building.morningSprite;
            case TimeOfDay.Afternoon: return building.afternoonSprite;
            case TimeOfDay.Evening: return building.eveningSprite;
            default: return null;
        }
    }

    private void UpdateBuildingsWithOutcome()
    {
        bool playerWon = CheckIfPlayerWon();

        foreach (BuildingData building in buildings)
        {
            if (building.buildingObject == null) continue;

            SpriteRenderer spriteRenderer = building.buildingObject.GetComponent<SpriteRenderer>();
            if (spriteRenderer == null) continue;

            if (building.victoryObject != null) building.victoryObject.SetActive(playerWon);
            if (building.defeatObject != null) building.defeatObject.SetActive(!playerWon);

            Sprite outcomeSprite = playerWon ? building.victorySprite : building.defeatSprite;
            if (outcomeSprite != null)
                spriteRenderer.sprite = outcomeSprite;
        }
    }
    #endregion

    #region Ruler Configuration (NEW)
    public void SetRulerConfig(RulerOption newConfig)
    {
        if (currentRulerConfig == newConfig) return;
        currentRulerConfig = newConfig;
        PrefsManager.SaveRulerConfig((int)currentRulerConfig);
        ApplyRulerConfiguration();
    }

    public RulerOption GetCurrentRulerConfig() => currentRulerConfig;

    private void ApplyRulerConfiguration()
    {
        if (kingRulerObject == null || queenRulerObject == null)
        {
            Debug.LogWarning("Ruler objects not assigned in TownManager!");
            return;
        }

        bool leftActive = true, rightActive = true;
        Sprite leftSprite = null, rightSprite = null;

        switch (currentRulerConfig)
        {
            case RulerOption.KingOnly:
                rightActive = false;
                leftSprite = GetSpriteForTime(kingMorning, kingAfternoon, kingEvening, kingVictory, kingDefeat);
                break;
            case RulerOption.QueenOnly:
                leftActive = false;
                rightSprite = GetSpriteForTime(queenMorning, queenAfternoon, queenEvening, queenVictory, queenDefeat);
                break;
            case RulerOption.KingAndQueen:
                leftSprite = GetSpriteForTime(kingMorning, kingAfternoon, kingEvening, kingVictory, kingDefeat);
                rightSprite = GetSpriteForTime(queenMorning, queenAfternoon, queenEvening, queenVictory, queenDefeat);
                break;
            case RulerOption.KingAndKing:
                leftSprite = GetSpriteForTime(kingMorning, kingAfternoon, kingEvening, kingVictory, kingDefeat);
                rightSprite = GetSpriteForTime(kingMorning, kingAfternoon, kingEvening, kingVictory, kingDefeat);
                break;
            case RulerOption.QueenAndQueen:
                leftSprite = GetSpriteForTime(queenMorning, queenAfternoon, queenEvening, queenVictory, queenDefeat);
                rightSprite = GetSpriteForTime(queenMorning, queenAfternoon, queenEvening, queenVictory, queenDefeat);
                break;
        }

        kingRulerObject.SetActive(leftActive);
        queenRulerObject.SetActive(rightActive);

        // For non-battle times, the sprites are already time-appropriate.
        // For battle outcome, GetSpriteForTime already handles victory/defeat.
        SetRulerSprite(kingRulerObject, leftSprite);
        SetRulerSprite(queenRulerObject, rightSprite);
    }

    private Sprite GetSpriteForTime(Sprite morning, Sprite afternoon, Sprite evening, Sprite victory, Sprite defeat)
    {
        // If in battle outcome, return victory/defeat
        if (GetCurrentTimeOfDay() == TimeOfDay.BattleOutcome)
            return CheckIfPlayerWon() ? victory : defeat;

        float currentHour = DateTime.Now.Hour + (DateTime.Now.Minute / 60f);
        float morningTime = GameManager.Instance.GetMorningTime();
        float afternoonTime = GameManager.Instance.GetAfternoonTime();
        float eveningTime = GameManager.Instance.GetEventTime();

        // Check from earliest to latest
        if (currentHour < morningTime)
            return morning;       // before morningTime -> morning (night/morning)
        else if (currentHour < afternoonTime)
            return afternoon;     // morningTime <= currentHour < afternoonTime -> afternoon
        else if (currentHour < eveningTime)
            return evening;       // afternoonTime <= currentHour < eveningTime -> evening
        else
            return evening;       // after eveningTime -> evening (or could be night)
    }

    private void SetRulerSprite(GameObject rulerObj, Sprite sprite)
    {
        if (rulerObj == null || !rulerObj.activeSelf) return;
        SpriteRenderer sr = rulerObj.GetComponent<SpriteRenderer>();
        if (sr != null && sprite != null)
            sr.sprite = sprite;
    }
    #endregion

    #region Outcome Determination
    private bool CheckIfPlayerWon()
    {
        return PrefsManager.LoadLastBattleVictory();
    }
    #endregion
}