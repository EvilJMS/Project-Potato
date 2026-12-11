using UnityEngine;

public class CircularColliderRing : MonoBehaviour
{
    [SerializeField] private int segmentCount = 24;
    [SerializeField] private float radius = 12f;
    [SerializeField] private float bottomY = -10f; // Hasta dónde baja el collider
    [SerializeField] private float topY = 8f;     // Hasta dónde sube el collider
    [SerializeField] private float wallThickness = 1f;
    [SerializeField] private float overlapFactor = 1.15f;

    [ContextMenu("Generar anillo de colliders")]
    public void GenerateRing()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }

        float height = Mathf.Max(0.1f, topY - bottomY);
        float centerY = bottomY + height * 0.5f;

        float circumference = 2f * Mathf.PI * radius;
        float segmentWidth = (circumference / segmentCount) * overlapFactor;

        for (int i = 0; i < segmentCount; i++)
        {
            float angleDeg = (360f / segmentCount) * i;
            float angleRad = angleDeg * Mathf.Deg2Rad;

            Vector3 localPos = new Vector3(
                Mathf.Sin(angleRad) * radius,
                centerY,
                Mathf.Cos(angleRad) * radius
            );

            GameObject segment = new GameObject($"WallSegment_{i:00}");
            segment.transform.SetParent(transform, false);
            segment.transform.localPosition = localPos;
            segment.transform.localRotation = Quaternion.Euler(0f, angleDeg, 0f);

            BoxCollider box = segment.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.size = new Vector3(segmentWidth, height, wallThickness);
        }
    }
}