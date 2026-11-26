// Copyright (c) Meta Platforms, Inc. and affiliates.
using System;
using Meta.XR.Movement.Retargeting;
using Meta.XR.Samples;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace NorthStar
{
    /// <summary>
    /// Runs North Star's body tracking post-processing after the Movement SDK CharacterRetargeter has applied the
    /// retargeted pose: the leg IK rig (custom leg solution for seated and standing play, see BodyPositions), then the
    /// physical hands arm IK and the synthetic hand fingers.
    /// </summary>
    [MetaCodeSample("NorthStar")]
    [DefaultExecutionOrder(220)] // After CharacterRetargeter.LateUpdate, before BodyPositions (9999)
    public class RetargetingPostProcessor : MonoBehaviour
    {
        /// <summary>
        /// Rotation from a body tracking hand joint to the matching character bone.
        /// </summary>
        [Serializable]
        public struct BoneCorrection
        {
            /// <summary>
            /// The character bone.
            /// </summary>
            public HumanBodyBones Bone;

            /// <summary>
            /// Rotation from the body tracking joint's axes to the character bone's axes.
            /// </summary>
            public Quaternion Rotation;
        }

        private const float SQR_EPSILON = 1e-8f;

        [SerializeField] private CharacterRetargeter m_retargeter;
        [SerializeField] private OVRBody m_body;
        [SerializeField] private Animator m_animator;
        [Tooltip("Leg IK constraints (custom leg solution, see BodyPositions), solved after the retargeted pose is applied")]
        [SerializeField] private Rig m_legRig;
        [SerializeField] private CustomRetargetingProcessorCorrectHand m_correctHandProcessor;
        [SerializeField] private SyntheticHandRetargetingProcessor m_syntheticHandProcessor;

        [Tooltip("Rotations from the body tracking hand and finger joints (OVR skeleton axes) to the character's bones")]
        [SerializeField] private BoneCorrection[] m_correctionQuaternions;

        [Tooltip("Follows the body tracking hips joint (parent of the inactive hand targets)")]
        [SerializeField] private Transform m_sourceHipsTarget;

        [Tooltip("Joints kept at their rest pose after retargeting: non-humanoid joints that Movement SDK v74 didn't " +
                 "drive, such as the palm (Cup) bones, which otherwise fold the hand")]
        [SerializeField] private Transform[] m_restPoseJoints = Array.Empty<Transform>();

        private TwoBoneIKConstraint[] m_legConstraints;
        private Pose[] m_restPoses = Array.Empty<Pose>();
        private Vector3[] m_sourcePositions = Array.Empty<Vector3>();
        private Quaternion[] m_sourceRotations = Array.Empty<Quaternion>();
        private int m_sourcePoseFrame = -1;

        /// <summary>
        /// Runtime copy of the correct hand processor.
        /// </summary>
        public CustomRetargetingProcessorCorrectHand CorrectHandProcessor { get; private set; }

        /// <summary>
        /// Runtime copy of the synthetic hand processor.
        /// </summary>
        public SyntheticHandRetargetingProcessor SyntheticHandProcessor { get; private set; }

        /// <summary>
        /// True if body tracking provides the full body skeleton.
        /// </summary>
        public bool IsSourceFullBody => m_body != null && m_body.ProvidedSkeletonType == OVRPlugin.BodyJointSet.FullBody;

        private void Awake()
        {
            m_restPoses = new Pose[m_restPoseJoints.Length];
            for (var i = 0; i < m_restPoseJoints.Length; i++)
            {
                if (m_restPoseJoints[i] != null)
                {
                    m_restPoses[i] = new Pose(m_restPoseJoints[i].localPosition, m_restPoseJoints[i].localRotation);
                }
            }

            if (m_correctHandProcessor != null) CorrectHandProcessor = Instantiate(m_correctHandProcessor);
            if (m_syntheticHandProcessor != null) SyntheticHandProcessor = Instantiate(m_syntheticHandProcessor);
        }

        private void Start()
        {
            if (CorrectHandProcessor != null) CorrectHandProcessor.SetupRetargetingProcessor(this);

            m_legConstraints = m_legRig != null ?
                m_legRig.GetComponentsInChildren<TwoBoneIKConstraint>() :
                Array.Empty<TwoBoneIKConstraint>();
        }

        private void Update()
        {
            if (m_sourceHipsTarget != null &&
                TryGetSourceBonePose((int)OVRSkeleton.BoneId.Body_Hips, out var hipsPose))
            {
                m_sourceHipsTarget.SetPositionAndRotation(hipsPose.position, hipsPose.rotation);
            }
        }

        private void LateUpdate()
        {
            // The retargeter applies its last pose again on frames where the body tracking pose isn't valid, so the
            // post-processing runs as soon as a retargeted pose has been applied once.
            if (m_retargeter == null || m_retargeter.SkeletonRetargeter is not { IsInitialized: true, AppliedPose: true })
            {
                return;
            }

            for (var i = 0; i < m_restPoseJoints.Length; i++)
            {
                if (m_restPoseJoints[i] != null)
                {
                    m_restPoseJoints[i].SetLocalPositionAndRotation(m_restPoses[i].position, m_restPoses[i].rotation);
                }
            }

            if (m_legRig != null && m_legRig.weight > 0.0f)
            {
                foreach (var leg in m_legConstraints)
                {
                    SolveTwoBoneIK(leg, m_legRig.weight);
                }
            }

            if (CorrectHandProcessor != null)
            {
                CorrectHandProcessor.PrepareRetargetingProcessor();
                CorrectHandProcessor.ProcessRetargetingLayer(this);
            }

            if (SyntheticHandProcessor != null)
            {
                SyntheticHandProcessor.ProcessRetargetingLayer(this);
            }
        }

        private void OnDestroy()
        {
            if (CorrectHandProcessor != null) Destroy(CorrectHandProcessor);
            if (SyntheticHandProcessor != null) Destroy(SyntheticHandProcessor);
        }

        private void OnDrawGizmos()
        {
            if (CorrectHandProcessor != null) CorrectHandProcessor.DrawGizmos();
        }

        /// <summary>
        /// The retargeted character.
        /// </summary>
        public Animator GetAnimatorTargetSkeleton() => m_animator;

        /// <summary>
        /// Rotation from a body tracking joint to the matching character bone, for the hand and finger bones.
        /// </summary>
        public Quaternion? GetCorrectionQuaternion(HumanBodyBones humanBodyBone)
        {
            if (m_correctionQuaternions == null)
            {
                return null;
            }

            foreach (var correction in m_correctionQuaternions)
            {
                if (correction.Bone == humanBodyBone)
                {
                    return correction.Rotation;
                }
            }

            return null;
        }

        /// <summary>
        /// World pose of a body tracking joint (OVRSkeleton.BoneId), placed relative to the character like the source
        /// skeleton of the retargeting. When the body tracking data isn't valid, the last valid pose is used, like the
        /// OVRSkeleton bones did with Movement SDK v74, so the hands keep following their targets.
        /// </summary>
        public bool TryGetSourceBonePose(int boneId, out Pose pose)
        {
            UpdateSourcePose();
            if (boneId < 0 || boneId >= m_sourcePositions.Length)
            {
                pose = default;
                return false;
            }

            pose = new Pose(transform.TransformPoint(m_sourcePositions[boneId]), transform.rotation * m_sourceRotations[boneId]);
            return true;
        }

        private void UpdateSourcePose()
        {
            if (m_body == null || m_sourcePoseFrame == Time.frameCount)
            {
                return;
            }

            m_sourcePoseFrame = Time.frameCount;
            var data = ((OVRSkeleton.IOVRSkeletonDataProvider)m_body).GetSkeletonPoseData();
            if (!data.IsDataValid || data.BoneTranslations == null || data.BoneRotations == null)
            {
                return; // keep the last valid pose
            }

            var count = Mathf.Min(data.BoneTranslations.Length, data.BoneRotations.Length);
            if (m_sourcePositions.Length != count)
            {
                m_sourcePositions = new Vector3[count];
                m_sourceRotations = new Quaternion[count];
            }

            for (var i = 0; i < count; i++)
            {
                m_sourcePositions[i] = data.BoneTranslations[i].FromFlippedZVector3f();
                m_sourceRotations[i] = data.BoneRotations[i].FromFlippedZQuatf();
            }
        }

        /// <summary>
        /// Solves a two bone IK constraint on the transforms, with the same algorithm as the Animation Rigging
        /// TwoBoneIKConstraint. The leg constraints are only used as data: the Animator stream would overwrite the
        /// retargeted pose, so they're solved here after the CharacterRetargeter has applied it.
        /// Maintain Target Offset isn't supported (the leg constraints don't use it).
        /// </summary>
        private static void SolveTwoBoneIK(TwoBoneIKConstraint constraint, float rigWeight)
        {
            var weight = constraint.weight * rigWeight;
            var data = constraint.data;
            if (!constraint.enabled || weight <= 0.0f || data.root == null || data.mid == null || data.tip == null || data.target == null)
            {
                return;
            }

            var root = data.root;
            var mid = data.mid;
            var tip = data.tip;
            var tipRotation = tip.rotation;

            var aPosition = root.position;
            var bPosition = mid.position;
            var cPosition = tip.position;
            var tPosition = Vector3.Lerp(cPosition, data.target.position, data.targetPositionWeight * weight);
            var tRotation = Quaternion.Lerp(tipRotation, data.target.rotation, data.targetRotationWeight * weight);
            var hintWeight = data.hintWeight * weight;
            var hasHint = data.hint != null && hintWeight > 0.0f;

            var ab = bPosition - aPosition;
            var bc = cPosition - bPosition;
            var ac = cPosition - aPosition;
            var at = tPosition - aPosition;

            var abLen = ab.magnitude;
            var bcLen = bc.magnitude;
            var acLen = ac.magnitude;
            var atLen = at.magnitude;

            var oldAbcAngle = TriangleAngle(acLen, abLen, bcLen);
            var newAbcAngle = TriangleAngle(atLen, abLen, bcLen);

            // Bend normal: keep the current one, else use the hint, else the target
            var axis = Vector3.Cross(ab, bc);
            if (axis.sqrMagnitude < SQR_EPSILON)
            {
                axis = hasHint ? Vector3.Cross(data.hint.position - aPosition, bc) : Vector3.zero;
                if (axis.sqrMagnitude < SQR_EPSILON) axis = Vector3.Cross(at, bc);
                if (axis.sqrMagnitude < SQR_EPSILON) axis = Vector3.up;
            }
            axis = Vector3.Normalize(axis);

            var halfAngle = 0.5f * (oldAbcAngle - newAbcAngle);
            var sin = Mathf.Sin(halfAngle);
            var cos = Mathf.Cos(halfAngle);
            mid.rotation = new Quaternion(axis.x * sin, axis.y * sin, axis.z * sin, cos) * mid.rotation;

            cPosition = tip.position;
            ac = cPosition - aPosition;
            root.rotation = Quaternion.FromToRotation(ac, at) * root.rotation;

            if (hasHint)
            {
                var acSqrMag = ac.sqrMagnitude;
                if (acSqrMag > 0.0f)
                {
                    bPosition = mid.position;
                    cPosition = tip.position;
                    ab = bPosition - aPosition;
                    ac = cPosition - aPosition;

                    var acNorm = ac / Mathf.Sqrt(acSqrMag);
                    var ah = data.hint.position - aPosition;
                    var abProj = ab - acNorm * Vector3.Dot(ab, acNorm);
                    var ahProj = ah - acNorm * Vector3.Dot(ah, acNorm);

                    var maxReach = abLen + bcLen;
                    if (abProj.sqrMagnitude > maxReach * maxReach * 0.001f && ahProj.sqrMagnitude > 0.0f)
                    {
                        var hintRotation = Quaternion.FromToRotation(abProj, ahProj);
                        hintRotation.x *= hintWeight;
                        hintRotation.y *= hintWeight;
                        hintRotation.z *= hintWeight;
                        root.rotation = NormalizeSafe(hintRotation) * root.rotation;
                    }
                }
            }

            tip.rotation = tRotation;
        }

        private static float TriangleAngle(float aLen, float aLen1, float aLen2)
        {
            var c = Mathf.Clamp((aLen1 * aLen1 + aLen2 * aLen2 - aLen * aLen) / (aLen1 * aLen2) / 2.0f, -1.0f, 1.0f);
            return Mathf.Acos(c);
        }

        private static Quaternion NormalizeSafe(Quaternion q)
        {
            var magnitude = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return magnitude > 1e-6f ? new Quaternion(q.x / magnitude, q.y / magnitude, q.z / magnitude, q.w / magnitude) : Quaternion.identity;
        }
    }
}