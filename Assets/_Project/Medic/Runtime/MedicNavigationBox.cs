using UnityEngine;
using UnityEngine.AI;

namespace Overgrowth.Medic
{
    public static class MedicNavigationBox
    {
        public static void Register(GameObject root)
        {
            if (!root.TryGetComponent<BoxCollider>(out var box) || box.isTrigger ||
                root.TryGetComponent<NavMeshObstacle>(out _))
                return;

            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = box.center;
            obstacle.size = box.size;
            obstacle.carvingMoveThreshold = .1f;
            obstacle.carvingTimeToStationary = .15f;
            obstacle.carveOnlyStationary = true;
            obstacle.carving = true;
        }
    }
}
