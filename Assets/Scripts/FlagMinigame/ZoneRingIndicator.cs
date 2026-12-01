using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class ZoneRingIndicator : MonoBehaviour
{
    public enum ZoneRole
    {
        CenterFlagSpawn,
        Team0Base,
        Team1Base
    }

    [Header("Rol de la Marca")]
    [SerializeField] private ZoneRole role = ZoneRole.CenterFlagSpawn;

    [Header("Aro en el Suelo (Estilo Misión RPG)")]
    [SerializeField] private float innerRadius = 1.25f;
    [SerializeField] private float outerRadius = 1.95f;
    [SerializeField] private int segments = 64;
    [SerializeField] private float groundOffset = 0.04f;
    [SerializeField, Range(0.05f, 0.9f)] private float ringOpacity = 0.42f;

    [Header("Haz de Luz Vertical (Muy Translúcido)")]
    [SerializeField] private bool showUpwardBeam = true;
    [SerializeField] private float beamRadius = 1.55f;
    [SerializeField] private float beamHeight = 3.6f;
    [SerializeField, Range(0f, 0.6f)] private float beamBottomAlpha = 0.18f;
    [SerializeField, Range(0f, 0.2f)] private float beamTopAlpha = 0f;

    [Header("Color y Pulso de Luz")]
    [SerializeField] private Color baseColor = new Color(1f, 0.85f, 0.25f, 1f);
    [SerializeField] private float idleBrightness = 0.95f;
    [SerializeField] private float activeBrightness = 1.65f;
    [SerializeField] private float pulseSpeed = 2.4f;

    private Material ringMaterial;
    private Material beamMaterial;
    private Texture2D softRingTex;
    private Texture2D softBeamTex;
    private FlagEntity cachedFlag;

    private void Awake()
    {
        softRingTex = CreateSoftRingTexture(128);
        softBeamTex = CreateSoftBeamTexture(64, 128);

        BuildHorizontalRingMesh();
        SetupRingMaterial();

        if (showUpwardBeam)
        {
            BuildUpwardBeam();
        }
    }

    private void OnDestroy()
    {
        if (softRingTex != null) Destroy(softRingTex);
        if (softBeamTex != null) Destroy(softBeamTex);
        if (ringMaterial != null) Destroy(ringMaterial);
        if (beamMaterial != null) Destroy(beamMaterial);
    }

    // Textura de aro difuminado en el borde interior y exterior para aspecto de luz RPG
    private Texture2D CreateSoftRingTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "SoftMissionRingTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half + 0.5f) / half;
                float dy = (y - half + 0.5f) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy); // 0 en centro, ~1 en borde

                // Banda luminosa suave centrada alrededor de dist = 0.72
                float band = Mathf.Exp(-Mathf.Pow((dist - 0.72f) / 0.20f, 2f));
                // Suave relleno interior muy tenue
                float innerGlow = Mathf.Clamp01(1f - dist) * 0.22f;
                float mask = dist <= 1f ? Mathf.Clamp01(band + innerGlow) : 0f;

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, mask));
            }
        }

        tex.Apply();
        return tex;
    }

    // Textura con degradado vertical suave: más visible abajo y se disuelve al subir
    private Texture2D CreateSoftBeamTexture(int width, int height)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "SoftMissionBeamTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        for (int y = 0; y < height; y++)
        {
            float v = (float)y / (height - 1); // 0 abajo, 1 arriba
            float verticalFade = Mathf.Pow(1f - v, 2.2f);
            // Evita corte seco pegado al suelo
            float bottomFade = Mathf.SmoothStep(0f, 0.12f, v);
            float alpha = verticalFade * bottomFade;

            for (int x = 0; x < width; x++)
            {
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        return tex;
    }

    private Material CreateTransparentLightMaterial(Texture2D tex, Color initialColor)
    {
        Material mat = null;

        // Intentar shader transparente de URP
        Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (urpUnlit != null)
        {
            mat = new Material(urpUnlit);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);   // Alpha
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);     // Off (doble cara)
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        else
        {
            Shader fallback = Shader.Find("Sprites/Default");
            if (fallback == null) fallback = Shader.Find("Unlit/Transparent");
            mat = new Material(fallback);
        }

        if (tex != null)
        {
            mat.mainTexture = tex;
        }
        mat.color = initialColor;
        return mat;
    }

    private void BuildHorizontalRingMesh()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        Mesh mesh = new Mesh { name = "MissionZoneRingMesh" };

        int vertCount = segments * 2;
        Vector3[] vertices = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] triangles = new int[segments * 6];

        for (int i = 0; i < segments; i++)
        {
            float t = (float)i / segments;
            float angle = t * Mathf.PI * 2f;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);

            int vIdx = i * 2;
            vertices[vIdx] = new Vector3(cos * innerRadius, groundOffset, sin * innerRadius);
            vertices[vIdx + 1] = new Vector3(cos * outerRadius, groundOffset, sin * outerRadius);

            // Mapeo radial dentro de la textura circular centrada en (0.5, 0.5)
            float rInnerNorm = (innerRadius / Mathf.Max(0.01f, outerRadius)) * 0.48f;
            float rOuterNorm = 0.48f;

            uvs[vIdx] = new Vector2(0.5f + cos * rInnerNorm, 0.5f + sin * rInnerNorm);
            uvs[vIdx + 1] = new Vector2(0.5f + cos * rOuterNorm, 0.5f + sin * rOuterNorm);

            int next = (i + 1) % segments;
            int nIdx = next * 2;
            int tIdx = i * 6;

            triangles[tIdx] = vIdx;
            triangles[tIdx + 1] = nIdx + 1;
            triangles[tIdx + 2] = vIdx + 1;

            triangles[tIdx + 3] = vIdx;
            triangles[tIdx + 4] = nIdx;
            triangles[tIdx + 5] = nIdx + 1;
        }

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mf.mesh = mesh;
    }

    private void SetupRingMaterial()
    {
        MeshRenderer mr = GetComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Color col = new Color(baseColor.r, baseColor.g, baseColor.b, ringOpacity);
        ringMaterial = CreateTransparentLightMaterial(softRingTex, col);
        mr.material = ringMaterial;
    }

    private void BuildUpwardBeam()
    {
        GameObject beamObject = new GameObject("MissionUpwardLightBeam");
        beamObject.transform.SetParent(transform, false);
        beamObject.transform.localPosition = new Vector3(0f, groundOffset, 0f);
        beamObject.transform.localRotation = Quaternion.identity;

        MeshFilter mf = beamObject.AddComponent<MeshFilter>();
        MeshRenderer mr = beamObject.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Mesh mesh = new Mesh { name = "MissionBeamCylinderMesh" };
        int vertCount = (segments + 1) * 2;
        Vector3[] vertices = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] triangles = new int[segments * 6];

        for (int i = 0; i <= segments; i++)
        {
            float u = (float)i / segments;
            float angle = u * Mathf.PI * 2f;
            float x = Mathf.Cos(angle) * beamRadius;
            float z = Mathf.Sin(angle) * beamRadius;

            int bottomIdx = i * 2;
            int topIdx = bottomIdx + 1;

            vertices[bottomIdx] = new Vector3(x, 0f, z);
            vertices[topIdx] = new Vector3(x, beamHeight, z);

            uvs[bottomIdx] = new Vector2(u, 0f);
            uvs[topIdx] = new Vector2(u, 1f);

            if (i < segments)
            {
                int nextBottom = (i + 1) * 2;
                int nextTop = nextBottom + 1;
                int triIdx = i * 6;

                triangles[triIdx] = bottomIdx;
                triangles[triIdx + 1] = topIdx;
                triangles[triIdx + 2] = nextTop;

                triangles[triIdx + 3] = bottomIdx;
                triangles[triIdx + 4] = nextTop;
                triangles[triIdx + 5] = nextBottom;
            }
        }

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mf.mesh = mesh;

        Color beamCol = new Color(baseColor.r, baseColor.g, baseColor.b, beamBottomAlpha);
        beamMaterial = CreateTransparentLightMaterial(softBeamTex, beamCol);
        mr.material = beamMaterial;
    }

    private void Update()
    {
        // Asegura que el marcador quede siempre horizontal en el suelo
        if (transform.parent != null)
        {
            Vector3 euler = transform.eulerAngles;
            if (Mathf.Abs(euler.x) > 0.01f || Mathf.Abs(euler.z) > 0.01f)
            {
                transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
            }
        }

        if (ringMaterial == null) return;

        if (cachedFlag == null)
        {
            cachedFlag = FindFirstObjectByType<FlagEntity>();
        }

        bool isHighlighted = false;

        if (cachedFlag != null)
        {
            if (role == ZoneRole.CenterFlagSpawn)
            {
                isHighlighted = cachedFlag.State == FlagState.AtBase && cachedFlag.OccupyingTeamId == -1;
            }
            else if (cachedFlag.State == FlagState.Carried && CaptureFlagMode.Instance != null)
            {
                int carrierTeam = CaptureFlagMode.Instance.GetPlayerTeam(cachedFlag.CarrierClientId);
                isHighlighted = (role == ZoneRole.Team0Base && carrierTeam == 0) ||
                                (role == ZoneRole.Team1Base && carrierTeam == 1);
            }
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed);
        float brightness = isHighlighted
            ? Mathf.Lerp(idleBrightness, activeBrightness, pulse)
            : idleBrightness * 0.55f;

        Color litColor = baseColor * brightness;

        float currentRingAlpha = isHighlighted
            ? Mathf.Lerp(ringOpacity * 0.75f, ringOpacity * 1.15f, pulse)
            : ringOpacity * 0.45f;
        litColor.a = Mathf.Clamp01(currentRingAlpha);
        ringMaterial.color = litColor;

        if (beamMaterial != null)
        {
            float baseBeamA = showUpwardBeam ? beamBottomAlpha : beamTopAlpha;
            float currentBeamAlpha = isHighlighted
                ? Mathf.Lerp(baseBeamA * 0.7f, baseBeamA * 1.35f, pulse)
                : baseBeamA * 0.4f;

            Color beamTint = baseColor * (brightness * 0.9f);
            beamTint.a = Mathf.Clamp01(currentBeamAlpha);
            beamMaterial.color = beamTint;
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(baseColor.r, baseColor.g, baseColor.b, 0.65f);
        Vector3 origin = transform.position + Vector3.up * groundOffset;

        int steps = 36;
        for (int i = 0; i < steps; i++)
        {
            float a1 = (float)i / steps * Mathf.PI * 2f;
            float a2 = (float)(i + 1) / steps * Mathf.PI * 2f;
            Vector3 p1 = origin + new Vector3(Mathf.Cos(a1) * outerRadius, 0f, Mathf.Sin(a1) * outerRadius);
            Vector3 p2 = origin + new Vector3(Mathf.Cos(a2) * outerRadius, 0f, Mathf.Sin(a2) * outerRadius);
            Gizmos.DrawLine(p1, p2);
        }

        if (showUpwardBeam)
        {
            Gizmos.DrawLine(origin, origin + Vector3.up * beamHeight);
        }
    }
}