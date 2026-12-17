using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    [SerializeField, Min(0)] private int startingCurrency;
    [SerializeField] private bool resetSavedProgressOnStart;
    [SerializeField] private Key resetProgressKey = Key.F10;

    public event Action<int, int> StatsChanged;

    public int TotalCollected { get; private set; }
    public int TotalDelivered { get; private set; }
    public int Currency { get; private set; }

    private void Awake()
    {
        if (resetSavedProgressOnStart)
        {
            GameProgressSave.ResetAll();
        }

        Currency = GameProgressSave.LoadCurrency(startingCurrency);
    }

    private void Update()
    {
        if (resetProgressKey == Key.None || Keyboard.current == null
            || !Keyboard.current[resetProgressKey].wasPressedThisFrame)
        {
            return;
        }

        GameProgressSave.ResetAll();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void RegisterCollectedItem()
    {
        TotalCollected++;
        NotifyStatsChanged();
    }

    public void RegisterDeliveredItem()
    {
        TotalDelivered++;
        NotifyStatsChanged();
    }

    public void RegisterCollectedCurrency(int amount)
    {
        if (amount <= 0)
        {
            Debug.LogError("Collected currency must be greater than zero.", this);
            return;
        }

        Currency += amount;
        GameProgressSave.SaveCurrency(Currency);
        NotifyStatsChanged();
    }

    public bool TrySpendCurrency(int amount)
    {
        if (amount < 0)
        {
            Debug.LogError("Currency spend amount cannot be negative.", this);
            return false;
        }

        if (Currency < amount)
        {
            return false;
        }

        Currency -= amount;
        GameProgressSave.SaveCurrency(Currency);
        NotifyStatsChanged();
        return true;
    }

    private void NotifyStatsChanged()
    {
        StatsChanged?.Invoke(TotalCollected, Currency);
    }
}
