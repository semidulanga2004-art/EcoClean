using System.Collections.Generic;
using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // A small group standing together: one speaks with gestures while the others look, nod and sometimes laugh,
    // then somebody else takes over.
    public sealed class Conversation : MonoBehaviour
    {
        [SerializeField] private Animator[] people;
        [SerializeField] private Vector2 turn = new Vector2(4f, 9f);

        private static readonly int[] Speaking = { Animator.StringToHash("TalkA"), Animator.StringToHash("TalkB") };
        private static readonly int Listen = Animator.StringToHash("Listen");
        private static readonly int Laugh = Animator.StringToHash("Laugh");

        private readonly List<Talker> talkers = new List<Talker>();
        private int speaker = -1;
        private float turnEnds, laughAt;

        private void Start()
        {
            foreach (Animator person in people)
            {
                person.Play(Listen, 0, Random.value);
                talkers.Add(person.gameObject.AddComponent<Talker>());
            }
            NextSpeaker();
        }

        private void Update()
        {
            if (Time.time > laughAt)
            {
                laughAt = float.MaxValue;
                for (int i = 0; i < people.Length; i++)
                    if (i != speaker && Random.value < 0.75f) people[i].CrossFadeInFixedTime(Laugh, 0.3f);
                Invoke(nameof(BackToListening), 2.6f);
            }
            if (Time.time > turnEnds) NextSpeaker();
        }

        private void NextSpeaker()
        {
            int next = Random.Range(0, people.Length - 1);
            if (next >= speaker && speaker >= 0) next++;
            speaker = Mathf.Min(next, people.Length - 1);
            for (int i = 0; i < people.Length; i++)
            {
                people[i].CrossFadeInFixedTime(i == speaker ? Speaking[Random.Range(0, Speaking.Length)] : Listen, 0.45f);
                // The speaker looks around the group, everybody else at the speaker.
                talkers[i].Target = talkers[i == speaker ? (speaker + 1 + Random.Range(0, people.Length - 1)) % people.Length : speaker].Head;
            }
            float length = Random.Range(turn.x, turn.y);
            turnEnds = Time.time + length;
            laughAt = Random.value < 0.45f ? Time.time + length * 0.6f : float.MaxValue;
        }

        private void BackToListening()
        {
            for (int i = 0; i < people.Length; i++)
                if (i != speaker) people[i].CrossFadeInFixedTime(Listen, 0.4f);
        }

        // Turns one person's head towards whoever they are listening to.
        private sealed class Talker : MonoBehaviour
        {
            private Animator animator;
            private Vector3 gaze;

            public Transform Target { get; set; }
            public Transform Head { get; private set; }

            private void Awake()
            {
                animator = GetComponent<Animator>();
                Head = animator.GetBoneTransform(HumanBodyBones.Head);
                gaze = Head.position + transform.forward;
            }

            private void OnAnimatorIK(int layer)
            {
                if (Target == null) return;
                gaze = Vector3.Lerp(gaze, Target.position + Vector3.up * 0.1f, 1f - Mathf.Exp(-4f * Time.deltaTime));
                animator.SetLookAtWeight(0.65f, 0.1f, 0.9f, 0f, 0.6f);
                animator.SetLookAtPosition(gaze);
            }
        }
    }
}
