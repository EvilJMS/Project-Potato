using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DisappearPlatform : NetworkBehaviour
{
    private Renderer platRenderer;
    private Collider platCollider;
    private Color originalColor;
    private bool isTriggered = false;

    private void Awake()
    {
        platRenderer = GetComponent<Renderer>();
        platCollider = GetComponent<Collider>();
        if (platRenderer != null)
        {
            originalColor = platRenderer.material.color;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        // Como el servidor controla el movimiento, solo él detecta y valida la colisión
        if (!IsServer || isTriggered) return;

        PlayerController player = collision.gameObject.GetComponent<PlayerController>();
        if (player == null)
        {
            player = collision.gameObject.GetComponentInParent<PlayerController>();
        }

        if (player == null || !player.IsSpawned || player.IsDeadOrRespawning) return;
        if (GameManager.Instance != null && GameManager.Instance.IsPlayerEliminated(player.OwnerClientId)) return;

        // Si el jugador tiene el power-up de inmunidad de plataformas activo (15s), no se activa
        if (player.HasPlatformImmunity) return;

        isTriggered = true;
        // Avisa al Host y a todos los Clientes conectados
        ActivatePlatformClientRpc();
    }

    [ClientRpc]
    private void ActivatePlatformClientRpc()
    {
        Debug.Log("hOLAAAAA");
        StartCoroutine(DelayedAction());
    }

    private IEnumerator DelayedAction()
    {
        // 1. Cambia a rojo
        if (platRenderer != null)
        {
            platRenderer.material.color = Color.red;
        }
        yield return new WaitForSeconds(2f);

        // 2. Desactiva Renderer y Collider (NO SetActive(false), para no matar la corrutina)
        if (platRenderer != null) platRenderer.enabled = false;
        if (platCollider != null) platCollider.enabled = false;

        // 3. Si la escena actual es Lobby, reaparece tras 3 segundos
        if (SceneManager.GetActiveScene().name == "Lobby")
        {
            yield return new WaitForSeconds(3f);
            if (platRenderer != null)
            {
                platRenderer.material.color = originalColor;
                platRenderer.enabled = true;
            }
            if (platCollider != null) platCollider.enabled = true;
            isTriggered = false;
        }
    }
}