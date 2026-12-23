using UnityEngine;
using UnityEngine.AI;

namespace EcoClean.Environment.Enhanced
{
    // Walking for people who have somewhere to go: follows the walkable ground, turns smoothly, keeps the feet from
    // sliding, gives way to the player and never ends up inside anybody. Whoever owns it decides where to go.
    public sealed class Footwork
    {
        public const float Radius = 0.26f;

        private readonly NavMeshAgent agent;
        private readonly Gait gait;
        private readonly float ownSpeed;
        private float waitedForPlayer, stuckTime;
        private Vector3 stuckFrom;

        public Vector3 Goal { get; private set; }
        public bool Blocked { get; private set; }
        public float Speed => agent.enabled ? agent.velocity.magnitude : 0f;

        public Footwork(NavMeshAgent agent, Animator animator, Gait gait, float speed)
        {
            this.agent = agent;
            this.gait = gait;
            gait.Bind(animator);
            agent.updateRotation = false;
            agent.acceleration = 3f;
            agent.stoppingDistance = 0.05f;
            agent.avoidancePriority = Random.Range(30, 60);
            ownSpeed = speed * Random.Range(0.93f, 1.07f);
        }

        public void GoTo(Vector3 goal)
        {
            if (agent.hasPath && (goal - Goal).sqrMagnitude < 0.01f) return;
            Goal = goal;
            stuckTime = 0f;
            agent.SetDestination(goal);
        }

        public bool Arrived(float within = 0.3f)
        {
            Vector3 gap = Goal - agent.transform.position;
            gap.y = 0f;
            return !agent.pathPending && gap.magnitude < within;
        }

        // hold: stand still for a reason of the owner's, such as a red signal or a queue.
        public void Tick(float dt, bool hold)
        {
            Transform me = agent.transform;
            Blocked = PlayerInTheWay(dt);
            agent.isStopped = hold || Blocked;
            float turn = agent.hasPath ? Vector3.Angle(Flat(me.forward), Flat(agent.steeringTarget - me.position)) : 0f;
            agent.speed = ownSpeed * Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(35f, 110f, turn));
            Vector3 v = Flat(agent.velocity);
            if (v.magnitude > 0.15f) me.rotation = Quaternion.RotateTowards(me.rotation, Quaternion.LookRotation(v), 200f * dt);
            gait.Tick(v.magnitude);
            PersonalSpace.Keep(agent, Radius, dt);

            // Two people meeting in a narrow place can stop each other; a new path frees them.
            if (agent.isStopped || !agent.hasPath || (me.position - stuckFrom).sqrMagnitude > 0.04f) { stuckFrom = me.position; stuckTime = 0f; return; }
            stuckTime += dt;
            if (stuckTime < 2f) return;
            stuckTime = 0f;
            Vector3 aside = me.position + Quaternion.Euler(0f, Random.Range(-100f, 100f), 0f) * me.forward * 0.8f;
            if (NavMesh.SamplePosition(aside, out NavMeshHit hit, 0.6f, NavMesh.AllAreas)) agent.Warp(Vector3.MoveTowards(me.position, hit.position, 0.12f));
            agent.SetDestination(Goal);
        }

        public static void Face(Transform who, Vector3 direction, float degrees)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f) who.rotation = Quaternion.RotateTowards(who.rotation, Quaternion.LookRotation(direction), degrees);
        }

        private bool PlayerInTheWay(float dt)
        {
            Transform player = PlayerObstacle.Player;
            if (player == null) return false;
            Vector3 to = Flat(player.position - agent.transform.position);
            bool close = to.magnitude < 1.2f && Vector3.Dot(to.normalized, agent.transform.forward) > 0.35f;
            waitedForPlayer = close ? waitedForPlayer + dt : 0f;
            return close && (waitedForPlayer < 2f || to.magnitude < 0.75f);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
