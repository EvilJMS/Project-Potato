using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class HexagoniaMode : NetworkBehaviour
{
    public static HexagoniaMode Instance { get; private set; }

    [Header("Configuración de Partida")]
    [SerializeField] private int winnerPoints = 100;
    [SerializeField] private float endRoundDelay = 3f;

    [Header("Plataformas de Salida y Cuenta Atrás")]
    [SerializeField] private StartCountdownPlatform[] startPlatforms;
    [SerializeField] private float startCountdownDuration = 3f;
    [SerializeField] private float introSpawnGraceSeconds = 0.5f;

    public float StartCountdownDuration => startCountdownDuration;

    private readonly NetworkVariable<bool> isCountdownActive = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<int> aliveCountNet = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<double> countdownEndServerTime = new(
        0.0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private HexTile[] allTiles;
    private readonly HashSet<ulong> alivePlayers = new HashSet<ulong>();
    private bool isMatchOver;
    private ulong winnerClientId = ulong.MaxValue;

    public bool IsMatchOver => isMatchOver;
    public bool IsCountdownActive => isCountdownActive.Value;
    public int AliveCount => aliveCountNet.Value;

    public double RemainingCountdownTime
    {
        get
        {
            if (!isCountdownActive.Value || NetworkManager.Singleton == null) return 0.0;
            return System.Math.Max(0.0, countdownEndServerTime.Value - NetworkManager.Singleton.ServerTime.Time);
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        IndexAllTiles();
    }

    private void IndexAllTiles()
    {
        HexTile[] found = FindObjectsByType<HexTile>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        System.Array.Sort(found, (a, b) =>
        {
            int cmpY = a.transform.position.y.CompareTo(b.transform.position.y);
            if (cmpY != 0) return cmpY;
            int cmpX = a.transform.position.x.CompareTo(b.transform.position.x);
            if (cmpX != 0) return cmpX;
            return a.transform.position.z.CompareTo(b.transform.position.z);
        });

        allTiles = found;
        for (int i = 0; i < allTiles.Length; i++)
        {
            allTiles[i].InitializeIndex(i);
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            alivePlayers.Clear();
            isMatchOver = false;
            winnerClientId = ulong.MaxValue;
            isCountdownActive.Value = false;
            countdownEndServerTime.Value = 0.0;

            if (NetworkManager.Singleton != null)
            {
                foreach (var kvp in NetworkManager.Singleton.ConnectedClients)
                {
                    if (GameManager.Instance != null && GameManager.Instance.IsPlayerEliminated(kvp.Key))
                        continue;

                    alivePlayers.Add(kvp.Key);
                }

                NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnectedServer;
            }

            aliveCountNet.Value = alivePlayers.Count;
            StartCoroutine(SetupRoundServerRoutine());
        }
    }

    private IEnumerator SetupRoundServerRoutine()
    {
        yield return null;

        if (NetworkManager.Singleton != null)
        {
            alivePlayers.Clear();
            foreach (var kvp in NetworkManager.Singleton.ConnectedClients)
            {
                if (GameManager.Instance != null && GameManager.Instance.IsPlayerEliminated(kvp.Key))
                    continue;

                alivePlayers.Add(kvp.Key);
            }
        }

        aliveCountNet.Value = alivePlayers.Count;
        int playerCount = alivePlayers.Count;
        SetupStartPlatformsClientRpc(playerCount);

        if (NetworkManager.Singleton != null && startPlatforms != null && startPlatforms.Length > 0)
        {
            int index = 0;
            foreach (var kvp in NetworkManager.Singleton.ConnectedClients)
            {
                if (GameManager.Instance != null && GameManager.Instance.IsPlayerEliminated(kvp.Key))
                    continue;

                if (kvp.Value.PlayerObject != null)
                {
                    PlayerController pc = kvp.Value.PlayerObject.GetComponent<PlayerController>();
                    if (pc != null)
                    {
                        int platformIdx = index % startPlatforms.Length;
                        Vector3 spawnPos = startPlatforms[platformIdx].SpawnPosition;
                        TeleportPlayerServer(pc, spawnPos);
                        index++;
                    }
                }
            }
        }

        // 1) Esperar a que spawnee (si aplica) y termine la cuenta atrás de la intro
        // 1) Esperar a que spawnee (si aplica) y termine la cuenta atrás de la intro
        float graceTimer = 0f;
        while (MinigameIntroOverlay.Instance == null && graceTimer < introSpawnGraceSeconds)
        {
            graceTimer += Time.deltaTime;
            yield return null;
        }

        // Iniciar la intro localizada con las claves de la imagen
        if (MinigameIntroOverlay.Instance != null)
        {
            int elimCount = GameManager.Instance != null ? GameManager.Instance.EliminationsTargetThisRound : 0;

            if (elimCount > 0)
            {
                // Pasa elimCount como {0} por si hex_desc_elim usa Smart String
                MinigameIntroOverlay.Instance.StartIntroCountdownServer(
                    "hex_title",
                    "hex_desc_elim",
                    -1f,
                    elimCount
                );
            }
            else
            {
                MinigameIntroOverlay.Instance.StartIntroCountdownServer(
                    "hex_title",
                    "hex_desc"
                );
            }
        }

        while (MinigameIntroOverlay.Instance != null && MinigameIntroOverlay.Instance.IsCountdownActive)
        {
            yield return null;
        }

        // 2) Cuenta atrás única: arranca el HUD y las plataformas a la vez
        double endTime = NetworkManager.Singleton != null
            ? NetworkManager.Singleton.ServerTime.Time + startCountdownDuration
            : Time.time + startCountdownDuration;

        countdownEndServerTime.Value = endTime;
        isCountdownActive.Value = true;

        StartPlatformCountdownClientRpc(playerCount, startCountdownDuration);

        while (NetworkManager.Singleton != null && NetworkManager.Singleton.ServerTime.Time < endTime)
        {
            yield return null;
        }

        isCountdownActive.Value = false;
    }

    private void TeleportPlayerServer(PlayerController pc, Vector3 targetPos)
    {
        CharacterController cc = pc.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        pc.transform.position = targetPos;

        Rigidbody rb = pc.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (cc != null) cc.enabled = true;
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void SetupStartPlatformsClientRpc(int activeCount)
    {
        if (startPlatforms == null) return;

        for (int i = 0; i < startPlatforms.Length; i++)
        {
            if (startPlatforms[i] != null)
            {
                startPlatforms[i].SetPlatformActiveLocal(i < activeCount);
            }
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void StartPlatformCountdownClientRpc(int activeCount, float duration)
    {
        if (startPlatforms == null) return;

        int limit = Mathf.Min(activeCount, startPlatforms.Length);
        for (int i = 0; i < limit; i++)
        {
            if (startPlatforms[i] != null)
            {
                startPlatforms[i].StartCountdownLocal(duration);
            }
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnectedServer;
        }

        if (Instance == this)
        {
            Instance = null;
        }

        base.OnNetworkDespawn();
    }

    private void OnClientDisconnectedServer(ulong clientId)
    {
        if (!IsServer || isMatchOver) return;

        if (alivePlayers.Remove(clientId))
        {
            aliveCountNet.Value = alivePlayers.Count;

            if (GameManager.Instance != null)
            {
                PlayerController disconnectedPlayer = FindPlayerByClientId(clientId);
                if (disconnectedPlayer != null)
                {
                    GameManager.Instance.RegisterPlayerEliminatedServer(disconnectedPlayer);
                }
            }

            CheckWinConditionServer();
        }
    }

    private PlayerController FindPlayerByClientId(ulong clientId)
    {
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController p in players)
        {
            if (p != null && p.IsSpawned && p.OwnerClientId == clientId)
            {
                return p;
            }
        }
        return null;
    }

    public void NotifyTileSteppedServer(int tileIndex, PlayerController player = null)
    {
        if (!IsServer || isMatchOver || isCountdownActive.Value) return;
        if (allTiles == null || tileIndex < 0 || tileIndex >= allTiles.Length) return;

        HexTile tile = allTiles[tileIndex];
        if (tile == null || tile.IsBroken) return;
        if (!player.hasPlatformImmunityNet.Value) { TriggerTileBreakClientRpc(tileIndex); }
        //TriggerTileBreakClientRpc(tileIndex);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void TriggerTileBreakClientRpc(int tileIndex)
    {
        if (allTiles == null || tileIndex < 0 || tileIndex >= allTiles.Length) return;
        allTiles[tileIndex].StartBreakSequenceLocal();
    }

    public void EliminatePlayerServer(PlayerController player)
    {
        if (!IsServer || isMatchOver || player == null) return;

        ulong clientId = player.OwnerClientId;
        bool removed = alivePlayers.Remove(clientId);
        Debug.Log($"[Hexagonia] Caída de clientId={clientId}, removed={removed}, vivos restantes={alivePlayers.Count}");

        if (!removed) return;

        aliveCountNet.Value = alivePlayers.Count;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RegisterPlayerEliminatedServer(player);
        }

        player.KillByLavaAndRespawnServer();
        CancelInvoke(nameof(FinishMinigameServer));

        CheckWinConditionServer();
    }

    private void CheckWinConditionServer()
    {
        if (!IsServer || isMatchOver) return;

        if (alivePlayers.Count <= 1)
        {
            isMatchOver = true;
            winnerClientId = ulong.MaxValue;

            foreach (ulong lastId in alivePlayers)
            {
                winnerClientId = lastId;
                break;
            }

            if (winnerClientId != ulong.MaxValue && GameManager.Instance != null)
            {
                //GameManager.Instance.AddScore(winnerClientId, winnerPoints);
            }

            AnnounceWinnerClientRpc(winnerClientId);
            Invoke(nameof(FinishMinigameServer), endRoundDelay);
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void AnnounceWinnerClientRpc(ulong winnerId)
    {
        Debug.Log(winnerId == ulong.MaxValue
            ? "¡Empate! Todos cayeron a la lava."
            : $"¡Jugador {winnerId} gana Hexagonia!");
        if (HexagoniaHUD.Instance != null) HexagoniaHUD.Instance.ShowMatchResult(winnerId);
    }

    private void FinishMinigameServer()
    {
        if (!IsServer) return;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnMinigameFinishedServer();
        }
    }
}
