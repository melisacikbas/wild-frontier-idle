using UnityEngine;
using UnityEngine.UI;

public class GameHUD : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;

    private Text collectedText;
    private Text currencyText;
    private bool hasDisplayedInitialValues;

    private void Awake()
    {
        if (gameManager == null)
        {
            gameManager = FindAnyObjectByType<GameManager>();
        }

        Transform panel = transform.Find("Panel");
        if (panel != null)
        {
            Transform collectedLabel = panel.Find("CollectedText");
            Transform currencyLabel = panel.Find("CurrencyText");
            collectedText = collectedLabel != null ? collectedLabel.GetComponent<Text>() : null;
            currencyText = currencyLabel != null ? currencyLabel.GetComponent<Text>() : null;
        }

        if (gameManager == null || collectedText == null || currencyText == null)
        {
            Debug.LogError("GameHUD requires a GameManager and both counter labels.", this);
        }
    }

    private void OnEnable()
    {
        if (gameManager == null)
        {
            return;
        }

        gameManager.StatsChanged += Refresh;
        Refresh(gameManager.TotalCollected, gameManager.Currency);
    }

    private void OnDisable()
    {
        if (gameManager != null)
        {
            gameManager.StatsChanged -= Refresh;
        }
    }

    private void Refresh(int totalCollected, int currency)
    {
        if (collectedText != null)
        {
            FeedbackEvents.ReportHudCounterChanged(
                collectedText,
                totalCollected,
                "TOPLANAN: ",
                hasDisplayedInitialValues);
        }

        if (currencyText != null)
        {
            FeedbackEvents.ReportHudCounterChanged(
                currencyText,
                currency,
                "PARA: $",
                hasDisplayedInitialValues);
        }

        hasDisplayedInitialValues = true;
    }
}
