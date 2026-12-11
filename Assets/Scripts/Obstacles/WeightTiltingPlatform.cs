using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(HingeJoint))]
public class PhysicsSeeSawPlatform : NetworkBehaviour
{
    [SerializeField] private float clientSmoothSpeed = 14f;

    private readonly NetworkVariable<float> syncedAngle = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private Rigidbody rb;
    private HingeJoint hinge;
    private Quaternion initialLocalRotation;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        hinge = GetComponent<HingeJoint>();
        initialLocalRotation = transform.localRotation;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            rb.isKinematic = false;
        }
        else
        {
            // En clientes cinemático para evitar peleas de físicas locales con el servidor
            rb.isKinematic = true;
        }
    }

    private void FixedUpdate()
    {
        if (IsServer)
        {
            syncedAngle.Value = hinge.angle;
        }
        else
        {
            float current = transform.localEulerAngles.x;
            if (current > 180f) current -= 360f;

            float nextAngle = Mathf.Lerp(current, syncedAngle.Value, Time.fixedDeltaTime * clientSmoothSpeed);
            transform.localRotation = initialLocalRotation * Quaternion.Euler(nextAngle, 0f, 0f);
        }
    }
}