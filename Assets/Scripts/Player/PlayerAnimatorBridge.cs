using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

public class PlayerAnimatorBridge : NetworkBehaviour
{
    [Header("Referencias de Animación")]
    [SerializeField] private Animator animator;
    [SerializeField] private NetworkAnimator networkAnimator;
    [SerializeField] private PlayerController playerController;

    [Header("Física y Suelo (Respaldo)")]
    [SerializeField] private Rigidbody rb;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.25f;
    [SerializeField] private LayerMask groundLayer = ~0;

    [Header("Ajustes")]
    [SerializeField] private float moveThreshold = 0.1f;
    [SerializeField] private bool autoTriggerJumpOnAirborne = false;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int GroundedHash = Animator.StringToHash("Grounded");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int IsAttackedHash = Animator.StringToHash("IsAttacked");

    private Vector3 lastPosition;
    private bool wasGrounded;
    private bool isStunned;

    private void Awake()
    {
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (networkAnimator == null)
        {
            networkAnimator = GetComponentInChildren<NetworkAnimator>();
        }

        if (playerController == null)
        {
            playerController = GetComponent<PlayerController>();
        }

        if (rb == null)
        {
            rb = GetComponent<Rigidbody>();
        }

        lastPosition = transform.position;
        wasGrounded = GetGroundedState();
    }

    public override void OnNetworkSpawn()
    {
        lastPosition = transform.position;
        wasGrounded = GetGroundedState();
    }

    private void Update()
    {
        if (animator == null) return;

        bool grounded = GetGroundedState();
        float horizontalSpeed = GetHorizontalSpeed();
        float animSpeed = grounded && horizontalSpeed > moveThreshold ? horizontalSpeed : 0f;

        animator.SetFloat(SpeedHash, animSpeed);
        animator.SetBool(GroundedHash, grounded);

        if (IsOwner && autoTriggerJumpOnAirborne && wasGrounded && !grounded && !isStunned)
        {
            SendTrigger(JumpHash);
        }

        wasGrounded = grounded;
        lastPosition = transform.position;
    }

    private bool GetGroundedState()
    {
        if (playerController != null && playerController.IsSpawned)
        {
            return playerController.isGroundedNet.Value;
        }

        if (groundCheck != null)
        {
            return Physics.CheckSphere(
                groundCheck.position,
                groundCheckRadius,
                groundLayer,
                QueryTriggerInteraction.Ignore
            );
        }

        return true;
    }

    private float GetHorizontalSpeed()
    {
        if (rb != null && !rb.isKinematic)
        {
            Vector3 vel = rb.linearVelocity;
            vel.y = 0f;
            return vel.magnitude;
        }

        float dt = Time.deltaTime;
        if (dt <= 0.0001f) return 0f;

        Vector3 delta = transform.position - lastPosition;
        delta.y = 0f;
        return delta.magnitude / dt;
    }

    public void NotifyJump()
    {
        if (isStunned) return;
        SendTrigger(JumpHash);
    }

    public void NotifyAttack()
    {
        if (isStunned) return;
        SendTrigger(AttackHash);
    }

    public void SetStunned(bool stunned)
    {
        bool justStunned = stunned && !isStunned;
        isStunned = stunned;

        if (justStunned)
        {
            SendTrigger(IsAttackedHash);
        }
    }

    private void SendTrigger(int triggerHash)
    {
        if (networkAnimator != null)
        {
            networkAnimator.SetTrigger(triggerHash);
        }
        else if (animator != null)
        {
            animator.SetTrigger(triggerHash);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
    }
}