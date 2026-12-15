using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class FootballMode : NetworkBehaviour
{
    [Header("Efectos de Gol")]
    [SerializeField] private ParticleSystem goalParticlesPrefab;
    [Header("Textos de Gol en Porterías")]
    [SerializeField] private TextMeshPro goalTextTeamA; // Texto en la portería donde marca el Equipo A
    [SerializeField] private TextMeshPro goalTextTeamB;
    [SerializeField] private Collider goalAreaA; // Arrastra aquí el Collider/Trigger de la portería A
    [SerializeField] private Collider goalAreaB; // Arrastra aquí el Collider/Trigger de la portería B
    [SerializeField] private float textHeightOffset = 2f;
    public static FootballMode Instance { get; private set; }

    [Header("Reglas de Partido")]
    [SerializeField] private int goalsToWin = 5;
    [SerializeField] private float matchDurationSeconds = 120f;
    [SerializeField] private float resetDelayAfterGoal = 2f;
    [SerializeField] private float endMatchDelay = 3f;
    [SerializeField] private int pointsPerWin = 100;

    [Header("Referencias de Escena")]
    [SerializeField] private GiantFootballBall giantBall;
    [SerializeField] private Transform ballSpawnPoint;

    public readonly NetworkVariable<int> teamAScoreNet = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<int> teamBScoreNet = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<float> remainingTimeNet = new(
        120f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<bool> isMatchOverNet = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public bool IsCountdownActive =>
        MinigameIntroOverlay.Instance != null && MinigameIntroOverlay.Instance.IsCountdownActive;

    private readonly Dictionary<ulong, int> playerTeams = new();
    private bool isResettingGoal;
    private bool isFinishingMatch;
    private Coroutine goalResetRoutine;
    private Coroutine finishMatchRoutine;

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

        if (giantBall == null)
        {
            giantBall = FindFirstObjectByType<GiantFootballBall>();
        }

        if (IsServer)
        {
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
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer)
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnectedServer;
                NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnectedServer;

                if (NetworkManager.Singleton.SceneManager != null)
                {
                    NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= OnSceneLoadedServer;
                }
            }

            ClearAllPlayerTeamsServer();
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

    private void OnClientConnectedServer(ulong clientId)
    {
        if (!IsServer) return;
        if (GameManager.Instance != null && GameManager.Instance.IsPlayerEliminated(clientId)) return;

        int team = GetBalancedTeamForNewPlayer();
        playerTeams[clientId] = team;

        PlayerController player = FindPlayerByClientId(clientId);
        if (player != null)
        {
            player.SetPlayerTeamServer(team);
            player.PlaceAtSpawnPointServer();
        }
    }

    private void OnClientDisconnectedServer(ulong clientId)
    {
        if (!IsServer) return;
        playerTeams.Remove(clientId);
    }

    public int GetPlayerTeam(ulong clientId)
    {
        if (playerTeams.TryGetValue(clientId, out int team))
        {
            return team;
        }

        int assigned = IsServer ? GetBalancedTeamForNewPlayer() : (int)(clientId % 2UL);
        if (IsServer)
        {
            playerTeams[clientId] = assigned;
        }
        return assigned;
    }

    private int GetBalancedTeamForNewPlayer()
    {
        int countA = 0;
        int countB = 0;

        foreach (int team in playerTeams.Values)
        {
            if (team == 0) countA++;
            else if (team == 1) countB++;
        }

        return countA <= countB ? 0 : 1;
    }

    public void AssignTeamsServer()
    {
        if (!IsServer) return;

        playerTeams.Clear();

        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        System.Array.Sort(players, (a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));

        int countA = 0;
        int countB = 0;

        foreach (PlayerController player in players)
        {
            if (player == null || !player.IsSpawned) continue;

            if (GameManager.Instance != null && GameManager.Instance.IsPlayerEliminated(player.OwnerClientId))
            {
                player.SetPlayerTeamServer(-1);
                continue;
            }

            int team = countA <= countB ? 0 : 1;
            playerTeams[player.OwnerClientId] = team;
            player.SetPlayerTeamServer(team);

            if (team == 0) countA++;
            else countB++;
        }
    }

    private void ClearAllPlayerTeamsServer()
    {
        if (!IsServer) return;

        playerTeams.Clear();
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController player in players)
        {
            if (player != null && player.IsSpawned)
            {
                player.SetPlayerTeamServer(-1);
            }
        }
    }

    public void StartMatchServer()
    {
        if (!IsServer) return;

        if (goalResetRoutine != null)
        {
            StopCoroutine(goalResetRoutine);
            goalResetRoutine = null;
        }

        if (finishMatchRoutine != null)
        {
            StopCoroutine(finishMatchRoutine);
            finishMatchRoutine = null;
        }

        isResettingGoal = false;
        isFinishingMatch = false;
        isMatchOverNet.Value = false;
        teamAScoreNet.Value = 0;
        teamBScoreNet.Value = 0;
        remainingTimeNet.Value = matchDurationSeconds;

        AssignTeamsServer();
        RespawnAllPlayersServer();
        ResetBallToCenterServer();

        if (MinigameIntroOverlay.Instance != null)
        {
            int elimCount = GameManager.Instance != null ? GameManager.Instance.EliminationsTargetThisRound : 0;

            if (elimCount > 0)
            {
                // Pasa goalsToWin como {0} y elimCount como {1}
                MinigameIntroOverlay.Instance.StartIntroCountdownServer(
                    "football_title",
                    "football_desc_elim",
                    -1f,
                    goalsToWin,
                    elimCount
                );
            }
            else
            {
                // Pasa solo goalsToWin como {0}
                MinigameIntroOverlay.Instance.StartIntroCountdownServer(
                    "football_title",
                    "football_desc",
                    -1f,
                    goalsToWin
                );
            }
        }
    }

    private void Update()
    {
        if (!IsServer || isMatchOverNet.Value || IsCountdownActive) return;

        if (matchDurationSeconds > 0f)
        {
            remainingTimeNet.Value = Mathf.Max(0f, remainingTimeNet.Value - Time.deltaTime);
            if (remainingTimeNet.Value <= 0f)
            {
                FinishMatchServer();
            }
        }
    }

    public void RegisterGoalServer(int scoringTeamId)
    {
        if (!IsServer || isMatchOverNet.Value || isResettingGoal) return;

        if (scoringTeamId == 0)
        {
            teamAScoreNet.Value++;
        }
        else if (scoringTeamId == 1)
        {
            teamBScoreNet.Value++;
        }

        OnGoalScoredClientRpc(scoringTeamId, teamAScoreNet.Value, teamBScoreNet.Value);

        if (teamAScoreNet.Value >= goalsToWin || teamBScoreNet.Value >= goalsToWin)
        {
            FinishMatchServer();
            return;
        }

        goalResetRoutine = StartCoroutine(ResetAfterGoalCoroutine());
    }

    private IEnumerator ResetAfterGoalCoroutine()
    {
        isResettingGoal = true;
        yield return new WaitForSeconds(resetDelayAfterGoal);

        ResetBallToCenterServer();
        RespawnAllPlayersServer();

        isResettingGoal = false;
        goalResetRoutine = null;
    }

    public void ResetBallToCenterServer()
    {
        if (!IsServer) return;

        if (giantBall == null)
        {
            giantBall = FindFirstObjectByType<GiantFootballBall>();
        }

        if (giantBall != null)
        {
            Vector3 targetPos = ballSpawnPoint != null
                ? ballSpawnPoint.position
                : Vector3.up * 2.5f;
            Quaternion targetRot = ballSpawnPoint != null
                ? ballSpawnPoint.rotation
                : Quaternion.identity;

            giantBall.ResetBallServer(targetPos, targetRot);
        }
    }

    private void RespawnAllPlayersServer()
    {
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController player in players)
        {
            if (player == null || !player.IsSpawned) continue;
            if (GameManager.Instance != null && GameManager.Instance.IsPlayerEliminated(player.OwnerClientId)) continue;

            player.ResetForNewMinigameServer();
            player.PlaceAtSpawnPointServer();
        }
    }

    private PlayerController FindPlayerByClientId(ulong clientId)
    {
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController player in players)
        {
            if (player != null && player.IsSpawned && player.OwnerClientId == clientId)
            {
                return player;
            }
        }
        return null;
    }

    private void FinishMatchServer()
    {
        if (!IsServer || isMatchOverNet.Value || isFinishingMatch) return;

        isFinishingMatch = true;
        isMatchOverNet.Value = true;

        int winningTeam = teamAScoreNet.Value >= teamBScoreNet.Value ? 0 : 1;
        int losingTeam = winningTeam == 0 ? 1 : 0;

        List<ulong> loserClientIds = new();
        foreach (var kvp in playerTeams)
        {
            if (kvp.Value == winningTeam && GameManager.Instance != null)
            {
                //GameManager.Instance.AddScore(kvp.Key, pointsPerWin);
            }
            else if (kvp.Value == losingTeam)
            {
                loserClientIds.Add(kvp.Key);
            }
        }

        OnMatchFinishedClientRpc(winningTeam, teamAScoreNet.Value, teamBScoreNet.Value);
        finishMatchRoutine = StartCoroutine(EndMatchAndAdvanceRoutine(loserClientIds));
    }

    private IEnumerator EndMatchAndAdvanceRoutine(List<ulong> loserClientIds)
    {
        yield return new WaitForSeconds(endMatchDelay);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.EnforceRemainingEliminationsServer(loserClientIds);
            GameManager.Instance.OnMinigameFinishedServer();
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void OnGoalScoredClientRpc(int scoringTeam, int scoreA, int scoreB)
    {
        if (goalParticlesPrefab == null) return;

        // 1. Calculamos dónde poner las partículas (en la posición actual de la pelota)
        Vector3 spawnPos = giantBall != null ? giantBall.transform.position : Vector3.zero;

        // 2. Creamos las partículas en la escena
        ParticleSystem particles = Instantiate(goalParticlesPrefab, spawnPos, Quaternion.identity);
        particles.Play();

        // Elegimos qué texto encender según el equipo que anotó
        TextMeshPro targetText = scoringTeam == 0 ? goalTextTeamA : goalTextTeamB;

        if (targetText != null)
        {
            StartCoroutine(ShowGoalInNetRoutine(targetText, scoringTeam));
        }

        // 3. Eliminamos el objeto de la escena a los 3 segundos para no llenar la memoria
        Destroy(particles.gameObject, 3f);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void OnMatchFinishedClientRpc(int winningTeam, int scoreA, int scoreB)
    {
    }

    private IEnumerator ShowGoalInNetRoutine(TextMeshPro goalText, int scoringTeam)
    {
        // 1. Elegimos el collider de la portería correspondiente
        Collider targetGoal = scoringTeam == 0 ? goalAreaA : goalAreaB;

        if (targetGoal != null)
        {
            // 2. Calculamos el centro geométrico exacto de la portería + altura extra
            Vector3 centerPos = targetGoal.bounds.center + Vector3.up * textHeightOffset;
            goalText.transform.position = centerPos;

            // 3. Orientamos el texto mirando hacia el centro del campo (0, centerPos.y, 0)
            // Nota: TextMeshPro 3D mira hacia su eje Z negativo, por eso invertimos la dirección
            Vector3 lookDir = centerPos - new Vector3(0f, centerPos.y, 0f);
            if (lookDir != Vector3.zero)
            {
                goalText.transform.rotation = Quaternion.LookRotation(lookDir);
            }
        }

        // 4. Forzamos el centrado interno de la caja de texto
        goalText.alignment = TextAlignmentOptions.Center;
        goalText.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        // 5. Configuramos mensaje, color y lo mostramos
        goalText.text = "¡GOL!";
        goalText.color = scoringTeam == 0 ? Color.cyan : Color.red;
        goalText.gameObject.SetActive(true);

        yield return new WaitForSeconds(resetDelayAfterGoal);

        goalText.gameObject.SetActive(false);
    }
}