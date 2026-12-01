using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PausaManager : MonoBehaviour
{
    public static PausaManager Instance { get; private set; }

    [Header("UI de Pausa")]
    public GameObject panel;
    [SerializeField] private bool persistAcrossScenes = true;

    public bool IsPaused => panel != null && panel.activeSelf;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (persistAcrossScenes)
        {
            DontDestroyOnLoad(gameObject);
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        ResolvePanelForCurrentScene(forceHide: true);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ResolvePanelForCurrentScene(forceHide: true);
    }

    private void ResolvePanelForCurrentScene(bool forceHide)
    {
        // Si panel es null o fue destruido al cambiar de escena, intentamos localizarlo
        if (panel == null)
        {
            // Busca cualquier GameObject con tag "PanelPausa" incluso si está desactivado en la escena
            Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Transform t in allTransforms)
            {
                if (t.CompareTag("PanelPausa"))
                {
                    panel = t.gameObject;
                    break;
                }
            }
        }

        if (panel != null && forceHide)
        {
            panel.SetActive(false);
        }
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            TogglePausa();
        }
    }

    public void TogglePausa()
    {
        if (panel == null)
        {
            ResolvePanelForCurrentScene(forceHide: false);
            if (panel == null)
            {
                Debug.LogWarning("[PausaManager] No se encontró ningún panel de pausa.");
                return;
            }
        }

        if (panel.activeSelf)
        {
            desactivePausa();
        }
        else
        {
            activePausa();
        }
    }

    public void activePausa()
    {
        if (panel == null) return;
        Debug.Log(panel);
        panel.SetActive(true);
    }

    public void desactivePausa()
    {
        if (panel == null) return;
        panel.SetActive(false);
    }
}