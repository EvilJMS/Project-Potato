using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class CaptureFlagHUD : MonoBehaviour
{
    [Header("Contenedor Principal")]
    [SerializeField] private GameObject hudContainer; // Arrastra aquí el panel padre del HUD
    [SerializeField] private GameObject hudContainerBoton; // Arrastra aquí el panel padre del HUD


    [Header("Marcadores y Temporizador")]
    [SerializeField] private TMP_Text team0ScoreText;
    [SerializeField] private TMP_Text team1ScoreText;
    [SerializeField] private TMP_Text team2ScoreText;
    [SerializeField] private TMP_Text team3ScoreText;
    [SerializeField] private TMP_Text timerText;

    [Header("Contenedores Opcionales Equipos 2 y 3 (Dinámicos)")]
    [SerializeField] private GameObject team2Container;
    [SerializeField] private GameObject team3Container;

    [Header("Estado de la Bandera")]
    [SerializeField] private TMP_Text flagStatusText;

    [Header("Banner de Fin de Partida")]
    [SerializeField] private GameObject matchEndPanel;
    [SerializeField] private TMP_Text matchEndTitleText;

    [Header("Tu Equipo (Opcional)")]
    [SerializeField] private TMP_Text localTeamText;

    private FlagEntity cachedFlag;
    private Coroutine hideBannerRoutine;

    private void Awake()
    {
        SetHudVisible(false);

        if (matchEndPanel != null)
        {
            matchEndPanel.SetActive(false);
        }
    }

    private void Update()
    {
        CaptureFlagMode mode = CaptureFlagMode.Instance;
        bool isIntroActive = MinigameIntroOverlay.Instance != null && MinigameIntroOverlay.Instance.IsCountdownActive;

        if (mode == null || isIntroActive)
        {
            SetHudVisible(false);
            return;
        }

        SetHudVisible(true);

        UpdateScoresAndTimer(mode);
        UpdateFlagStatus(mode);
        UpdateLocalTeamBadge(mode);
        UpdateMatchEndBanner(mode);
    }

    private void SetHudVisible(bool visible)
    {
        if (hudContainer != null && hudContainer.activeSelf != visible)
        {
            hudContainer.SetActive(visible);
            hudContainerBoton.SetActive(visible);   
        }
    }

    private void UpdateScoresAndTimer(CaptureFlagMode mode)
    {
        int activeTeams = Mathf.Clamp(mode.ActiveTeamCount, 2, 4);

        if (team0ScoreText != null)
        {
            team0ScoreText.text = mode.GetTeamScore(0).ToString();
        }

        if (team1ScoreText != null)
        {
            team1ScoreText.text = mode.GetTeamScore(1).ToString();
        }

        bool hasTeam2 = activeTeams > 2;
        if (team2Container != null)
        {
            team2Container.SetActive(hasTeam2);
        }
        if (team2ScoreText != null)
        {
            team2ScoreText.gameObject.SetActive(hasTeam2);
            if (hasTeam2)
            {
                team2ScoreText.text = mode.GetTeamScore(2).ToString();
            }
        }

        bool hasTeam3 = activeTeams > 3;
        if (team3Container != null)
        {
            team3Container.SetActive(hasTeam3);
        }
        if (team3ScoreText != null)
        {
            team3ScoreText.gameObject.SetActive(hasTeam3);
            if (hasTeam3)
            {
                team3ScoreText.text = mode.GetTeamScore(3).ToString();
            }
        }

        if (timerText != null)
        {
            int totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, mode.RemainingTime));
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            timerText.text = $"{minutes:00}:{seconds:00}";
        }
    }

    private void UpdateFlagStatus(CaptureFlagMode mode)
    {
        if (flagStatusText == null) return;

        if (cachedFlag == null)
        {
            cachedFlag = FindFirstObjectByType<FlagEntity>();
        }

        if (cachedFlag == null)
        {
            flagStatusText.text = "Bandera: --";
            return;
        }

        switch (cachedFlag.State)
        {
            case FlagState.AtBase:
                if (cachedFlag.OccupyingTeamId >= 0)
                {
                    flagStatusText.text = $"Bandera en base del Equipo {cachedFlag.OccupyingTeamId}";
                }
                else
                {
                    flagStatusText.text = "Bandera disponible en el centro";
                }
                break;

            case FlagState.Carried:
                int carrierTeam = mode.GetPlayerTeam(cachedFlag.CarrierClientId);
                string carrierLabel = (NetworkManager.Singleton != null && cachedFlag.CarrierClientId == NetworkManager.Singleton.LocalClientId)
                    ? "TÚ"
                    : $"Jugador #{cachedFlag.CarrierClientId}";
                flagStatusText.text = $"Bandera llevada por {carrierLabel} (Equipo {carrierTeam})";
                break;

            case FlagState.Dropped:
                flagStatusText.text = "¡Bandera caída en el suelo!";
                break;
        }
    }

    private void UpdateLocalTeamBadge(CaptureFlagMode mode)
    {
        if (localTeamText == null || NetworkManager.Singleton == null) return;

        if (!NetworkManager.Singleton.IsListening)
        {
            localTeamText.text = string.Empty;
            return;
        }

        int myTeam = mode.GetPlayerTeam(NetworkManager.Singleton.LocalClientId);
        localTeamText.text = $"Tu equipo: Equipo {myTeam}";
    }

    private void UpdateMatchEndBanner(CaptureFlagMode mode)
    {
        if (matchEndPanel == null) return;

        if (!mode.IsMatchOver)
        {
            if (matchEndPanel.activeSelf)
            {
                matchEndPanel.SetActive(false);
            }
            return;
        }

        if (!matchEndPanel.activeSelf)
        {
            matchEndPanel.SetActive(true);
            if (matchEndTitleText != null)
            {
                int winner = mode.WinningTeam;
                matchEndTitleText.text = winner >= 0
                    ? $"¡Victoria del Equipo {winner}!"
                    : "¡Empate!";
            }

            if (hideBannerRoutine != null) StopCoroutine(hideBannerRoutine);
            hideBannerRoutine = StartCoroutine(AutoHideBannerRoutine(3.4f));
        }
    }

    private IEnumerator AutoHideBannerRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (matchEndPanel != null)
        {
            matchEndPanel.SetActive(false);
        }
    }
}