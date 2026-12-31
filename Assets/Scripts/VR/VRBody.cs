using UnityEngine;

/// <summary>
/// Corps du joueur en VR (representation humanoide) : la scientifique, sans tete ni mains, suit le casque.
/// Les jambes marchent avec le deplacement, les bras rejoignent les mains des manettes (IK a deux os)
/// et les genoux plient quand on se baisse ou qu'on s'assoit. Purement visuel : aucune collision.
/// </summary>
public sealed class VRBody : MonoBehaviour
{
    private const float ModelEyes = 1.6f;      // hauteur des yeux du modele (m)
    private const float NeckBehindEyes = .13f;
    private const float TurnAfter = 40f;       // la tete tourne librement avant que le buste suive
    private const float MaxStretch = .3f;

    private static readonly int SpeedId = Animator.StringToHash("Speed"), GroundedId = Animator.StringToHash("IsGrounded");

    private sealed class Limb { public Transform Root, Middle, End; }

    private Animator animator;
    private Transform head, floor;
    private VRHand[] hands;
    private Limb leftArm, rightArm, leftLeg, rightLeg;
    private Transform hips;
    private float yaw, standing, speed;
    private bool turning, placed;
    private Vector3 lastHead;

    public static VRBody Attach(Animator model, Mesh headless, Transform camera, Transform origin, VRHand[] vrHands)
    {
        SkinnedMeshRenderer kept = null;
        foreach (SkinnedMeshRenderer s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            // le maillage du corps a les memes os et les memes materiaux que l'original ; les cheveux restent caches
            bool body = kept == null && s.sharedMesh != null && headless.name.StartsWith(s.sharedMesh.name + " ");
            s.enabled = body;
            if (body) { s.sharedMesh = headless; s.updateWhenOffscreen = true; kept = s; }
        }
        if (kept == null) { Debug.LogWarning("[VR] corps : maillage du personnage introuvable"); return null; }
        VRBody b = model.gameObject.AddComponent<VRBody>();
        b.animator = model; b.head = camera; b.floor = origin; b.hands = vrHands;
        model.enabled = true; model.applyRootMotion = false; model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        b.hips = model.GetBoneTransform(HumanBodyBones.Hips);
        b.leftArm = b.Bones(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
        b.rightArm = b.Bones(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
        b.leftLeg = b.Bones(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
        b.rightLeg = b.Bones(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
        return b;
    }

    private Limb Bones(HumanBodyBones a, HumanBodyBones b, HumanBodyBones c) =>
        new Limb { Root = animator.GetBoneTransform(a), Middle = animator.GetBoneTransform(b), End = animator.GetBoneTransform(c) };

    /// <summary>Ecart entre le poignet du corps et celui de la main (m) ; tests.</summary>
    public float WristGap(VRHand hand) => ((hand.Left ? leftArm : rightArm).End.position - hand.Wrist.position).magnitude;
    public Vector3 HipsPosition => hips.position;
    public float LowestFoot => Mathf.Min(leftLeg.End.position.y, rightLeg.End.position.y) - floor.position.y;

    private void OnEnable() { Application.onBeforeRender += FollowHands; }
    private void OnDisable() { Application.onBeforeRender -= FollowHands; }

    private void Update()
    {
        Vector3 step = head.position - lastHead; step.y = 0f; lastHead = head.position;
        float now = step.magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
        if (now > 8f) now = 0f;   // teleportation : pas de course
        speed = Mathf.Lerp(speed, now < .15f ? 0f : Mathf.Min(now, 3.6f), Time.deltaTime * 8f);
        animator.SetFloat(SpeedId, speed);
        animator.SetBool(GroundedId, true);
    }

    private void LateUpdate()
    {
        float eyes = head.position.y - floor.position.y;
        standing = Mathf.Clamp(Mathf.Max(standing, eyes), 1.3f, 2f);
        float scale = standing / ModelEyes, drop = Mathf.Clamp(standing - eyes, 0f, .8f * scale);

        Turn();
        Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
        Vector3 at = head.position - facing * Vector3.forward * (NeckBehindEyes * scale); at.y = floor.position.y;
        transform.SetPositionAndRotation(at, facing);
        transform.localScale = Vector3.one * (scale / Mathf.Max(1e-4f, transform.parent != null ? transform.parent.lossyScale.x : 1f));

        if (drop > .02f) Bend(facing, drop);
        FollowHands();
    }

    private void Turn()
    {
        Vector3 f = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (f.sqrMagnitude < .04f) f = Vector3.ProjectOnPlane(head.up * -Mathf.Sign(head.forward.y), Vector3.up);   // regard vertical
        float look = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        if (!placed) { yaw = look; placed = true; }
        float off = Mathf.DeltaAngle(yaw, look);
        if (Mathf.Abs(off) > 100f) yaw = look;   // rotation par crans ou teleportation
        if (Mathf.Abs(off) > TurnAfter || speed > .4f) turning = true;
        if (!turning) return;
        yaw = Mathf.MoveTowardsAngle(yaw, look, Time.deltaTime * 240f);
        if (Mathf.Abs(Mathf.DeltaAngle(yaw, look)) < 4f) turning = false;
    }

    // accroupi ou assis : le bassin descend, les pieds restent au sol
    private void Bend(Quaternion facing, float drop)
    {
        Vector3 forward = facing * Vector3.forward;
        Vector3 l = leftLeg.End.position + forward * (drop * .45f), r = rightLeg.End.position + forward * (drop * .45f);
        Quaternion lr = leftLeg.End.rotation, rr = rightLeg.End.rotation;
        hips.position += Vector3.down * drop;
        Solve(leftLeg, l, forward, 0f); Solve(rightLeg, r, forward, 0f);
        leftLeg.End.rotation = lr; rightLeg.End.rotation = rr;
    }

    [BeforeRenderOrder(200)]   // apres la derniere mise a jour des manettes
    private void FollowHands()
    {
        if (hands == null || animator == null) return;
        foreach (VRHand h in hands)
        {
            if (h == null || !h.isActiveAndEnabled) continue;
            Limb arm = h.Left ? leftArm : rightArm;
            Vector3 elbow = Vector3.down - transform.forward * .5f + transform.right * (h.Left ? -.45f : .45f);
            Solve(arm, h.Wrist.position, elbow, MaxStretch);
            arm.End.rotation = h.Wrist.rotation;
        }
    }

    private static void Solve(Limb limb, Vector3 target, Vector3 pole, float stretch)
    {
        Vector3 a = limb.Root.position;
        float la = (limb.Middle.position - a).magnitude, lb = (limb.End.position - limb.Middle.position).magnitude;
        Vector3 to = target - a;
        if (to.sqrMagnitude < 1e-6f) return;
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(la - lb) + .001f, la + lb - .001f);
        Vector3 dir = to.normalized, side = Vector3.ProjectOnPlane(pole, dir).normalized;
        float cos = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
        Vector3 joint = a + dir * (la * cos) + side * (la * Mathf.Sqrt(1f - cos * cos));
        limb.Root.rotation = Quaternion.FromToRotation(limb.Middle.position - a, joint - a) * limb.Root.rotation;
        limb.Middle.rotation = Quaternion.FromToRotation(limb.End.position - limb.Middle.position, a + dir * d - limb.Middle.position) * limb.Middle.rotation;
        if (stretch > 0f && to.magnitude - d < stretch) limb.End.position = target;   // manche un peu trop courte : on comble l'ecart
    }
}
