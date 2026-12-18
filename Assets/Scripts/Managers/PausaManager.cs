using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PausaManager : MonoBehaviour
{
    public static PausaManager Instance { get; private set; }

    [Header("UI de Pausa")]
    [SerializeField] public GameObject panel;
    [SerializeField] private GameObject optionsPanel;

    [Header("Selección de Colores (Solo en Lobby)")]
    [SerializeField] private GameObject colorSelectionPanel;
    [SerializeField] private string lobbySceneName = "Lobby";

    public bool IsPaused => panel != null && panel.activeSelf;
    public bool IsOptionsOpen => isOptionsOpen && optionsPanel != null && optionsPanel.activeSelf;
    public bool IsColorPanelOpen => colorSelectionPanel != null && colorSelectionPanel.activeSelf;
    public bool IsInLobby => SceneManager.GetActiveScene().name == lobbySceneName;

    private bool isOptionsOpen;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        Time.timeScale = 1f;

        if (panel != null)
        {
            panel.SetActive(false);
        }

        SetOptionsPanelState(false);

        if (colorSelectionPanel != null)
        {
            colorSelectionPanel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        Time.timeScale = 1f;
    }

    private void OnActiveSceneChanged(Scene previousScene, Scene newScene)
    {
        SetOptionsPanelState(false);

        if (newScene.name != lobbySceneName && colorSelectionPanel != null)
        {
            colorSelectionPanel.SetActive(false);
        }
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            TogglePausa();
        }
    }

    public void ToggleOptions()
    {
        SetOptionsPanelState(!isOptionsOpen);
    }

    public void OpenOptions()
    {
        SetOptionsPanelState(true);
    }

    public void CloseOptions()
    {
        SetOptionsPanelState(false);
    }

    private void SetOptionsPanelState(bool open)
    {
        isOptionsOpen = open;

        if (optionsPanel != null)
        {
            optionsPanel.SetActive(open);
        }
    }

    public void TogglePausa()
    {
        if (panel == null)
        {
            //Debug.LogWarning("[PausaManager] Asigna el 'Panel' en el Inspector.");
            return;
        }

        if (panel.activeSelf)
        {
            DesactivePausa();
        }
        else
        {
            ActivePausa();
        }
    }

    public void ActivePausa()
    {
        if (panel == null) return;

        panel.SetActive(true);
        SetOptionsPanelState(false);

        if (colorSelectionPanel != null)
        {
            colorSelectionPanel.SetActive(IsInLobby);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void DesactivePausa()
    {
        if (panel == null) return;

        panel.SetActive(false);

        if (isOptionsOpen)
        {
            SetOptionsPanelState(false);
        }

        if (colorSelectionPanel != null)
        {
            colorSelectionPanel.SetActive(false);
        }

        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        //Debug.Log($"[PausaManager] DesactivePausa -> visible={Cursor.visible}, lock={Cursor.lockState}");
    }
}
