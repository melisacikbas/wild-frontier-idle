using System;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    [SerializeField, Min(0)] private int startingCurrency;

    public event Action<int, int> StatsChanged;

    public int TotalCollected { get; private set; }
    public int TotalDelivered { get; private set; }
    public int Currency { get; private set; }

    private void Awake()
    {
        Currency = startingCurrency;
    }

    public void RegisterCollectedItem()
    {
        TotalCollected++;
        NotifyStatsChanged();
    }

    public void RegisterDeliveredItem(int reward)
    {
        if (reward < 0)
        {
            Debug.LogError("Delivery reward cannot be negative.", this);
            return;
        }

        TotalDelivered++;
        Currency += reward;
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
        NotifyStatsChanged();
        return true;
    }

    private void NotifyStatsChanged()
    {
        StatsChanged?.Invoke(TotalCollected, Currency);
    }
}
