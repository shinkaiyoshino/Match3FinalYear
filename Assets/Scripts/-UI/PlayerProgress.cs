using UnityEngine;

// Small saved player data (PlayerPrefs): best score per level, current level of the set and the vibration setting.
// Music / sound on-off are saved by SoundManager.
public static class PlayerProgress
{
    const string BestKeyPrefix = "Match3_Best_";
    const string VibrationKey = "Match3_VibrationOn";
    const string LevelIndexKey = "Match3_LevelIndex";

    public static int GetBestScore(string levelKey)
    {
        return PlayerPrefs.GetInt(BestKeyPrefix + levelKey, 0);
    }

    // Returns true when this is a new best
    public static bool RecordScore(string levelKey, int score)
    {
        if (string.IsNullOrEmpty(levelKey) || score <= GetBestScore(levelKey))
            return false;
        PlayerPrefs.SetInt(BestKeyPrefix + levelKey, score);
        PlayerPrefs.Save();
        return true;
    }

    // Position in GameMaster's level list (wrapped by GameMaster, so the list can change size)
    public static int LevelIndex
    {
        get => PlayerPrefs.GetInt(LevelIndexKey, 0);
        set { PlayerPrefs.SetInt(LevelIndexKey, Mathf.Max(0, value)); PlayerPrefs.Save(); }
    }

    public static bool VibrationOn
    {
        get => PlayerPrefs.GetInt(VibrationKey, 1) == 1;
        set { PlayerPrefs.SetInt(VibrationKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    // Short buzz on phones when vibration is on (no-op in the Editor / on desktop)
    public static void Vibrate()
    {
        if (!VibrationOn)
            return;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }
}
