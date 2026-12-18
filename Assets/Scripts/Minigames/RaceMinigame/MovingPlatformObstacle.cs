using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class MovingPlatformObstacle : NetworkBehaviour
{
    [Header("Movimiento de Plataforma")]
    [SerializeField] private Vector3 moveOffset = new Vector3(3.5f, 0f, 0f);
    [SerializeField] private float speed = 2f;

    [Header("Detección de Jugadores Encima")]
    [SerializeField] private float topCheckHeight = 1.2f;
    [SerializeField] private LayerMask playerLayerMask = ~0;

    private Vector3 startLocalPos;
    private Vector3 previousWorldPos;
    private Collider platformCollider;
    private readonly HashSet<ulong> movedPlayersThisStep = new();

    private void Awake()
    {
        startLocalPos = transform.localPosition;
        platformCollider = GetComponent<Collider>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        previousWorldPos = transform.position;
    }

    private void FixedUpdate()
    {
        if (!IsServer) return;

        Vector3 oldWorldPos = transform.position;

        float pingPong = Mathf.PingPong(Time.time * speed, 1f);
        transform.localPosition = startLocalPos + moveOffset * pingPong;

        Vector3 newWorldPos = transform.position;
        Vector3 deltaMove = newWorldPos - oldWorldPos;

        if (deltaMove.sqrMagnitude > 0.000001f)
        {
            CarryPlayersOnPlatformServer(deltaMove);
        }

        previousWorldPos = newWorldPos;
    }

    private void CarryPlayersOnPlatformServer(Vector3 deltaMove)
    {
        if (platformCollider == null) return;

        movedPlayersThisStep.Clear();

        Bounds bounds = platformCollider.bounds;
        Vector3 center = new Vector3(bounds.center.x, bounds.max.y + topCheckHeight * 0.5f, bounds.center.z);
        Vector3 halfExtents = new Vector3(
            Mathf.Max(0.1f, bounds.extents.x * 0.95f),
            topCheckHeight * 0.5f,
            Mathf.Max(0.1f, bounds.extents.z * 0.95f)
        );

        Collider[] hits = Physics.OverlapBox(center, halfExtents, Quaternion.identity, playerLayerMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hits.Length; i++)
        {
            PlayerController player = hits[i].GetComponentInParent<PlayerController>();
            if (player == null || !player.IsSpawned) continue;
            if (!movedPlayersThisStep.Add(player.OwnerClientId)) continue;

            ApplyDeltaToPlayerServer(player, deltaMove);
        }
    }

    private void ApplyDeltaToPlayerServer(PlayerController player, Vector3 deltaMove)
    {
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null)
        {
            bool wasEnabled = cc.enabled;
            cc.enabled = false;
            player.transform.position += deltaMove;
            cc.enabled = wasEnabled;
            return;
        }

        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.MovePosition(rb.position + deltaMove);
            return;
        }

        player.transform.position += deltaMove;
    }
}