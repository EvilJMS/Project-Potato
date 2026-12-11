using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class GlobalScoreboardHUD : MonoBehaviour
{
    public static GlobalScoreboardHUD Instance { get; private set; }

    [Header("Ajustes del Leaderboard Global")]
    [SerializeField] private int fontSize = 28;
    [SerializeField] private float refreshInterval = 0.15f;

    [Header("Posición y Tamaño")]
    [SerializeField] private Vector2 panelSize = new Vector2(520f, 440f);
    [SerializeField] private float leftMargin = 30f;

    [Header("Estilo Visual")]
    [SerializeField] private Sprite backgroundSprite;
    [SerializeField] private Color backgroundColor = Color.white;
    [SerializeField] private bool useSlicedType = true;

    private GameObject panelGo;
    private TextMeshProUGUI listText;
    private float nextRefreshTime;
    private readonly StringBuilder sb = new StringBuilder(256);

    private struct Entry
    {
        public ulong clientId;
        public string name;
        public int score;
    }

    private readonly List<Entry> entries = new List<Entry>(16);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        EnsureEventSystem();
        BuildUI();
    }

    private void Update()
    {
        bool tabHeld = Keyboard.current != null && Keyboard.current.tabKey.isPressed;

        if (panelGo != null && panelGo.activeSelf != tabHeld)
        {
            panelGo.SetActive(tabHeld);
            if (tabHeld)
            {
                RefreshTable();
                nextRefreshTime = Time.unscaledTime + refreshInterval;
            }
        }

        if (tabHeld && Time.unscaledTime >= nextRefreshTime)
        {
            RefreshTable();
            nextRefreshTime = Time.unscaledTime + refreshInterval;
        }
    }

    private void RefreshTable()
    {
        if (listText == null) return;

        entries.Clear();

        if (GameManager.Instance != null && GameManager.Instance.leaderboard != null)
        {
            var board = GameManager.Instance.leaderboard;
            for (int i = 0; i < board.Count; i++)
            {
                var item = board[i];
                string displayName = item.playerName.Length > 0
                    ? item.playerName.ToString()
                    : $"Player {item.clientId}";

                entries.Add(new Entry
                {
                    clientId = item.clientId,
                    name = displayName,
                    score = item.score
                });
            }
        }

        if (NetworkManager.Singleton != null)
        {
            foreach (var kvp in NetworkManager.Singleton.ConnectedClients)
            {
                ulong id = kvp.Key;
                bool exists = false;
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].clientId == id)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    entries.Add(new Entry
                    {
                        clientId = id,
                        name = $"Player {id}",
                        score = 0
                    });
                }
            }
        }

        entries.Sort((a, b) =>
        {
            int cmp = b.score.CompareTo(a.score);
            if (cmp != 0) return cmp;
            return a.clientId.CompareTo(b.clientId);
        });

        sb.Clear();
        sb.AppendLine("<b>LEADERBOARD GLOBAL</b>");
        sb.AppendLine("------------------------------------");

        if (entries.Count == 0)
        {
            sb.AppendLine("Sin jugadores");
        }
        else
        {
            for (int i = 0; i < entries.Count; i++)
            {
                sb.AppendLine($"#{i + 1}  {entries[i].name}  —  {entries[i].score} pts");
            }
        }

        listText.text = sb.ToString();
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

        GameObject esGo = new GameObject("EventSystem");
        esGo.transform.SetParent(transform);
        esGo.AddComponent<EventSystem>();
        esGo.AddComponent<InputSystemUIInputModule>();
    }

    private void BuildUI()
    {
        GameObject canvasGo = new GameObject("GlobalScoreboardCanvas");
        canvasGo.transform.SetParent(transform);

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        panelGo = new GameObject("LeaderboardPanel");
        panelGo.transform.SetParent(canvasGo.transform, false);

        // Posicionado en el lado izquierdo, centrado verticalmente
        RectTransform rect = panelGo.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(leftMargin, 0f);
        rect.sizeDelta = panelSize;

        // Fondo con Sprite personalizado o color sólido por defecto
        Image bg = panelGo.AddComponent<Image>();
        if (backgroundSprite != null)
        {
            bg.sprite = backgroundSprite;
            bg.color = backgroundColor;
            if (useSlicedType)
            {
                bg.type = Image.Type.Sliced;
            }
        }
        else
        {
            bg.color = new Color(0.06f, 0.08f, 0.14f, 0.92f);
        }

        GameObject textGo = new GameObject("LeaderboardText");
        textGo.transform.SetParent(panelGo.transform, false);

        RectTransform textRect = textGo.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(28f, 20f);
        textRect.offsetMax = new Vector2(-28f, -20f);

        listText = textGo.AddComponent<TextMeshProUGUI>();
        listText.text = "";
        listText.fontSize = fontSize;
        listText.color = Color.white;
        listText.alignment = TextAlignmentOptions.TopLeft;
        listText.raycastTarget = false;

        panelGo.SetActive(false);
    }
}
