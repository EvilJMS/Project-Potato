using UnityEngine;
using Unity.Netcode;

public class FollowCamera : MonoBehaviour
{
    [Header("Referencias")]
    [Tooltip("El personaje que la cámara debe seguir (se asigna automáticamente).")]
    public Transform objetivo;

    [Header("Configuración de Distancia")]
    public float distancia = 4.0f;
    public float altura = 1.2f;

    [Header("Sensibilidad (Nuevo Input System)")]
    public float sensibilidadX = 0.4f;
    public float sensibilidadY = 0.4f;
    [SerializeField] private float multiplicadorSensibilidad = 1.0f;
    [SerializeField] private float sensibilidadMin = 0.1f;
    [SerializeField] private float sensibilidadMax = 3.0f;
    [SerializeField] private bool guardarEnPlayerPrefs = true;

    [Header("Límites de Ángulo (Vertical)")]
    public float anguloMinY = -5f;
    public float anguloMaxY = 45f;

    [Header("Suavizado Elástico")]
    public float suavizadoPosicion = 10.0f;
    public float suavizadoRotacion = 12.0f;

    private const string SensitivityPrefKey = "CameraSensitivityMultiplier";

    private float baseSensibilidadX;
    private float baseSensibilidadY;
    private float targetRotacionX = 0.0f;
    private float targetRotacionY = 0.0f;
    private float currentRotacionX = 0.0f;
    private float currentRotacionY = 0.0f;

    public float MultiplicadorSensibilidad => multiplicadorSensibilidad;
    public float SensibilidadMin => sensibilidadMin;
    public float SensibilidadMax => sensibilidadMax;

    private void Awake()
    {
        baseSensibilidadX = sensibilidadX;
        baseSensibilidadY = sensibilidadY;

        float inicial = guardarEnPlayerPrefs
            ? PlayerPrefs.GetFloat(SensitivityPrefKey, multiplicadorSensibilidad)
            : multiplicadorSensibilidad;

        SetSensibilidadMultiplier(inicial);
    }

    void Start()
    {
        Vector3 angulos = transform.eulerAngles;
        targetRotacionX = angulos.y;
        targetRotacionY = angulos.x;

        currentRotacionX = targetRotacionX;
        currentRotacionY = targetRotacionY;
    }

    public void SetSensibilidadMultiplier(float nuevoMultiplicador)
    {
        multiplicadorSensibilidad = Mathf.Clamp(nuevoMultiplicador, sensibilidadMin, sensibilidadMax);
        sensibilidadX = baseSensibilidadX * multiplicadorSensibilidad;
        sensibilidadY = baseSensibilidadY * multiplicadorSensibilidad;

        if (guardarEnPlayerPrefs)
        {
            PlayerPrefs.SetFloat(SensitivityPrefKey, multiplicadorSensibilidad);
            PlayerPrefs.Save();
        }
    }

    void LateUpdate()
    {
        if (objetivo == null)
        {
            BuscarJugadorLocal();
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            Vector3 posicionBloqueada = objetivo.position - (Quaternion.Euler(currentRotacionY, currentRotacionX, 0) * Vector3.forward * distancia) + (Vector3.up * altura);
            transform.position = Vector3.Lerp(transform.position, posicionBloqueada, suavizadoPosicion * Time.deltaTime);
            return;
        }

        if (UnityEngine.InputSystem.Mouse.current != null)
        {
            Vector2 deltaRaton = UnityEngine.InputSystem.Mouse.current.delta.ReadValue();

            targetRotacionX += deltaRaton.x * sensibilidadX;
            targetRotacionY -= deltaRaton.y * sensibilidadY;
        }

        targetRotacionY = Mathf.Clamp(targetRotacionY, anguloMinY, anguloMaxY);

        currentRotacionX = Mathf.LerpAngle(currentRotacionX, targetRotacionX, suavizadoRotacion * Time.deltaTime);
        currentRotacionY = Mathf.LerpAngle(currentRotacionY, targetRotacionY, suavizadoRotacion * Time.deltaTime);

        Quaternion rotacionFinal = Quaternion.Euler(currentRotacionY, currentRotacionX, 0);
        Vector3 posicionDeseada = objetivo.position - (rotacionFinal * Vector3.forward * distancia) + (Vector3.up * altura);

        transform.position = Vector3.Lerp(transform.position, posicionDeseada, suavizadoPosicion * Time.deltaTime);
        transform.rotation = rotacionFinal;
    }

    private void BuscarJugadorLocal()
    {
        foreach (var netObj in FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
        {
            if (netObj.IsOwner && netObj.CompareTag("Player"))
            {
                objetivo = netObj.transform;
                Debug.Log("¡Cámara conectada automáticamente al jugador local tras el cambio de escena!");
                break;
            }
        }
    }
}