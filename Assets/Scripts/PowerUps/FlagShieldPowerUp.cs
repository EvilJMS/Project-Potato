using UnityEngine;

public class FlagShieldPowerUp : PowerUpPickupBase
{
    [Header("Escudo Bandera")]
    [SerializeField] private bool grantShield = true;

    protected override void Reset()
    {
        base.Reset();
        respawnAfterPickup = true;
        respawnDelay = 12f;
    }

    protected override void ApplyPowerUpServer(PlayerController player)
    {
        player.GrantFlagShieldServer(grantShield);
    }
}