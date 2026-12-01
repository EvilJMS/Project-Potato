using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class ColorSelectionManager : NetworkBehaviour
{
    public static ColorSelectionManager Instance { get; private set; }

    [Header("Assign your material buttons and materials in order")]
    [SerializeField] private Button[] colorButtons;
    public Material[] materials; // Cambiado de Color[] a Material[]

    private NetworkList<ulong> colorOwners;
    private const ulong UNCLAIMED = ulong.MaxValue;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        colorOwners = new NetworkList<ulong>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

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
            colorOwners.Clear();
            int count = Mathf.Max(
                colorButtons != null ? colorButtons.Length : 0,
                materials != null ? materials.Length : 0
            );

            for (int i = 0; i < count; i++)
            {
                colorOwners.Add(UNCLAIMED);
            }

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
            }

            // Si ya había jugadores spawneados antes que este manager, asignarles índice de material
            PlayerController[] existingPlayers = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
            foreach (PlayerController player in existingPlayers)
            {
                int assignedIndex = AssignFirstAvailableMaterialIndexServer(player.OwnerClientId);
                player.SetMaterialIndexFromServer(assignedIndex);
            }
        }

        if (colorButtons != null)
        {
            for (int i = 0; i < colorButtons.Length; i++)
            {
                if (colorButtons[i] == null) continue;
                int materialIndex = i;
                colorButtons[i].onClick.RemoveAllListeners();
                colorButtons[i].onClick.AddListener(() => OnColorButtonClicked(materialIndex));
            }
        }

        colorOwners.OnListChanged += OnColorListChanged;
        RefreshUI();
    }

    public override void OnNetworkDespawn()
    {
        colorOwners.OnListChanged -= OnColorListChanged;

        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        if (Instance == this) Instance = null;
        base.OnNetworkDespawn();
    }

    // Devuelve el índice del material disponible (en lugar de un Color)
    public int AssignFirstAvailableMaterialIndexServer(ulong clientId)
    {
        if (!IsServer || materials == null || materials.Length == 0)
            return 0;

        for (int i = 0; i < colorOwners.Count && i < materials.Length; i++)
        {
            if (colorOwners[i] == clientId)
                return i;
        }

        for (int i = 0; i < colorOwners.Count && i < materials.Length; i++)
        {
            if (colorOwners[i] == UNCLAIMED)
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
        Debug.Log($"[ColorSelectionManager] Click en botón de material {materialIndex}");
        RequestMaterialServerRpc(materialIndex);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestMaterialServerRpc(int materialIndex, RpcParams rpcParams = default)
    {
        if (materialIndex < 0 || materialIndex >= colorOwners.Count || materials == null || materialIndex >= materials.Length)
            return;

        ulong senderId = rpcParams.Receive.SenderClientId;

        if (colorOwners[materialIndex] != UNCLAIMED) return;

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

    private void OnColorListChanged(NetworkListEvent<ulong> changeEvent)
    {
        RefreshUI();
    }

    private void RefreshUI()
    {
        if (colorButtons == null) return;

        for (int i = 0; i < colorButtons.Length; i++)
        {
            if (colorButtons[i] == null) continue;

            if (i < colorOwners.Count)
            {
                colorButtons[i].interactable = (colorOwners[i] == UNCLAIMED);
            }
            else
            {
                colorButtons[i].interactable = true;
            }
        }
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (!IsServer) return;
        ReleaseColorServer(clientId);
    }
}
