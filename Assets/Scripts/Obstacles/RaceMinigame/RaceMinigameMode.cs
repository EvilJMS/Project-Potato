using System.Collections;
using System.Collections.Generic;
using TMPro; // Asegúrate de tener TextMeshPro importado
using Unity.Netcode;
using UnityEngine;

public class RaceMinigameMode : GameModeBase
{
    public static RaceMinigameMode Instance { get; private set; }

    [Header("Configuración de Carrera")]
    [SerializeField] private float raceDurationSeconds = 60f;
    [SerializeField] private int[] placementPoints = { 30, 20, 10, 5 }; // Puntos según orden de llegada
    [SerializeField] private bool endWhenAllFinish = true;

    [Header("UI Fin de Carrera")]
    [SerializeField] private GameObject raceFinishedPanel; // Panel o contenedor del texto
    [SerializeField] private TMP_Text raceFinishedText;    // Opcional: por si quieres forzar el texto por código
    [SerializeField] private float endScreenDelay = 3f;    // Segundos antes de cambiar de escena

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

        // Nos aseguramos de que el cartel esté oculto al empezar
        if (raceFinishedPanel != null)
        {
            raceFinishedPanel.SetActive(false);
        }

        if (IsServer)
        {
            RefreshActiveRacersServer();
            remainingTime.Value = raceDurationSeconds;
            finishedCount.Value = 0;

            if (MinigameIntroOverlay.Instance != null)
            {
                int elimCount = Game != null ? Game.EliminationsTargetThisRound : 0;
                string descKey = elimCount > 0 ? "race_desc_elim" : "race_desc_normal";

                MinigameIntroOverlay.Instance.StartIntroCountdownServer("race_title", descKey, elimCount);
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

        if (!finishedPlayers.Add(clientId)) return;

        finishedCount.Value = finishedPlayers.Count;
        int rankIndex = finishedPlayers.Count - 1;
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

        // Iniciamos la secuencia de fin de carrera (mostrar UI -> esperar -> cambiar escena)
        StartCoroutine(FinishSequenceRoutine());
    }

    private IEnumerator FinishSequenceRoutine()
    {
        // 1. Mostrar el texto en todos los clientes
        ShowRaceFinishedClientRpc();

        // 2. Esperar unos segundos para que los jugadores lean el mensaje
        yield return new WaitForSeconds(endScreenDelay);

        if (Game == null) yield break;

        // 3. Aplicar eliminaciones y cambiar de escena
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
            Game.GoToWinnerSceneServer();
        }
    }

    [ClientRpc]
    private void ShowRaceFinishedClientRpc()
    {
        if (raceFinishedText != null)
        {
            raceFinishedText.text = "CARRERA TERMINADA";
        }

        if (raceFinishedPanel != null)
        {
            raceFinishedPanel.SetActive(true);
        }
    }
}
