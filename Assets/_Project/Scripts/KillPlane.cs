using UnityEngine;

public class KillPlane : MonoBehaviour
{
    public Transform respawnPoint;

    void OnTriggerEnter(Collider other)
    {
        var player = other.GetComponentInParent<PlayerMovement>();
        if (player == null || respawnPoint == null) return;

        if (player.TryGetComponent<PlayerCombat>(out var combat) && combat.isActiveAndEnabled)
            combat.Respawn(respawnPoint);
        else
            player.RespawnAt(respawnPoint);
    }
}
