using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PlayerController : NetworkBehaviour
{
    [Header("Movimiento y Salto")]
    public float speed = 5f;
    public float jumpForce = 5f;
    // Añade esta variable en tu clase
    private float lastJumpTime = -1f;
    [SerializeField] private float coyoteTime = 0.14f;
    [SerializeField] private float knockbackDuration = 0.25f;
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private Transform groundCheckPoint;
    [SerializeField] private float groundCheckRadius = 0.35f;
    private float clientLastJumpTime = -10f;
    private float serverLastJumpTime = -10f;
    [SerializeField] private float jumpCooldown = 0.25f;
    private float clientCoyoteTimer = 0f;


    [Header("Golpe Cuerpo a Cuerpo (Empuje + Stun)")]
    [SerializeField] private Key meleeKey = Key.Q;
    [SerializeField] private float meleeCooldown = 0.7f;
    [SerializeField] private float meleeRange = 2.2f;
    [SerializeField] private float meleeRadius = 1.3f;
    [SerializeField] private float meleeStunDuration = 1.6f;
    [SerializeField] private float meleePushForce = 7.5f;
    [SerializeField] private float meleeUpwardLift = 2.5f;
    [SerializeField] private int meleeHitsToDropFlag = 2;
    [SerializeField] private AudioClip meleeSwingClip;
    [SerializeField] private Color meleeVisualColor = new Color(1f, 0.45f, 0.1f, 0.65f);

    [Header("Input System (Actions)")]
    [SerializeField] private InputActionReference moveAction; // Value -> Vector2 (WASD / Flechas / Stick)
    [SerializeField] private InputActionReference jumpAction; // Button (Space)
    [SerializeField] private InputActionReference meleeAction; // Button (ej. clic/tecla melee)
    [SerializeField] private InputActionReference colorAction; // Button (C)
    [SerializeField] private InputActionReference shootAction; // Button (F)

    [Header("Referencias UI, Modelo y Audio")]
    public TextMeshProUGUI userName;
    public GameObject panel;
    public GameObject menuManager;
    public ColorSelectionManager colorSelectionManager;
    [SerializeField] private Transform modelRoot;
    public AudioSource audioSource;
    public AudioClip jumpClip;

    [Header("Colores de Nombre por Equipo")]
    [SerializeField] private Color teamAColor = new Color(0.25f, 0.6f, 1f, 1f);
    [SerializeField] private Color teamBColor = new Color(1f, 0.3f, 0.3f, 1f);

    [Header("Configuración de Disparo")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform firePoint;

    private Renderer playerRenderer;
    private Material playerMaterialInstance;
    private Rigidbody rb;
    private bool materialAppliedPendingManager;
    private Color defaultNameColor = Color.white;
    private bool hasCachedDefaultNameColor;

    private Vector3 inputVector;
    private Vector3 lastSentInput;
    private bool hasSentZeroInput = true;

    public bool isGrounded;
    private float coyoteTimer;
    private float knockbackTimer;
    private float stunTimer;
    private float lastMeleeTimeServer;

    private FlagEntity carriedFlag;
    private int flagHitCount;
    private bool isDeadOrRespawning;

    private Vector3? lastCheckpointPos;
    private Quaternion lastCheckpointRot;

    [Header("Estado de Power-Ups")]
    [SerializeField] private float baseMoveSpeed = 7f;
    [SerializeField] private float baseJumpForce = 10f;
    [Header("Visual Escudo de Bandera")]
    [SerializeField] private GameObject flagShieldVisual;
    [Header("Visual power up plataformas")]
    [SerializeField] private GameObject platformVisual;


    public readonly NetworkVariable<bool> hasFlagShieldNet = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<bool> hasSpeedBoostNet = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<bool> hasPlatformImmunityNet = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private Coroutine speedBoostRoutine;
    private Coroutine platformImmunityRoutine;


    public void GrantFlagShieldServer(bool enabled)
    {
        if (!IsServer) return;

        hasFlagShieldNet.Value = enabled;
        OnFlagShieldChangedClientRpc(enabled);
    }

    public bool TryConsumeFlagShieldServer()
    {
        if (!IsServer || !hasFlagShieldNet.Value) return false;

        hasFlagShieldNet.Value = false;
        OnFlagShieldChangedClientRpc(false);
        return true;
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void OnFlagShieldChangedClientRpc(bool active)
    {
        if (flagShieldVisual != null)
        {
            flagShieldVisual.SetActive(active);
        }
    }

    public FlagEntity CarriedFlag => carriedFlag;
    public bool IsDeadOrRespawning => isDeadOrRespawning;

    private PlayerAnimatorBridge animBridge;

    private readonly NetworkVariable<int> playerMaterialIndex = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<Color> playerColor = new(
        Color.white,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<FixedString32Bytes> playerName = new(
        "AwA",
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<int> playerTeam = new(
        -1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<bool> isReady = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<bool> isGroundedNet = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<bool> isStunnedNet = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<int> flagHitsNet = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<bool> isCarryingFlagNet = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<bool> isDeadNet = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );




    public bool HasFlagShield => hasFlagShieldNet.Value;
    public bool HasSpeedBoost => hasSpeedBoostNet.Value;
    public bool HasPlatformImmunity => hasPlatformImmunityNet.Value;


    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        animBridge = GetComponent<PlayerAnimatorBridge>();
        if (animBridge == null)
        {
            animBridge = GetComponentInChildren<PlayerAnimatorBridge>(true);
        }

        if (userName != null && !hasCachedDefaultNameColor)
        {
            defaultNameColor = userName.color;
            hasCachedDefaultNameColor = true;
        }

        RefreshVisualRenderer();
    }

    private void RefreshVisualRenderer()
    {
        if (modelRoot != null)
        {
            playerRenderer = modelRoot.GetComponentInChildren<Renderer>(true);
        }

        if (playerRenderer == null)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject != gameObject)
                {
                    playerRenderer = r;
                    break;
                }
            }
        }

        if (playerRenderer == null)
        {
            playerRenderer = GetComponent<Renderer>();
        }

        if (playerRenderer != null)
        {
            playerMaterialInstance = playerRenderer.material;
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        RefreshVisualRenderer();
        RefreshPauseReference(resetPauseState: true);

        playerMaterialIndex.OnValueChanged += OnMaterialIndexChanged;
        playerName.OnValueChanged += OnNameChanged;
        playerTeam.OnValueChanged += OnTeamChanged;
        isStunnedNet.OnValueChanged += OnStunnedChanged;

        if (animBridge != null)
        {
            animBridge.SetStunned(isStunnedNet.Value);
        }

        if (IsServer)
        {
            if (rb != null) rb.isKinematic = false;

            ColorSelectionManager colorMgr = GetColorSelectionManager();
            int assignedIndex = colorMgr != null
                ? colorMgr.AssignFirstAvailableMaterialIndexServer(OwnerClientId)
                : 0;

            playerMaterialIndex.Value = assignedIndex;
            playerName.Value = $"Player_{OwnerClientId}";

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += OnSceneLoadedServer;
            }

            RefreshTeamFromActiveModeServer();
            PlaceAtSpawnPointServer();
        }
        else
        {
            if (rb != null) rb.isKinematic = true;
        }

        if (userName != null)
        {
            if (!hasCachedDefaultNameColor)
            {
                defaultNameColor = userName.color;
                hasCachedDefaultNameColor = true;
            }
            userName.text = playerName.Value.ToString();
            ApplyTeamNameColor(playerTeam.Value);
        }

        if (IsOwner)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            isReady.OnValueChanged += OnReadyStateChanged;
        }

        ApplyMaterial(playerMaterialIndex.Value);
    }

    public override void OnNetworkDespawn()
    {
        playerMaterialIndex.OnValueChanged -= OnMaterialIndexChanged;
        playerName.OnValueChanged -= OnNameChanged;
        playerTeam.OnValueChanged -= OnTeamChanged;
        isStunnedNet.OnValueChanged -= OnStunnedChanged;

        if (IsServer)
        {
            inputVector = Vector3.zero;
            knockbackTimer = 0f;
            stunTimer = 0f;
            isGroundedNet.Value = false;

            ColorSelectionManager colorMgr = GetColorSelectionManager();

            if (colorMgr != null)
            {
                colorMgr.ReleaseColorServer(OwnerClientId);
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= OnSceneLoadedServer;
            }
        }

        if (IsOwner)
        {
            isReady.OnValueChanged -= OnReadyStateChanged;
        }

        base.OnNetworkDespawn();
    }

    private void OnStunnedChanged(bool previousValue, bool newValue)
    {
        if (animBridge != null)
        {
            animBridge.SetStunned(newValue);
        }
    }

    private void OnSceneLoadedServer(
        string sceneName,
        LoadSceneMode loadSceneMode,
        List<ulong> clientsCompleted,
        List<ulong> clientsTimedOut)
    {
        if (!IsServer) return;

        RefreshPauseReference(resetPauseState: true);
        ResetForNewMinigameServer();
        RefreshTeamFromActiveModeServer();
        PlaceAtSpawnPointServer();
    }

    public void RefreshTeamFromActiveModeServer()
    {
        if (!IsServer) return;

        int resolvedTeam = -1;

        if (CaptureFlagMode.Instance != null)
        {
            resolvedTeam = CaptureFlagMode.Instance.GetPlayerTeam(OwnerClientId);
        }
        else if (FootballMode.Instance != null)
        {
            resolvedTeam = FootballMode.Instance.GetPlayerTeam(OwnerClientId);
        }

        playerTeam.Value = resolvedTeam;
    }

    public void SetPlayerTeamServer(int teamId)
    {
        if (!IsServer) return;
        playerTeam.Value = teamId;
    }

    private void OnTeamChanged(int previousValue, int newValue)
    {
        ApplyTeamNameColor(newValue);
    }

    private void ApplyTeamNameColor(int teamId)
    {
        if (userName == null) return;

        if (!hasCachedDefaultNameColor)
        {
            defaultNameColor = userName.color;
            hasCachedDefaultNameColor = true;
        }

        if (teamId == 0)
        {
            userName.color = teamAColor;
        }
        else if (teamId == 1)
        {
            userName.color = teamBColor;
        }
        else
        {
            userName.color = defaultNameColor;
        }
    }

    public void SetCheckpointServer(Vector3 position, Quaternion rotation)
    {
        if (!IsServer) return;

        if (!lastCheckpointPos.HasValue || Vector3.Distance(lastCheckpointPos.Value, position) > 0.25f)
        {
            lastCheckpointPos = position;
            lastCheckpointRot = rotation;
        }
    }

    public void ResetCheckpointServer()
    {
        if (!IsServer) return;
        lastCheckpointPos = null;
    }

    public void RespawnAtLastCheckpointServer()
    {
        if (!IsServer) return;

        if (lastCheckpointPos.HasValue)
        {
            TeleportToServer(lastCheckpointPos.Value, lastCheckpointRot);
        }
        else
        {
            PlaceAtSpawnPointServer();
        }
    }

    public void ApplyKnockbackServer(Vector3 impulse)
    {
        if (!IsServer || rb == null || isDeadOrRespawning) return;

        knockbackTimer = knockbackDuration;
        rb.AddForce(impulse, ForceMode.Impulse);
    }

    public void SetCarriedFlagServer(FlagEntity flag)
    {
        if (!IsServer) return;
        carriedFlag = flag;
        flagHitCount = 0;
        isCarryingFlagNet.Value = true;
        flagHitsNet.Value = 0;
    }

    public void ClearCarriedFlagServer()
    {
        if (!IsServer) return;
        carriedFlag = null;
        flagHitCount = 0;
        isCarryingFlagNet.Value = false;
        flagHitsNet.Value = 0;
    }

    public void DropCarriedFlagServer()
    {
        if (!IsServer || carriedFlag == null) return;
        FlagEntity flagToDrop = carriedFlag;
        ClearCarriedFlagServer();
        flagToDrop.DropAtPositionServer(transform.position);
    }

    public void ApplyHitPushAndStunServer(Vector3 pushImpulse, float duration, int hitsToDrop)
    {
        if (!IsServer || isDeadOrRespawning) return;

        stunTimer = Mathf.Max(stunTimer, duration);
        knockbackTimer = Mathf.Max(knockbackTimer, duration * 0.65f);
        isStunnedNet.Value = true;
        inputVector = Vector3.zero;

        if (rb != null)
        {
            rb.linearVelocity = new Vector3(0f, Mathf.Max(0f, rb.linearVelocity.y), 0f);
            rb.AddForce(pushImpulse, ForceMode.Impulse);
        }

        if (carriedFlag != null)
        {
            flagHitCount++;
            flagHitsNet.Value = flagHitCount;

            if (flagHitCount >= hitsToDrop)
            {
                DropCarriedFlagServer();
            }
        }
    }

    public void KillByLavaAndRespawnServer()
    {
        if (!IsServer || isDeadOrRespawning) return;

        isDeadOrRespawning = true;
        isDeadNet.Value = true;
        stunTimer = 0f;
        isStunnedNet.Value = false;
        knockbackTimer = 0f;
        inputVector = Vector3.zero;

        if (carriedFlag != null)
        {
            DropCarriedFlagServer();
        }

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        SetPlayerVisualsVisibleClientRpc(false);

        if (CaptureFlagMode.Instance != null)
        {
            CaptureFlagMode.Instance.SchedulePlayerRespawnServer(this);
        }
        else if (HexagoniaMode.Instance != null)
        {
            // En Hexagonia no respawnea: queda eliminado hasta fin de ronda
        }
        else
        {
            RespawnFromLavaServer();
        }
    }

    public void RespawnFromLavaServer()
    {
        if (!IsServer) return;

        isDeadOrRespawning = false;
        isDeadNet.Value = false;
        flagHitCount = 0;
        flagHitsNet.Value = 0;
        stunTimer = 0f;
        isStunnedNet.Value = false;
        knockbackTimer = 0f;

        if (rb != null)
        {
            rb.isKinematic = false;
        }

        PlaceAtSpawnPointServer();
        SetPlayerVisualsVisibleClientRpc(true);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void SetPlayerVisualsVisibleClientRpc(bool visible)
    {
        RefreshVisualRenderer();
        if (playerRenderer != null)
        {
            playerRenderer.enabled = visible;
        }
        if (userName != null)
        {
            userName.gameObject.SetActive(visible);
        }
        if (visible)
        {
            ApplyMaterial(playerMaterialIndex.Value);
            ApplyTeamNameColor(playerTeam.Value);
        }
    }

    private void OnReadyStateChanged(bool previousValue, bool newValue)
    {
        if (IsOwner && LobbyManager.Instance != null)
        {
            LobbyManager.Instance.UpdateLocalReadyUI(newValue);
        }
    }

    public void PlaceAtSpawnPointServer()
    {
        if (!IsServer) return;

        RefreshTeamFromActiveModeServer();

        SceneSpawnPoints spawnContainer = FindFirstObjectByType<SceneSpawnPoints>();
        if (spawnContainer == null) return;

        Transform[] sourceArray = spawnContainer.spawnPoints;
        if (playerTeam.Value >= 0)
        {
            sourceArray = spawnContainer.GetSpawnsForTeam(playerTeam.Value);
        }

        if (sourceArray == null || sourceArray.Length == 0) return;

        List<Transform> validSpawns = new List<Transform>(sourceArray.Length);
        foreach (Transform sp in sourceArray)
        {
            if (sp != null) validSpawns.Add(sp);
        }

        if (validSpawns.Count == 0) return;

        int index = (int)(OwnerClientId % (ulong)validSpawns.Count);
        Transform targetSpawn = validSpawns[index];
        TeleportToServer(targetSpawn.position, targetSpawn.rotation);
    }

    public void TeleportToServer(Vector3 position, Quaternion rotation)
    {
        if (!IsServer) return;

        knockbackTimer = 0f;
        stunTimer = 0f;
        isStunnedNet.Value = false;

        if (rb != null)
        {
            bool wasKinematic = rb.isKinematic;
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = position;
            rb.rotation = rotation;
            rb.isKinematic = wasKinematic;
        }

        transform.SetPositionAndRotation(position, rotation);

        if (TryGetComponent<NetworkTransform>(out NetworkTransform netTransform))
        {
            netTransform.Teleport(position, rotation, transform.localScale);
        }
    }

    private void OnColorChanged(Color previousValue, Color newValue)
    {
        ApplyColor(newValue);
    }

    private void OnNameChanged(FixedString32Bytes previousValue, FixedString32Bytes newValue)
    {
        if (userName != null)
        {
            userName.text = newValue.ToString();
        }
        // Si somos el servidor, actualizamos también el leaderboard global
        if (IsServer && GameManager.Instance != null)
        {
            GameManager.Instance.UpdatePlayerNameServer(OwnerClientId, newValue);
        }
    }

    private void ApplyColor(Color newColor)
    {
        if (playerMaterialInstance != null)
        {
            playerMaterialInstance.color = newColor;
        }
        else if (playerRenderer != null)
        {
            playerRenderer.material.color = newColor;
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestColorChangeServerRpc()
    {
        playerColor.Value = new Color(Random.value, Random.value, Random.value, 1f);
    }

    public void ToggleReady()
    {
        if (IsOwner)
        {
            ToggleReadyServerRpc();
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ToggleReadyServerRpc()
    {
        isReady.Value = !isReady.Value;

        if (LobbyManager.Instance != null)
        {
            LobbyManager.Instance.UpdateButtons();
        }
    }

    private bool IsMinigameCountdownActive()
    {
        if (HexagoniaMode.Instance != null && HexagoniaMode.Instance.IsCountdownActive)
            return true;

        if (MinigameIntroOverlay.Instance != null && MinigameIntroOverlay.Instance.IsCountdownActive)
            return true;

        return false;
    }

    private void Update()
    {
        if (materialAppliedPendingManager && GetColorSelectionManager() != null)
        {
            ApplyMaterial(playerMaterialIndex.Value);
        }

        if (!IsOwner) return;

        // Actualizamos el coyoteTimer local del cliente usando isGroundedNet.Value
        if (isGroundedNet.Value && (Time.time - clientLastJumpTime >= jumpCooldown))
        {
            clientCoyoteTimer = coyoteTime;
        }
        else
        {
            clientCoyoteTimer = Mathf.Max(0f, clientCoyoteTimer - Time.deltaTime);
        }

        HandleCursorOnClick();

        if (IsMinigameCountdownActive())
        {
            SendInputIfChanged(Vector3.zero);
            return;
        }

        float h = 0f;
        float v = 0f;

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            if (moveAction != null && moveAction.action != null)
            {
                Vector2 moveInput = moveAction.action.ReadValue<Vector2>();
                h = moveInput.x;
                v = moveInput.y;
            }
            else if (Keyboard.current != null)
            {
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) h -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) h += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) v -= 1f;
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) v += 1f;
            }

            bool jumpPressed = jumpAction != null && jumpAction.action != null
                ? jumpAction.action.WasPressedThisFrame()
                : (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame);

            if (jumpPressed)
            {
                bool canJump = !isStunnedNet.Value
                               && !isDeadOrRespawning
                               && (isGroundedNet.Value || clientCoyoteTimer > 0f)
                               && (Time.time - clientLastJumpTime >= jumpCooldown);

                if (canJump)
                {
                    clientLastJumpTime = Time.time;
                    clientCoyoteTimer = 0f;

                    animBridge?.NotifyJump();
                    RequestJumpServerRpc();
                }
            }

            bool meleePressed = meleeAction != null && meleeAction.action != null
                ? meleeAction.action.WasPressedThisFrame()
                : (Keyboard.current != null && Keyboard.current[meleeKey].wasPressedThisFrame);

            if (meleePressed)
            {
                if (!isStunnedNet.Value && !isDeadOrRespawning && Time.time - lastMeleeTimeServer >= meleeCooldown)
                {
                    animBridge?.NotifyAttack();
                }
                RequestMeleeAttackServerRpc();
            }

        }

        Vector3 desiredMove = ComputeCameraRelativeDirection(h, v);
        SendInputIfChanged(desiredMove);
    }


    private void HandleCursorOnClick()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == "WinnerScreen" || sceneName == "MainMenu")
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            bool overUi = UnityEngine.EventSystems.EventSystem.current != null &&
                          UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

            if (!overUi)
            {
                PausaManager pause = GetPauseManager();
                if (pause != null && pause.IsPaused)
                {
                    pause.DesactivePausa();
                }

                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }

    private void RefreshPauseReference(bool resetPauseState)
    {
        panel = null;
        menuManager = null;

        PausaManager pause = GetPauseManager();
        if (pause != null && resetPauseState)
        {
            pause.DesactivePausa();
        }
    }

    private PausaManager GetPauseManager()
    {
        if (PausaManager.Instance != null)
        {
            menuManager = PausaManager.Instance.gameObject;
            panel = PausaManager.Instance.panel;
            return PausaManager.Instance;
        }

        if (menuManager == null)
        {
            Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Transform t in allTransforms)
            {
                if (t.CompareTag("PanelPausa"))
                {
                    panel = t.gameObject;
                    menuManager = panel;
                    break;
                }
            }
        }

        return menuManager != null ? menuManager.GetComponent<PausaManager>() : null;
    }

    private Vector3 ComputeCameraRelativeDirection(float h, float v)
    {
        Vector3 localInput = new Vector3(h, 0f, v);
        if (localInput.sqrMagnitude < 0.01f)
        {
            return Vector3.zero;
        }

        localInput.Normalize();

        Camera mainCam = Camera.main;
        if (mainCam == null) return localInput;

        Vector3 forward = mainCam.transform.forward;
        Vector3 right = mainCam.transform.right;
        forward.y = 0f;
        right.y = 0f;

        if (forward.sqrMagnitude < 0.0001f && right.sqrMagnitude < 0.0001f)
            return localInput;

        forward.Normalize();
        right.Normalize();

        Vector3 dir = (forward * localInput.z) + (right * localInput.x);
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.zero;
    }

    private void SendInputIfChanged(Vector3 desiredMove)
    {
        if (desiredMove.sqrMagnitude < 0.0001f)
        {
            if (!hasSentZeroInput)
            {
                lastSentInput = Vector3.zero;
                hasSentZeroInput = true;
                SubmitInputServerRpc(Vector3.zero);
            }
            return;
        }

        hasSentZeroInput = false;
        if ((desiredMove - lastSentInput).sqrMagnitude > 0.0025f)
        {
            lastSentInput = desiredMove;
            SubmitInputServerRpc(desiredMove);
        }
    }

    private void FixedUpdate()
    {
        if (!IsServer || rb == null) return;
        if (externalPlatformDeltaServer.sqrMagnitude > 0.0000001f)
        {
            if (rb.isKinematic)
            {
                transform.position += externalPlatformDeltaServer;
            }
            else
            {
                rb.MovePosition(rb.position + externalPlatformDeltaServer);
            }
            externalPlatformDeltaServer = Vector3.zero;
        }
        if (isDeadOrRespawning) return;

        bool groundDetectedNow = HasGroundBelowServer();
        if (groundDetectedNow)
        {
            isGrounded = true;
            coyoteTimer = coyoteTime;
        }
        else
        {
            isGrounded = false;
            coyoteTimer -= Time.fixedDeltaTime;
        }

        if (isGroundedNet.Value != isGrounded)
        {
            isGroundedNet.Value = isGrounded;
        }

        if (stunTimer > 0f)
        {
            stunTimer -= Time.fixedDeltaTime;
            if (stunTimer <= 0f)
            {
                stunTimer = 0f;
                isStunnedNet.Value = false;
            }
        }

        if (knockbackTimer > 0f)
        {
            knockbackTimer -= Time.fixedDeltaTime;
        }
        else if (stunTimer <= 0f)
        {
            Vector3 targetVelocity = inputVector * speed;
            rb.linearVelocity = new Vector3(targetVelocity.x, rb.linearVelocity.y, targetVelocity.z);
        }

        if (stunTimer <= 0f && inputVector.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(inputVector, Vector3.up);
            rb.MoveRotation(targetRot);
        }

        rb.angularVelocity = Vector3.zero;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SubmitInputServerRpc(Vector3 newInput)
    {
        if (IsMinigameCountdownActive())
        {
            inputVector = Vector3.zero;
            return;
        }

        if (stunTimer > 0f || isDeadOrRespawning)
        {
            inputVector = Vector3.zero;
            return;
        }

        inputVector = newInput;
    }

    // 1. Añade estas variables arriba en tu PlayerController
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestJumpServerRpc()
    {
        if (IsMinigameCountdownActive()) return;
        if (rb == null || isDeadOrRespawning || stunTimer > 0f) return;

        if (Time.time - serverLastJumpTime < jumpCooldown) return;

        if (isGrounded || coyoteTimer > 0f)
        {
            serverLastJumpTime = Time.time;

            Vector3 vel = rb.linearVelocity;
            if (vel.y < 0f) vel.y = 0f;
            rb.linearVelocity = vel;

            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
            PlayJumpSoundClientRpc();
            NotifyJumpClientRpc();

            isGrounded = false;
            isGroundedNet.Value = false;
            coyoteTimer = 0f;
        }
    }



    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestMeleeAttackServerRpc()
    {
        if (isDeadOrRespawning || stunTimer > 0f) return;
        if (Time.time - lastMeleeTimeServer < meleeCooldown) return;

        lastMeleeTimeServer = Time.time;
        NotifyAttackClientRpc();

        Vector3 hitCenter = transform.position + transform.forward * (meleeRange * 0.65f) + Vector3.up * 0.8f;
        PlayMeleeSwingClientRpc(hitCenter, transform.rotation, meleeRadius);

        Collider[] hits = Physics.OverlapSphere(hitCenter, meleeRadius, ~0, QueryTriggerInteraction.Collide);

        int attackerTeam = playerTeam.Value;

        HashSet<PlayerController> hitTargets = new HashSet<PlayerController>();

        foreach (Collider col in hits)
        {
            if (col.gameObject == gameObject || col.transform.IsChildOf(transform))
                continue;

            PlayerController target = col.GetComponent<PlayerController>();
            if (target == null) target = col.GetComponentInParent<PlayerController>();

            if (target == null || target == this || target.IsDeadOrRespawning)
                continue;

            if (!hitTargets.Add(target))
                continue;

            if (attackerTeam >= 0 && attackerTeam == target.playerTeam.Value)
                continue;

            Vector3 pushDir = target.transform.position - transform.position;
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.001f)
            {
                pushDir = transform.forward;
            }
            pushDir.Normalize();

            Vector3 impulse = pushDir * meleePushForce + Vector3.up * meleeUpwardLift;
            target.ApplyHitServer(target, impulse);
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void NotifyJumpClientRpc()
    {
        if (!IsOwner)
        {
            animBridge?.NotifyJump();
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void NotifyAttackClientRpc()
    {
        if (!IsOwner)
        {
            animBridge?.NotifyAttack();
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void PlayMeleeSwingClientRpc(Vector3 center, Quaternion rot, float radius)
    {
        if (audioSource != null && meleeSwingClip != null)
        {
            audioSource.PlayOneShot(meleeSwingClip);
        }

        GameObject slashFx = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slashFx.name = "MeleeHitIndicator";
        slashFx.transform.SetPositionAndRotation(center, rot);
        slashFx.transform.localScale = new Vector3(radius * 1.4f, radius * 0.6f, radius * 0.75f);

        Collider col = slashFx.GetComponent<Collider>();
        if (col != null)
        {
            Destroy(col);
        }

        Renderer rend = slashFx.GetComponent<Renderer>();
        if (rend != null)
        {
            //rend.material.color = meleeVisualColor;
            rend.enabled = false;
        }

        Destroy(slashFx, 0.16f);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void PlayJumpSoundClientRpc()
    {
        if (audioSource != null && jumpClip != null)
        {
            audioSource.PlayOneShot(jumpClip);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void ChangeColorServerRpc(Color newColor)
    {
        playerColor.Value = newColor;
    }


    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestNameChangeServerRpc(string nuevoNombre)
    {
        if (string.IsNullOrEmpty(nuevoNombre)) return;

        if (nuevoNombre.Length > 32)
        {
            nuevoNombre = nuevoNombre[..32];
        }

        playerName.Value = nuevoNombre;
    }

    private bool IsValidGroundCollider(Collider col)
    {
        if (col == null || col.isTrigger) return false;
        if (col.gameObject == gameObject || col.transform.IsChildOf(transform)) return false;

        int layerBit = 1 << col.gameObject.layer;
        return (groundMask.value & layerBit) != 0;
    }

    private bool HasGroundBelowServer()
    {
        Vector3 origin = groundCheckPoint != null
            ? groundCheckPoint.position
            : transform.position + Vector3.down * 0.45f;

        Collider[] hits = Physics.OverlapSphere(origin, groundCheckRadius, groundMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            if (IsValidGroundCollider(hits[i]))
            {
                return true;
            }
        }

        return false;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!IsServer) return;
        if (Time.time - serverLastJumpTime < jumpCooldown) return;

        if (IsValidGroundCollision(collision))
        {
            isGrounded = true;
            isGroundedNet.Value = true;
            coyoteTimer = coyoteTime;
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        if (!IsServer) return;
        if (Time.time - serverLastJumpTime < jumpCooldown) return;

        if (IsValidGroundCollision(collision))
        {
            isGrounded = true;
            isGroundedNet.Value = true;
            coyoteTimer = coyoteTime;
        }
    }

    private void OnCollisionExit(Collision collision)
    {
        if (!IsServer) return;

        if (IsValidGroundCollider(collision.collider))
        {
            // Si acaba de saltar, forzamos false directamente
            if (Time.time - serverLastJumpTime < jumpCooldown)
            {
                isGrounded = false;
                isGroundedNet.Value = false;
                return;
            }

            isGrounded = HasGroundBelowServer();
            isGroundedNet.Value = isGrounded;
        }
    }

    // Nuevo método auxiliar que valida el collider Y que el contacto sea por debajo (no una pared)
    private bool IsValidGroundCollision(Collision collision)
    {
        if (!IsValidGroundCollider(collision.collider)) return false;

        for (int i = 0; i < collision.contactCount; i++)
        {
            // normal.y > 0.6f equivale a superficies con menos de ~53 grados de inclinación
            if (collision.GetContact(i).normal.y > 0.6f)
            {
                return true;
            }
        }

        return false;
    }


    public void SetColorFromServer(Color newColor)
    {
        if (!IsServer) return;
        playerColor.Value = newColor;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.35f, 0.1f, 0.45f);
        Vector3 hitCenter = transform.position + transform.forward * (meleeRange * 0.65f) + Vector3.up * 0.8f;
        Gizmos.DrawWireSphere(hitCenter, meleeRadius);

        Gizmos.color = new Color(0.1f, 0.85f, 0.35f, 0.45f);
        Vector3 groundOrigin = groundCheckPoint != null
            ? groundCheckPoint.position
            : transform.position + Vector3.down * 0.45f;
        Gizmos.DrawWireSphere(groundOrigin, groundCheckRadius);
    }

    public void ResetForNewMinigameServer()
    {
        if (!IsServer) return;

        isDeadOrRespawning = false;
        isDeadNet.Value = false;
        flagHitCount = 0;
        flagHitsNet.Value = 0;
        stunTimer = 0f;
        isStunnedNet.Value = false;
        knockbackTimer = 0f;
        inputVector = Vector3.zero;
        lastSentInput = Vector3.zero;
        hasSentZeroInput = true;
        isGrounded = false;
        isGroundedNet.Value = false;
        coyoteTimer = 0f;

        RefreshTeamFromActiveModeServer();

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        SetPlayerVisualsVisibleClientRpc(true);
    }

    public void SetMaterialIndexFromServer(int index)
    {
        if (!IsServer) return;

        if (playerMaterialIndex.Value == index)
        {
            ApplyMaterial(index);
        }
        else
        {
            playerMaterialIndex.Value = index;
        }
    }

    private void OnMaterialIndexChanged(int previousValue, int newValue)
    {
        ApplyMaterial(newValue);
    }

    private void ApplyMaterial(int index)
    {
        RefreshVisualRenderer();
        if (playerRenderer == null) return;

        ColorSelectionManager colorMgr = GetColorSelectionManager();
        if (colorMgr != null && colorMgr.materials != null && index >= 0 && index < colorMgr.materials.Length)
        {
            if (colorMgr.materials[index] != null)
            {
                playerRenderer.sharedMaterial = colorMgr.materials[index];
                playerMaterialInstance = playerRenderer.material;
                materialAppliedPendingManager = false;
                return;
            }
        }

        materialAppliedPendingManager = true;
    }

    private ColorSelectionManager GetColorSelectionManager()
    {
        if (ColorSelectionManager.Instance != null)
            return ColorSelectionManager.Instance;

        if (colorSelectionManager != null)
            return colorSelectionManager;

        colorSelectionManager = FindFirstObjectByType<ColorSelectionManager>();
        return colorSelectionManager;
    }

    public void ApplySpeedAndJumpBoostServer(float speedMultiplier, float jumpMultiplier, float durationSeconds)
    {
        if (!IsServer) return;

        if (speedBoostRoutine != null)
        {
            StopCoroutine(speedBoostRoutine);
            speedBoostRoutine = null;
        }

        speedBoostRoutine = StartCoroutine(SpeedAndJumpBoostRoutine(speedMultiplier, jumpMultiplier, durationSeconds));
    }

    private IEnumerator SpeedAndJumpBoostRoutine(float speedMultiplier, float jumpMultiplier, float durationSeconds)
    {
        speed = baseMoveSpeed * speedMultiplier;
        jumpForce = baseJumpForce * jumpMultiplier;
        hasSpeedBoostNet.Value = true;
        OnSpeedBoostChangedClientRpc(true);

        yield return new WaitForSeconds(durationSeconds);

        speed = baseMoveSpeed;
        jumpForce = baseJumpForce;
        hasSpeedBoostNet.Value = false;
        OnSpeedBoostChangedClientRpc(false);
        speedBoostRoutine = null;
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void OnSpeedBoostChangedClientRpc(bool active)
    {
        // Activa o desactiva aquí partículas/estela de velocidad en el jugador
    }

    private Vector3 externalPlatformDeltaServer;

    public void AddExternalPlatformDeltaServer(Vector3 deltaMove)
    {
        if (!IsServer || isDeadOrRespawning) return;
        externalPlatformDeltaServer += deltaMove;
    }

    public void GrantPlatformImmunityServer(float durationSeconds)
    {
        if (!IsServer) return;

        if (platformImmunityRoutine != null)
        {
            StopCoroutine(platformImmunityRoutine);
            platformImmunityRoutine = null;
        }

        platformImmunityRoutine = StartCoroutine(PlatformImmunityRoutine(durationSeconds));
    }

    private IEnumerator PlatformImmunityRoutine(float durationSeconds)
    {
        hasPlatformImmunityNet.Value = true;
        OnPlatformImmunityChangedClientRpc(true);

        yield return new WaitForSeconds(durationSeconds);

        hasPlatformImmunityNet.Value = false;
        OnPlatformImmunityChangedClientRpc(false);
        platformImmunityRoutine = null;
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void OnPlatformImmunityChangedClientRpc(bool active)
    {
        platformVisual.SetActive(active);
    }

    public void ApplyHitServer(PlayerController attacker, Vector3 knockbackForce)
    {
        if (!IsServer || IsDeadOrRespawning) return;

        if (TryConsumeFlagShieldServer())
        {
            return;
        }

        ApplyHitPushAndStunServer(knockbackForce, meleeStunDuration, meleeHitsToDropFlag);
    }


}