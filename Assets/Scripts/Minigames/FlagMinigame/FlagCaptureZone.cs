using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class FlagCaptureZone : NetworkBehaviour
{
    [Header("Configuración de Base")]
    [SerializeField] private int ownerTeamId = 0;
    [SerializeField] private int pointsPerCapture = 1;
    [SerializeField] private Transform flagAnchor;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        TryScoreFlag(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryScoreFlag(other);
    }

    private void TryScoreFlag(Collider other)
    {
        if (!IsServer || CaptureFlagMode.Instance == null || CaptureFlagMode.Instance.IsMatchOver)
            return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null) player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsDeadOrRespawning) return;

        FlagEntity carried = player.CarriedFlag;
        if (carried == null) return;

        int playerTeam = CaptureFlagMode.Instance.GetPlayerTeam(player.OwnerClientId);
        if (playerTeam != ownerTeamId) return;

        Vector3 anchorPos = flagAnchor != null ? flagAnchor.position : transform.position;
        carried.PlaceInBaseServer(ownerTeamId, anchorPos);
        CaptureFlagMode.Instance.AddTeamScoreServer(ownerTeamId, pointsPerCapture);
    }
}