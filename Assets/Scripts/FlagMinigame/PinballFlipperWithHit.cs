using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PinballFlipperWithHit : MonoBehaviour
{
    public enum FlipAxis
    {
        X,
        Y,
        Z
    }

    [Header("Movimiento Pinball")]
    [SerializeField] private FlipAxis flipAxis = FlipAxis.Y;
    [SerializeField] private float restAngle = 0f;
    [SerializeField] private float hitAngle = 45f;
    [SerializeField] private float snapUpSpeed = 24f;
    [SerializeField] private float returnSpeed = 10f;
    [SerializeField] private bool autoCycle = true;
    [SerializeField] private float hitHoldTime = 0.14f;
    [SerializeField] private float cycleInterval = 1.6f;
    [SerializeField] private float initialDelay = 0.5f;

    [Header("Empuje en Todo el Objeto")]
    [SerializeField] private float pushForce = 14f;
    [SerializeField] private float upwardForce = 5f;
    [SerializeField] private bool onlyWhenFlipping = false;
    [SerializeField] private float hitCooldown = 0.4f;

    [Header("Stun y Bandera (Por Inspector)")]
    [SerializeField] private bool applyStun = true;
    [SerializeField] private float stunDuration = 1.0f;
    [SerializeField] private bool canDropFlag = false;
    [SerializeField] private int hitsToDropFlag = 2;

    private Quaternion initialLocalRotation;
    private float currentAngle;
    private bool isFlippingUp;
    private float timer;
    private readonly Dictionary<ulong, float> lastHitTimes = new Dictionary<ulong, float>();

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;

        initialLocalRotation = transform.localRotation;
        currentAngle = restAngle;
        timer = -initialDelay;
    }

    private void Update()
    {
        if (autoCycle)
        {
            timer += Time.deltaTime;

            if (!isFlippingUp && timer >= cycleInterval)
            {
                isFlippingUp = true;
                timer = 0f;
            }
            else if (isFlippingUp && timer >= hitHoldTime)
            {
                isFlippingUp = false;
                timer = 0f;
            }
        }

        float targetAngle = isFlippingUp ? hitAngle : restAngle;
        float speed = isFlippingUp ? snapUpSpeed : returnSpeed;

        currentAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, speed * Time.deltaTime * 10f);
        transform.localRotation = initialLocalRotation * Quaternion.AngleAxis(currentAngle, GetAxisVector(flipAxis));
    }

    private void OnTriggerEnter(Collider other)
    {
        TryHitPlayer(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryHitPlayer(other);
    }

    private void TryHitPlayer(Collider other)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;

        if (onlyWhenFlipping && !isFlippingUp) return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null) player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsDeadOrRespawning) return;

        ulong clientId = player.OwnerClientId;
        float now = Time.time;
        if (lastHitTimes.TryGetValue(clientId, out float lastHit) && now - lastHit < hitCooldown)
        {
            return;
        }
        lastHitTimes[clientId] = now;

        Vector3 pushDir = player.transform.position - transform.position;
        pushDir.y = 0f;
        if (pushDir.sqrMagnitude < 0.001f)
        {
            pushDir = transform.right;
            pushDir.y = 0f;
        }
        pushDir.Normalize();

        Vector3 impulse = pushDir * pushForce + Vector3.up * upwardForce;
        float effectiveStunDuration = applyStun ? stunDuration : 0f;
        int effectiveHitsToDrop = canDropFlag ? Mathf.Max(1, hitsToDropFlag) : int.MaxValue;

        player.ApplyHitPushAndStunServer(impulse, effectiveStunDuration, effectiveHitsToDrop);
    }

    private static Vector3 GetAxisVector(FlipAxis axis)
    {
        return axis switch
        {
            FlipAxis.X => Vector3.right,
            FlipAxis.Y => Vector3.up,
            _ => Vector3.forward
        };
    }
}