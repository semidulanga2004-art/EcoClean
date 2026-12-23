using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace EcoClean.Environment.Enhanced
{
    // Agent avoidance only steers; this makes it firm. Walkers never end up inside each other or the player.
    // Only the walker moves, never the player, and only over walkable ground.
    public static class PersonalSpace
    {
        private struct Walker
        {
            public Transform Body;
            public float Radius;
        }

        private const float PlayerRadius = 0.40f;
        private static readonly List<Walker> Walkers = new List<Walker>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => Walkers.Clear();

        // Anybody who should be respected can enter; only those who call Keep are moved.
        public static void Enter(Component who, float radius) => Walkers.Add(new Walker { Body = who.transform, Radius = radius });

        public static void Leave(Component who) => Walkers.RemoveAll(w => w.Body == null || (who != null && w.Body == who.transform));

        // Nobody, the player included, stands or walks near this place.
        public static bool Free(Vector3 place, float distance)
        {
            foreach (Walker w in Walkers)
                if (w.Body != null && Away(place, w.Body.position, distance) != Vector3.zero) return false;
            Transform player = PlayerObstacle.Player;
            return player == null || Away(place, player.position, distance) == Vector3.zero;
        }

        public static void Keep(NavMeshAgent agent, float radius, float dt)
        {
            Transform me = agent.transform;
            Vector3 here = me.position;
            Vector3 push = Vector3.zero;
            foreach (Walker other in Walkers)
                if (other.Body != me && other.Body != null) push += Away(here, other.Body.position, radius + other.Radius) * 0.5f;
            Transform player = PlayerObstacle.Player;
            if (player != null) push += Away(here, player.position, radius + PlayerRadius);
            if (push != Vector3.zero) agent.Move(Vector3.ClampMagnitude(push, 3f * dt));
        }

        private static Vector3 Away(Vector3 here, Vector3 other, float distance)
        {
            Vector3 gap = here - other;
            gap.y = 0f;
            float now = gap.magnitude;
            return now >= distance || now < 0.001f ? Vector3.zero : gap / now * (distance - now);
        }
    }
}
