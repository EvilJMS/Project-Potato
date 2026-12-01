using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class CaptureFlagMode : NetworkBehaviour
{
    public static CaptureFlagMode Instance { get; private set; }

    [Header("Configuración de Partida")]
    [SerializeField] private float matchDurationSeconds = 180f;
    [SerializeField] private int winScore = 3;
    [SerializeField] private float respawnDelaySeconds = 3f;

    [Header("Puntos Globales (Leaderboard)")]
    [SerializeField] private int winMatchPoints = 25;

    [Header("Bandera Única")]
    [SerializeField] private FlagEntity flagEntity;

    public bool IsMatchOver => matchEnded.Value;
    public float RemainingTime => remainingTime.Value;
    public int WinningTeam => winningTeam.Value;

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

    private readonly NetworkList<int> teamScores = new();
    private readonly Dictionary<ulong, int> playerTeamMap = new();
    private bool finishingRoutineStarted;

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

        if (!IsServer) return;

        remainingTime.Value = matchDurationSeconds;
        matchEnded.Value = false;
        winningTeam.Value = -1;
        finishingRoutineStarted = false;

        teamScores.Clear();
        teamScores.Add(0);
        teamScores.Add(0);

        AssignTeamsToConnectedPlayers();

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnectedServer;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnectedServer;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnectedServer;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnectedServer;
        }

        if (Instance == this)
        {
            Instance = null;
        }

        base.OnNetworkDespawn();
    }

    private void OnClientConnectedServer(ulong clientId)
    {
        if (!IsServer || matchEnded.Value) return;
        AssignTeamToPlayerServer(clientId);
    }

    private void OnClientDisconnectedServer(ulong clientId)
    {
        if (!IsServer) return;
        playerTeamMap.Remove(clientId);
    }

    private void AssignTeamsToConnectedPlayers()
    {
        if (NetworkManager.Singleton == null) return;

        int idx = 0;
        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            playerTeamMap[clientId] = idx % 2;
            idx++;
        }
    }

    private void AssignTeamToPlayerServer(ulong clientId)
    {
        if (playerTeamMap.ContainsKey(clientId)) return;

        int team0Count = 0;
        int team1Count = 0;
        foreach (int t in playerTeamMap.Values)
        {
            if (t == 0) team0Count++;
            else team1Count++;
        }

        playerTeamMap[clientId] = team0Count <= team1Count ? 0 : 1;
    }

    public int GetPlayerTeam(ulong clientId)
    {
        if (playerTeamMap.TryGetValue(clientId, out int team)) return team;
        return (int)(clientId % 2UL);
    }

    public int GetTeamScore(int teamId)
    {
        if (teamId >= 0 && teamId < teamScores.Count) return teamScores[teamId];
        return 0;
    }

    public void AddTeamScoreServer(int teamId, int delta)
    {
        if (!IsServer || matchEnded.Value) return;
        if (teamId < 0 || teamId >= teamScores.Count) return;

        int next = Mathf.Min(winScore, teamScores[teamId] + delta);
        teamScores[teamId] = next;

        if (next >= winScore)
        {
            DeclareWinnerServer(teamId);
        }
    }

    private void Update()
    {
        if (!IsServer || matchEnded.Value) return;

        remainingTime.Value = Mathf.Max(0f, remainingTime.Value - Time.deltaTime);

        if (remainingTime.Value <= 0f)
        {
            int score0 = GetTeamScore(0);
            int score1 = GetTeamScore(1);

            if (score0 > score1) DeclareWinnerServer(0);
            else if (score1 > score0) DeclareWinnerServer(1);
            else DeclareWinnerServer(-1);
        }
    }

    public void DeclareWinnerServer(int winnerTeamId)
    {
        if (!IsServer || matchEnded.Value) return;

        winningTeam.Value = winnerTeamId;
        matchEnded.Value = true;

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
        if (GameManager.Instance == null || NetworkManager.Singleton == null) return;

        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            if (GetPlayerTeam(clientId) == winnerTeamId)
            {
                GameManager.Instance.AddScore(clientId, winMatchPoints);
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
            GameManager.Instance.OnMinigameFinishedServer();
        }
    }
}