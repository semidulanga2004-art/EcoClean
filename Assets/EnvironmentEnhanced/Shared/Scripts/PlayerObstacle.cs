using UnityEngine;
using UnityEngine.AI;

namespace EcoClean.Environment.Enhanced
{
    // Lets walking people and dogs see the player: an invisible obstacle that follows the player around.
    // The player object itself is never touched.
    public sealed class PlayerObstacle : MonoBehaviour
    {
        private static PlayerObstacle instance;
        private Transform player;

        public static Transform Player
        {
            get
            {
                if (instance == null)
                {
                    PlayerMovement found = FindFirstObjectByType<PlayerMovement>();
                    if (found == null) return null;
                    instance = new GameObject("Player obstacle for walkers").AddComponent<PlayerObstacle>();
                    instance.player = found.transform;
                    NavMeshObstacle obstacle = instance.gameObject.AddComponent<NavMeshObstacle>();
                    obstacle.shape = NavMeshObstacleShape.Capsule;
                    obstacle.radius = 0.4f;
                    obstacle.height = 1.8f;
                    obstacle.center = Vector3.up * 0.9f;
                }
                return instance.player;
            }
        }

        private void LateUpdate()
        {
            if (player != null) transform.position = player.position;
        }
    }
}
