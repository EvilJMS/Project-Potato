using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NetworkObject))]
public class GiantFootballBall : NetworkBehaviour
{
    [Header("Física de Pelota Enorme")]
    [SerializeField] private float pushMultiplier = 1.45f;
    [SerializeField] private float upwardKickImpulse = 2.2f;
    [SerializeField] private float maxLinearSpeed = 24f;
    [SerializeField] private float outOfBoundsY = -15f;
    [SerializeField] private Transform fallbackCenter;

    private Rigidbody rb;
    private Vector3 initialPosition;
    private Quaternion initialRotation;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        initialPosition = transform.position;
        initialRotation = transform.rotation;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (rb != null)
        {
            rb.isKinematic = !IsServer;
        }
    }

    private void FixedUpdate()
    {
        if (!IsServer || rb == null || rb.isKinematic) return;

        if (rb.linearVelocity.magnitude > maxLinearSpeed)
        {
            rb.linearVelocity = rb.linearVelocity.normalized * maxLinearSpeed;
        }

        if (transform.position.y < outOfBoundsY)
        {
            Vector3 centerPos = fallbackCenter != null ? fallbackCenter.position : initialPosition;
            Quaternion centerRot = fallbackCenter != null ? fallbackCenter.rotation : initialRotation;
            ResetBallServer(centerPos, centerRot);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!IsServer || rb == null || rb.isKinematic) return;

        PlayerController player = collision.collider.GetComponent<PlayerController>();
        if (player == null)
        {
            player = collision.collider.GetComponentInParent<PlayerController>();
        }

        if (player == null || player.IsDeadOrRespawning) return;

        Vector3 pushDir = transform.position - player.transform.position;
        pushDir.y = 0f;
        if (pushDir.sqrMagnitude < 0.001f)
        {
            pushDir = player.transform.forward;
        }
        pushDir.Normalize();

        float playerSpeed = player.speed * pushMultiplier;
        Vector3 impulse = pushDir * playerSpeed + Vector3.up * upwardKickImpulse;
        rb.AddForce(impulse, ForceMode.Impulse);
    }

    public void ResetBallServer(Vector3 position, Quaternion rotation)
    {
        if (!IsServer) return;

        if (rb != null)
        {
            bool wasKinematic = rb.isKinematic;
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = position;
            rb.rotation = rotation;
            rb.isKinematic = wasKinematic;
        }

        transform.SetPositionAndRotation(position, rotation);

        if (TryGetComponent<NetworkTransform>(out NetworkTransform netTransform))
        {
            netTransform.Teleport(position, rotation, transform.localScale);
        }
    }
}