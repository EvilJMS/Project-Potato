using TMPro;
using UnityEngine;

public class FootballUI : MonoBehaviour
{
    [Header("Contenedor Principal")]
    [SerializeField] private GameObject hudContainer; // Arrastra aquí el panel padre del marcador

    [Header("Marcador y Tiempo")]
    [SerializeField] private TextMeshProUGUI teamAScoreText;
    [SerializeField] private TextMeshProUGUI teamBScoreText;
    [SerializeField] private TextMeshProUGUI timerText;

    [Header("Fin de Partido")]
    [SerializeField] private GameObject matchOverPanel;
    [SerializeField] private TextMeshProUGUI winnerText;

    private int lastScoreA = -1;
    private int lastScoreB = -1;
    private int lastSeconds = -1;
    private bool lastMatchOver = false;

    private void Start()
    {
        if (matchOverPanel != null)
        {
            matchOverPanel.SetActive(false);
        }

        SetHudVisible(false);
    }

    private void Update()
    {
        FootballMode mode = FootballMode.Instance;
        bool isIntroActive = MinigameIntroOverlay.Instance != null && MinigameIntroOverlay.Instance.IsCountdownActive;

        // Ocultar mientras no exista el modo o la intro siga activa
        if (mode == null || isIntroActive)
        {
            SetHudVisible(false);
            return;
        }

        // Si el HUD estaba oculto y acaba de terminar la intro, forzamos el refresco
        bool wasHidden = hudContainer != null && !hudContainer.activeSelf;
        SetHudVisible(true);

        RefreshUI(mode, force: wasHidden);
    }

    private void SetHudVisible(bool visible)
    {
        if (hudContainer != null && hudContainer.activeSelf != visible)
        {
            hudContainer.SetActive(visible);
        }
    }

    private void RefreshUI(FootballMode mode, bool force)
    {
        int scoreA = mode.teamAScoreNet.Value;
        int scoreB = mode.teamBScoreNet.Value;
        int totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, mode.remainingTimeNet.Value));
        bool matchOver = mode.isMatchOverNet.Value;

        if (force || scoreA != lastScoreA)
        {
            lastScoreA = scoreA;
            if (teamAScoreText != null)
            {
                teamAScoreText.text = scoreA.ToString();
            }
        }

        if (force || scoreB != lastScoreB)
        {
            lastScoreB = scoreB;
            if (teamBScoreText != null)
            {
                teamBScoreText.text = scoreB.ToString();
            }
        }

        if (force || totalSeconds != lastSeconds)
        {
            lastSeconds = totalSeconds;
            if (timerText != null)
            {
                int minutes = totalSeconds / 60;
                int seconds = totalSeconds % 60;
                timerText.text = $"{minutes:00}:{seconds:00}";
            }
        }

        if (force || matchOver != lastMatchOver)
        {
            lastMatchOver = matchOver;
            if (matchOverPanel != null)
            {
                matchOverPanel.SetActive(matchOver);
            }

            if (matchOver && winnerText != null)
            {
                if (scoreA > scoreB)
                    winnerText.text = "¡Gana el Equipo A!";
                else if (scoreB > scoreA)
                    winnerText.text = "¡Gana el Equipo B!";
                else
                    winnerText.text = "¡Empate!";
            }
        }
    }
}

