using UnityEngine;
using UnityEngine.AI;

namespace EcoClean.Environment.Enhanced
{
    // The game writes some words into the world when a level starts: the score of each Beach zone, "Helper challenge" and the
    // hidden rubbish prompt. They hung loose in the air and showed through walls. This gives them a sign to stand on.
    // The words, their objects and what they do stay the game's.
    public sealed class SignDressing : MonoBehaviour
    {
        [SerializeField] private Material lettering;
        [Tooltip("Board for the zone scores. Origin in the middle of the board.")]
        [SerializeField] private GameObject zoneSign;
        [Tooltip("Sign, or painted mark, for the helper challenge.")]
        [SerializeField] private GameObject helperSign;
        [Tooltip("The helper sign is a mark painted on the road, because cars drive there.")]
        [SerializeField] private bool helperLiesFlat;
        [Tooltip("Height of the board above the ground.")]
        [SerializeField] private float helperHeight = 1.45f;
        [Tooltip("Compass angle the helper sign is turned to.")]
        [SerializeField] private float helperFacing;
        [SerializeField, Min(1f)] private float giveUpAfter = 20f;

        private float next;

        private void Update()
        {
            if (Time.timeSinceLevelLoad < next) return;
            next = Time.timeSinceLevelLoad + 0.5f;
            foreach (TextMesh words in FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (words.TryGetComponent(out SignLettering _)) continue;
                if (words.name == "Zone Label") Zone(words);
                else if (words.name == "Worker Challenge Sign") Helper(words);
                else if (words.name == "Hidden Waste Prompt") words.gameObject.AddComponent<SignLettering>().Bind(lettering, null, 1.5f, 0.34f, 0f, false);
            }
            if (Time.timeSinceLevelLoad > giveUpAfter) enabled = false;
        }

        private void Zone(TextMesh words)
        {
            Transform plain = words.transform.parent;
            plain.GetComponent<Renderer>().enabled = false;
            GameObject board = Instantiate(zoneSign, plain.position, plain.rotation, transform);
            words.gameObject.AddComponent<SignLettering>().Bind(lettering, board.transform, 2.5f, 0.74f, 0.065f, false);
            WalkAround(board.transform, new Vector3(3.2f, 3f, 0.4f));
        }

        private void Helper(TextMesh words)
        {
            Transform plain = words.transform.parent;
            plain.GetComponent<Renderer>().enabled = false;
            // In the Park the game puts it at the height of the roof; the sign belongs on the ground below.
            Vector3 ground = Physics.Raycast(plain.position, Vector3.down, out RaycastHit hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point : plain.position + Vector3.down * 0.22f;
            GameObject board = Instantiate(helperSign, ground + Vector3.up * (helperLiesFlat ? 0.01f : helperHeight), Quaternion.Euler(0f, helperFacing, 0f), transform);
            // The repaired Park's helper board is at the Area 2 collection shelter.
            // Inset the field so both the idle label and the interaction prompt refit.
            float inset = words.gameObject.scene.name == "Gameplay_Level1_Repaired" ? 0.85f : 1f;
            words.gameObject.AddComponent<SignLettering>().Bind(lettering, board.transform,
                (helperLiesFlat ? 1.75f : 1.16f) * inset, (helperLiesFlat ? 0.95f : 0.46f) * inset,
                helperLiesFlat ? 0.02f : 0.065f, helperLiesFlat);
            if (!helperLiesFlat) WalkAround(board.transform, new Vector3(1.5f, 3f, 1.4f));
        }

        private static void WalkAround(Transform sign, Vector3 size)
        {
            var block = sign.gameObject.AddComponent<NavMeshObstacle>();
            block.shape = NavMeshObstacleShape.Box;
            block.size = size;
            block.carving = true;
        }
    }
}
