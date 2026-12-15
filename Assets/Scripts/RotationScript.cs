using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class RotationScript : MonoBehaviour
{
    [Header("Rotación de Ruleta")]
    public Vector3 rotationSpeed = new Vector3(0f, 0f, 90f);
    [SerializeField] private Space rotationSpace = Space.Self;

    [Header("Arrastre del Jugador Encima")]
    [SerializeField] private bool carryPlayersOnTop = true;
    [Tooltip("Distancia vertical desde transform.position.y hasta la superficie donde pisa el jugador.")]
    [SerializeField] private float floorYOffset = 0f;
    [SerializeField] private float surfaceTolerance = 0.25f;
    [SerializeField] private float checkBandHeight = 2.0f;
    [SerializeField] private float horizontalRadiusScale = 0.98f;
    [Tooltip("Si es true, mantiene el desplazamiento vertical calculado; si es false, lo deja en 0 para que la física/suelo maneje Y.")]
    [SerializeField] private bool keepVerticalDelta = false;
    [SerializeField] private bool rotatePlayerWithObstacle = false;
    [SerializeField] private LayerMask playerLayerMask = ~0;

    [Header("Debug")]
    [SerializeField] private bool enableDebugLogs = true;
    [SerializeField] private bool drawDebugBox = true;

    private Collider col;
    private readonly HashSet<ulong> carriedPlayersThisStep = new();
    private Vector3 lastBoxCenter;
    private Vector3 lastBoxHalfExtents;
    private bool hasLastBox;

    private void Awake()
    {
        col = GetComponent<Collider>();
        if (col == null)
        {
            col = GetComponentInChildren<Collider>();
        }

        if (enableDebugLogs)
        {
            Debug.Log($"[RouletteDebug][Awake] obj='{name}', col={(col != null ? col.GetType().Name : "NULL")}, pos={transform.position}, scale={transform.localScale}");
        }
    }

    private void FixedUpdate()
    {
        bool isNetListening = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        bool isServer = !isNetListening || NetworkManager.Singleton.IsServer;

        if (!isServer)
        {
            if (enableDebugLogs)
            {
                Debug.LogWarning($"[RouletteDebug][FixedUpdate] Saltado porque IsListening={isNetListening} e IsServer={isServer} en '{name}'.");
            }
            return;
        }

        Vector3 eulerDelta = rotationSpeed * Time.fixedDeltaTime;
        Quaternion deltaRot = Quaternion.Euler(eulerDelta);

        if (rotationSpace == Space.Self)
        {
            transform.localRotation = transform.localRotation * deltaRot;
        }
        else
        {
            transform.rotation = deltaRot * transform.rotation;
        }

        if (carryPlayersOnTop)
        {
            CarryPlayersOnRoulette(deltaRot, eulerDelta);
        }
    }

    private void CarryPlayersOnRoulette(Quaternion deltaRot, Vector3 eulerDelta)
    {
        if (col == null)
        {
            if (enableDebugLogs)
            {
                //Debug.LogWarning($"[RouletteDebug][Carry] '{name}' no tiene Collider.");
            }
            return;
        }

        carriedPlayersThisStep.Clear();

        ComputeDetectionBox(out Vector3 boxCenter, out Vector3 halfExtents);
        lastBoxCenter = boxCenter;
        lastBoxHalfExtents = halfExtents;
        hasLastBox = true;

        Collider[] hits = Physics.OverlapBox(
            boxCenter,
            halfExtents,
            Quaternion.identity,
            playerLayerMask,
            QueryTriggerInteraction.Ignore
        );

        if (enableDebugLogs)
        {
            //Debug.Log($"[RouletteDebug][Box] boxCenter={boxCenter}, halfExtents={halfExtents}, hits={hits.Length}");
        }

        // Eje de giro alrededor de la posición del obstáculo
        Vector3 pivotPoint = transform.position;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider hitCol = hits[i];
            PlayerController player = hitCol.GetComponentInParent<PlayerController>();
            if (player == null) player = hitCol.GetComponentInChildren<PlayerController>();

            if (enableDebugLogs)
            {
                //Debug.Log($"[RouletteDebug][Hit {i}] col='{hitCol.name}' (layer={LayerMask.LayerToName(hitCol.gameObject.layer)}), player={(player != null ? player.name : "NULL")}, isSpawned={player?.IsSpawned}, owner={player?.OwnerClientId}");
            }

            if (player == null || !player.IsSpawned) continue;

            ulong id = player.OwnerClientId;
            if (!carriedPlayersThisStep.Add(id)) continue;

            Vector3 currentPos = player.transform.position;
            Vector3 rotatedPos = pivotPoint + deltaRot * (currentPos - pivotPoint);
            Vector3 deltaMove = rotatedPos - currentPos;

            if (!keepVerticalDelta)
            {
                deltaMove.y = 0f;
            }

            if (enableDebugLogs)
            {
                //Debug.Log($"[RouletteDebug][Move] player='{player.name}', deltaMove={deltaMove.ToString("F5")}");
            }

            if (deltaMove.sqrMagnitude > 0.00000001f)
            {
                player.AddExternalPlatformDeltaServer(deltaMove);
            }

            if (rotatePlayerWithObstacle && eulerDelta.sqrMagnitude > 0.00001f)
            {
                Rigidbody rb = player.GetComponent<Rigidbody>();
                if (rb == null) rb = player.GetComponentInChildren<Rigidbody>();

                if (rb != null && !rb.isKinematic)
                {
                    rb.MoveRotation(deltaRot * rb.rotation);
                }
                else
                {
                    player.transform.Rotate(eulerDelta, rotationSpace);
                }
            }
        }
    }

    private void ComputeDetectionBox(out Vector3 boxCenter, out Vector3 halfExtents)
    {
        Bounds bounds = col.bounds;
        float floorY = transform.position.y + floorYOffset;
        float bottomY = floorY - surfaceTolerance;
        float topY = floorY + Mathf.Max(0.2f, checkBandHeight);
        float boxHeight = Mathf.Max(0.2f, topY - bottomY);
        float boxCenterY = bottomY + boxHeight * 0.5f;

        boxCenter = new Vector3(bounds.center.x, boxCenterY, bounds.center.z);
        halfExtents = new Vector3(
            Mathf.Max(0.1f, bounds.extents.x * horizontalRadiusScale),
            boxHeight * 0.5f,
            Mathf.Max(0.1f, bounds.extents.z * horizontalRadiusScale)
        );
    }

    private void OnDrawGizmos()
    {
        if (!drawDebugBox) return;

        Collider targetCol = col != null ? col : GetComponent<Collider>();
        if (targetCol == null) targetCol = GetComponentInChildren<Collider>();
        if (targetCol == null) return;

        Vector3 center;
        Vector3 extents;

        if (hasLastBox)
        {
            center = lastBoxCenter;
            extents = lastBoxHalfExtents;
        }
        else
        {
            Collider previousCol = col;
            col = targetCol;
            ComputeDetectionBox(out center, out extents);
            col = previousCol;
        }

        Gizmos.color = new Color(0f, 1f, 0.4f, 0.35f);
        Gizmos.DrawCube(center, extents * 2f);
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(center, extents * 2f);
    }
}