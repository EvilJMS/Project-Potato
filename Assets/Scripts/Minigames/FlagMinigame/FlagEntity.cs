using Unity.Netcode;
using UnityEngine;

public enum FlagState : byte
{
    AtBase = 0,
    Carried = 1,
    Dropped = 2
}

[RequireComponent(typeof(Collider))]
public class FlagEntity : NetworkBehaviour
{
    [Header("Configuración de Bandera Única")]
    [SerializeField] private Transform initialSpawnPoint;
    [SerializeField] private float returnToInitialDelay = 12f;
    [SerializeField] private float carryHeightOffset = 1.6f;
    [SerializeField] private float clientLerpSpeed = 18f;

    [Header("Cooldown de Recogida al Soltar")]
    [SerializeField] private float selfPickupBlockDuration = 1.25f;

    private ulong? blockedDropperClientId;
    private float selfPickupBlockUntilTime;

    public FlagState State => flagState.Value;
    public ulong CarrierClientId => carrierClientId.Value;
    public int OccupyingTeamId => occupyingTeamId.Value;

    private readonly NetworkVariable<FlagState> flagState = new(
        FlagState.AtBase,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<ulong> carrierClientId = new(
        ulong.MaxValue,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<int> occupyingTeamId = new(
        -1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<Vector3> syncedPosition = new(
        Vector3.zero,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<Quaternion> syncedRotation = new(
        Quaternion.identity,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private Vector3 initialPos;
    private Quaternion initialRot;
    private float droppedTimer;
    private Collider triggerCollider;

    private void Awake()
    {
        triggerCollider = GetComponent<Collider>();
        triggerCollider.isTrigger = true;

        initialPos = initialSpawnPoint != null ? initialSpawnPoint.position : transform.position;
        initialRot = initialSpawnPoint != null ? initialSpawnPoint.rotation : transform.rotation;
    }

    public bool CanBePickedUpByServer(ulong clientId)
    {
        if (!IsServer) return false;

        if (blockedDropperClientId.HasValue && clientId == blockedDropperClientId.Value)
        {
            if (Time.time < selfPickupBlockUntilTime)
            {
                return false;
            }

            blockedDropperClientId = null;
        }

        return true;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsServer)
        {
            ReturnToInitialServer();
        }
        else
        {
            transform.SetPositionAndRotation(syncedPosition.Value, syncedRotation.Value);
        }
    }

    private void Update()
    {
        if (IsServer)
        {
            if (CaptureFlagMode.Instance != null && !CaptureFlagMode.Instance.IsMatchOver)
            {
                switch (flagState.Value)
                {
                    case FlagState.Carried:
                        FollowCarrierServer();
                        break;

                    case FlagState.Dropped:
                        droppedTimer += Time.deltaTime;
                        if (droppedTimer >= returnToInitialDelay)
                        {
                            ReturnToInitialServer();
                        }
                        break;
                }
            }

            syncedPosition.Value = transform.position;
            syncedRotation.Value = transform.rotation;
        }
        else
        {
            transform.position = Vector3.Lerp(
                transform.position,
                syncedPosition.Value,
                Time.deltaTime * clientLerpSpeed
            );
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                syncedRotation.Value,
                Time.deltaTime * clientLerpSpeed
            );
        }
    }

    private void FollowCarrierServer()
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.ConnectedClients.TryGetValue(carrierClientId.Value, out var client))
        {
            DropAtPositionServer(transform.position);
            return;
        }

        if (client.PlayerObject != null)
        {
            transform.position = client.PlayerObject.transform.position + Vector3.up * carryHeightOffset;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryPickOrSteal(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryPickOrSteal(other);
    }

    private void TryPickOrSteal(Collider other)
    {
        if (!IsServer || CaptureFlagMode.Instance == null || CaptureFlagMode.Instance.IsMatchOver)
            return;

        if (flagState.Value == FlagState.Carried)
            return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null) player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsDeadOrRespawning || player.CarriedFlag != null)
            return;

        if (flagState.Value == FlagState.Dropped && !CanBePickedUpByServer(player.OwnerClientId))
            return;

        int playerTeam = CaptureFlagMode.Instance.GetPlayerTeam(player.OwnerClientId);

        if (flagState.Value == FlagState.AtBase && occupyingTeamId.Value >= 0)
        {
            if (playerTeam == occupyingTeamId.Value)
                return;
        }

        PickUpByServer(player);
    }

    public void PickUpByServer(PlayerController player)
    {
        if (!IsServer || player == null) return;
        if (player.CarriedFlag != null) return;
        if (flagState.Value == FlagState.Dropped && !CanBePickedUpByServer(player.OwnerClientId)) return;

        if (blockedDropperClientId.HasValue && blockedDropperClientId.Value != player.OwnerClientId)
        {
            blockedDropperClientId = null;
        }

        carrierClientId.Value = player.OwnerClientId;
        occupyingTeamId.Value = -1;
        flagState.Value = FlagState.Carried;
        droppedTimer = 0f;

        if (triggerCollider != null) triggerCollider.enabled = false;
        player.SetCarriedFlagServer(this);
    }

    public void PlaceInBaseServer(int teamId, Vector3 basePosition)
    {
        if (!IsServer) return;

        blockedDropperClientId = null;
        selfPickupBlockUntilTime = 0f;

        ClearCarrierOnlyServer();
        occupyingTeamId.Value = teamId;
        flagState.Value = FlagState.AtBase;
        droppedTimer = 0f;

        Vector3 pos = basePosition;
        pos.y += 0.5f;
        transform.position = pos;
        syncedPosition.Value = pos;

        if (triggerCollider != null) triggerCollider.enabled = true;
    }

    public void DropAtPositionServer(Vector3 dropPos)
    {
        if (!IsServer) return;

        ulong previousCarrierId = carrierClientId.Value;
        bool hadCarrier = previousCarrierId != ulong.MaxValue;

        ClearCarrierOnlyServer();
        occupyingTeamId.Value = -1;
        flagState.Value = FlagState.Dropped;
        droppedTimer = 0f;

        if (hadCarrier && selfPickupBlockDuration > 0f)
        {
            blockedDropperClientId = previousCarrierId;
            selfPickupBlockUntilTime = Time.time + selfPickupBlockDuration;
        }
        else
        {
            blockedDropperClientId = null;
            selfPickupBlockUntilTime = 0f;
        }

        Vector3 safePos = dropPos;
        safePos.y += 0.6f;
        transform.position = safePos;
        syncedPosition.Value = safePos;

        if (TryGetComponent<Rigidbody>(out Rigidbody flagRb) && !flagRb.isKinematic)
        {
            flagRb.linearVelocity = Vector3.zero;
            flagRb.angularVelocity = Vector3.zero;
        }

        if (triggerCollider != null) triggerCollider.enabled = true;
    }

    public void ReturnToInitialServer()
    {
        if (!IsServer) return;

        blockedDropperClientId = null;
        selfPickupBlockUntilTime = 0f;

        ClearCarrierOnlyServer();
        occupyingTeamId.Value = -1;
        flagState.Value = FlagState.AtBase;
        droppedTimer = 0f;

        transform.SetPositionAndRotation(initialPos, initialRot);
        syncedPosition.Value = initialPos;
        syncedRotation.Value = initialRot;

        if (triggerCollider != null) triggerCollider.enabled = true;
    }

    private void ClearCarrierOnlyServer()
    {
        if (carrierClientId.Value != ulong.MaxValue &&
            NetworkManager.Singleton != null &&
            NetworkManager.Singleton.ConnectedClients.TryGetValue(carrierClientId.Value, out var client) &&
            client.PlayerObject != null &&
            client.PlayerObject.TryGetComponent<PlayerController>(out var pc))
        {
            pc.ClearCarriedFlagServer();
        }

        carrierClientId.Value = ulong.MaxValue;
    }
}