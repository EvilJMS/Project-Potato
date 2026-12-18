using TMPro;
using Unity.Netcode;
using UnityEngine;

public class RaceHudUI : MonoBehaviour
{
    [Header("Contenedor Principal")]
    [SerializeField] private GameObject hudContainer; // Arrastra aquí el panel padre de los textos

    [Header("Referencias UI (TextMeshPro)")]
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI finishersText;
    [SerializeField] private TextMeshProUGUI statusBannerText;

    [Header("Formatos")]
    [SerializeField] private string timerPrefix = "Tiempo: ";
    [SerializeField] private string finishersPrefix = "Meta: ";

    private void Start()
    {
        SetHudVisible(false);
    }

    private void Update()
    {
        RaceMinigameMode mode = RaceMinigameMode.Instance;

        // Comprobar si la intro sigue activa
        bool isIntroActive = MinigameIntroOverlay.Instance != null && MinigameIntroOverlay.Instance.IsCountdownActive;

        // Ocultar si no hay modo activo o si estamos en la intro
        if (mode == null || isIntroActive)
        {
            SetHudVisible(false);
            return;
        }

        // Mostrar el HUD una vez terminada la intro
        SetHudVisible(true);

        UpdateTimer(mode.RemainingTimeValue);
        UpdateFinishers(mode);
        UpdateStatusBanner(mode);
    }

    private void SetHudVisible(bool visible)
    {
        if (hudContainer != null && hudContainer.activeSelf != visible)
        {
            hudContainer.SetActive(visible);
        }
    }

    private void UpdateTimer(float secondsLeft)
    {
        if (timerText == null) return;

        float clamped = Mathf.Max(0f, secondsLeft);
        int minutes = Mathf.FloorToInt(clamped / 60f);
        int seconds = Mathf.FloorToInt(clamped % 60f);

        if (minutes > 0)
            timerText.text = $"{timerPrefix}{minutes:00}:{seconds:00}";
        else
            timerText.text = $"{timerPrefix}{clamped:0.0}s";
    }

    private void UpdateFinishers(RaceMinigameMode mode)
    {
        if (finishersText == null) return;

        int totalConnected = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
            ? NetworkManager.Singleton.ConnectedClientsIds.Count
            : 0;

        if (totalConnected > 0)
            finishersText.text = $"{finishersPrefix}{mode.FinishedCountValue} / {totalConnected}";
        else
            finishersText.text = $"{finishersPrefix}{mode.FinishedCountValue}";
    }

    private void UpdateStatusBanner(RaceMinigameMode mode)
    {
        if (statusBannerText == null) return;

        if (mode.IsRaceFinished)
        {
            statusBannerText.gameObject.SetActive(true);
            statusBannerText.text = "¡Carrera terminada!";
            return;
        }

        ulong localId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;
        if (localId != ulong.MaxValue && mode.HasClientFinished(localId))
        {
            statusBannerText.gameObject.SetActive(true);
            statusBannerText.text = "¡Has cruzado la meta! Esperando al resto...";
        }
        else
        {
            statusBannerText.gameObject.SetActive(false);
        }
    }
}
