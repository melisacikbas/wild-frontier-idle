using System;
using System.Collections.Generic;
using UnityEngine;

public static class GameProgressSave
{
    private const string Prefix = "WildFrontierIdle.";
    private const string TrackedKeysKey = Prefix + "TrackedKeys";
    private const string CurrencyKey = Prefix + "Currency";

    public static int LoadCurrency(int fallback)
    {
        TrackKey(CurrencyKey);
        return PlayerPrefs.GetInt(CurrencyKey, Mathf.Max(0, fallback));
    }

    public static void SaveCurrency(int currency)
    {
        TrackKey(CurrencyKey);
        PlayerPrefs.SetInt(CurrencyKey, Mathf.Max(0, currency));
        PlayerPrefs.Save();
    }

    public static int LoadUpgradeLevel(string saveId)
    {
        string key = GetKey("Upgrade.", saveId);
        TrackKey(key);
        return PlayerPrefs.GetInt(key, 0);
    }

    public static void SaveUpgradeLevel(string saveId, int level)
    {
        string key = GetKey("Upgrade.", saveId);
        TrackKey(key);
        PlayerPrefs.SetInt(key, Mathf.Max(0, level));
        PlayerPrefs.Save();
    }

    public static bool IsUnlocked(string saveId)
    {
        string key = GetKey("Unlocked.", saveId);
        TrackKey(key);
        return PlayerPrefs.GetInt(key, 0) != 0;
    }

    public static void SetUnlocked(string saveId)
    {
        string key = GetKey("Unlocked.", saveId);
        TrackKey(key);
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
    }

    public static void ResetAll()
    {
        string trackedKeys = PlayerPrefs.GetString(TrackedKeysKey, string.Empty);
        string[] keys = trackedKeys.Split(
            new[] { ';' },
            StringSplitOptions.RemoveEmptyEntries);
        foreach (string key in keys)
        {
            PlayerPrefs.DeleteKey(key);
        }

        PlayerPrefs.DeleteKey(TrackedKeysKey);
        PlayerPrefs.Save();
    }

    private static string GetKey(string category, string saveId)
    {
        if (string.IsNullOrWhiteSpace(saveId))
        {
            Debug.LogError("Progress save ID cannot be empty.");
            return Prefix + category + "Invalid";
        }

        return Prefix + category + saveId;
    }

    private static void TrackKey(string key)
    {
        string trackedKeys = PlayerPrefs.GetString(TrackedKeysKey, string.Empty);
        string[] keys = trackedKeys.Split(
            new[] { ';' },
            StringSplitOptions.RemoveEmptyEntries);
        if (Array.IndexOf(keys, key) >= 0)
        {
            return;
        }

        List<string> updatedKeys = new List<string>(keys) { key };
        PlayerPrefs.SetString(TrackedKeysKey, string.Join(";", updatedKeys));
    }
}
