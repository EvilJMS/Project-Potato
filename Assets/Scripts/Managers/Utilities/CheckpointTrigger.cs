using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class CheckpointTrigger : NetworkBehaviour
{
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private ParticleSystem activationParticles;

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;
    }

    public Vector3 GetRespawnPosition()
    {
        return respawnPoint != null ? respawnPoint.position : transform.position + Vector3.up * 0.5f;
    }

    public Quaternion GetRespawnRotation()
    {
        return respawnPoint != null ? respawnPoint.rotation : transform.rotation;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;

        if (RaceMinigameMode.Instance != null && RaceMinigameMode.Instance.IsRaceFinished)
            return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null)
        {
            player = other.GetComponentInParent<PlayerController>();
        }

        if (player == null || !player.IsSpawned || player.IsDeadOrRespawning) return;

        if (GameManager.Instance != null && GameManager.Instance.IsPlayerEliminated(player.OwnerClientId))
            return;

        player.SetCheckpointServer(GetRespawnPosition(), GetRespawnRotation());

        // Preparamos los parámetros para enviarlo SOLO al cliente dueño del jugador
        ClientRpcParams clientRpcParams = new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIds = new ulong[] { player.OwnerClientId }
            }
        };

        PlayCheckpointParticlesClientRpc(clientRpcParams);
    }

    [ClientRpc]
    private void PlayCheckpointParticlesClientRpc(ClientRpcParams clientRpcParams = default)
    {
        if (activationParticles != null)
        {
            activationParticles.Play();
        }
    }
}
