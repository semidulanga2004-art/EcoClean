using UnityEngine;
using UnityEngine.InputSystem;

public sealed class BeachLitter : MonoBehaviour
{
    [SerializeField] private PlayerMovement player;
    [SerializeField] private EnvironmentTimer timer;
    [SerializeField] private AudioClip pickup;
    [SerializeField] private float reach = 2.5f;
    private AudioSource sound;

    private void Awake()
    {
        sound = gameObject.AddComponent<AudioSource>();
    }

    private void Update()
    {
        if (Time.timeScale <= 0 || !player.isActiveAndEnabled || player.IsSwimming) return;
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            CollectNearest();
    }

    private void CollectNearest()
    {
        Transform nearest = null;
        float best = reach * reach;
        foreach (Transform item in transform)
        {
            if (!item.gameObject.activeSelf) continue;
            float distance = (item.position - player.transform.position).sqrMagnitude;
            if (distance > best) continue;
            best = distance;
            nearest = item;
        }
        if (!nearest) return;
        nearest.gameObject.SetActive(false);
        timer.AwardBeachPickup();
        sound.PlayOneShot(pickup);
    }
}
