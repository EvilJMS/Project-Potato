using UnityEngine;

public class RaceBoostPowerUp : PowerUpPickupBase
{
    [Header("Boost de Carrera")]
    [SerializeField] private float speedMultiplier = 1.45f;
    [SerializeField] private float jumpMultiplier = 1.3f;
    [SerializeField] private float durationSeconds = 8f;

    protected override void Reset()
    {
        base.Reset();
        respawnAfterPickup = true;
        respawnDelay = 10f;
    }

    protected override void ApplyPowerUpServer(PlayerController player)
    {
        player.ApplySpeedAndJumpBoostServer(speedMultiplier, jumpMultiplier, durationSeconds);
    }
}