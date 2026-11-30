using UnityEngine;

/// <summary>Returns Timmy to the Area 2 entrance if he falls below the park.</summary>
public sealed class Area2FallRecovery : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private float fallDistance = 12f;

    private void LateUpdate()
    {
        if (player == null)
        {
            PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
            if (movement != null) player = movement.transform;
        }
        if (player == null || player.position.x < transform.position.x - 2f || player.position.y >= transform.position.y - fallDistance) return;

        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.SetPositionAndRotation(transform.TransformPoint(new Vector3(5f, 1f, 0f)), Quaternion.identity);
        if (controller != null) controller.enabled = true;
    }
}
