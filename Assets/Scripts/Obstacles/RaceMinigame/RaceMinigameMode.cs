using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class RaceMinigameMode : GameModeBase
{
    public static RaceMinigameMode Instance { get; private set; }

    [Header("Configuración de Carrera")]
    [SerializeField] private float raceDurationSeconds = 60f;
    [SerializeField] private int[] placementPoints = { 30, 20, 10, 5 }; // Puntos según orden de llegada
    [SerializeField] private bool endWhenAllFinish = true;

    private readonly NetworkVariable<float> remainingTime = new(
        60f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<int> finishedCount = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly HashSet<ulong> finishedPlayers = new();
    private readonly HashSet<ulong> activeRacers = new();
    private bool isRaceFinished = false;
    private Coroutine timerRoutine;

    public float RemainingTimeValue => remainingTime.Value;
    public int FinishedCountValue => finishedCount.Value;
    public int ActiveRacersCount => activeRacers.Count;
    public bool IsRaceFinished => isRaceFinished;

    public bool HasClientFinished(ulong clientId)
    {
        return finishedPlayers.Contains(clientId);
    }

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    protected override void OnModeStart()
    {
        finishedPlayers.Clear();
        activeRacers.Clear();
        isRaceFinished = false;

        if (IsServer)
        {
            RefreshActiveRacersServer();
            remainingTime.Value = raceDurationSeconds;
            finishedCount.Value = 0;

            if (MinigameIntroOverlay.Instance != null)
            {
                string elimText = Game != null && Game.EliminationsTargetThisRound > 0
                    ? $"Se eliminan {Game.EliminationsTargetThisRound} al terminar."
                    : "¡Cruza la meta antes que nadie!";

                MinigameIntroOverlay.Instance.StartIntroCountdownServer("¡CARRERA!", elimText);
            }

            timerRoutine = StartCoroutine(RaceTimerRoutine());
        }
    }

    protected override void OnModeEnd()
    {
        if (timerRoutine != null)
        {
            StopCoroutine(timerRoutine);
            timerRoutine = null;
        }

        if (Instance == this) Instance = null;
    }

    private void RefreshActiveRacersServer()
    {
        activeRacers.Clear();

        if (NetworkManager.Singleton != null)
        {
            foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                if (Game == null || !Game.IsPlayerEliminated(clientId))
                {
                    activeRacers.Add(clientId);
                }
            }
        }

        if (activeRacers.Count == 0)
        {
            PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
            foreach (PlayerController p in players)
            {
                if (p != null && p.IsSpawned)
                {
                    if (Game == null || !Game.IsPlayerEliminated(p.OwnerClientId))
                    {
                        activeRacers.Add(p.OwnerClientId);
                    }
                }
            }
        }
    }

    private IEnumerator RaceTimerRoutine()
    {
        while (remainingTime.Value > 0f && !isRaceFinished)
        {
            bool countdownActive = MinigameIntroOverlay.Instance != null && MinigameIntroOverlay.Instance.IsCountdownActive;
            if (!countdownActive)
            {
                yield return new WaitForSeconds(1f);
                remainingTime.Value = Mathf.Max(0f, remainingTime.Value - 1f);
            }
            else
            {
                yield return null;
            }
        }

        if (!isRaceFinished)
        {
            FinishModeServer();
        }
    }

    /// <summary>
    /// Llamado en el servidor cuando un jugador cruza la meta.
    /// </summary>
    public void PlayerCrossedFinishServer(ulong clientId)
    {
        if (!IsServer || isRaceFinished) return;
        if (Game != null && Game.IsPlayerEliminated(clientId)) return;

        if (activeRacers.Count > 0 && !activeRacers.Contains(clientId)) return;

        // Evita contar dos veces al mismo jugador si toca el trigger más de una vez
        if (!finishedPlayers.Add(clientId)) return;

        finishedCount.Value = finishedPlayers.Count;
        int rankIndex = finishedPlayers.Count - 1; // 0 = 1er puesto, 1 = 2do puesto...
        int pointsAwarded = rankIndex < placementPoints.Length
            ? placementPoints[rankIndex]
            : (placementPoints.Length > 0 ? placementPoints[^1] : 0);

        if (Game != null && pointsAwarded > 0)
        {
            //Game.AddScore(clientId, pointsAwarded);
        }

        Debug.Log($"[Carrera] Jugador {clientId} cruzó la meta en posición #{rankIndex + 1} (+{pointsAwarded} pts).");

        if (endWhenAllFinish && activeRacers.Count > 0 && finishedPlayers.Count >= activeRacers.Count)
        {
            FinishModeServer();
        }
    }

    public override void FinishModeServer()
    {
        if (!IsServer || isRaceFinished) return;
        isRaceFinished = true;

        if (timerRoutine != null)
        {
            StopCoroutine(timerRoutine);
            timerRoutine = null;
        }

        if (Game == null) return;

        // Prioriza eliminar a los corredores activos que no llegaron a cruzar la meta
        List<ulong> nonFinishedLosers = new();
        foreach (ulong racerId in activeRacers)
        {
            if (!finishedPlayers.Contains(racerId))
            {
                nonFinishedLosers.Add(racerId);
            }
        }

        Game.EnforceRemainingEliminationsServer(nonFinishedLosers);

        if (Game.currentRound.Value < Game.maxRounds.Value)
        {
            Game.LoadRandomMinigame();
        }
        else
        {
            Game.ReturnToLobby();
        }
    }
}