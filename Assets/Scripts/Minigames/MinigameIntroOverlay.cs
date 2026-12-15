using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization.Settings; // <-- Añadido
using UnityEngine.SceneManagement;

public class MinigameIntroOverlay : NetworkBehaviour
{
    public static MinigameIntroOverlay Instance { get; private set; }

    [Header("Localización")]
    [SerializeField] private string localizationTable = "textos_idiomas"; // Nombre de tu tabla

    [Header("Ajustes del Minijuego (Claves de Tabla)")]
    [SerializeField] private string minigameTitleKey = "default_minigame_title";
    [SerializeField] private string minigameDescriptionKey = "default_minigame_desc";
    [SerializeField] private float countdownDuration = 4f;
    [SerializeField] private bool autoStartOnSpawn = true;

    [Header("Cámara Demo (Intro)")]
    [SerializeField] private Camera demoCamera;
    [SerializeField] private Transform cameraStartPoint;
    [SerializeField] private Transform cameraEndPoint;

    [Header("Referencias UI")]
    [SerializeField] private GameObject overlayPanel;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private TextMeshProUGUI countdownText;

    public bool IsCountdownActive => isCountdownActiveNet.Value;

    public readonly NetworkVariable<bool> isCountdownActiveNet = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<float> remainingSecondsNet = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private Coroutine countdownRoutine;
    private float activeDuration;
    private int currentEliminationArg = 0; // Argumento numérico opcional para Smart Strings

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        activeDuration = countdownDuration;
        //ApplyTextsLocal();
        SetDemoCameraActive(false);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        Instance = this;

        isCountdownActiveNet.OnValueChanged += OnCountdownStateChanged;
        ApplyTextsLocal();
        SetPanelVisibleLocal(isCountdownActiveNet.Value);
        SetDemoCameraActive(isCountdownActiveNet.Value);

        if (IsServer)
        {
            if (autoStartOnSpawn)
            {
                StartIntroCountdownServer();
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += OnSceneLoadedServer;
            }
        }
    }

    public override void OnNetworkDespawn()
    {
        isCountdownActiveNet.OnValueChanged -= OnCountdownStateChanged;

        if (IsServer && NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
        {
            NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= OnSceneLoadedServer;
        }

        if (Instance == this)
        {
            Instance = null;
        }

        base.OnNetworkDespawn();
    }

    private void OnSceneLoadedServer(
        string sceneName,
        LoadSceneMode loadSceneMode,
        List<ulong> clientsCompleted,
        List<ulong> clientsTimedOut)
    {
        if (!IsServer || !autoStartOnSpawn) return;
        StartIntroCountdownServer();
    }

    // Ahora recibe las CLAVES y un argumento numérico opcional (ej: número de eliminados)
    public void StartIntroCountdownServer(string titleKey = null, string descriptionKey = null, int elimArg = 0, float customDuration = -1f)
    {
        if (!IsServer) return;

        if (!string.IsNullOrEmpty(titleKey))
            minigameTitleKey = titleKey;

        if (!string.IsNullOrEmpty(descriptionKey))
            minigameDescriptionKey = descriptionKey;

        currentEliminationArg = elimArg;
        float duration = customDuration > 0f ? customDuration : countdownDuration;

        if (countdownRoutine != null)
        {
            StopCoroutine(countdownRoutine);
            countdownRoutine = null;
        }

        remainingSecondsNet.Value = duration;
        isCountdownActiveNet.Value = duration > 0f;

        SyncIntroContentClientRpc(minigameTitleKey, minigameDescriptionKey, currentEliminationArg, duration, isCountdownActiveNet.Value);

        if (duration > 0f)
        {
            countdownRoutine = StartCoroutine(CountdownRoutine(duration));
        }
    }

    public void CancelIntroCountdownServer()
    {
        if (!IsServer) return;

        if (countdownRoutine != null)
        {
            StopCoroutine(countdownRoutine);
            countdownRoutine = null;
        }

        remainingSecondsNet.Value = 0f;
        isCountdownActiveNet.Value = false;
        SyncIntroContentClientRpc(minigameTitleKey, minigameDescriptionKey, currentEliminationArg, activeDuration, false);
    }

    private IEnumerator CountdownRoutine(float duration)
    {
        float timer = duration;
        while (timer > 0f)
        {
            remainingSecondsNet.Value = timer;
            yield return null;
            timer -= Time.deltaTime;
        }

        remainingSecondsNet.Value = 0f;
        isCountdownActiveNet.Value = false;
        SyncIntroContentClientRpc(minigameTitleKey, minigameDescriptionKey, currentEliminationArg, duration, false);
        countdownRoutine = null;
    }

    private void Update()
    {
        if (!isCountdownActiveNet.Value) return;

        if (overlayPanel != null && overlayPanel.activeSelf && countdownText != null)
        {
            int secondsLeft = Mathf.CeilToInt(Mathf.Max(0f, remainingSecondsNet.Value));

            // Traducción local de la cuenta atrás
            if (secondsLeft > 0)
            {
                countdownText.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                    localizationTable, "intro_starts_in", new object[] { secondsLeft }
                );
            }
            else
            {
                countdownText.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                    localizationTable, "intro_go"
                );
            }
        }

        UpdateDemoCamera();
    }

    private void UpdateDemoCamera()
    {
        if (demoCamera == null || cameraStartPoint == null || cameraEndPoint == null) return;

        float safeDuration = Mathf.Max(0.01f, activeDuration);
        float progress = 1f - Mathf.Clamp01(remainingSecondsNet.Value / safeDuration);
        float smoothProgress = Mathf.SmoothStep(0f, 1f, progress);

        demoCamera.transform.position = Vector3.Lerp(cameraStartPoint.position, cameraEndPoint.position, smoothProgress);
        demoCamera.transform.rotation = Quaternion.Slerp(cameraStartPoint.rotation, cameraEndPoint.rotation, smoothProgress);
    }

    private void OnCountdownStateChanged(bool previousValue, bool newValue)
    {
        SetPanelVisibleLocal(newValue);
        SetDemoCameraActive(newValue);
    }

    private void SetDemoCameraActive(bool active)
    {
        if (demoCamera == null) return;

        if (active && cameraStartPoint != null)
        {
            demoCamera.transform.SetPositionAndRotation(cameraStartPoint.position, cameraStartPoint.rotation);
        }

        demoCamera.gameObject.SetActive(active);
    }

    private void SetPanelVisibleLocal(bool visible)
    {
        if (overlayPanel != null)
        {
            overlayPanel.SetActive(visible);
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void SyncIntroContentClientRpc(string titleKey, string descriptionKey, int elimArg, float duration, bool visible)
    {
        minigameTitleKey = titleKey;
        minigameDescriptionKey = descriptionKey;
        currentEliminationArg = elimArg;
        activeDuration = duration > 0f ? duration : countdownDuration;
        ApplyTextsLocal();
        SetPanelVisibleLocal(visible);
        SetDemoCameraActive(visible);
    }

    // ... dentro de MinigameIntroOverlay.cs ...

    private int[] currentDescriptionArgs = System.Array.Empty<int>();

    // Usa 'params int[] args' para pasar 0, 1 o varios números cómodamente
    public void StartIntroCountdownServer(string titleKey = null, string descriptionKey = null, float customDuration = -1f, params int[] args)
    {
        if (!IsServer) return;

        if (!string.IsNullOrEmpty(titleKey))
            minigameTitleKey = titleKey;

        if (!string.IsNullOrEmpty(descriptionKey))
            minigameDescriptionKey = descriptionKey;

        currentDescriptionArgs = args ?? System.Array.Empty<int>();
        float duration = customDuration > 0f ? customDuration : countdownDuration;

        if (countdownRoutine != null)
        {
            StopCoroutine(countdownRoutine);
            countdownRoutine = null;
        }

        remainingSecondsNet.Value = duration;
        isCountdownActiveNet.Value = duration > 0f;

        SyncIntroContentClientRpc(minigameTitleKey, minigameDescriptionKey, currentDescriptionArgs, duration, isCountdownActiveNet.Value);

        if (duration > 0f)
        {
            countdownRoutine = StartCoroutine(CountdownRoutine(duration));
        }
    }

    private void ApplyTextsLocal()
    {
        if (titleText != null && !string.IsNullOrEmpty(minigameTitleKey))
        {
            titleText.text = LocalizationSettings.StringDatabase.GetLocalizedString(localizationTable, minigameTitleKey);
        }

        if (descriptionText != null && !string.IsNullOrEmpty(minigameDescriptionKey))
        {
            object[] smartArgs;

            if (currentDescriptionArgs != null && currentDescriptionArgs.Length > 0)
            {
                smartArgs = new object[currentDescriptionArgs.Length];
                for (int i = 0; i < currentDescriptionArgs.Length; i++)
                {
                    smartArgs[i] = currentDescriptionArgs[i];
                }
            }
            else
            {
                // Respaldo seguro por si la clave por defecto del Inspector es un Smart String con {0} o {1}
                smartArgs = new object[] { 0, 0 };
            }

            descriptionText.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                localizationTable, minigameDescriptionKey, smartArgs
            );
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void SyncIntroContentClientRpc(string titleKey, string descriptionKey, int[] args, float duration, bool visible)
    {
        minigameTitleKey = titleKey;
        minigameDescriptionKey = descriptionKey;
        currentDescriptionArgs = args ?? System.Array.Empty<int>();
        activeDuration = duration > 0f ? duration : countdownDuration;

        ApplyTextsLocal();
        SetPanelVisibleLocal(visible);
        SetDemoCameraActive(visible);
    }

}
