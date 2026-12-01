using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class HexagoniaHUD : MonoBehaviour
{
    public static HexagoniaHUD Instance { get; private set; }

    [Header("Ajustes de UI Generada")]
    [SerializeField] private string goMessage = "¡YA!";
    [SerializeField] private float goDisplayTime = 0.8f;
    [SerializeField] private int countdownFontSize = 96;
    [SerializeField] private int aliveFontSize = 32;
    [SerializeField] private int resultFontSize = 54;

    private Canvas hudCanvas;
    private TextMeshProUGUI countdownText;
    private TextMeshProUGUI aliveCountText;
    private GameObject resultBanner;
    private TextMeshProUGUI resultText;

    private int lastShownAliveCount = -1;
    private bool countdownStarted;
    private bool countdownFinished;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        EnsureEventSystem();
        BuildUI();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (HexagoniaMode.Instance == null) return;

        int alive = HexagoniaMode.Instance.AliveCount;
        if (alive != lastShownAliveCount)
        {
            lastShownAliveCount = alive;
            UpdateAliveCount(alive);
        }

        if (HexagoniaMode.Instance.IsCountdownActive)
        {
            countdownStarted = true;
            double remaining = HexagoniaMode.Instance.RemainingCountdownTime;

            if (countdownText != null)
            {
                if (!countdownText.gameObject.activeSelf)
                {
                    countdownText.gameObject.SetActive(true);
                }

                if (remaining > 0.05)
                {
                    countdownText.text = Mathf.CeilToInt((float)remaining).ToString();
                }
            }
        }
        else if (countdownStarted && !countdownFinished)
        {
            countdownFinished = true;
            FinishCountdownUI();
        }
    }

    private void EnsureEventSystem()
    {
        EventSystem existing = FindFirstObjectByType<EventSystem>();
        if (existing != null)
        {
            if (existing.TryGetComponent<StandaloneInputModule>(out StandaloneInputModule oldModule))
            {
                Destroy(oldModule);
            }

            if (!existing.TryGetComponent<InputSystemUIInputModule>(out _))
            {
                existing.gameObject.AddComponent<InputSystemUIInputModule>();
            }
            return;
        }

        GameObject eventSystemGo = new GameObject("EventSystem");
        eventSystemGo.transform.SetParent(transform);
        eventSystemGo.AddComponent<EventSystem>();
        eventSystemGo.AddComponent<InputSystemUIInputModule>();
    }

    private void BuildUI()
    {
        GameObject canvasGo = new GameObject("HexagoniaRuntimeCanvas");
        canvasGo.transform.SetParent(transform);

        hudCanvas = canvasGo.AddComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hudCanvas.sortingOrder = 100;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // 1. Contador de jugadores vivos (arriba izquierda)
        GameObject aliveGo = new GameObject("AliveCountText");
        aliveGo.transform.SetParent(canvasGo.transform, false);

        RectTransform aliveRect = aliveGo.AddComponent<RectTransform>();
        aliveRect.anchorMin = new Vector2(0f, 1f);
        aliveRect.anchorMax = new Vector2(0f, 1f);
        aliveRect.pivot = new Vector2(0f, 1f);
        aliveRect.anchoredPosition = new Vector2(36f, -32f);
        aliveRect.sizeDelta = new Vector2(360f, 64f);

        Image aliveBg = aliveGo.AddComponent<Image>();
        aliveBg.color = new Color(0f, 0f, 0f, 0.45f);

        GameObject aliveLabelGo = new GameObject("Label");
        aliveLabelGo.transform.SetParent(aliveGo.transform, false);
        RectTransform aliveLabelRect = aliveLabelGo.AddComponent<RectTransform>();
        aliveLabelRect.anchorMin = Vector2.zero;
        aliveLabelRect.anchorMax = Vector2.one;
        aliveLabelRect.offsetMin = new Vector2(16f, 4f);
        aliveLabelRect.offsetMax = new Vector2(-16f, -4f);

        aliveCountText = aliveLabelGo.AddComponent<TextMeshProUGUI>();
        aliveCountText.text = "Vivos: 0";
        aliveCountText.fontSize = aliveFontSize;
        aliveCountText.fontStyle = FontStyles.Bold;
        aliveCountText.color = Color.white;
        aliveCountText.alignment = TextAlignmentOptions.MidlineLeft;
        aliveCountText.raycastTarget = false;

        // 2. Contador central de inicio (3, 2, 1 / ¡YA!)
        GameObject countdownGo = new GameObject("CountdownText");
        countdownGo.transform.SetParent(canvasGo.transform, false);

        RectTransform countdownRect = countdownGo.AddComponent<RectTransform>();
        countdownRect.anchorMin = new Vector2(0.5f, 0.5f);
        countdownRect.anchorMax = new Vector2(0.5f, 0.5f);
        countdownRect.pivot = new Vector2(0.5f, 0.5f);
        countdownRect.anchoredPosition = new Vector2(0f, 80f);
        countdownRect.sizeDelta = new Vector2(700f, 200f);

        countdownText = countdownGo.AddComponent<TextMeshProUGUI>();
        countdownText.text = "";
        countdownText.fontSize = countdownFontSize;
        countdownText.fontStyle = FontStyles.Bold;
        countdownText.color = new Color(1f, 0.85f, 0.2f, 1f);
        countdownText.alignment = TextAlignmentOptions.Center;
        countdownText.outlineWidth = 0.25f;
        countdownText.outlineColor = Color.black;
        countdownText.raycastTarget = false;
        countdownGo.SetActive(false);

        // 3. Banner final de ganador / empate
        resultBanner = new GameObject("ResultBanner");
        resultBanner.transform.SetParent(canvasGo.transform, false);

        RectTransform bannerRect = resultBanner.AddComponent<RectTransform>();
        bannerRect.anchorMin = new Vector2(0.5f, 0.5f);
        bannerRect.anchorMax = new Vector2(0.5f, 0.5f);
        bannerRect.pivot = new Vector2(0.5f, 0.5f);
        bannerRect.anchoredPosition = Vector2.zero;
        bannerRect.sizeDelta = new Vector2(920f, 220f);

        Image bannerBg = resultBanner.AddComponent<Image>();
        bannerBg.color = new Color(0.08f, 0.08f, 0.12f, 0.88f);

        GameObject resultTextGo = new GameObject("ResultText");
        resultTextGo.transform.SetParent(resultBanner.transform, false);

        RectTransform resultTextRect = resultTextGo.AddComponent<RectTransform>();
        resultTextRect.anchorMin = Vector2.zero;
        resultTextRect.anchorMax = Vector2.one;
        resultTextRect.offsetMin = new Vector2(24f, 16f);
        resultTextRect.offsetMax = new Vector2(-24f, -16f);

        resultText = resultTextGo.AddComponent<TextMeshProUGUI>();
        resultText.text = "";
        resultText.fontSize = resultFontSize;
        resultText.fontStyle = FontStyles.Bold;
        resultText.color = Color.white;
        resultText.alignment = TextAlignmentOptions.Center;
        resultText.raycastTarget = false;

        resultBanner.SetActive(false);
    }

    public void UpdateAliveCount(int aliveCount)
    {
        if (aliveCountText != null)
        {
            aliveCountText.text = $"Vivos: {aliveCount}";
        }
    }

    public void FinishCountdownUI()
    {
        CancelInvoke(nameof(HideCountdownText));
        if (countdownText != null)
        {
            countdownText.text = goMessage;
            countdownText.gameObject.SetActive(true);
            Invoke(nameof(HideCountdownText), goDisplayTime);
        }
    }

    private void HideCountdownText()
    {
        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(false);
        }
    }

    public void ShowMatchResult(ulong winnerClientId)
    {
        if (resultBanner != null)
        {
            resultBanner.SetActive(true);
        }

        if (resultText != null)
        {
            resultText.text = winnerClientId == ulong.MaxValue
                ? "¡Empate! Todos cayeron a la lava."
                : $"¡Ganador: Player_{winnerClientId}!";
        }
    }
}