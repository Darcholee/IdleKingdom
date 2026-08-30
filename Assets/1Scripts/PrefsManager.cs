using UnityEngine;
using System.Collections.Generic;
using System;

#region Data Structures
[System.Serializable]
public class PositionData
{
    public List<Vector3> positions;
}

[System.Serializable]
public class UnitButtonData
{
    public string id;
    public string text;
    public ChoreButtonManager.UnitType unitType;
    public int siblingIndex;
}

[System.Serializable]
public class RewardButtonData
{
    public string id;
    public string title;
    public int price;
    public string headerSpriteName;
    public string currentSpriteName;
    public bool useDiamonds;
    public int siblingIndex;
    public bool isAltState;
}

[System.Serializable]
public class GameSaveData
{
    public int coins;
    public int diamonds;
    public int winStreak;
    public int lossStreak;
    public int totalWins;
    public int totalLosses;
    public int enemyStrength;

    public int spearerCount;
    public int archerCount;
    public int knightCount;
    public int mageCount;

    public string countdownCompletedDate;
    public bool battleTriggered;
    public bool lastBattleVictory;
    public int currentEnemyIndex;
    public string enemySpawnDate;
    public string enemyDefeatedDate;

    public string saveVersion;
    public string lastSaveDate;
}

[System.Serializable]
internal class StringListWrapper
{
    public List<string> ids;
}

[System.Serializable]
public class WrapupSessionData
{
    public List<string> allChoreIds = new List<string>();
    public List<int> choreCounts = new List<int>();
    public List<string> choreLabels = new List<string>();
    public string sessionDate = "";
}

// NEW: For battlefield sprite slot data (position + sprite index)
[System.Serializable]
public class SpriteSlotData
{
    public Vector3 localPosition;
    public int spriteIndex;
}

// Helper to serialise/deserialise a list
[System.Serializable]
public class SerializableList<T>
{
    public List<T> list = new List<T>();
}
#endregion

public static class PrefsManager
{
    #region Constants
    private const string SaveVersionKey = "SaveVersion";
    private const string CurrentSaveVersion = "1.0.0";

    private const string SpearerKey = "SpearerCount";
    private const string ArcherKey = "ArcherCount";
    private const string KnightKey = "KnightCount";
    private const string MageKey = "MageCount";

    private const string SpearerPositionsKey = "SpearerPositions";
    private const string ArcherPositionsKey = "ArcherPositions";
    private const string KnightPositionsKey = "KnightPositions";
    private const string MagePositionsKey = "MagePositions";

    private const string CoinsKey = "PlayerCoins";
    private const string DiamondsKey = "PlayerDiamonds";
    private const string WinStreakKey = "WinStreak";
    private const string LossStreakKey = "LossStreak";
    private const string TotalWinsKey = "TotalWins";
    private const string TotalLossesKey = "TotalLosses";
    private const string EnemyStrengthKey = "CurrentEnemyStrength";
    private const string DifficultyMultiplierKey = "DifficultyMultiplier";

    private const string CountdownDateKey = "CountdownCompletedDate";
    private const string BattleTriggeredKey = "BattleTriggered";
    private const string LastBattleVictoryKey = "LastBattleVictory";
    private const string BattleCompletedKey = "BattleCompleted";
    private const string PostBattleResetDoneKey = "PostBattleResetDone";

    private const string ButtonListKey = "UnitButtonList";
    private const string RewardButtonListKey = "RewardButtonList";

    private const string EnemyIndexKey = "CurrentEnemyIndex";
    private const string EnemyDateKey = "EnemySpawnDate";
    private const string EnemyDefeatedDateKey = "EnemyDefeatedDate";

    private const string LastSaveDateKey = "LastSaveDate";
    private const string FirstLaunchKey = "FirstLaunch";

    private const string RulerConfigKey = "RulerConfig";
    #endregion

    // --- Unit Attack Keys ---
    private const string SpearerAttackKey = "SpearerAttack";
    private const string ArcherAttackKey = "ArcherAttack";
    private const string KnightAttackKey = "KnightAttack";
    private const string MageAttackKey = "MageAttack";

    // --- Unit Health Keys ---
    private const string SpearerHealthKey = "SpearerHealth";
    private const string ArcherHealthKey = "ArcherHealth";
    private const string KnightHealthKey = "KnightHealth";
    private const string MageHealthKey = "MageHealth";

    // --- Cooldown Multiplier Keys ---
    private const string SpearerCooldownMultKey = "SpearerCooldownMult";
    private const string ArcherCooldownMultKey = "ArcherCooldownMult";
    private const string KnightCooldownMultKey = "KnightCooldownMult";
    private const string MageCooldownMultKey = "MageCooldownMult";

    // --- Base (prefab default) stat keys – written once from Inspector values,
    //     never cleared by DeleteAllData so Load* always has a real fallback. ---
    private const string SpearerBaseHealthKey = "SpearerBaseHealth";
    private const string SpearerBaseAttackKey = "SpearerBaseAttack";
    private const string ArcherBaseHealthKey = "ArcherBaseHealth";
    private const string ArcherBaseAttackKey = "ArcherBaseAttack";
    private const string KnightBaseHealthKey = "KnightBaseHealth";
    private const string KnightBaseAttackKey = "KnightBaseAttack";
    private const string MageBaseHealthKey = "MageBaseHealth";
    private const string MageBaseAttackKey = "MageBaseAttack";

    // --- Battlefield sprite slot persistence ---
    private const string BattlefieldSlotDataKeysListKey = "BattlefieldSlotDataKeys";
    private const string BattlefieldSlotDataKeyPrefix = "BattlefieldSlotData_";
    private const string ConsecutiveMissedBattlesKey = "ConsecutiveMissedBattles";

    #region First Launch Management
    public static bool IsFirstLaunch()
    {
        return PlayerPrefs.GetInt(FirstLaunchKey, 1) == 1;
    }

    public static void MarkFirstLaunchComplete()
    {
        PlayerPrefs.SetInt(FirstLaunchKey, 0);
        PlayerPrefs.Save();
    }
    #endregion

    #region Save Validation and Migration
    public static void ValidateSaveData()
    {
        string savedVersion = PlayerPrefs.GetString(SaveVersionKey, "");

        if (string.IsNullOrEmpty(savedVersion))
        {
            Debug.Log("No save version found. Initializing save system...");
            PlayerPrefs.SetString(SaveVersionKey, CurrentSaveVersion);
            PlayerPrefs.Save();
        }
        else if (savedVersion != CurrentSaveVersion)
        {
            Debug.Log($"Migrating save data from {savedVersion} to {CurrentSaveVersion}");
            MigrateSaveData(savedVersion, CurrentSaveVersion);
        }
    }

    private static void MigrateSaveData(string oldVersion, string newVersion)
    {
        PlayerPrefs.SetString(SaveVersionKey, newVersion);
        PlayerPrefs.Save();
    }
    #endregion

    #region Unit Management
    public static void SaveSpearer(int value)
    {
        PlayerPrefs.SetInt(SpearerKey, Mathf.Max(0, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveArcher(int value)
    {
        PlayerPrefs.SetInt(ArcherKey, Mathf.Max(0, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveKnight(int value)
    {
        PlayerPrefs.SetInt(KnightKey, Mathf.Max(0, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveMage(int value)
    {
        PlayerPrefs.SetInt(MageKey, Mathf.Max(0, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveAll(int spearer, int archer, int knight, int mage)
    {
        PlayerPrefs.SetInt(SpearerKey, Mathf.Max(0, spearer));
        PlayerPrefs.SetInt(ArcherKey, Mathf.Max(0, archer));
        PlayerPrefs.SetInt(KnightKey, Mathf.Max(0, knight));
        PlayerPrefs.SetInt(MageKey, Mathf.Max(0, mage));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static int LoadSpearer() => Mathf.Max(0, PlayerPrefs.GetInt(SpearerKey, 0));
    public static int LoadArcher() => Mathf.Max(0, PlayerPrefs.GetInt(ArcherKey, 0));
    public static int LoadKnight() => Mathf.Max(0, PlayerPrefs.GetInt(KnightKey, 0));
    public static int LoadMage() => Mathf.Max(0, PlayerPrefs.GetInt(MageKey, 0));

    public static int GetTotalSoldierCount()
    {
        return LoadSpearer() + LoadArcher() + LoadKnight() + LoadMage();
    }
    #endregion

    #region Unit Attack Management
    public static void SaveSpearerAttack(int value)
    {
        PlayerPrefs.SetInt(SpearerAttackKey, Mathf.Max(1, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveArcherAttack(int value)
    {
        PlayerPrefs.SetInt(ArcherAttackKey, Mathf.Max(1, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveKnightAttack(int value)
    {
        PlayerPrefs.SetInt(KnightAttackKey, Mathf.Max(1, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveMageAttack(int value)
    {
        PlayerPrefs.SetInt(MageAttackKey, Mathf.Max(1, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static int LoadSpearerAttack() => PlayerPrefs.HasKey(SpearerAttackKey) ? PlayerPrefs.GetInt(SpearerAttackKey) : PlayerPrefs.GetInt(SpearerBaseAttackKey, 1);
    public static int LoadArcherAttack() => PlayerPrefs.HasKey(ArcherAttackKey) ? PlayerPrefs.GetInt(ArcherAttackKey) : PlayerPrefs.GetInt(ArcherBaseAttackKey, 1);
    public static int LoadKnightAttack() => PlayerPrefs.HasKey(KnightAttackKey) ? PlayerPrefs.GetInt(KnightAttackKey) : PlayerPrefs.GetInt(KnightBaseAttackKey, 1);
    public static int LoadMageAttack() => PlayerPrefs.HasKey(MageAttackKey) ? PlayerPrefs.GetInt(MageAttackKey) : PlayerPrefs.GetInt(MageBaseAttackKey, 1);
    #endregion

    #region Unit Health Management
    public static void SaveSpearerHealth(int value)
    {
        PlayerPrefs.SetInt(SpearerHealthKey, Mathf.Max(1, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }
    public static void SaveArcherHealth(int value)
    {
        PlayerPrefs.SetInt(ArcherHealthKey, Mathf.Max(1, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }
    public static void SaveKnightHealth(int value)
    {
        PlayerPrefs.SetInt(KnightHealthKey, Mathf.Max(1, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }
    public static void SaveMageHealth(int value)
    {
        PlayerPrefs.SetInt(MageHealthKey, Mathf.Max(1, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static int LoadSpearerHealth() => PlayerPrefs.HasKey(SpearerHealthKey) ? PlayerPrefs.GetInt(SpearerHealthKey) : PlayerPrefs.GetInt(SpearerBaseHealthKey, 1);
    public static int LoadArcherHealth() => PlayerPrefs.HasKey(ArcherHealthKey) ? PlayerPrefs.GetInt(ArcherHealthKey) : PlayerPrefs.GetInt(ArcherBaseHealthKey, 1);
    public static int LoadKnightHealth() => PlayerPrefs.HasKey(KnightHealthKey) ? PlayerPrefs.GetInt(KnightHealthKey) : PlayerPrefs.GetInt(KnightBaseHealthKey, 1);
    public static int LoadMageHealth() => PlayerPrefs.HasKey(MageHealthKey) ? PlayerPrefs.GetInt(MageHealthKey) : PlayerPrefs.GetInt(MageBaseHealthKey, 1);
    #endregion

    #region Unit Cooldown Multiplier Management
    public static void SaveSpearerCooldownMultiplier(float value)
    {
        PlayerPrefs.SetFloat(SpearerCooldownMultKey, Mathf.Clamp(value, 0.3f, 1f));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }
    public static void SaveArcherCooldownMultiplier(float value)
    {
        PlayerPrefs.SetFloat(ArcherCooldownMultKey, Mathf.Clamp(value, 0.3f, 1f));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }
    public static void SaveKnightCooldownMultiplier(float value)
    {
        PlayerPrefs.SetFloat(KnightCooldownMultKey, Mathf.Clamp(value, 0.3f, 1f));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }
    public static void SaveMageCooldownMultiplier(float value)
    {
        PlayerPrefs.SetFloat(MageCooldownMultKey, Mathf.Clamp(value, 0.3f, 1f));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static float LoadSpearerCooldownMultiplier() => PlayerPrefs.GetFloat(SpearerCooldownMultKey, 1.0f);
    public static float LoadArcherCooldownMultiplier() => PlayerPrefs.GetFloat(ArcherCooldownMultKey, 1.0f);
    public static float LoadKnightCooldownMultiplier() => PlayerPrefs.GetFloat(KnightCooldownMultKey, 1.0f);
    public static float LoadMageCooldownMultiplier() => PlayerPrefs.GetFloat(MageCooldownMultKey, 1.0f);
    #endregion

    #region Position Management (Unit positions)
    public static void SaveSpearerPositions(List<Vector3> positions) => SavePositions(SpearerPositionsKey, positions);
    public static void SaveArcherPositions(List<Vector3> positions) => SavePositions(ArcherPositionsKey, positions);
    public static void SaveKnightPositions(List<Vector3> positions) => SavePositions(KnightPositionsKey, positions);
    public static void SaveMagePositions(List<Vector3> positions) => SavePositions(MagePositionsKey, positions);

    private static void SavePositions(string key, List<Vector3> positions)
    {
        if (positions == null)
        {
            Debug.LogWarning($"Attempted to save null position list for key: {key}");
            return;
        }

        PositionData data = new PositionData { positions = positions };
        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(key, json);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static List<Vector3> LoadSpearerPositions() => LoadPositions(SpearerPositionsKey);
    public static List<Vector3> LoadArcherPositions() => LoadPositions(ArcherPositionsKey);
    public static List<Vector3> LoadKnightPositions() => LoadPositions(KnightPositionsKey);
    public static List<Vector3> LoadMagePositions() => LoadPositions(MagePositionsKey);

    private static List<Vector3> LoadPositions(string key)
    {
        string json = PlayerPrefs.GetString(key, "");

        if (string.IsNullOrEmpty(json))
            return new List<Vector3>();

        try
        {
            PositionData data = JsonUtility.FromJson<PositionData>(json);
            return data?.positions ?? new List<Vector3>();
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to load positions from key {key}: {e.Message}");
            return new List<Vector3>();
        }
    }
    #endregion

    #region Battlefield Sprite Slot Management (position + sprite index)
    public static List<SpriteSlotData> LoadBattlefieldSlotData(string entryKey)
    {
        if (string.IsNullOrEmpty(entryKey)) return new List<SpriteSlotData>();
        string json = PlayerPrefs.GetString(BattlefieldSlotDataKeyPrefix + entryKey, "");
        if (string.IsNullOrEmpty(json)) return new List<SpriteSlotData>();

        try
        {
            var wrapper = JsonUtility.FromJson<SerializableList<SpriteSlotData>>(json);
            return wrapper?.list ?? new List<SpriteSlotData>();
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to load battlefield slot data for key {entryKey}: {e.Message}");
            return new List<SpriteSlotData>();
        }
    }

    public static void SaveBattlefieldSlotData(string entryKey, List<SpriteSlotData> data)
    {
        if (string.IsNullOrEmpty(entryKey) || data == null) return;

        var wrapper = new SerializableList<SpriteSlotData> { list = data };
        string json = JsonUtility.ToJson(wrapper);
        PlayerPrefs.SetString(BattlefieldSlotDataKeyPrefix + entryKey, json);
        UpdateLastSaveDate();

        // Track the key so we can clear all later
        List<string> keys = LoadStringList(BattlefieldSlotDataKeysListKey);
        if (!keys.Contains(entryKey))
        {
            keys.Add(entryKey);
            SaveStringList(BattlefieldSlotDataKeysListKey, keys);
        }
        PlayerPrefs.Save();
    }

    public static void ClearAllBattlefieldSlotData()
    {
        List<string> keys = LoadStringList(BattlefieldSlotDataKeysListKey);
        foreach (string key in keys)
        {
            PlayerPrefs.DeleteKey(BattlefieldSlotDataKeyPrefix + key);
        }
        PlayerPrefs.DeleteKey(BattlefieldSlotDataKeysListKey);
        PlayerPrefs.Save();
    }
    #endregion

    #region Economy Management
    public static void SaveCoins(int value)
    {
        PlayerPrefs.SetInt(CoinsKey, Mathf.Max(0, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveDiamonds(int value)
    {
        PlayerPrefs.SetInt(DiamondsKey, Mathf.Max(0, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveWinStreak(int value)
    {
        PlayerPrefs.SetInt(WinStreakKey, Mathf.Max(0, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveLossStreak(int value)
    {
        PlayerPrefs.SetInt(LossStreakKey, Mathf.Max(0, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveTotalWins(int value)
    {
        PlayerPrefs.SetInt(TotalWinsKey, Mathf.Max(0, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveTotalLosses(int value)
    {
        PlayerPrefs.SetInt(TotalLossesKey, Mathf.Max(0, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveEnemyStrength(int value)
    {
        PlayerPrefs.SetInt(EnemyStrengthKey, Mathf.Max(1, value));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveDifficultyMultiplier(float value)
    {
        PlayerPrefs.SetFloat(DifficultyMultiplierKey, value);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static float LoadDifficultyMultiplier()
    {
        return PlayerPrefs.GetFloat(DifficultyMultiplierKey, 1.0f);
    }

    public static int LoadCoins() => Mathf.Max(0, PlayerPrefs.GetInt(CoinsKey, 0));
    public static int LoadDiamonds() => Mathf.Max(0, PlayerPrefs.GetInt(DiamondsKey, 0));
    public static int LoadWinStreak() => Mathf.Max(0, PlayerPrefs.GetInt(WinStreakKey, 0));
    public static int LoadLossStreak() => Mathf.Max(0, PlayerPrefs.GetInt(LossStreakKey, 0));
    public static int LoadTotalWins() => Mathf.Max(0, PlayerPrefs.GetInt(TotalWinsKey, 0));
    public static int LoadTotalLosses() => Mathf.Max(0, PlayerPrefs.GetInt(TotalLossesKey, 0));
    public static int LoadEnemyStrength() => Mathf.Max(1, PlayerPrefs.GetInt(EnemyStrengthKey, 1));
    #endregion

    #region Battle Management
    public static void SaveCountdownCompletedDate(string dateString)
    {
        PlayerPrefs.SetString(CountdownDateKey, dateString);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static string LoadCountdownCompletedDate() => PlayerPrefs.GetString(CountdownDateKey, "");

    public static void SaveBattleTriggered(bool triggered)
    {
        PlayerPrefs.SetInt(BattleTriggeredKey, triggered ? 1 : 0);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static bool LoadBattleTriggered() => PlayerPrefs.GetInt(BattleTriggeredKey, 0) == 1;

    public static void SaveLastBattleVictory(bool victory)
    {
        PlayerPrefs.SetInt(LastBattleVictoryKey, victory ? 1 : 0);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveBattleCompleted(bool completed)
    {
        PlayerPrefs.SetInt(BattleCompletedKey, completed ? 1 : 0);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static bool LoadBattleCompleted()
    {
        return PlayerPrefs.GetInt(BattleCompletedKey, 0) == 1;
    }

    public static void SavePostBattleResetDone(bool done)
    {
        PlayerPrefs.SetInt(PostBattleResetDoneKey, done ? 1 : 0);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static bool LoadPostBattleResetDone()
    {
        return PlayerPrefs.GetInt(PostBattleResetDoneKey, 0) == 1;
    }

    public static bool LoadLastBattleVictory() => PlayerPrefs.GetInt(LastBattleVictoryKey, 0) == 1;

    private const string EventTimeKey = "EventTime";

    public static void SaveEventTime(int hour)
    {
        PlayerPrefs.SetInt(EventTimeKey, Mathf.Clamp(hour, 5, 22));
        PlayerPrefs.Save();
    }

    public static int LoadEventTime()
    {
        return PlayerPrefs.GetInt(EventTimeKey, 18);
    }
    #endregion

    #region Ruler Configuration
    public static void SaveRulerConfig(int config)
    {
        PlayerPrefs.SetInt(RulerConfigKey, config);
        PlayerPrefs.Save();
    }

    public static int LoadRulerConfig()
    {
        return PlayerPrefs.GetInt(RulerConfigKey, 2); // default: KingAndQueen (2)
    }
    #endregion

    #region Unit Button Management
    public static List<string> LoadButtonIDs()
    {
        return LoadStringList(ButtonListKey);
    }

    public static void SaveButtonIDs(List<string> ids)
    {
        SaveStringList(ButtonListKey, ids);
    }

    public static void SaveUnitButtonData(UnitButtonData data)
    {
        if (!ValidateData(data, "UnitButtonData")) return;

        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString($"UnitButton_{data.id}", json);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static UnitButtonData LoadUnitButtonData(string id)
    {
        return LoadData<UnitButtonData>($"UnitButton_{id}");
    }

    public static void DeleteUnitButtonData(string id)
    {
        DeleteData($"UnitButton_{id}");
    }
    #endregion

    #region Reward Button Management
    public static void SaveRewardButtonIDs(List<string> ids)
    {
        SaveStringList(RewardButtonListKey, ids);
    }

    public static List<string> LoadRewardButtonIDs()
    {
        return LoadStringList(RewardButtonListKey);
    }

    public static void SaveRewardButtonData(RewardButtonData data)
    {
        if (!ValidateData(data, "RewardButtonData")) return;

        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString($"RewardButton_{data.id}", json);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static RewardButtonData LoadRewardButtonData(string id)
    {
        return LoadData<RewardButtonData>($"RewardButton_{id}");
    }

    public static void DeleteRewardButtonData(string id)
    {
        DeleteData($"RewardButton_{id}");
    }
    #endregion

    #region Enemy Management
    public static void SaveEnemyIndex(int index)
    {
        PlayerPrefs.SetInt(EnemyIndexKey, index);
        PlayerPrefs.SetString(EnemyDateKey, DateTime.Now.ToString("yyyy-MM-dd"));
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static int LoadEnemyIndex() => PlayerPrefs.GetInt(EnemyIndexKey, -1);
    public static string LoadEnemyDate() => PlayerPrefs.GetString(EnemyDateKey, "");

    public static void SaveEnemyDefeatedDate(string dateString)
    {
        PlayerPrefs.SetString(EnemyDefeatedDateKey, dateString);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static void SaveConsecutiveMissedBattles(int count)
    {
        PlayerPrefs.SetInt(ConsecutiveMissedBattlesKey, Mathf.Max(0, count));
        PlayerPrefs.Save();
    }

    public static int LoadConsecutiveMissedBattles()
    {
        return PlayerPrefs.GetInt(ConsecutiveMissedBattlesKey, 0);
    }

    public static string LoadEnemyDefeatedDate() => PlayerPrefs.GetString(EnemyDefeatedDateKey, "");
    #endregion

    #region Generic Data Operations
    public static void SaveString(string key, string value)
    {
        PlayerPrefs.SetString(key, value);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static string LoadString(string key, string defaultValue = "")
    {
        return PlayerPrefs.GetString(key, defaultValue);
    }

    private static List<string> LoadStringList(string key)
    {
        string json = PlayerPrefs.GetString(key, "");

        if (string.IsNullOrEmpty(json))
            return new List<string>();

        try
        {
            StringListWrapper wrapper = JsonUtility.FromJson<StringListWrapper>(json);
            return wrapper?.ids ?? new List<string>();
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to load string list from key {key}: {e.Message}");
            return new List<string>();
        }
    }

    private static void SaveStringList(string key, List<string> ids)
    {
        if (ids == null)
        {
            Debug.LogWarning($"Attempted to save null string list for key: {key}");
            return;
        }

        StringListWrapper wrapper = new StringListWrapper { ids = ids };
        string json = JsonUtility.ToJson(wrapper);
        PlayerPrefs.SetString(key, json);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    private static T LoadData<T>(string key) where T : class
    {
        if (string.IsNullOrEmpty(key))
        {
            Debug.LogWarning($"Attempted to load {typeof(T).Name} with empty key");
            return null;
        }

        string json = PlayerPrefs.GetString(key, "");

        if (string.IsNullOrEmpty(json))
            return null;

        try
        {
            return JsonUtility.FromJson<T>(json);
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to load {typeof(T).Name} from key {key}: {e.Message}");
            return null;
        }
    }

    private static bool ValidateData(object data, string dataType)
    {
        if (data == null)
        {
            Debug.LogWarning($"Attempted to save null {dataType}");
            return false;
        }

        var idProperty = data.GetType().GetProperty("id");
        if (idProperty != null)
        {
            string id = idProperty.GetValue(data) as string;
            if (string.IsNullOrEmpty(id))
            {
                Debug.LogWarning($"Attempted to save {dataType} with empty ID");
                return false;
            }
        }

        return true;
    }

    private static void DeleteData(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            Debug.LogWarning($"Attempted to delete data with empty key");
            return;
        }

        PlayerPrefs.DeleteKey(key);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }
    #endregion

    #region Save Metadata
    private static void UpdateLastSaveDate()
    {
        PlayerPrefs.SetString(LastSaveDateKey, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
    }

    public static string GetLastSaveDate()
    {
        return PlayerPrefs.GetString(LastSaveDateKey, "Never");
    }
    #endregion

    #region Backup and Export
    public static GameSaveData CreateBackup()
    {
        return new GameSaveData
        {
            coins = LoadCoins(),
            diamonds = LoadDiamonds(),
            winStreak = LoadWinStreak(),
            lossStreak = LoadLossStreak(),
            totalWins = LoadTotalWins(),
            totalLosses = LoadTotalLosses(),
            enemyStrength = LoadEnemyStrength(),

            spearerCount = LoadSpearer(),
            archerCount = LoadArcher(),
            knightCount = LoadKnight(),
            mageCount = LoadMage(),

            countdownCompletedDate = LoadCountdownCompletedDate(),
            battleTriggered = LoadBattleTriggered(),
            lastBattleVictory = LoadLastBattleVictory(),
            currentEnemyIndex = LoadEnemyIndex(),
            enemySpawnDate = LoadEnemyDate(),
            enemyDefeatedDate = LoadEnemyDefeatedDate(),

            saveVersion = CurrentSaveVersion,
            lastSaveDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };
    }

    public static void RestoreBackup(GameSaveData backup)
    {
        if (backup == null)
        {
            Debug.LogError("Cannot restore null backup");
            return;
        }

        SaveCoins(backup.coins);
        SaveDiamonds(backup.diamonds);
        SaveWinStreak(backup.winStreak);
        SaveLossStreak(backup.lossStreak);
        SaveTotalWins(backup.totalWins);
        SaveTotalLosses(backup.totalLosses);
        SaveEnemyStrength(backup.enemyStrength);

        SaveAll(backup.spearerCount, backup.archerCount, backup.knightCount, backup.mageCount);

        SaveCountdownCompletedDate(backup.countdownCompletedDate);
        SaveBattleTriggered(backup.battleTriggered);
        SaveLastBattleVictory(backup.lastBattleVictory);
        SaveEnemyIndex(backup.currentEnemyIndex);

        Debug.Log($"Backup restored from {backup.lastSaveDate}");
    }

    public static string ExportSaveData()
    {
        GameSaveData backup = CreateBackup();
        return JsonUtility.ToJson(backup, true);
    }

    public static bool ImportSaveData(string json)
    {
        if (string.IsNullOrEmpty(json))
        {
            Debug.LogError("Cannot import empty save data");
            return false;
        }

        try
        {
            GameSaveData backup = JsonUtility.FromJson<GameSaveData>(json);
            RestoreBackup(backup);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to import save data: {e.Message}");
            return false;
        }
    }
    #endregion

    #region Wrapup Session Management
    private const string WrapupSessionKey = "WrapupSessionData";

    public static void SaveWrapupSession(WrapupSessionData data)
    {
        if (data == null) return;
        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(WrapupSessionKey, json);
        UpdateLastSaveDate();
        PlayerPrefs.Save();
    }

    public static WrapupSessionData LoadWrapupSession()
    {
        string json = PlayerPrefs.GetString(WrapupSessionKey, "");
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var data = JsonUtility.FromJson<WrapupSessionData>(json);
                if (data != null) return data;
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to load WrapupSessionData: {e.Message}");
            }
        }
        return new WrapupSessionData
        {
            sessionDate = DateTime.Now.ToString("yyyy-MM-dd")
        };
    }

    public static void ResetWrapupSession(string newSessionDate = "")
    {
        var fresh = new WrapupSessionData
        {
            sessionDate = string.IsNullOrEmpty(newSessionDate)
                ? DateTime.Now.ToString("yyyy-MM-dd")
                : newSessionDate
        };
        SaveWrapupSession(fresh);
    }
    #endregion

    #region Reset Operations
    public static void ResetUnits()
    {
        SaveAll(0, 0, 0, 0);
        PlayerPrefs.DeleteKey(SpearerPositionsKey);
        PlayerPrefs.DeleteKey(ArcherPositionsKey);
        PlayerPrefs.DeleteKey(KnightPositionsKey);
        PlayerPrefs.DeleteKey(MagePositionsKey);
        ClearAllBattlefieldSlotData();  // <-- clear both positions and sprite indices
        PlayerPrefs.Save();
    }

    public static void ResetEconomy()
    {
        SaveCoins(0);
        SaveDiamonds(0);
        SaveWinStreak(0);
        SaveLossStreak(0);
        SaveTotalWins(0);
        SaveTotalLosses(0);
        SaveEnemyStrength(1);
        PlayerPrefs.Save();
        Debug.Log("Economy data reset");
    }

    public static void ResetButtons()
    {
        List<string> buttonIDs = LoadButtonIDs();
        foreach (string id in buttonIDs)
        {
            DeleteUnitButtonData(id);
        }
        PlayerPrefs.DeleteKey(ButtonListKey);
        PlayerPrefs.Save();
        Debug.Log("Button data reset");
    }

    public static void ResetRewardButtons()
    {
        List<string> rewardButtonIDs = LoadRewardButtonIDs();
        foreach (string id in rewardButtonIDs)
        {
            DeleteRewardButtonData(id);
        }
        PlayerPrefs.DeleteKey(RewardButtonListKey);
        PlayerPrefs.Save();
        Debug.Log("Reward button data reset");
    }

    /// <summary>
    /// Call this once from BlacksmithPanelManager.Start() to persist the
    /// prefab-defined base stats. These survive DeleteAllData so Load* always
    /// has a real fallback even on a fresh install or after a full reset.
    /// </summary>
    public static void SaveBaseUnitStats(
        int spearerHealth, int spearerAttack,
        int archerHealth, int archerAttack,
        int knightHealth, int knightAttack,
        int mageHealth, int mageAttack)
    {
        PlayerPrefs.SetInt(SpearerBaseHealthKey, spearerHealth);
        PlayerPrefs.SetInt(SpearerBaseAttackKey, spearerAttack);
        PlayerPrefs.SetInt(ArcherBaseHealthKey, archerHealth);
        PlayerPrefs.SetInt(ArcherBaseAttackKey, archerAttack);
        PlayerPrefs.SetInt(KnightBaseHealthKey, knightHealth);
        PlayerPrefs.SetInt(KnightBaseAttackKey, knightAttack);
        PlayerPrefs.SetInt(MageBaseHealthKey, mageHealth);
        PlayerPrefs.SetInt(MageBaseAttackKey, mageAttack);
        PlayerPrefs.Save();
        Debug.Log("Base unit stats saved to prefs.");
    }

    public static void DeleteAllData()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
        Debug.Log("ALL game data deleted.");
    }

    public static void ResetForNewDay()
    {
        ResetUnits();
        SaveCountdownCompletedDate("");
        SaveBattleTriggered(false);
        PlayerPrefs.Save();
        Debug.Log("Game reset for new day (economy preserved)");
    }
    #endregion

    #region Debug Tools
    public static void DebugPrintAllData()
    {
        Debug.Log("=== SAVE DATA DEBUG ===");
        Debug.Log($"Version: {PlayerPrefs.GetString(SaveVersionKey, "Unknown")}");
        Debug.Log($"Last Save: {GetLastSaveDate()}");
        Debug.Log($"Coins: {LoadCoins()}, Diamonds: {LoadDiamonds()}");
        Debug.Log($"Win Streak: {LoadWinStreak()}, Loss Streak: {LoadLossStreak()}");
        Debug.Log($"Total Wins: {LoadTotalWins()}, Total Losses: {LoadTotalLosses()}");
        Debug.Log($"Enemy Strength: {LoadEnemyStrength()}");
        Debug.Log($"Last Battle Victory: {LoadLastBattleVictory()}");
        Debug.Log($"Soldiers: S{LoadSpearer()} A{LoadArcher()} K{LoadKnight()} M{LoadMage()}");
        Debug.Log($"Attack  : S{LoadSpearerAttack()} A{LoadArcherAttack()} K{LoadKnightAttack()} M{LoadMageAttack()}");
        Debug.Log($"Health  : S{LoadSpearerHealth()} A{LoadArcherHealth()} K{LoadKnightHealth()} M{LoadMageHealth()}");
        Debug.Log($"Cooldown: S{LoadSpearerCooldownMultiplier():F2} A{LoadArcherCooldownMultiplier():F2} K{LoadKnightCooldownMultiplier():F2} M{LoadMageCooldownMultiplier():F2}");
        Debug.Log($"Buttons: {LoadButtonIDs().Count} saved");
        Debug.Log($"Reward Buttons: {LoadRewardButtonIDs().Count} saved");
        Debug.Log($"Ruler Config: {LoadRulerConfig()}");
        Debug.Log("======================");
    }

    public static int GetApproximateSaveSize()
    {
        string exportedData = ExportSaveData();
        return exportedData.Length;
    }
    #endregion
}