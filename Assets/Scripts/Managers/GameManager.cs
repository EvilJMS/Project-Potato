using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Escenas del Juego")]
    public string[] minigameScenes;
    [SerializeField] private string menuSceneName = "MainMenu";
    [SerializeField] private string lobbySceneName = "Lobby";
    [SerializeField] private string winnerSceneName = "WinnerScreen";

    [Header("Rondas")]
    [SerializeField] private bool scaleRoundsByPlayerCount = true;
    [SerializeField] private int defaultMaxRounds = 3;
    [SerializeField] private int maxRoundsCap = 8;

    [Header("Eliminación por Jugadores y Rondas Restantes")]
    [SerializeField] private bool enableRoundEliminations = true;
    [SerializeField] private int targetFinalistsInLastRound = 2; // 2 = 1v1 en la última ronda
    [SerializeField] private Vector3 spectatorOffset = new Vector3(0f, 18f, 0f);

    [Header("Puntos por Posición Final")]
    [SerializeField] private int[] pointsByPlacement = { 100, 75, 50, 35, 25, 15, 10, 5 }; // Índice 0 = 1º puesto
    [SerializeField] private int fallbackParticipationPoints = 5; // Puntos mínimos si hay más jugadores que puestos en el array

    // Guarda los clientId en el orden en que fueron eliminados (el primero de la lista es el peor puesto)
    private readonly List<ulong> eliminationOrder = new();

    public readonly NetworkVariable<int> maxRounds = new(
        1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<int> currentRound = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<int> alivePlayersCount = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<int> eliminationsTargetThisRound = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<ulong> winnerClientIdNet = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public ulong WinnerClientId => winnerClientIdNet.Value;

    [Serializable]
    public struct PlayerScoreData : INetworkSerializable, IEquatable<PlayerScoreData>
    {
        public ulong clientId;
        public FixedString32Bytes playerName;
        public int score;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref clientId);
            serializer.SerializeValue(ref playerName);
            serializer.SerializeValue(ref score);
        }

        public bool Equals(PlayerScoreData other)
        {
            return clientId == other.clientId &&
                   score == other.score &&
                   playerName == other.playerName;
        }
    }

    public NetworkList<PlayerScoreData> leaderboard;

    private readonly List<string> shuffledMinigameQueue = new();
    private readonly HashSet<ulong> aliveClientIds = new();
    private readonly HashSet<ulong> eliminatedClientIds = new();
    private int eliminationsDoneThisRound = 0;

    public int RemainingRoundsCount => Mathf.Max(0, maxRounds.Value - currentRound.Value);
    public int EliminationsTargetThisRound => eliminationsTargetThisRound.Value;
    public int EliminationsRemainingThisRound => Mathf.Max(0, eliminationsTargetThisRound.Value - eliminationsDoneThisRound);

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            leaderboard = new NetworkList<PlayerScoreData>();
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnectLocal;
        }

        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnServerClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnServerClientDisconnected;

            if (NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += OnNetworkSceneLoadedServer;
            }

            foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
            {
                EnsurePlayerInLeaderboard(client.ClientId);
            }
        }
    }

    public override void OnNetworkDespawn()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnectLocal;
            NetworkManager.Singleton.OnClientConnectedCallback -= OnServerClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnServerClientDisconnected;

            if (NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= OnNetworkSceneLoadedServer;
            }
        }

        base.OnNetworkDespawn();
    }

    private void OnClientDisconnectLocal(ulong clientId)
    {
        if (NetworkManager.Singleton == null) return;

        if (clientId == 0 || clientId == NetworkManager.Singleton.LocalClientId)
        {
            Debug.Log("Se perdió la conexión con el servidor o el host cerró la partida. Volviendo al menú...");
            ExecuteReturnToMenu();
        }
    }

    private void OnServerClientConnected(ulong clientId)
    {
        if (!IsServer) return;
        EnsurePlayerInLeaderboard(clientId);

        if (currentRound.Value > 0 && !eliminatedClientIds.Contains(clientId))
        {
            aliveClientIds.Add(clientId);
            alivePlayersCount.Value = aliveClientIds.Count;
        }
    }

    private void OnServerClientDisconnected(ulong clientId)
    {
        if (!IsServer) return;

        for (int i = 0; i < leaderboard.Count; i++)
        {
            if (leaderboard[i].clientId == clientId)
            {
                leaderboard.RemoveAt(i);
                break;
            }
        }

        aliveClientIds.Remove(clientId);
        eliminatedClientIds.Remove(clientId);
        alivePlayersCount.Value = aliveClientIds.Count;
    }

    private void OnNetworkSceneLoadedServer(
        string sceneName,
        LoadSceneMode loadSceneMode,
        List<ulong> clientsCompleted,
        List<ulong> clientsTimedOut)
    {
        if (!IsServer) return;

        if (sceneName == lobbySceneName || sceneName == menuSceneName)
        {
            ResetEliminationTrackingServer();
            return;
        }

        if (sceneName == winnerSceneName)
        {
            return;
        }

        if (enableRoundEliminations && currentRound.Value > 0)
        {
            CalculateEliminationQuotaForCurrentRoundServer();
            ApplyEliminatedStateToDeadPlayersServer();
        }
    }

    private void EnsurePlayerInLeaderboard(ulong clientId)
    {
        for (int i = 0; i < leaderboard.Count; i++)
        {
            if (leaderboard[i].clientId == clientId) return;
        }

        leaderboard.Add(new PlayerScoreData
        {
            clientId = clientId,
            playerName = $"Player {clientId}",
            score = 0
        });
    }

    public void AddScore(ulong clientId, int points)
    {
        if (!IsServer) return;

        for (int i = 0; i < leaderboard.Count; i++)
        {
            if (leaderboard[i].clientId == clientId)
            {
                PlayerScoreData data = leaderboard[i];
                data.score += points;
                leaderboard[i] = data;
                break;
            }
        }
    }

    public int GetScore(ulong clientId)
    {
        if (leaderboard == null) return 0;

        for (int i = 0; i < leaderboard.Count; i++)
        {
            if (leaderboard[i].clientId == clientId)
            {
                return leaderboard[i].score;
            }
        }

        return 0;
    }

    public string GetPlayerName(ulong clientId)
    {
        if (leaderboard != null)
        {
            for (int i = 0; i < leaderboard.Count; i++)
            {
                if (leaderboard[i].clientId == clientId)
                {
                    return leaderboard[i].playerName.ToString();
                }
            }
        }

        return $"Player {clientId}";
    }

    private int CalculateRoundsForPlayerCount(int playerCount)
    {
        if (!scaleRoundsByPlayerCount)
        {
            return Mathf.Max(1, defaultMaxRounds);
        }

        int rounds = playerCount - 1;
        return Mathf.Clamp(rounds, 1, maxRoundsCap);
    }

    private void BuildShuffledMinigameQueue()
    {
        shuffledMinigameQueue.Clear();
        HashSet<string> uniqueScenes = new();

        if (minigameScenes != null)
        {
            for (int i = 0; i < minigameScenes.Length; i++)
            {
                string scene = minigameScenes[i]?.Trim();
                if (!string.IsNullOrEmpty(scene) && uniqueScenes.Add(scene))
                {
                    shuffledMinigameQueue.Add(scene);
                }
            }
        }

        for (int i = shuffledMinigameQueue.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (shuffledMinigameQueue[i], shuffledMinigameQueue[j]) = (shuffledMinigameQueue[j], shuffledMinigameQueue[i]);
        }
    }

    private void InitializeAlivePlayersForMatchServer()
    {
        aliveClientIds.Clear();
        eliminatedClientIds.Clear();
        eliminationOrder.Clear(); // <-- Limpiamos el historial al empezar partida
        eliminationsDoneThisRound = 0;

        if (NetworkManager.Singleton != null)
        {
            foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
            {
                aliveClientIds.Add(client.ClientId);
            }
        }

        if (aliveClientIds.Count == 0)
        {
            PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
            foreach (PlayerController p in players)
            {
                if (p != null && p.IsSpawned)
                {
                    aliveClientIds.Add(p.OwnerClientId);
                }
            }
        }

        alivePlayersCount.Value = aliveClientIds.Count;
    }

    private void CalculateEliminationQuotaForCurrentRoundServer()
    {
        eliminationsDoneThisRound = 0;

        int alive = aliveClientIds.Count;
        int roundsLeftIncludingCurrent = Mathf.Max(1, maxRounds.Value - currentRound.Value + 1);

        if (alive <= 1)
        {
            eliminationsTargetThisRound.Value = 0;
            return;
        }

        if (roundsLeftIncludingCurrent <= 1)
        {
            // Última ronda: deja 1 ganador vivo
            eliminationsTargetThisRound.Value = alive - 1;
            return;
        }

        int desiredFinalists = Mathf.Clamp(targetFinalistsInLastRound, 1, alive);
        float fractionRemaining = (float)(roundsLeftIncludingCurrent - 1) / roundsLeftIncludingCurrent;
        int targetSurvivorsAfterRound = Mathf.Max(desiredFinalists, Mathf.RoundToInt(alive * fractionRemaining));
        targetSurvivorsAfterRound = Mathf.Clamp(targetSurvivorsAfterRound, desiredFinalists, alive);

        int toEliminate = Mathf.Max(0, alive - targetSurvivorsAfterRound);
        eliminationsTargetThisRound.Value = Mathf.Min(toEliminate, alive - 1);
    }

    public bool IsPlayerEliminated(ulong clientId)
    {
        return enableRoundEliminations && eliminatedClientIds.Contains(clientId);
    }

    public bool RegisterPlayerEliminatedServer(PlayerController player)
    {
        if (!IsServer || !enableRoundEliminations || player == null) return false;

        ulong id = player.OwnerClientId;
        if (!aliveClientIds.Remove(id))
        {
            return HasReachedRoundEliminationQuota();
        }

        eliminatedClientIds.Add(id);
        eliminationOrder.Add(id); // <-- Guardamos el orden exacto en que fue eliminado
        eliminationsDoneThisRound++;
        alivePlayersCount.Value = aliveClientIds.Count;

        MovePlayerToSpectatorServer(player);
        return HasReachedRoundEliminationQuota();
    }

    public void EnforceRemainingEliminationsServer(List<ulong> priorityLosers = null)
    {
        if (!IsServer || !enableRoundEliminations) return;

        int needed = EliminationsRemainingThisRound;
        if (needed <= 0 || aliveClientIds.Count <= 1) return;

        if (priorityLosers != null)
        {
            for (int i = 0; i < priorityLosers.Count && needed > 0 && aliveClientIds.Count > 1; i++)
            {
                ulong id = priorityLosers[i];
                if (aliveClientIds.Contains(id))
                {
                    PlayerController p = FindPlayerByClientId(id);
                    if (p != null)
                    {
                        RegisterPlayerEliminatedServer(p);
                        needed--;
                    }
                }
            }
        }

        List<ulong> candidates = new List<ulong>(aliveClientIds);
        while (needed > 0 && candidates.Count > 1)
        {
            int idx = UnityEngine.Random.Range(0, candidates.Count);
            ulong victimId = candidates[idx];
            candidates.RemoveAt(idx);

            PlayerController victim = FindPlayerByClientId(victimId);
            if (victim != null)
            {
                RegisterPlayerEliminatedServer(victim);
                needed--;
            }
        }
    }

    public bool HasReachedRoundEliminationQuota()
    {
        return aliveClientIds.Count <= 1 || eliminationsDoneThisRound >= eliminationsTargetThisRound.Value;
    }

    private void ApplyEliminatedStateToDeadPlayersServer()
    {
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController p in players)
        {
            if (p != null && p.IsSpawned && eliminatedClientIds.Contains(p.OwnerClientId))
            {
                MovePlayerToSpectatorServer(p);
            }
        }
    }

    private void MovePlayerToSpectatorServer(PlayerController player)
    {
        if (player == null) return;
        player.TeleportToServer(player.transform.position + spectatorOffset, player.transform.rotation);
    }

    private void ResetEliminationTrackingServer()
    {
        aliveClientIds.Clear();
        eliminatedClientIds.Clear();
        eliminationOrder.Clear(); // <-- Limpiamos también al volver al lobby
        eliminationsDoneThisRound = 0;
        alivePlayersCount.Value = 0;
        eliminationsTargetThisRound.Value = 0;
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

    public void ResetAllReadyStatesServer()
    {
        if (!IsServer) return;

        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController player in players)
        {
            player.isReady.Value = false;
        }
    }

    public void ReturnToMenuByButton()
    {
        ExecuteReturnToMenu();
    }

    public void ExecuteReturnToMenu()
    {
        if (NetworkManager.Singleton != null)
        {
            if (NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }

            if (NetworkManager.Singleton.gameObject != null)
            {
                Destroy(NetworkManager.Singleton.gameObject);
            }
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(menuSceneName);
    }

    public void ReturnAllClientsToMenuServer()
    {
        if (!IsServer) return;
        ReturnToMenuClientRpc();
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ReturnToMenuClientRpc()
    {
        ExecuteReturnToMenu();
    }

    public void LoadSceneServer(string sceneName)
    {
        if (!IsServer || NetworkManager.Singleton == null || NetworkManager.Singleton.SceneManager == null)
            return;

        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogError("El nombre de escena está vacío.");
            return;
        }

        NetworkManager.Singleton.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }

    public void LoadRandomMinigame()
    {
        if (!IsServer) return;

        if (minigameScenes == null || minigameScenes.Length == 0)
        {
            Debug.LogError("No hay escenas de minijuegos configuradas en minigameScenes.");
            return;
        }

        if (currentRound.Value == 0 && NetworkManager.Singleton != null)
        {
            int connectedCount = NetworkManager.Singleton.ConnectedClients.Count;
            maxRounds.Value = CalculateRoundsForPlayerCount(connectedCount);
            BuildShuffledMinigameQueue();
            InitializeAlivePlayersForMatchServer();
            Debug.Log($"Jugadores conectados: {connectedCount} -> Rondas configuradas: {maxRounds.Value}");
        }

        if (shuffledMinigameQueue.Count == 0)
        {
            BuildShuffledMinigameQueue();
        }

        if (shuffledMinigameQueue.Count == 0)
        {
            Debug.LogError("No hay escenas válidas en minigameScenes tras filtrar vacíos/duplicados.");
            return;
        }

        currentRound.Value += 1;

        int randomIndex = UnityEngine.Random.Range(0, shuffledMinigameQueue.Count);
        string selectedScene = shuffledMinigameQueue[randomIndex];
        shuffledMinigameQueue.RemoveAt(randomIndex);

        if (enableRoundEliminations)
        {
            CalculateEliminationQuotaForCurrentRoundServer();
        }

        Debug.Log($"Ronda {currentRound.Value}/{maxRounds.Value} -> Cargando minijuego: {selectedScene} (Eliminaciones objetivo: {eliminationsTargetThisRound.Value})");
        LoadSceneServer(selectedScene);
    }

    public void OnMinigameFinishedServer()
    {
        Debug.Log("Acaba el juego");
        if (!IsServer) return;

        if (enableRoundEliminations && aliveClientIds.Count <= 1)
        {
            Debug.Log("No quedan jugadores vivos o solo queda uno. Se termina la partida.");
            GoToWinnerSceneServer();
            return;
        }

        if (currentRound.Value >= maxRounds.Value)
        {
            GoToWinnerSceneServer();
        }
        else
        {
            LoadRandomMinigame();
        }
    }

    public void GoToWinnerSceneServer()
    {
        if (!IsServer) return;

        ulong winnerId = ResolveWinnerClientIdServer();
        winnerClientIdNet.Value = winnerId;

        // Calculamos posiciones finales y damos los puntos correspondientes
        AwardPointsByFinalPlacementServer(winnerId);

        currentRound.Value = 0;
        shuffledMinigameQueue.Clear();

        if (!string.IsNullOrEmpty(winnerSceneName))
        {
            LoadSceneServer(winnerSceneName);
        }
        else
        {
            ReturnToLobby();
        }
    }
    private void AwardPointsByFinalPlacementServer(ulong winnerId)
    {
        // Construimos la lista completa desde el 1º puesto hasta el último
        List<ulong> finalRanking = new();

        // 1. El ganador va primero (Posición 1)
        if (winnerId != 0 || aliveClientIds.Contains(0))
        {
            finalRanking.Add(winnerId);
        }

        // 2. Añadimos al resto en orden inverso (el último en ser eliminado queda 2º, etc.)
        for (int i = eliminationOrder.Count - 1; i >= 0; i--)
        {
            ulong id = eliminationOrder[i];
            if (!finalRanking.Contains(id))
            {
                finalRanking.Add(id);
            }
        }

        // 3. Repartimos los puntos según su índice (0 = 1º, 1 = 2º, 2 = 3º...)
        for (int placeIndex = 0; placeIndex < finalRanking.Count; placeIndex++)
        {
            ulong clientId = finalRanking[placeIndex];
            int pointsToAward = placeIndex < pointsByPlacement.Length
                ? pointsByPlacement[placeIndex]
                : fallbackParticipationPoints;

            AddScore(clientId, pointsToAward);
            Debug.Log($"Posición #{placeIndex + 1}: {GetPlayerName(clientId)} recibe +{pointsToAward} pts.");
        }
    }

    private ulong ResolveWinnerClientIdServer()
    {
        // Quien quede vivo al final de las rondas (o el último jugador vivo restante)
        foreach (ulong aliveId in aliveClientIds)
        {
            return aliveId;
        }

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClientsIds.Count > 0)
        {
            return NetworkManager.Singleton.ConnectedClientsIds[0];
        }

        return 0;
    }

    public void ReturnToLobby()
    {
        if (!IsServer) return;

        currentRound.Value = 0;
        shuffledMinigameQueue.Clear();
        ResetEliminationTrackingServer();
        ResetAllReadyStatesServer();
        Debug.Log(lobbySceneName);
        LoadSceneServer(lobbySceneName);
    }

    public void UpdatePlayerNameServer(ulong clientId, FixedString32Bytes newName)
    {
        if (!IsServer) return;

        for (int i = 0; i < leaderboard.Count; i++)
        {
            if (leaderboard[i].clientId == clientId)
            {
                PlayerScoreData data = leaderboard[i];
                data.playerName = newName;
                leaderboard[i] = data; // Al reasignar el elemento, Netcode sincroniza el cambio con todos
                break;
            }
        }
    }

    public bool TrySpendScore(ulong clientId, int pointsCost)
    {
        if (!IsServer || pointsCost <= 0)
            return pointsCost <= 0;

        for (int i = 0; i < leaderboard.Count; i++)
        {
            if (leaderboard[i].clientId == clientId)
            {
                PlayerScoreData data = leaderboard[i];
                if (data.score < pointsCost)
                {
                    return false;
                }

                data.score -= pointsCost;
                leaderboard[i] = data; // Reasignar actualiza y sincroniza la NetworkList
                return true;
            }
        }

        return false;
    }
}