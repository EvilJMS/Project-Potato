using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class WinnerSceneManager : NetworkBehaviour
{
    public static WinnerSceneManager Instance { get; private set; }
    [Header("Órbita de Cámara")]
    [SerializeField] private bool orbitWinner = true;
    [SerializeField] private float orbitSpeed = 25f;      // Grados por segundo
    [SerializeField] private float orbitDistance = 4.5f;  // Distancia al ganador
    [SerializeField] private float orbitHeight = 1.8f;    // Altura de la cámara
    [SerializeField] private float lookAtHeightOffset = 1.1f; // Altura del cuerpo del personaje a la que mira

    private Transform winnerTransform;
    private float currentOrbitAngle;

    [Header("Escena y Podio")]
    [SerializeField] private Transform podiumSpawnPoint;
    [SerializeField] private Transform losersHidePoint;
    [SerializeField] private Camera podiumCamera;

    [Header("UI de Victoria")]
    [SerializeField] private TMP_Text winnerTitleText;
    [SerializeField] private TMP_Text winnerScoreText;
    [SerializeField] private Button lobbyButton;
    [SerializeField] private Button menuButton;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (lobbyButton != null)
        {
            lobbyButton.onClick.AddListener(OnLobbyButtonClicked);
        }

        if (menuButton != null)
        {
            menuButton.onClick.AddListener(OnMenuButtonClicked);
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        Instance = this;

        // Liberar y mostrar el ratón para todos los clientes en la escena de victoria
        UnlockCursor();

        if (podiumCamera == null)
        {
            podiumCamera = Camera.main;
        }

        if (IsServer)
        {
            StartCoroutine(SetupWinnerSceneRoutine());
        }

        RefreshWinnerUI();
    }

    private void Update()
    {
        // Respaldo: asegura que el ratón siga libre por si el PlayerController intenta bloquearlo
        if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
        {
            UnlockCursor();
        }
    }

    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        base.OnNetworkDespawn();
    }

    private IEnumerator SetupWinnerSceneRoutine()
    {
        // Espera un frame para asegurar que los PlayerController estén listos en la nueva escena
        yield return null;

        ulong winnerId = GameManager.Instance != null ? GameManager.Instance.WinnerClientId : 0;
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);

        foreach (PlayerController p in players)
        {
            if (p == null || !p.IsSpawned) continue;

            if (p.OwnerClientId == winnerId)
            {
                p.SetPlayerTeamServer(-1);
                if (podiumSpawnPoint != null)
                {
                    p.TeleportToServer(podiumSpawnPoint.position, podiumSpawnPoint.rotation);
                }
            }
            else
            {
                p.SetPlayerTeamServer(-1);
                if (losersHidePoint != null)
                {
                    p.TeleportToServer(losersHidePoint.position, losersHidePoint.rotation);
                }
            }
        }

        UpdateWinnerUIClientRpc(winnerId);
    }

    private void RefreshWinnerUI(ulong? forcedWinnerId = null)
    {
        ulong winnerId = forcedWinnerId ?? (GameManager.Instance != null ? GameManager.Instance.WinnerClientId : 0);

        if (winnerTitleText != null)
        {
            string winnerName = GameManager.Instance != null
                ? GameManager.Instance.GetPlayerName(winnerId)
                : $"Player {winnerId}";
            winnerTitleText.text = $"¡GANADOR: {winnerName}!";
        }

        if (winnerScoreText != null)
        {
            int score = GameManager.Instance != null ? GameManager.Instance.GetScore(winnerId) : 0;
            winnerScoreText.text = $"Puntuación: {score} pts";
        }
    }

    private void OnLobbyButtonClicked()
    {
        RequestReturnToLobbyServerRpc();
    }

    private void OnMenuButtonClicked()
    {
        RequestReturnToMenuServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestReturnToLobbyServerRpc()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ReturnToLobby();
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestReturnToMenuServerRpc()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ExecuteReturnToMenu();
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void UpdateWinnerUIClientRpc(ulong winnerId)
    {
        RefreshWinnerUI(winnerId);

        // Buscamos el Transform del jugador ganador en este cliente para orbitar sobre él
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController p in players)
        {
            if (p != null && p.OwnerClientId == winnerId)
            {
                winnerTransform = p.transform;
                break;
            }
        }
    }

    private void LateUpdate()
    {
        if (!orbitWinner || podiumCamera == null) return;

        // Usamos el Transform del ganador si ya cargó, o podiumSpawnPoint como respaldo
        Transform target = winnerTransform != null ? winnerTransform : podiumSpawnPoint;
        if (target == null) return;

        currentOrbitAngle += orbitSpeed * Time.deltaTime;
        float rad = currentOrbitAngle * Mathf.Deg2Rad;

        Vector3 centerPos = target.position;
        Vector3 offset = new Vector3(
            Mathf.Sin(rad) * orbitDistance,
            orbitHeight,
            Mathf.Cos(rad) * orbitDistance
        );

        podiumCamera.transform.position = centerPos + offset;
        podiumCamera.transform.LookAt(centerPos + Vector3.up * lookAtHeightOffset);
    }
}
