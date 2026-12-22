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
            public NavMeshAgent Agent;
            public float Radius;
        }

        private const float PlayerRadius = 0.40f;
        private static readonly List<Walker> Walkers = new List<Walker>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => Walkers.Clear();

        public static void Enter(NavMeshAgent agent, float radius) => Walkers.Add(new Walker { Agent = agent, Radius = radius });

        public static void Leave(NavMeshAgent agent) => Walkers.RemoveAll(w => w.Agent == agent);

        public static void Keep(NavMeshAgent agent, float radius, float dt)
        {
            Vector3 here = agent.transform.position;
            Vector3 push = Vector3.zero;
            foreach (Walker other in Walkers)
                if (other.Agent != agent) push += Away(here, other.Agent.transform.position, radius + other.Radius) * 0.5f;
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
