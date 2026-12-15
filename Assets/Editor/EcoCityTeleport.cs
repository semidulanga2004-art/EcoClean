using UnityEditor;
using UnityEngine;

// Play-mode shortcuts for testing the City scene: moves the player to a few places in the city.
public static class EcoCityTeleport
{
    [MenuItem("Tools/EcoClean/City/Teleport to metro platform")] private static void Platform() => Go(new Vector3(18f, -5.9f, 20f), 180f);
    [MenuItem("Tools/EcoClean/City/Teleport to metro stairs")] private static void Stairs() => Go(new Vector3(11f, .2f, 7.5f), 0f);
    [MenuItem("Tools/EcoClean/City/Teleport to junction crossing")] private static void Crossing() => Go(new Vector3(7.5f, .2f, 6.6f), 90f);
    [MenuItem("Tools/EcoClean/City/Teleport to bus stop")] private static void BusStop() => Go(new Vector3(-20.5f, .2f, 5.3f), 270f);
    [MenuItem("Tools/EcoClean/City/Teleport to park")] private static void Park() => Go(new Vector3(-20f, .2f, -20f), 225f);

    [MenuItem("Tools/EcoClean/City/Run self-test")]
    private static void SelfTest()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Enter play mode in the City scene first.");
            return;
        }

        new GameObject("City self-test").AddComponent<EcoClean.Environment.CityDiagnostics>();
    }

    private static void Go(Vector3 position, float yaw)
    {
        PlayerMovement player = Object.FindFirstObjectByType<PlayerMovement>();
        if (player == null)
        {
            Debug.LogWarning("Enter play mode in the City scene first.");
            return;
        }

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        if (cc != null) cc.enabled = true;
    }
}
