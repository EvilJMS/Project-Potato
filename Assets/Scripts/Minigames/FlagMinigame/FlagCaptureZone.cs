using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class FlagCaptureZone : NetworkBehaviour
{
    [Header("Configuración de Base")]
    [SerializeField] private int ownerTeamId = 0;
    [SerializeField] private int pointsPerCapture = 1;
    [SerializeField] private Transform flagAnchor;
    [SerializeField] private float captureCooldown = 0.5f;

    [Header("Debug")]
    [SerializeField] private bool enableDebugLogs = true;

    private float lastCaptureTimeServer = -999f;

    private void LogDebug(string message)
    {
        if (enableDebugLogs)
        {
            Debug.Log($"[FlagCaptureZone][BaseTeam:{ownerTeamId}][Server:{IsServer}] {message}");
        }
    }

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        TryScoreFlag(other, "OnTriggerEnter");
    }

    private void OnTriggerStay(Collider other)
    {
        Debug.Log($"OnTriggerStay called for {other.name}");    
        TryScoreFlag(other, "OnTriggerStay");
    }

    private void TryScoreFlag(Collider other, string source)
    {
        if (!IsServer) return;

        if (CaptureFlagMode.Instance == null || CaptureFlagMode.Instance.IsMatchOver)
        {
            return;
        }

        if (Time.time - lastCaptureTimeServer < captureCooldown)
        {
            return;
        }

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null) player = other.GetComponentInParent<PlayerController>();
        if (player == null) return;

        if (player.IsDeadOrRespawning)
        {
            LogDebug($"Jugador {player.OwnerClientId} ignorado porque está muerto/respawneando ({source})");
            return;
        }

        FlagEntity carried = player.CarriedFlag;
        if (carried == null)
        {
            return;
        }

        int playerTeam = CaptureFlagMode.Instance.GetPlayerTeam(player.OwnerClientId);
        LogDebug($"Jugador {player.OwnerClientId} (Equipo {playerTeam}) entró con bandera en base Equipo {ownerTeamId} ({source})");

        if (playerTeam != ownerTeamId)
        {
            LogDebug($"Equipo distinto: jugador es Equipo {playerTeam} y la base es del Equipo {ownerTeamId}. No suma.");
            return;
        }

        lastCaptureTimeServer = Time.time;

        Vector3 anchorPos = flagAnchor != null ? flagAnchor.position : transform.position;
        player.ClearCarriedFlagServer();
        carried.PlaceInBaseServer(ownerTeamId, anchorPos);
        CaptureFlagMode.Instance.AddTeamScoreServer(ownerTeamId, pointsPerCapture);
        LogDebug($"Captura completada por jugador {player.OwnerClientId} para Equipo {ownerTeamId} (+{pointsPerCapture})");
    }
}
