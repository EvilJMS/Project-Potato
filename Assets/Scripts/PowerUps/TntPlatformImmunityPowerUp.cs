using UnityEngine;

public class TntPlatformImmunityPowerUp : PowerUpPickupBase
{
    [Header("Inmunidad de Plataformas")]
    [SerializeField] private float immunityDuration = 15f;

    protected override void Reset()
    {
        base.Reset();
        respawnAfterPickup = false;
    }

    protected override void ApplyPowerUpServer(PlayerController player)
    {
        player.GrantPlatformImmunityServer(immunityDuration);
    }
}
