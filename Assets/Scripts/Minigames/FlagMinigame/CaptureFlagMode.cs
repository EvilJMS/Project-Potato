using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement; // <-- Añadido para OnLoadEventCompleted

public class CaptureFlagMode : NetworkBehaviour
{
    public static CaptureFlagMode Instance { get; private set; }

    [Header("Configuración de Partida")]
    [SerializeField] private float matchDurationSeconds = 180f;
    [SerializeField] private int winScore = 3;
    [SerializeField] private float respawnDelaySeconds = 3f;

    [Header("Equipos Dinámicos (Min 2 / Max 4)")]
    [SerializeField] private int minTeams = 2;
    [SerializeField] private int maxTeams = 4;

    [Header("Puntuación Periódica en Base (Opcional)")]
    [SerializeField] private bool scoreWhileHeldInBase = false;
    [SerializeField] private float baseHoldIntervalSeconds = 3f;
    [SerializeField] private int baseHoldPointsPerTick = 1;

    [Header("Puntos Globales (Leaderboard)")]
    [SerializeField] private int winMatchPoints = 25;

    [Header("Bandera Única")]
    [SerializeField] private FlagEntity flagEntity;

    [Header("Debug")]
    [SerializeField] private bool enableDebugLogs = true;

    public bool IsMatchOver => matchEnded.Value;
    public float RemainingTime => remainingTime.Value;
    public int WinningTeam => winningTeam.Value;
    public int ActiveTeamCount => activeTeamCountNet.Value;

    public event Action OnTeamScoresChanged;
    public event Action OnMatchStateChanged;

    private readonly NetworkVariable<float> remainingTime = new(
        180f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<bool> matchEnded = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<int> winningTeam = new(
        -1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<int> activeTeamCountNet = new(
        2,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkList<int> teamScores = new();
    private readonly Dictionary<ulong, int> playerTeamMap = new();
    private bool finishingRoutineStarted;
    private float baseHoldTimer;

    private void LogDebug(string message)
    {
        if (enableDebugLogs)
        {
            Debug.Log($"[CaptureFlagMode][Server:{IsServer}] {message}");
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
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        Instance = this;

        teamScores.OnListChanged += HandleTeamScoresListChanged;
        activeTeamCountNet.OnValueChanged += HandleActiveTeamCountChanged;
        remainingTime.OnValueChanged += HandleRemainingTimeChanged;

        if (!IsServer) return;

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnectedServer;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnectedServer;

            if (NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += OnSceneLoadedServer;
            }
        }

        StartMatchServer();
    }

    public override void OnNetworkDespawn()
    {
        teamScores.OnListChanged -= HandleTeamScoresListChanged;
        activeTeamCountNet.OnValueChanged -= HandleActiveTeamCountChanged;
        remainingTime.OnValueChanged -= HandleRemainingTimeChanged;

        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnectedServer;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnectedServer;

            if (NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= OnSceneLoadedServer;
            }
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
        if (!IsServer) return;
        StartMatchServer();
    }

    public void StartMatchServer()
    {
        if (!IsServer) return;

        remainingTime.Value = matchDurationSeconds;
        matchEnded.Value = false;
        winningTeam.Value = -1;
        finishingRoutineStarted = false;
        baseHoldTimer = 0f;

        RebuildTeamsForConnectedPlayersServer();

        // Lanzar la intro localizada con winScore ({0}) y eliminaciones ({1})
        if (MinigameIntroOverlay.Instance != null)
        {
            int elimCount = GameManager.Instance != null ? GameManager.Instance.EliminationsTargetThisRound : 0;

            if (elimCount > 0)
            {
                MinigameIntroOverlay.Instance.StartIntroCountdownServer(
                    "ctf_title",
                    "ctf_desc_elim",
                    -1f,
                    winScore,
                    elimCount
                );
            }
            else
            {
                MinigameIntroOverlay.Instance.StartIntroCountdownServer(
                    "ctf_title",
                    "ctf_desc",
                    -1f,
                    winScore
                );
            }
        }
    }

    private void HandleTeamScoresListChanged(NetworkListEvent<int> changeEvent)
    {
        LogDebug($"[SCORE-SYNC] teamScores evento={changeEvent.Type}, equipo={changeEvent.Index}, nuevoValor={changeEvent.Value}");
        OnTeamScoresChanged?.Invoke();
        OnMatchStateChanged?.Invoke();
    }

    private void HandleActiveTeamCountChanged(int previousValue, int newValue)
    {
        LogDebug($"Equipos activos cambiados: {previousValue} -> {newValue}");
        OnMatchStateChanged?.Invoke();
    }

    private void HandleRemainingTimeChanged(float previousValue, float newValue)
    {
        OnMatchStateChanged?.Invoke();
    }

    private void OnClientConnectedServer(ulong clientId)
    {
        if (!IsServer || matchEnded.Value) return;
        LogDebug($"Cliente conectado: {clientId}. Recalculando equipos...");
        RebuildTeamsForConnectedPlayersServer();
    }

    private void OnClientDisconnectedServer(ulong clientId)
    {
        if (!IsServer) return;
        playerTeamMap.Remove(clientId);
        LogDebug($"Cliente desconectado: {clientId}");
    }

    private int CalculateTeamCount(int playerCount)
    {
        int clampedMin = Mathf.Clamp(minTeams, 2, 4);
        int clampedMax = Mathf.Clamp(maxTeams, clampedMin, 4);

        int desired = playerCount >= 4 ? Mathf.Min(clampedMax, playerCount) : clampedMin;
        return Mathf.Clamp(desired, clampedMin, clampedMax);
    }

    private void RebuildTeamsForConnectedPlayersServer()
    {
        if (NetworkManager.Singleton == null) return;

        List<ulong> connectedIds = new List<ulong>(NetworkManager.Singleton.ConnectedClientsIds);
        int teamCount = CalculateTeamCount(connectedIds.Count);
        activeTeamCountNet.Value = teamCount;

        List<int> previousScores = new List<int>(teamScores.Count);
        for (int i = 0; i < teamScores.Count; i++)
        {
            previousScores.Add(teamScores[i]);
        }

        teamScores.Clear();
        for (int t = 0; t < teamCount; t++)
        {
            teamScores.Add(t < previousScores.Count ? previousScores[t] : 0);
        }

        int[] countsPerTeam = new int[teamCount];
        playerTeamMap.Clear();

        for (int i = 0; i < connectedIds.Count; i++)
        {
            ulong clientId = connectedIds[i];

            int bestTeam = 0;
            for (int t = 1; t < teamCount; t++)
            {
                if (countsPerTeam[t] < countsPerTeam[bestTeam])
                {
                    bestTeam = t;
                }
            }

            playerTeamMap[clientId] = bestTeam;
            countsPerTeam[bestTeam]++;
            LogDebug($"Jugador {clientId} asignado al Equipo {bestTeam} (Total jugadores={connectedIds.Count}, Equipos activos={teamCount})");
        }
    }

    public int GetPlayerTeam(ulong clientId)
    {
        if (playerTeamMap.TryGetValue(clientId, out int team)) return team;
        int teamCount = Mathf.Max(2, activeTeamCountNet.Value);
        return (int)(clientId % (ulong)teamCount);
    }

    public int GetTeamScore(int teamId)
    {
        if (teamId >= 0 && teamId < teamScores.Count) return teamScores[teamId];
        return 0;
    }

    public void AddTeamScoreServer(int teamId, int delta)
    {
        LogDebug($"[SCORE-CHECK] Intentando sumar +{delta} al Equipo {teamId} (matchEnded={matchEnded.Value}, scoresCount={teamScores.Count})");

        if (!IsServer)
        {
            LogDebug($"[SCORE-REJECT] Ignorado porque NO es servidor (teamId={teamId}, delta={delta})");
            return;
        }

        if (matchEnded.Value)
        {
            LogDebug($"[SCORE-REJECT] Ignorado porque la partida ya terminó (teamId={teamId})");
            return;
        }

        if (teamId < 0 || teamId >= teamScores.Count)
        {
            LogDebug($"[SCORE-REJECT] teamId fuera de rango: {teamId} (teamScores.Count={teamScores.Count})");
            return;
        }

        int previousScore = teamScores[teamId];
        int next = Mathf.Min(winScore, previousScore + delta);
        teamScores[teamId] = next;
        LogDebug($"[SCORE-OK] ¡PUNTO SUMADO! Equipo {teamId}: {previousScore} -> {next}/{winScore} (delta=+{delta})");
        if (next >= winScore)
        {
            LogDebug($"[SCORE-WIN] Equipo {teamId} alcanzó winScore ({next}/{winScore}). Declarando ganador...");
            DeclareWinnerServer(teamId);
        }
    }
    private bool IsIntroOrCountdownActive()
    {
        return MinigameIntroOverlay.Instance != null && MinigameIntroOverlay.Instance.IsCountdownActive;
    }
    private void Update()
    {
        if (!IsServer || matchEnded.Value) return;
        if (IsIntroOrCountdownActive()) return;
        remainingTime.Value = Mathf.Max(0f, remainingTime.Value - Time.deltaTime);
        if (scoreWhileHeldInBase)
        {
            if (flagEntity == null)
            {
                if (enableDebugLogs && Time.frameCount % 180 == 0)
                    Debug.LogWarning("[CaptureFlagMode] scoreWhileHeldInBase activo pero flagEntity es NULL.");
                baseHoldTimer = 0f;
            }
            else if (flagEntity.State == FlagState.AtBase && flagEntity.OccupyingTeamId >= 0)
            {
                baseHoldTimer += Time.deltaTime;
                if (enableDebugLogs && Time.frameCount % 60 == 0)
                {
                    Debug.Log($"[CaptureFlagMode][TICK-WAIT] Equipo={flagEntity.OccupyingTeamId}, timer={baseHoldTimer:F2}/{baseHoldIntervalSeconds:F2}");
                }
                if (baseHoldTimer >= baseHoldIntervalSeconds)
                {
                    baseHoldTimer = 0f;
                    LogDebug($"[SCORE-TICK] Tick de base: bandera en base del Equipo {flagEntity.OccupyingTeamId}, sumando +{baseHoldPointsPerTick}");
                    AddTeamScoreServer(flagEntity.OccupyingTeamId, baseHoldPointsPerTick);
                }
            }
            else
            {
                if (enableDebugLogs && Time.frameCount % 180 == 0)
                {
                    Debug.Log($"[CaptureFlagMode][TICK-IDLE] State={flagEntity.State}, OccupyingTeamId={flagEntity.OccupyingTeamId}");
                }
                baseHoldTimer = 0f;
            }
        }
        else
        {
            baseHoldTimer = 0f;
        }
        if (remainingTime.Value <= 0f)
        {
            int bestTeam = -1;
            int bestScore = -1;
            bool tie = false;
            for (int t = 0; t < teamScores.Count; t++)
            {
                int s = teamScores[t];
                if (s > bestScore)
                {
                    bestScore = s;
                    bestTeam = t;
                    tie = false;
                }
                else if (s == bestScore && bestScore >= 0)
                {
                    tie = true;
                }
            }
            LogDebug($"Tiempo agotado. Mejor puntuación={bestScore}, equipo={bestTeam}, empate={tie}");
            DeclareWinnerServer(tie ? -1 : bestTeam);
        }
    }
    public void DeclareWinnerServer(int winnerTeamId)
    {
        if (!IsServer || matchEnded.Value) return;
        winningTeam.Value = winnerTeamId;
        matchEnded.Value = true;
        LogDebug($"Ganador declarado: Equipo {winnerTeamId}");
        if (winnerTeamId >= 0)
        {
            AwardPointsToWinningTeamServer(winnerTeamId);
        }
        if (!finishingRoutineStarted)
        {
            finishingRoutineStarted = true;
            StartCoroutine(FinishMinigameRoutine());
        }
    }
    private void AwardPointsToWinningTeamServer(int winnerTeamId)
    {
        if (GameManager.Instance == null || NetworkManager.Singleton == null)
        {
            LogDebug($"[GLOBAL-SCORE] No se pudo otorgar puntos globales: GameManager={GameManager.Instance != null}, NetMgr={NetworkManager.Singleton != null}");
            return;
        }
        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            if (GetPlayerTeam(clientId) == winnerTeamId)
            {
                LogDebug($"[GLOBAL-SCORE] Sumando {winMatchPoints} puntos globales a cliente {clientId} (Equipo {winnerTeamId})");
                //GameManager.Instance.AddScore(clientId, winMatchPoints);
            }
        }
    }
    public void SchedulePlayerRespawnServer(PlayerController player)
    {
        if (!IsServer || player == null) return;
        StartCoroutine(RespawnPlayerAfterDelayRoutine(player, respawnDelaySeconds));
    }
    private IEnumerator RespawnPlayerAfterDelayRoutine(PlayerController player, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (player != null && player.IsSpawned)
        {
            player.RespawnFromLavaServer();
        }
    }
    private IEnumerator FinishMinigameRoutine()
    {
        yield return new WaitForSeconds(3.5f);
        if (GameManager.Instance != null)
        {
            LogDebug("Finalizando minijuego en GameManager...");
            GameManager.Instance.OnMinigameFinishedServer();
        }
    }
}