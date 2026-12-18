using System.Collections.Generic;
using UnityEngine;

public class RaceTrackBuilder : MonoBehaviour
{
    public enum TrackThemeStyle
    {
        ClassicGauntlet,
        ChaosPinballRun
    }

    [Header("Estilo y Dimensiones Generales")]
    [SerializeField] private TrackThemeStyle trackStyle = TrackThemeStyle.ChaosPinballRun;
    [SerializeField] private float trackWidth = 38f;
    [SerializeField] private float startLength = 28f;
    [SerializeField] private float rampLength = 16f;
    [SerializeField] private float rampHeight = 5f;
    [SerializeField] private float finishLength = 34f;

    [Header("Prefabs Personalizados (Opcional: si va vacío, usa primitiva)")]
    [Tooltip("Prefab de obstáculo/parachoques tipo pinball (ej. bumpers, flippers o bolos)")]
    [SerializeField] private GameObject pinballPrefab;
    [SerializeField] private Vector3 pinballScaleMultiplier = Vector3.one;

    [Tooltip("Prefab de barra o aspa giratoria")]
    [SerializeField] private GameObject sweeperPrefab;
    [SerializeField] private Vector3 sweeperScaleMultiplier = Vector3.one;

    [Tooltip("Prefab de plataforma móvil")]
    [SerializeField] private GameObject movingPlatformPrefab;
    [SerializeField] private Vector3 movingPlatformScaleMultiplier = Vector3.one;

    [Tooltip("Prefab de bloque de empuje / bumper")]
    [SerializeField] private GameObject pushBlockPrefab;
    [SerializeField] private Vector3 pushBlockScaleMultiplier = Vector3.one;

    [Header("Seguridad de Bordes y Spawn Points")]
    [SerializeField] private float pushBlockSize = 3.2f;
    [SerializeField] private float edgeMargin = 2.2f;
    [SerializeField] private int spawnCount = 24;
    [SerializeField] private float spawnSpacingX = 2.5f;
    [SerializeField] private float spawnSpacingZ = 3.2f;

    [Header("Materiales Opcionales")]
    [SerializeField] private Material floorMaterial;
    [SerializeField] private Material accentFloorMaterial;
    [SerializeField] private Material obstacleMaterial;
    [SerializeField] private Material finishMaterial;

    [Header("Visibilidad de Triggers de Checkpoint y Meta")]
    [SerializeField] private bool showTriggerVolumesInScene = false;

    private const string GeneratedRootName = "Generated_FallGuysTrack_V2";

    [ContextMenu("Generar Circuito Fall Guys Completo")]
    public void GenerateTrack()
    {
        ClearGeneratedTrack();

        GameObject root = new GameObject(GeneratedRootName);
        root.transform.SetParent(transform, false);

        float z = 0f;
        float y = 0f;
        int checkpointIndex = 1;

        // 01. SALIDA
        GameObject startZone = CreateFolder("01_StartZone", root.transform);
        CreateBox("StartFloor", startZone.transform,
            new Vector3(0f, y - 0.5f, z + startLength * 0.5f),
            new Vector3(trackWidth, 1f, startLength),
            floorMaterial, "Ground");

        CreateSpawnPoints(startZone.transform, y + 0.5f, z + 5f);
        z += startLength;

        // 02. RAMPA + MESETA + CHECKPOINT 1
        GameObject sec1 = CreateFolder("02_Section_RampAndCheckpoint", root.transform);
        CreateRamp("Ramp_Ascent", sec1.transform,
            new Vector3(0f, y, z), trackWidth, rampLength, rampHeight,
            accentFloorMaterial != null ? accentFloorMaterial : floorMaterial, "Ground");
        z += rampLength;
        y += rampHeight;

        float plateauLen = 18f;
        CreateBox("Plateau_1", sec1.transform,
            new Vector3(0f, y - 0.5f, z + plateauLen * 0.5f),
            new Vector3(trackWidth, 1f, plateauLen),
            floorMaterial, "Ground");

        CreateCheckpoint(sec1.transform, checkpointIndex++,
            new Vector3(0f, y, z + plateauLen * 0.55f),
            trackWidth, respawnOffsetZ: -2.0f);
        z += plateauLen;

        // 03. SALTOS PROGRESIVOS + CHECKPOINT 2
        GameObject sec2 = CreateFolder("03_Section_JumpGaps", root.transform);
        float gap = 3.2f;
        float padLen = 11f;

        for (int i = 0; i < 4; i++)
        {
            float widthFactor = 1f - (i * 0.05f);
            CreateBox($"JumpPad_{i + 1}", sec2.transform,
                new Vector3(0f, y - 0.5f, z + gap + padLen * 0.5f),
                new Vector3(trackWidth * widthFactor, 1f, padLen),
                floorMaterial, "Ground");
            z += gap + padLen;
        }

        CreateCheckpoint(sec2.transform, checkpointIndex++,
            new Vector3(0f, y, z - padLen * 0.45f),
            trackWidth * 0.85f, respawnOffsetZ: -1.5f);

        // 04. GIRATORIOS / SWEEPERS + CHECKPOINT 3
        GameObject sec3 = CreateFolder("04_Section_Sweepers", root.transform);
        float sweeperLen = 50f;
        CreateBox("SweeperFloor", sec3.transform,
            new Vector3(0f, y - 0.5f, z + sweeperLen * 0.5f),
            new Vector3(trackWidth, 1f, sweeperLen),
            floorMaterial, "Ground");

        float[] sweeperOffsets = { 8f, 19f, 30f, 41f };
        Vector3[] sweeperSpeeds =
        {
            new Vector3(0f, 85f, 0f),
            new Vector3(0f, -110f, 0f),
            new Vector3(0f, 130f, 0f),
            new Vector3(0f, -145f, 0f)
        };

        for (int i = 0; i < sweeperOffsets.Length; i++)
        {
            SpawnSweeper(sec3.transform,
                new Vector3(0f, y + 0.65f, z + sweeperOffsets[i]),
                trackWidth * 0.9f,
                sweeperSpeeds[i % sweeperSpeeds.Length]);
        }

        CreateCheckpoint(sec3.transform, checkpointIndex++,
            new Vector3(0f, y, z + sweeperLen - 4f),
            trackWidth, respawnOffsetZ: -2.0f);
        z += sweeperLen;

        // 05. PLATAFORMAS MÓVILES + CHECKPOINT 4
        GameObject sec4 = CreateFolder("05_Section_MovingPlatforms", root.transform);
        CreateBox("MovingStartLedge", sec4.transform,
            new Vector3(0f, y - 0.5f, z + 3.5f),
            new Vector3(trackWidth, 1f, 7f),
            floorMaterial, "Ground");
        z += 7f;

        float platWidth = Mathf.Max(8f, trackWidth * 0.34f);
        float platLength = 7f;
        float platStepZ = 10f;
        float[] xPositions =
        {
            -trackWidth * 0.18f,
            trackWidth * 0.18f,
            -trackWidth * 0.12f,
            trackWidth * 0.12f
        };

        for (int i = 0; i < xPositions.Length; i++)
        {
            SpawnMovingPlatform(sec4.transform,
                new Vector3(xPositions[i], y - 0.5f, z + platLength * 0.5f),
                new Vector3(platWidth, 1f, platLength));
            z += platStepZ;
        }

        float endPlatLen = 9f;
        CreateBox("MovingEndPlatform", sec4.transform,
            new Vector3(0f, y - 0.5f, z + endPlatLen * 0.5f),
            new Vector3(trackWidth, 1f, endPlatLen),
            floorMaterial, "Ground");

        CreateCheckpoint(sec4.transform, checkpointIndex++,
            new Vector3(0f, y, z + endPlatLen * 0.6f),
            trackWidth, respawnOffsetZ: -1.5f);
        z += endPlatLen;

        // 06. ZONA PINBALL / BUMPERS ESCALONADOS + CHECKPOINT 5
        GameObject sec5 = CreateFolder("06_Section_PinballAndBumpers", root.transform);
        float bumperLen = 46f;
        CreateBox("BumperFloor", sec5.transform,
            new Vector3(0f, y - 0.5f, z + bumperLen * 0.5f),
            new Vector3(trackWidth, 1f, bumperLen),
            accentFloorMaterial != null ? accentFloorMaterial : floorMaterial, "Ground");

        Vector3 blockScale = new Vector3(pushBlockSize, 2.6f, pushBlockSize);
        float blockY = y + blockScale.y * 0.5f;
        float[] rowOffsets = { 6f, 13.5f, 21f, 28.5f, 36f };

        for (int r = 0; r < rowOffsets.Length; r++)
        {
            bool usePinballRow = (trackStyle == TrackThemeStyle.ChaosPinballRun) && (r % 2 == 1);
            int itemsInRow = usePinballRow ? 5 : ((r % 2 == 0) ? 4 : 3);
            float rowZ = z + rowOffsets[r];

            for (int c = 0; c < itemsInRow; c++)
            {
                float t = itemsInRow == 1 ? 0.5f : (float)c / (itemsInRow - 1);
                float clampedX = GetSafeX(t, trackWidth, pushBlockSize, edgeMargin);

                if (usePinballRow)
                {
                    SpawnPinballObstacle(sec5.transform, new Vector3(clampedX, y, rowZ), blockScale);
                }
                else
                {
                    SpawnPushBlock(sec5.transform, new Vector3(clampedX, blockY, rowZ), blockScale);
                }
            }
        }

        CreateCheckpoint(sec5.transform, checkpointIndex++,
            new Vector3(0f, y, z + bumperLen - 3.5f),
            trackWidth, respawnOffsetZ: -2.0f);
        z += bumperLen;

        // 07. BAJADA + OBSTÁCULOS FINALES + META
        GameObject finishZone = CreateFolder("07_DescentAndFinish", root.transform);
        CreateRamp("Ramp_Descent", finishZone.transform,
            new Vector3(0f, y, z), trackWidth, rampLength, -rampHeight,
            accentFloorMaterial != null ? accentFloorMaterial : floorMaterial, "Ground");
        z += rampLength;
        y -= rampHeight;

        CreateBox("FinalFloor", finishZone.transform,
            new Vector3(0f, y - 0.5f, z + finishLength * 0.5f),
            new Vector3(trackWidth, 1f, finishLength),
            floorMaterial, "Ground");

        SpawnSweeper(finishZone.transform,
            new Vector3(0f, y + 0.65f, z + finishLength * 0.30f),
            trackWidth * 0.9f,
            new Vector3(0f, 135f, 0f));

        if (trackStyle == TrackThemeStyle.ChaosPinballRun)
        {
            SpawnPinballObstacle(finishZone.transform, new Vector3(-trackWidth * 0.22f, y, z + finishLength * 0.48f), blockScale);
            SpawnPinballObstacle(finishZone.transform, new Vector3(0f, y, z + finishLength * 0.52f), blockScale);
            SpawnPinballObstacle(finishZone.transform, new Vector3(trackWidth * 0.22f, y, z + finishLength * 0.48f), blockScale);
        }

        SpawnSweeper(finishZone.transform,
            new Vector3(0f, y + 0.65f, z + finishLength * 0.66f),
            trackWidth * 0.9f,
            new Vector3(0f, -155f, 0f));

        CreateFinishLine(finishZone.transform,
            new Vector3(0f, y + 2.2f, z + finishLength - 3f),
            new Vector3(trackWidth, 4.4f, 2f));

        z += finishLength;

        // 08. KILLPLANE GENERAL
        GameObject hazardZone = CreateFolder("08_HazardZone", root.transform);
        GameObject killPlane = new GameObject("KillPlane");
        killPlane.transform.SetParent(hazardZone.transform, false);
        killPlane.transform.position = new Vector3(0f, y - 18f, z * 0.5f);

        BoxCollider killCol = killPlane.AddComponent<BoxCollider>();
        killCol.isTrigger = true;
        killCol.size = new Vector3(trackWidth * 5f, 1f, z + 60f);
        killPlane.AddComponent<KillPlaneTrigger>();
    }

    private void SpawnPinballObstacle(Transform parent, Vector3 floorPos, Vector3 fallbackScale)
    {
        if (pinballPrefab != null)
        {
            GameObject obj = InstantiatePrefab(pinballPrefab, parent, floorPos, Quaternion.identity, pinballScaleMultiplier);
            obj.name = "Pinball_Prefab";
            return;
        }

        // Fallback si no hay prefab asignado: bumper cilíndrico/cúbico con PushObstacle
        GameObject bumper = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bumper.name = "PinballBumper_Fallback";
        bumper.transform.SetParent(parent, false);
        bumper.transform.localPosition = floorPos + new Vector3(0f, 1.3f, 0f);
        bumper.transform.localScale = new Vector3(fallbackScale.x * 0.75f, 1.3f, fallbackScale.z * 0.75f);

        Rigidbody rb = bumper.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        ApplyMaterial(bumper, obstacleMaterial);
        bumper.AddComponent<PushObstacle>();
    }

    private void SpawnSweeper(Transform parent, Vector3 centerPos, float barLength, Vector3 eulerSpeed)
    {
        if (sweeperPrefab != null)
        {
            GameObject obj = InstantiatePrefab(sweeperPrefab, parent, centerPos, Quaternion.identity, sweeperScaleMultiplier);
            obj.name = "Sweeper_Prefab";

            if (obj.GetComponent<RotatingObstacle>() == null)
            {
                RotatingObstacle rot = obj.AddComponent<RotatingObstacle>();
                rot.SetRotationSpeed(eulerSpeed);
            }
            return;
        }

        GameObject pivot = new GameObject("SweeperPivot");
        pivot.transform.SetParent(parent, false);
        pivot.transform.localPosition = centerPos;

        GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = "SweeperBar";
        bar.transform.SetParent(pivot.transform, false);
        bar.transform.localPosition = Vector3.zero;
        bar.transform.localScale = new Vector3(barLength, 0.75f, 0.75f);

        Rigidbody rb = bar.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        ApplyMaterial(bar, obstacleMaterial);
        bar.AddComponent<PushObstacle>();

        RotatingObstacle rotFallback = pivot.AddComponent<RotatingObstacle>();
        rotFallback.SetRotationSpeed(eulerSpeed);
    }

    private void SpawnMovingPlatform(Transform parent, Vector3 localPos, Vector3 scale)
    {
        if (movingPlatformPrefab != null)
        {
            GameObject obj = InstantiatePrefab(movingPlatformPrefab, parent, localPos, Quaternion.identity, movingPlatformScaleMultiplier);
            obj.name = "MovingPlatform_Prefab";
            TrySetTag(obj, "Ground");
            return;
        }

        GameObject plat = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plat.name = "MovingPlatform";
        plat.transform.SetParent(parent, false);
        plat.transform.localPosition = localPos;
        plat.transform.localScale = scale;

        TrySetTag(plat, "Ground");
        ApplyMaterial(plat, floorMaterial);
        plat.AddComponent<MovingPlatformObstacle>();
    }

    private void SpawnPushBlock(Transform parent, Vector3 localPos, Vector3 scale)
    {
        if (pushBlockPrefab != null)
        {
            GameObject obj = InstantiatePrefab(pushBlockPrefab, parent, localPos, Quaternion.identity, pushBlockScaleMultiplier);
            obj.name = "PushBlock_Prefab";
            return;
        }

        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = "PushBlock";
        block.transform.SetParent(parent, false);
        block.transform.localPosition = localPos;
        block.transform.localScale = scale;

        Rigidbody rb = block.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        ApplyMaterial(block, obstacleMaterial);
        block.AddComponent<PushObstacle>();
    }

    private GameObject InstantiatePrefab(GameObject prefab, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scaleMult)
    {
        GameObject instance;
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            instance = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, parent);
        }
        else
        {
            instance = Instantiate(prefab, parent);
        }
#else
        instance = Instantiate(prefab, parent);
#endif
        instance.transform.localPosition = localPos;
        instance.transform.localRotation = localRot;
        instance.transform.localScale = Vector3.Scale(prefab.transform.localScale, scaleMult);
        return instance;
    }

    private float GetSafeX(float normalizedT, float width, float objWidth, float margin)
    {
        float halfTrack = width * 0.5f;
        float halfObj = objWidth * 0.5f;
        float maxAbsX = Mathf.Max(0f, halfTrack - halfObj - margin);
        return Mathf.Lerp(-maxAbsX, maxAbsX, Mathf.Clamp01(normalizedT));
    }

    [ContextMenu("Limpiar Circuito Generado")]
    public void ClearGeneratedTrack()
    {
        string[] oldNames =
        {
            GeneratedRootName,
            "Generated_FallGuysTrack_Final",
            "Generated_FallGuysTrack_XXL",
            "Generated_FallGuysTrack_XL",
            "Generated_FallGuysTrack_Wide",
            "Generated_FallGuysTrack"
        };

        foreach (string n in oldNames)
        {
            Transform existing = transform.Find(n);
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }
        }
    }

    private GameObject CreateFolder(string folderName, Transform parent)
    {
        GameObject obj = new GameObject(folderName);
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private void CreateBox(string objName, Transform parent, Vector3 localPos, Vector3 scale, Material mat, string tagName)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = objName;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPos;
        cube.transform.localScale = scale;

        TrySetTag(cube, tagName);
        ApplyMaterial(cube, mat);
    }

    private void CreateRamp(string objName, Transform parent, Vector3 startPos, float width, float length, float height, Material mat, string tagName)
    {
        GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ramp.name = objName;
        ramp.transform.SetParent(parent, false);

        float slopeLength = Mathf.Sqrt(length * length + height * height);
        float thickness = 0.6f;
        float angleRad = Mathf.Atan2(-height, length);
        float angleDeg = angleRad * Mathf.Rad2Deg;

        Vector3 midPoint = startPos + new Vector3(0f, height * 0.5f, length * 0.5f);
        Vector3 normalOffset = new Vector3(0f, -thickness * 0.5f / Mathf.Max(0.2f, Mathf.Cos(angleRad)), 0f);

        ramp.transform.localPosition = midPoint + normalOffset;
        ramp.transform.localRotation = Quaternion.Euler(angleDeg, 0f, 0f);
        ramp.transform.localScale = new Vector3(width, thickness, slopeLength);

        TrySetTag(ramp, tagName);
        ApplyMaterial(ramp, mat);
    }

    private void CreateSpawnPoints(Transform parent, float yPos, float zPos)
    {
        GameObject containerObj = new GameObject("SpawnPoints");
        containerObj.transform.SetParent(parent, false);
        containerObj.transform.localPosition = new Vector3(0f, yPos, zPos);

        SceneSpawnPoints spawnComp = containerObj.AddComponent<SceneSpawnPoints>();
        List<Transform> points = new List<Transform>();

        int cols = Mathf.Max(1, Mathf.FloorToInt((trackWidth - 4f) / spawnSpacingX));
        for (int i = 0; i < spawnCount; i++)
        {
            int col = i % cols;
            int row = i / cols;

            float xOffset = (col - (cols - 1) * 0.5f) * spawnSpacingX;
            float zOffset = -row * spawnSpacingZ;

            GameObject sp = new GameObject($"Spawn_{i}");
            sp.transform.SetParent(containerObj.transform, false);
            sp.transform.localPosition = new Vector3(xOffset, 0f, zOffset);
            points.Add(sp.transform);
        }

        spawnComp.spawnPoints = points.ToArray();
    }

    private void CreateCheckpoint(Transform parent, int index, Vector3 floorPos, float width, float respawnOffsetZ = -1.5f)
    {
        GameObject cpObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cpObj.name = $"Checkpoint_{index}";
        cpObj.transform.SetParent(parent, false);
        cpObj.transform.localPosition = floorPos + new Vector3(0f, 1.8f, 0f);
        cpObj.transform.localScale = new Vector3(width, 3.6f, 1.4f);

        BoxCollider col = cpObj.GetComponent<BoxCollider>();
        col.isTrigger = true;

        Renderer rend = cpObj.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.enabled = showTriggerVolumesInScene;
        }

        GameObject respawnChild = new GameObject($"RespawnPoint_{index}");
        respawnChild.transform.SetParent(parent, false);
        respawnChild.transform.localPosition = floorPos + new Vector3(0f, 0.8f, respawnOffsetZ);

        if (Physics.Raycast(respawnChild.transform.position + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 12f))
        {
            respawnChild.transform.position = hit.point + Vector3.up * 0.5f;
        }

        CheckpointTrigger cpTrigger = cpObj.AddComponent<CheckpointTrigger>();
#if UNITY_EDITOR
        UnityEditor.SerializedObject so = new UnityEditor.SerializedObject(cpTrigger);
        UnityEditor.SerializedProperty prop = so.FindProperty("respawnPoint");
        if (prop != null)
        {
            prop.objectReferenceValue = respawnChild.transform;
            so.ApplyModifiedProperties();
        }
#endif
    }

    private void CreateFinishLine(Transform parent, Vector3 localPos, Vector3 size)
    {
        GameObject finishObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        finishObj.name = "FinishLineTrigger";
        finishObj.transform.SetParent(parent, false);
        finishObj.transform.localPosition = localPos;
        finishObj.transform.localScale = size;

        BoxCollider col = finishObj.GetComponent<BoxCollider>();
        col.isTrigger = true;

        Renderer rend = finishObj.GetComponent<Renderer>();
        if (rend != null)
        {
            if (finishMaterial != null)
            {
                rend.sharedMaterial = finishMaterial;
                rend.enabled = true;
            }
            else
            {
                rend.enabled = showTriggerVolumesInScene;
            }
        }

        finishObj.AddComponent<FinishLineTrigger>();
    }

    private void TrySetTag(GameObject obj, string tagName)
    {
        if (string.IsNullOrEmpty(tagName)) return;
        try
        {
            obj.tag = tagName;
        }
        catch (UnityException)
        {
            Debug.LogWarning($"[RaceTrackBuilder] El tag '{tagName}' no existe en Tag Manager.");
        }
    }

    private void ApplyMaterial(GameObject obj, Material mat)
    {
        if (mat == null) return;
        Renderer rend = obj.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.sharedMaterial = mat;
        }
    }
}