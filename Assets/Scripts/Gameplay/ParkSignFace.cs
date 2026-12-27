using UnityEngine;

// Keep the same live TextMesh (including the gate's locked/open state) on the visible face.
public sealed class ParkSignFace : MonoBehaviour
{
    private Transform board, viewer;
    private bool onBack;

    public void Bind(Transform plate, Camera camera)
    {
        board = plate;
        viewer = camera.transform;
        if (gameObject.scene.name == "Gameplay_Level1_Repaired" &&
            (plate.name == "Welcome sign board" || plate.name == "Garden sign plate"))
            transform.localScale *= 0.85f;
        SetFace(false);
    }

    private void LateUpdate()
    {
        if (!viewer || !board) return;
        bool back = Vector3.Dot(viewer.position - board.position, board.right) > 0;
        if (back != onBack) SetFace(back);
    }

    private void SetFace(bool back)
    {
        onBack = back;
        float offset = board.lossyScale.x * .5f + .025f;
        transform.SetPositionAndRotation(board.position + board.right * (back ? offset : -offset),
            board.rotation * Quaternion.Euler(0, back ? -90 : 90, 0));
    }
}
