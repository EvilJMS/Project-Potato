using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class ColorSelectionManager : NetworkBehaviour
{
    public static ColorSelectionManager Instance { get; private set; }

    [Header("Assign your material buttons and materials in order")]
    [SerializeField] private Button[] colorButtons;
    public Material[] materials;

    [Header("Coste en puntos por color (0 = gratis / desbloqueado de base)")]
    [SerializeField] private int[] materialCosts;

    [Header("Marcadores de color comprable por puntos (badge + texto)")]
    [SerializeField] private GameObject[] purchasableBadges;
    [SerializeField] private TMP_Text[] costTexts;

    private readonly NetworkList<ulong> colorOwners = new();
    // Empaqueta: ((ulong)clientId << 32) | (uint)materialIndex
    private readonly NetworkList<ulong> unlockedColorEntries = new();

    private const ulong UNCLAIMED = ulong.MaxValue;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        colorOwners.OnListChanged += OnColorListChanged;
        unlockedColorEntries.OnListChanged += OnUnlockedListChanged;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        Instance = this;

        if (materials == null || materials.Length == 0)
        {
            Debug.LogWarning("[ColorSelectionManager] El array 'materials' está vacío en el Inspector.");
        }

        if (colorButtons == null || colorButtons.Length == 0)
        {
            Debug.LogWarning("[ColorSelectionManager] El array 'colorButtons' está vacío en el Inspector.");
        }

        if (IsServer)
        {
            int count = Mathf.Max(
                colorButtons != null ? colorButtons.Length : 0,
                materials != null ? materials.Length : 0
            );

            colorOwners.Clear();
            unlockedColorEntries.Clear();

            for (int i = 0; i < count; i++)
            {
                colorOwners.Add(UNCLAIMED);
            }

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
                NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnectedServer;
            }

            PlayerController[] existingPlayers = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
            foreach (PlayerController player in existingPlayers)
            {
                AssignInitialMaterialToPlayerServer(player);
            }
        }

        BindButtons();
        RefreshUI();
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnectedServer;
        }

        if (Instance == this)
        {
            Instance = null;
        }

        base.OnNetworkDespawn();
    }

    private void OnDestroy()
    {
        colorOwners.OnListChanged -= OnColorListChanged;
        unlockedColorEntries.OnListChanged -= OnUnlockedListChanged;

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private int GetColorCost(int materialIndex)
    {
        if (materialCosts == null || materialIndex < 0 || materialIndex >= materialCosts.Length)
            return 0;

        return Mathf.Max(0, materialCosts[materialIndex]);
    }

    private static ulong PackUnlockEntry(ulong clientId, int materialIndex)
    {
        return (clientId << 32) | (uint)materialIndex;
    }

    public bool IsColorUnlockedForClient(ulong clientId, int materialIndex)
    {
        if (GetColorCost(materialIndex) <= 0)
            return true;

        ulong target = PackUnlockEntry(clientId, materialIndex);
        for (int i = 0; i < unlockedColorEntries.Count; i++)
        {
            if (unlockedColorEntries[i] == target)
                return true;
        }

        return false;
    }

    private void UnlockColorForClientServer(ulong clientId, int materialIndex)
    {
        if (!IsServer || IsColorUnlockedForClient(clientId, materialIndex))
            return;

        unlockedColorEntries.Add(PackUnlockEntry(clientId, materialIndex));
    }

    private void BindButtons()
    {
        if (colorButtons == null) return;

        for (int i = 0; i < colorButtons.Length; i++)
        {
            if (colorButtons[i] == null) continue;
            int materialIndex = i;
            colorButtons[i].onClick.RemoveAllListeners();
            colorButtons[i].onClick.AddListener(() => OnColorButtonClicked(materialIndex));
        }
    }

    private void OnClientConnectedServer(ulong clientId)
    {
        if (!IsServer) return;

        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController player in players)
        {
            if (player.OwnerClientId == clientId)
            {
                AssignInitialMaterialToPlayerServer(player);
                break;
            }
        }
    }

    public void AssignInitialMaterialToPlayerServer(PlayerController player)
    {
        if (!IsServer || player == null) return;

        int assignedIndex = AssignFirstAvailableMaterialIndexServer(player.OwnerClientId);
        player.SetMaterialIndexFromServer(assignedIndex);
    }

    public int AssignFirstAvailableMaterialIndexServer(ulong clientId)
    {
        if (!IsServer || materials == null || materials.Length == 0 || colorOwners.Count == 0)
            return 0;

        for (int i = 0; i < colorOwners.Count && i < materials.Length; i++)
        {
            if (colorOwners[i] == clientId && IsColorUnlockedForClient(clientId, i))
                return i;
        }

        for (int i = 0; i < colorOwners.Count && i < materials.Length; i++)
        {
            if (colorOwners[i] == UNCLAIMED && IsColorUnlockedForClient(clientId, i))
            {
                colorOwners[i] = clientId;
                return i;
            }
        }

        return 0;
    }

    public void ReleaseColorServer(ulong clientId)
    {
        if (!IsServer) return;

        for (int i = 0; i < colorOwners.Count; i++)
        {
            if (colorOwners[i] == clientId)
            {
                colorOwners[i] = UNCLAIMED;
            }
        }
    }

    private void OnColorButtonClicked(int materialIndex)
    {
        RequestMaterialServerRpc(materialIndex);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestMaterialServerRpc(int materialIndex, RpcParams rpcParams = default)
    {
        if (materialIndex < 0 || materialIndex >= colorOwners.Count || materials == null || materialIndex >= materials.Length)
            return;

        ulong senderId = rpcParams.Receive.SenderClientId;

        // 1. Si ya está ocupado por otro jugador, no se puede tomar
        if (colorOwners[materialIndex] != UNCLAIMED && colorOwners[materialIndex] != senderId)
            return;

        // 2. Si requiere compra con puntos y aún no lo ha desbloqueado
        if (!IsColorUnlockedForClient(senderId, materialIndex))
        {
            int cost = GetColorCost(materialIndex);
            if (!TrySpendPointsServer(senderId, cost))
            {
                Debug.Log($"[ColorSelectionManager] Jugador {senderId} no tiene suficientes puntos ({cost}) para el color {materialIndex}.");
                return;
            }

            UnlockColorForClientServer(senderId, materialIndex);
        }

        // 3. Liberar color anterior del jugador y asignar el nuevo
        for (int i = 0; i < colorOwners.Count; i++)
        {
            if (colorOwners[i] == senderId)
            {
                colorOwners[i] = UNCLAIMED;
            }
        }

        colorOwners[materialIndex] = senderId;

        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController player in players)
        {
            if (player.OwnerClientId == senderId)
            {
                player.SetMaterialIndexFromServer(materialIndex);
                break;
            }
        }
    }

    private bool TrySpendPointsServer(ulong clientId, int cost)
    {
        if (!IsServer) return false;
        if (cost <= 0) return true;
        if (GameManager.Instance == null) return false;

        return GameManager.Instance.TrySpendScore(clientId, cost);
    }

    private void OnColorListChanged(NetworkListEvent<ulong> changeEvent)
    {
        RefreshUI();
    }

    private void OnUnlockedListChanged(NetworkListEvent<ulong> changeEvent)
    {
        RefreshUI();
    }

    private void RefreshUI()
    {
        if (colorButtons == null) return;

        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;

        for (int i = 0; i < colorButtons.Length; i++)
        {
            if (colorButtons[i] == null) continue;

            GameObject imagenHija = colorButtons[i].transform.GetChild(0).gameObject;
            bool isClaimedByAny = i < colorOwners.Count && colorOwners[i] != UNCLAIMED;
            bool isClaimedByOther = isClaimedByAny && colorOwners[i] != localClientId;

            int cost = GetColorCost(i);
            bool isUnlockedForLocal = IsColorUnlockedForClient(localClientId, i);
            bool showPurchasableMark = cost > 0 && !isUnlockedForLocal;

            // Mantiene bloqueado si está elegido por otro jugador
            colorButtons[i].interactable = !isClaimedByOther;

            // Mantiene el comportamiento original de selección
            imagenHija.SetActive(isClaimedByAny);

            // Muestra badge y texto solo en colores comprables aún no desbloqueados
            if (purchasableBadges != null && i < purchasableBadges.Length && purchasableBadges[i] != null)
            {
                purchasableBadges[i].SetActive(showPurchasableMark);
            }

            if (costTexts != null && i < costTexts.Length && costTexts[i] != null)
            {
                costTexts[i].gameObject.SetActive(showPurchasableMark);
                if (showPurchasableMark)
                {
                    costTexts[i].text = $"{cost} pts";
                }
            }
        }
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (!IsServer) return;
        ReleaseColorServer(clientId);
    }
}