using UnityEngine;

// Apply a two-bone reach after the humanoid walk cycle has animated the legs and torso.
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Animator))]
public sealed class LitterCarryPose : MonoBehaviour
{
    private Animator rig;
    private Transform actor;
    private float grip;
    private float width;
    private bool carrying;
    private Vector3 centre;

    private void Awake()
    {
        rig = GetComponent<Animator>();
        rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    public void Reach(Transform player, Vector3 target, float halfWidth)
    {
        actor = player;
        centre = target;
        width = Mathf.Clamp(halfWidth, .11f, .24f);
        carrying = true;
    }

    public void Release() => carrying = false;

    private void LateUpdate()
    {
        if (!actor || !rig.isHuman || Time.timeScale <= 0 || (!carrying && grip <= 0)) return;
        grip = Mathf.MoveTowards(grip, carrying ? 1 : 0, Time.deltaTime * 6f);
        Vector3 offset = centre - actor.position;
        Vector3 aim = actor.position + Vector3.up * Mathf.Max(.62f, offset.y) +
                      Vector3.ClampMagnitude(Vector3.ProjectOnPlane(offset, Vector3.up), .63f);
        var spine = rig.GetBoneTransform(HumanBodyBones.Spine);
        float bend = Mathf.Clamp01((1.05f - offset.y) * 1.8f);
        if (spine) spine.rotation = Quaternion.AngleAxis(28 * bend * grip, actor.right) * spine.rotation;
        ReachArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, aim, -1);
        ReachArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, aim, 1);
    }

    private void ReachArm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Vector3 aim, int side)
    {
        var shoulder = rig.GetBoneTransform(upper);
        var elbow = rig.GetBoneTransform(lower);
        var wrist = rig.GetBoneTransform(hand);
        Vector3 outward = actor.right * side;
        Vector3 target = aim + outward * width - actor.forward * .055f;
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
