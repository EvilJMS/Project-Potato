using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MinigameIntroOverlay : NetworkBehaviour
{
    public static MinigameIntroOverlay Instance { get; private set; }

    [Header("Ajustes del Minijuego")]
    [SerializeField] private string minigameTitle = "MINIJUEGO";
    [SerializeField][TextArea(2, 4)] private string minigameDescription = "Prepárate para empezar.";
    [SerializeField] private float countdownDuration = 4f;
    [SerializeField] private bool autoStartOnSpawn = true;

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

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ApplyTextsLocal();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        Instance = this;

        isCountdownActiveNet.OnValueChanged += OnCountdownStateChanged;
        ApplyTextsLocal();
        SetPanelVisibleLocal(isCountdownActiveNet.Value);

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

    public void StartIntroCountdownServer(string customTitle = null, string customDescription = null, float customDuration = -1f)
    {
        if (!IsServer) return;

        if (!string.IsNullOrEmpty(customTitle))
        {
            minigameTitle = customTitle;
        }

        if (!string.IsNullOrEmpty(customDescription))
        {
            minigameDescription = customDescription;
        }

        float duration = customDuration > 0f ? customDuration : countdownDuration;

        if (countdownRoutine != null)
        {
            StopCoroutine(countdownRoutine);
            countdownRoutine = null;
        }

        remainingSecondsNet.Value = duration;
        isCountdownActiveNet.Value = duration > 0f;

        SyncIntroContentClientRpc(minigameTitle, minigameDescription, isCountdownActiveNet.Value);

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
        SyncIntroContentClientRpc(minigameTitle, minigameDescription, false);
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
        SyncIntroContentClientRpc(minigameTitle, minigameDescription, false);
        countdownRoutine = null;
    }

    private void Update()
    {
        if (overlayPanel == null || !overlayPanel.activeSelf || countdownText == null) return;

        int secondsLeft = Mathf.CeilToInt(Mathf.Max(0f, remainingSecondsNet.Value));
        countdownText.text = secondsLeft > 0 ? $"Empieza en {secondsLeft}..." : "¡YA!";
    }

    private void OnCountdownStateChanged(bool previousValue, bool newValue)
    {
        SetPanelVisibleLocal(newValue);
    }

    private void ApplyTextsLocal()
    {
        if (titleText != null) titleText.text = minigameTitle;
        if (descriptionText != null) descriptionText.text = minigameDescription;
    }

    private void SetPanelVisibleLocal(bool visible)
    {
        if (overlayPanel != null)
        {
            overlayPanel.SetActive(visible);
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void SyncIntroContentClientRpc(string title, string description, bool visible)
    {
        minigameTitle = title;
        minigameDescription = description;
        ApplyTextsLocal();
        SetPanelVisibleLocal(visible);
    }
}