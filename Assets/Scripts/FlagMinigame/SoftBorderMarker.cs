using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SoftBorderZoneMarker : MonoBehaviour
{
    public enum ZoneRole
    {
        CenterFlagSpawn,
        Team0Base,
        Team1Base
    }

    [Header("Rol de la Zona")]
    [SerializeField] private ZoneRole role = ZoneRole.CenterFlagSpawn;

    [Header("Borde Difuminado en el Suelo")]
    [SerializeField] private float radius = 2.0f;
    [SerializeField] private float groundOffset = 0.04f;
    [SerializeField, Range(0.05f, 1f)] private float borderPeakAlpha = 0.75f;
    [SerializeField, Range(0.05f, 0.45f)] private float borderSoftness = 0.14f;

    [Header("Resplandor Suave Hacia Arriba")]
    [SerializeField] private bool showSoftRimLift = true;
    [SerializeField] private float rimLiftHeight = 1.0f;
    [SerializeField, Range(0f, 0.5f)] private float rimLiftAlpha = 0.22f;

    [Header("Color y Pulso")]
    [SerializeField] private Color baseColor = new Color(0.25f, 0.55f, 1f, 1f);
    [SerializeField] private float idleMultiplier = 0.6f;
    [SerializeField] private float activeMinMultiplier = 0.9f;
    [SerializeField] private float activeMaxMultiplier = 1.4f;
    [SerializeField] private float pulseSpeed = 2.5f;

    private Material floorMat;
    private Material liftMat;
    private Texture2D borderTex;
    private GameObject liftObj;
    private FlagEntity cachedFlag;

    private void Awake()
    {
        borderTex = CreateSoftBorderTexture(256);
        BuildFloorQuad();
        floorMat = CreateGuaranteedTransparentMaterial(borderTex);
        GetComponent<MeshRenderer>().material = floorMat;

        if (showSoftRimLift)
        {
            BuildRimLiftWall();
            liftMat = CreateGuaranteedTransparentMaterial(null);
            liftObj.GetComponent<MeshRenderer>().material = liftMat;
        }
    }

    private void OnDestroy()
    {
        if (borderTex != null) Destroy(borderTex);
        if (floorMat != null) Destroy(floorMat);
        if (liftMat != null) Destroy(liftMat);
    }

    private Texture2D CreateSoftBorderTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "SoftBorderRingTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float half = size * 0.5f;
        float ringCenter = 0.78f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half + 0.5f) / half;
                float dy = (y - half + 0.5f) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = 0f;
                if (r < 0.98f)
                {
                    float distFromEdge = Mathf.Abs(r - ringCenter);
                    float band = Mathf.Exp(-Mathf.Pow(distFromEdge / borderSoftness, 2f));
                    float outerFade = 1f - Mathf.SmoothStep(ringCenter, 0.98f, r);
                    alpha = Mathf.Clamp01(band * outerFade);
                }

                // RGB blanco para que el tinte del material dé el color limpio
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        return tex;
    }

    private void BuildFloorQuad()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        MeshRenderer mr = GetComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Mesh mesh = new Mesh { name = "SoftBorderDisc" };
        float y = groundOffset;

        mesh.vertices = new[]
        {
            new Vector3(-radius, y, -radius),
            new Vector3(-radius, y,  radius),
            new Vector3( radius, y,  radius),
            new Vector3( radius, y, -radius)
        };

        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 0f)
        };

        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mf.mesh = mesh;
    }

    private void BuildRimLiftWall()
    {
        liftObj = new GameObject("SoftRimLift");
        liftObj.transform.SetParent(transform, false);
        liftObj.transform.localPosition = new Vector3(0f, groundOffset, 0f);
        liftObj.transform.localRotation = Quaternion.identity;

        MeshFilter mf = liftObj.AddComponent<MeshFilter>();
        MeshRenderer mr = liftObj.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        const int segs = 64;
        float wallRadius = radius * 0.78f;

        Vector3[] verts = new Vector3[(segs + 1) * 2];
        Color[] colors = new Color[(segs + 1) * 2];
        int[] tris = new int[segs * 12]; // Doble cara

        Color bottomVertexColor = new Color(1f, 1f, 1f, 1f);
        Color topVertexColor = new Color(1f, 1f, 1f, 0f); // 100% transparente arriba

        for (int i = 0; i <= segs; i++)
        {
            float u = (float)i / segs;
            float angle = u * Mathf.PI * 2f;
            float x = Mathf.Cos(angle) * wallRadius;
            float z = Mathf.Sin(angle) * wallRadius;

            int b = i * 2;
            int t = b + 1;

            verts[b] = new Vector3(x, 0f, z);
            verts[t] = new Vector3(x, rimLiftHeight, z);

            colors[b] = bottomVertexColor;
            colors[t] = topVertexColor;

            if (i < segs)
            {
                int nb = (i + 1) * 2;
                int nt = nb + 1;

                int idx1 = i * 6;
                tris[idx1] = b;
                tris[idx1 + 1] = t;
                tris[idx1 + 2] = nt;
                tris[idx1 + 3] = b;
                tris[idx1 + 4] = nt;
                tris[idx1 + 5] = nb;

                int idx2 = segs * 6 + i * 6;
                tris[idx2] = b;
                tris[idx2 + 1] = nt;
                tris[idx2 + 2] = t;
                tris[idx2 + 3] = b;
                tris[idx2 + 4] = nb;
                tris[idx2 + 5] = nt;
            }
        }

        Mesh mesh = new Mesh { name = "SoftRimLiftMesh" };
        mesh.vertices = verts;
        mesh.colors = colors;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mf.mesh = mesh;
    }

    private Material CreateGuaranteedTransparentMaterial(Texture2D tex)
    {
        // Sprites/Default siempre respeta textura alpha + vertex colors en URP y Built-in
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("UI/Default");

        Material mat = new Material(shader);
        if (tex != null)
        {
            mat.mainTexture = tex;
        }
        return mat;
    }

    private void Update()
    {
        if (floorMat == null) return;

        if (transform.parent != null)
        {
            Vector3 e = transform.eulerAngles;
            if (Mathf.Abs(e.x) > 0.01f || Mathf.Abs(e.z) > 0.01f)
            {
                transform.rotation = Quaternion.Euler(0f, e.y, 0f);
            }
        }

        if (cachedFlag == null)
        {
            cachedFlag = FindFirstObjectByType<FlagEntity>();
        }

        bool isActive = false;
        if (cachedFlag != null)
        {
            if (role == ZoneRole.CenterFlagSpawn)
            {
                isActive = cachedFlag.State == FlagState.AtBase && cachedFlag.OccupyingTeamId == -1;
            }
            else if (cachedFlag.State == FlagState.Carried && CaptureFlagMode.Instance != null)
            {
                int carrierTeam = CaptureFlagMode.Instance.GetPlayerTeam(cachedFlag.CarrierClientId);
                isActive = (role == ZoneRole.Team0Base && carrierTeam == 0) ||
                           (role == ZoneRole.Team1Base && carrierTeam == 1);
            }
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed);
        float mult = isActive
            ? Mathf.Lerp(activeMinMultiplier, activeMaxMultiplier, pulse)
            : idleMultiplier;

        Color c = baseColor;
        c.a = Mathf.Clamp01(borderPeakAlpha * mult);
        floorMat.color = c;

        if (liftMat != null)
        {
            Color l = baseColor;
            l.a = Mathf.Clamp01(rimLiftAlpha * mult);
            liftMat.color = l;
        }
    }
}