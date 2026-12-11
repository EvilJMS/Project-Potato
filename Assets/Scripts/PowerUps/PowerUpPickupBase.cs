using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;

public abstract class PowerUpPickupBase : NetworkBehaviour
{
    [Header("Configuración del Pickup")]
    [SerializeField] protected bool respawnAfterPickup = true;
    [SerializeField] protected float respawnDelay = 10f;

    [Header("Referencias Visuales y Colisión")]
    [SerializeField] protected GameObject visualRoot;
    [SerializeField] protected Collider triggerCollider;

    protected bool isAvailable = true;

    protected virtual void Reset()
    {
        if (triggerCollider == null)
        {
            triggerCollider = GetComponent<Collider>();
        }

        if (triggerCollider != null)
        {
            triggerCollider.isTrigger = true;
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsServer)
        {
            isAvailable = true;
            SetPickupVisibleClientRpc(true);
        }
    }

    protected virtual void OnTriggerEnter(Collider other)
    {
        if (!IsServer || !isAvailable) return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null)
        {
            player = other.GetComponentInParent<PlayerController>();
        }

        if (!CanCollectPowerUp(player)) return;

        isAvailable = false;
        ApplyPowerUpServer(player);

        if (respawnAfterPickup)
        {
            StartCoroutine(RespawnRoutine());
        }
        else
        {
            SetPickupVisibleClientRpc(false);
        }
    }

    protected virtual bool CanCollectPowerUp(PlayerController player)
    {
        if (player == null || !player.IsSpawned || player.IsDeadOrRespawning)
            return false;

        if (GameManager.Instance != null && GameManager.Instance.IsPlayerEliminated(player.OwnerClientId))
            return false;

        return true;
    }

    protected abstract void ApplyPowerUpServer(PlayerController player);

    protected virtual IEnumerator RespawnRoutine()
    {
        SetPickupVisibleClientRpc(false);

        yield return new WaitForSeconds(respawnDelay);

        isAvailable = true;
        SetPickupVisibleClientRpc(true);
    }

    [Rpc(SendTo.ClientsAndHost)]
    protected void SetPickupVisibleClientRpc(bool visible)
    {
        if (visualRoot != null)
        {
            visualRoot.SetActive(visible);
        }
        else
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in renderers)
            {
                r.enabled = visible;
            }
        }

        RotationScript rot = GetComponent<RotationScript>();
        if (rot != null)
        {
            rot.enabled = visible;
        }

        if (triggerCollider != null)
        {
            triggerCollider.enabled = visible;
        }
    }
}