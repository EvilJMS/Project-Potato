using Unity.Netcode;
using UnityEngine;

public class PendulumAxe : MonoBehaviour
{
    public enum Axis
    {
        X,
        Y,
        Z
    }

    [Header("Oscilación del Péndulo")]
    [SerializeField] private Axis swingAxis = Axis.Z;
    [SerializeField] private float maxAngle = 55f;
    [SerializeField] private float swingSpeed = 2.2f;
    [SerializeField] private float phaseOffset = 0f;

    [Header("Ecuación Física Opcional (Aceleración Real)")]
    [SerializeField] private bool useSmoothHarmonic = true;

    private Quaternion initialLocalRotation;

    private void Awake()
    {
        initialLocalRotation = transform.localRotation;
    }

    private void Update()
    {
        double timeSource = GetSyncedTime();
        float t = (float)timeSource * swingSpeed + phaseOffset;

        float angle;
        if (useSmoothHarmonic)
        {
            // Movimiento armónico suave: frena en los extremos y acelera al pasar por el centro
            angle = Mathf.Sin(t) * maxAngle;
        }
        else
        {
            // Oscilación triangular lineal entre -maxAngle y +maxAngle
            float pingPong = Mathf.PingPong(t / Mathf.PI, 1f);
            angle = Mathf.Lerp(-maxAngle, maxAngle, pingPong);
        }

        Vector3 axisVector = GetAxisVector(swingAxis);
        transform.localRotation = initialLocalRotation * Quaternion.AngleAxis(angle, axisVector);
    }

    private double GetSyncedTime()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            return NetworkManager.Singleton.ServerTime.Time;
        }
        return Time.time;
    }

    private static Vector3 GetAxisVector(Axis axis)
    {
        return axis switch
        {
            Axis.X => Vector3.right,
            Axis.Y => Vector3.up,
            _ => Vector3.forward
        };
    }
}