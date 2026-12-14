using System.Collections;
using UnityEngine;

public class PeriodicVerticalMover : MonoBehaviour
{
    [Header("Desplazamiento Vertical")]
    [SerializeField] private float liftHeight = 3f;
    [SerializeField] private float moveUpDuration = 0.6f;
    [SerializeField] private float moveDownDuration = 0.6f;

    [Header("Pausas en Cada Extremo")]
    [SerializeField] private float delayAtBottom = 1.5f;
    [SerializeField] private float delayAtTop = 1.0f;
    [SerializeField] private float initialDelay = 0f;

    [Header("Suavizado y Opciones")]
    [SerializeField] private bool useSmoothStep = true;
    [SerializeField] private AnimationCurve customCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private bool useCustomCurve = false;
    [SerializeField] private bool playOnStart = true;

    private Vector3 startPosition;
    private Vector3 targetPosition;
    private Rigidbody rb;
    private Coroutine moveRoutine;

    private void Awake()
    {
        startPosition = transform.position;
        targetPosition = startPosition + Vector3.up * liftHeight;
        rb = GetComponent<Rigidbody>();
    }

    private void OnEnable()
    {
        if (playOnStart && moveRoutine == null)
        {
            moveRoutine = StartCoroutine(MoveLoop());
        }
    }

    private void OnDisable()
    {
        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
            moveRoutine = null;
        }
    }

    public void StartMovement()
    {
        if (moveRoutine == null && isActiveAndEnabled)
        {
            moveRoutine = StartCoroutine(MoveLoop());
        }
    }

    public void StopMovement()
    {
        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
            moveRoutine = null;
        }
    }

    private IEnumerator MoveLoop()
    {
        if (initialDelay > 0f)
        {
            yield return new WaitForSeconds(initialDelay);
        }

        while (true)
        {
            // Subir
            yield return MoveBetween(startPosition, targetPosition, moveUpDuration);

            if (delayAtTop > 0f)
            {
                yield return new WaitForSeconds(delayAtTop);
            }

            // Bajar
            yield return MoveBetween(targetPosition, startPosition, moveDownDuration);

            if (delayAtBottom > 0f)
            {
                yield return new WaitForSeconds(delayAtBottom);
            }
        }
    }

    private IEnumerator MoveBetween(Vector3 from, Vector3 to, float duration)
    {
        if (duration <= 0.0001f)
        {
            ApplyPosition(to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            if (useCustomCurve)
            {
                t = customCurve.Evaluate(t);
            }
            else if (useSmoothStep)
            {
                t = Mathf.SmoothStep(0f, 1f, t);
            }

            ApplyPosition(Vector3.LerpUnclamped(from, to, t));
            yield return null;
        }

        ApplyPosition(to);
    }

    private void ApplyPosition(Vector3 position)
    {
        if (rb != null && rb.isKinematic)
        {
            rb.MovePosition(position);
        }
        else
        {
            transform.position = position;
        }
    }
}