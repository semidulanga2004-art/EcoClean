using UnityEngine;

// Apply a two-bone reach after the humanoid walk cycle has animated the legs and torso.
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public sealed class LitterCarryPose : MonoBehaviour
{
    private Animator rig;
    private PlayerMovement player;
    private WastePickupController pickup;
    private Transform actor;
    private WasteItem previous;
    private Renderer[] meshes;
    private AnimatorCullingMode originalCulling;
    private float grip;
    private float width;

    internal void Bind(WastePickupController controller, PlayerMovement owner)
    {
        rig = GetComponent<Animator>();
        pickup = controller;
        player = owner;
        actor = owner.transform;
    }

    // Sample the existing attachment after input. The Animator supplies a fresh pose
    // every frame, so releasing the item immediately hands both arms back to it.
    private void LateUpdate()
    {
        if (Time.timeScale <= 0) return;
        var item = pickup && pickup.isActiveAndEnabled ? pickup.HeldItem : null;
        if (!item || !player || !player.isActiveAndEnabled || player.IsSwimming ||
            !rig || !rig.isActiveAndEnabled || !rig.isHuman)
        {
            Release();
            return;
        }
        if (previous != item)
        {
            if (meshes == null)
            {
                originalCulling = rig.cullingMode;
                rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            previous = item;
            meshes = item.GetComponentsInChildren<Renderer>();
            grip = 0;
        }
        if (meshes.Length == 0 || !meshes[0]) return;
        var bounds = meshes[0].bounds;
        for (int i = 1; i < meshes.Length; i++)
            if (meshes[i]) bounds.Encapsulate(meshes[i].bounds);

        var right = actor.right;
        width = Mathf.Clamp(Mathf.Abs(right.x) * bounds.extents.x +
                            Mathf.Abs(right.z) * bounds.extents.z, .075f, .17f);
        grip = Mathf.MoveTowards(grip, 1f, Time.deltaTime * 6f);
        // Aim just under the near edge. Keep the wrists within reach on tall
        // bottles whose rendered base is well below the collider centre.
        var forward = actor.forward;
        float depth = Mathf.Abs(forward.x) * bounds.extents.x +
                      Mathf.Abs(forward.z) * bounds.extents.z;
        var aim = bounds.center - forward * Mathf.Clamp(depth * .65f, .06f, .18f);
        aim.y -= Mathf.Min(.105f, bounds.extents.y);
        aim.y = Mathf.Max(aim.y, actor.position.y + .72f);
        // Reach across to the fixed right-side attachment without moving the item.
        var spine = rig.GetBoneTransform(HumanBodyBones.Spine);
        if (spine)
        {
            float tilt = Mathf.Clamp(13f + (1f - (aim.y - actor.position.y)) * 35f, 10, 24);
            spine.rotation = Quaternion.AngleAxis(18 * grip, actor.up)
                * Quaternion.AngleAxis(tilt * grip, right) * spine.rotation;
        }
        ReachArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, aim, -1);
        ReachArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, aim, 1);
    }

    private void OnDisable() => Release();

    private void Release()
    {
        if (rig && meshes != null) rig.cullingMode = originalCulling;
        previous = null;
        meshes = null;
        grip = 0;
    }

    private void ReachArm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Vector3 aim, int side)
    {
        var shoulder = rig.GetBoneTransform(upper);
        var elbow = rig.GetBoneTransform(lower);
        var wrist = rig.GetBoneTransform(hand);
        if (!shoulder || !elbow || !wrist) return;
        Vector3 outward = actor.right * side;
        Vector3 target = aim + outward * width - actor.forward * .025f;
        Vector3 reach = target - shoulder.position;
        float a = Vector3.Distance(shoulder.position, elbow.position);
        float b = Vector3.Distance(elbow.position, wrist.position);
        if (reach.sqrMagnitude < .0001f || a < .001f || b < .001f) return;
        float d = Mathf.Clamp(reach.magnitude, Mathf.Abs(a-b)+.001f, a+b-.001f);
        float along = (a*a + d*d - b*b)/(2*d);
        Vector3 bend = Vector3.ProjectOnPlane(Vector3.down + outward * .65f, reach).normalized;
        Vector3 arm = reach.normalized * along + bend * Mathf.Sqrt(Mathf.Max(0, a*a - along*along));
        AimBone(shoulder, elbow, arm);
        AimBone(elbow, wrist, target - elbow.position);
    }

    private void AimBone(Transform bone, Transform child, Vector3 direction)
    {
        Quaternion turn = Quaternion.FromToRotation(child.position - bone.position, direction);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, grip) * bone.rotation;
    }
}
