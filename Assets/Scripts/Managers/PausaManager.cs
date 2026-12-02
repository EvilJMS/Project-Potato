using UnityEngine;
using UnityEngine.InputSystem;

public class PausaManager : MonoBehaviour
{
    public static PausaManager Instance { get; private set; }

    [Header("UI de Pausa")]
    [SerializeField] public GameObject panel;

    public bool IsPaused => panel != null && panel.activeSelf;

    private void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;

        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        Time.timeScale = 1f;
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
            Debug.LogWarning("[PausaManager] Asigna el 'Panel' en el Inspector.");
            return;
        }

        if (panel.activeSelf)
        {
            Debug.Log("[PausaManager] Desactivando pausa.");
            DesactivePausa();
        }
        else
        {
            Debug.Log("[PausaManager] Activando pausa.");
            ActivePausa();
        }
    }

    public void ActivePausa()
    {
        if (panel == null) return;
        panel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void DesactivePausa()
    {
        if (panel == null) return;
        panel.SetActive(false);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}