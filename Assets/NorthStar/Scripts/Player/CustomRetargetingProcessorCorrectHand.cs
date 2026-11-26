// Copyright (c) Meta Platforms, Inc. and affiliates.
using System;
using System.Collections.Generic;
using Meta.XR.Movement.Retargeting.IK;
using Meta.XR.Samples;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;
using static OVRUnityHumanoidSkeletonRetargeter;

namespace NorthStar
{
    /// <summary>
    /// NOTE: This is a modified/repurposed version of the original RetargetingProcessorCorrectHand class that has added support for overriding hand rotation
    /// 
    /// Retargeting processor used to fix the arm via an IK algorithm so that the retargeted hand position matches
    /// the tracked hand position. Run by <see cref="RetargetingPostProcessor"/> after the Movement SDK CharacterRetargeter.
    /// </summary>
    [MetaCodeSample("NorthStar")]
    [CreateAssetMenu(fileName = "Correct Hand", menuName = "Data/Retargeting Processors/Correct Hand",
        order = 1)]
    public sealed class CustomRetargetingProcessorCorrectHand : ScriptableObject
    {
        /// <summary>
        /// The weight of this processor.
        /// </summary>
        [Range(0.0f, 1.0f)]
        public float Weight = 1.0f;

        /// <summary>
        /// Processor for blending and correcting a hand with IK.
        /// </summary>
        [Serializable]
        public class HandProcessor
        {
            /// <summary>
            /// The hand bone.
            /// </summary>
            public Transform HandBone => _armBones[0];

            /// <summary>
            /// The weight of the hand blending.
            /// </summary>
            [Range(0.0f, 1.0f)]
            public float BlendHandWeight = 1.0f;

            /// <summary>
            /// The weight of the hand IK.
            /// </summary>
            [Range(0.0f, 1.0f)]
            public float HandIKWeight = 1.0f;

            /// <summary>
            /// If true, use the world hand position for placing the hand instead of the scaled position.
            /// </summary>
            [SerializeField]
            private bool _useWorldHandPosition = true;

            /// <inheritdoc cref="_useWorldHandPosition" />
            public bool UseWorldHandPosition
            {
                get => _useWorldHandPosition;
                set => _useWorldHandPosition = value;
            }

            /// <summary>
            /// If true, use the custom hand target position for the target position.
            /// </summary>
            [SerializeField]
            private bool _useCustomHandTargetPosition = true;

            /// <inheritdoc cref="_useCustomHandTargetPosition" />
            public bool UseCustomHandTargetPosition
            {
                get => _useCustomHandTargetPosition;
                set => _useCustomHandTargetPosition = value;
            }

            /// <summary>
            /// If true, use the custom hand target rotation for the target rotation.
            /// </summary>
            [SerializeField]
            private bool _useCustomHandTargetRotation = true;

            public bool UseCustomHandTargetRotation
            {
                get => _useCustomHandTargetRotation;
                set => _useCustomHandTargetRotation = value;
            }


            [SerializeField]
            private Vector3 _customHandRotationOffset;

            public Vector3 CustomHandRotationOffset
            {
                get => _customHandRotationOffset;
                set => _customHandRotationOffset = value;
            }

            [SerializeField]
            private Vector3 _customHandPositionOffset;

            public Vector3 CustomHandPositionOffset
            {
                get => _customHandPositionOffset;
                set => _customHandPositionOffset = value;
            }

            /// <summary>
            /// If true, use the secondary bone position before solving for the target position.
            /// </summary>
            [SerializeField]
            private bool _useSecondaryBoneId = true;

            /// <inheritdoc cref="_useSecondaryBoneId" />
            public bool UseSecondaryBoneId
            {
                get => _useSecondaryBoneId;
                set => _useSecondaryBoneId = value;
            }

            /// <summary>
            /// The custom hand target position.
            /// </summary>
            private Vector3? _customHandTargetPosition;

            /// <inheritdoc cref="_customHandTargetPosition" />
            public Vector3? CustomHandTargetPosition
            {
                get => _customHandTargetPosition;
                set => _customHandTargetPosition = value;
            }

            /// <summary>
            /// The custom hand target rotation.
            /// </summary>
            private Quaternion? _customHandTargetRotation;

            public Quaternion? CustomHandTargetRotation
            {
                get => _customHandTargetRotation;
                set => _customHandTargetRotation = value;
            }

            /// <summary>
            /// (Full Body) Secondary Bone ID, usually the lower arm. This is the target bone
            /// that the upper arm will pre-rotate to for a more accurate IK solve. Can be modified depending
            /// on the skeleton used.
            /// </summary>
            [SerializeField]
            private OVRHumanBodyBonesMappings.FullBodyTrackingBoneId _fullBodySecondBoneIdToTest =
                OVRHumanBodyBonesMappings.FullBodyTrackingBoneId.FullBody_LeftArmLower;

            /// <inheritdoc cref="_fullBodySecondBoneIdToTest"/>
            public OVRHumanBodyBonesMappings.FullBodyTrackingBoneId FullBodySecondBoneIdToTest
            {
                get => _fullBodySecondBoneIdToTest;
                set => _fullBodySecondBoneIdToTest = value;
            }

            /// <summary>
            /// (Full Body) Bone ID, usually the wrist. Can be modified depending
            /// on the skeleton used.
            /// </summary>
            [SerializeField]
            private OVRHumanBodyBonesMappings.FullBodyTrackingBoneId _fullBodyBoneIdToTest =
                OVRHumanBodyBonesMappings.FullBodyTrackingBoneId.FullBody_LeftHandWrist;

            /// <inheritdoc cref="_fullBodyBoneIdToTest"/>
            public OVRHumanBodyBonesMappings.FullBodyTrackingBoneId FullBodyBoneIdToTest
            {
                get => _fullBodyBoneIdToTest;
                set => _fullBodyBoneIdToTest = value;
            }

            /// <summary>
            /// Bone ID, usually the wrist. Can be modified depending
            /// on the skeleton used.
            /// </summary>
            [SerializeField]
            private OVRHumanBodyBonesMappings.BodyTrackingBoneId _boneIdToTest =
                OVRHumanBodyBonesMappings.BodyTrackingBoneId.Body_LeftHandWrist;

            /// <inheritdoc cref="_boneIdToTest"/>
            public OVRHumanBodyBonesMappings.BodyTrackingBoneId BoneIdToTest
            {
                get => _boneIdToTest;
                set => _boneIdToTest = value;
            }

            /// <summary>
            /// Arm chain bones to affect. WARNING: Advanced feature.
            /// </summary>
            [SerializeField, Optional]
            private HumanBodyBones[] _armChainBones;

            /// <inheritdoc cref="_armChainBones"/>
            public HumanBodyBones[] ArmChainBones
            {
                get => _armChainBones;
                set => _armChainBones = value;
            }

            private Transform[] _armBones;
            private Transform[] _armBonesEndEffectorLast;
            private float[] _distanceToNextBoneEndEffectorLast;
            private Vector3 _originalHandPosition;

            private Vector3 _cachedBonePosition;
            private Pose _cachedHeadPose;
            private bool _hasCachedPoses;
            private Transform _ovrCameraRigHead;
            private float _cachedWeight;

            public void SetupRetargetingProcessor(RetargetingPostProcessor postProcessor,
                CustomRetargetingProcessorCorrectHand parentProcessor, Handedness handedness)
            {
                // Skip the finger bones.
                var armBones = new List<Transform>();
                var animator = postProcessor.GetAnimatorTargetSkeleton();

                // We iterate from the jaw downward, as the first bone is the effector, which is the hand.
                // Hand -> Lower Arm -> Upper Arm -> Shoulder.
                for (var i = HumanBodyBones.Jaw; i >= HumanBodyBones.Hips; i--)
                {
                    var boneTransform = animator.GetBoneTransform(i);
                    if (boneTransform == null)
                    {
                        continue;
                    }

                    if (!IsArmBone(i, handedness))
                    {
                        continue;
                    }

                    if (!BonePassesChainTest(i))
                    {
                        continue;
                    }

                    armBones.Add(boneTransform);
                }

                _armBones = armBones.ToArray();
                armBones.Reverse();

                // If the secondary bone id is not set, set it to use the appropriate side
                if (_useSecondaryBoneId)
                {
                    if (_fullBodySecondBoneIdToTest == OVRHumanBodyBonesMappings.FullBodyTrackingBoneId.NoOverride)
                    {
                        if (_fullBodyBoneIdToTest ==
                            OVRHumanBodyBonesMappings.FullBodyTrackingBoneId.FullBody_LeftHandWrist)
                        {
                            _fullBodySecondBoneIdToTest =
                                OVRHumanBodyBonesMappings.FullBodyTrackingBoneId.FullBody_LeftArmLower;
                        }

                        if (_fullBodyBoneIdToTest ==
                            OVRHumanBodyBonesMappings.FullBodyTrackingBoneId.FullBody_RightHandWrist)
                        {
                            _fullBodySecondBoneIdToTest =
                                OVRHumanBodyBonesMappings.FullBodyTrackingBoneId.FullBody_RightArmLower;
                        }
                    }
                }

                // Some IK solutions require end effector to be last.
                _armBonesEndEffectorLast = armBones.ToArray();
                _distanceToNextBoneEndEffectorLast = new float[_armBones.Length];
                UpdateBoneDistances();

                if (OVRManager.instance)
                {
                    var ovrCameraRig = OVRManager.instance.gameObject.GetComponent<OVRCameraRig>();
                    if (ovrCameraRig != null)
                    {
                        _ovrCameraRigHead = ovrCameraRig.centerEyeAnchor;
                    }
                    else if (parentProcessor.HeadViewType == HeadView.OVRCameraRig)
                    {
                        Debug.LogError($"OVRCameraRig is missing for " +
                                       $"{postProcessor.gameObject.name}'s blend hand processor.");
                    }
                }
            }

            private static bool IsArmBone(HumanBodyBones humanBodyBone, Handedness handedness)
            {
                return handedness == Handedness.Left
                    ? humanBodyBone is HumanBodyBones.LeftShoulder or HumanBodyBones.LeftUpperArm
                        or HumanBodyBones.LeftLowerArm or HumanBodyBones.LeftHand
                    : humanBodyBone is HumanBodyBones.RightShoulder or HumanBodyBones.RightUpperArm
                        or HumanBodyBones.RightLowerArm or HumanBodyBones.RightHand;
            }

            private bool BonePassesChainTest(HumanBodyBones humanBodyBone)
            {
                if (_armChainBones == null || _armChainBones.Length == 0)
                {
                    return true;
                }

                var boneFound = false;
                foreach (var bone in _armChainBones)
                {
                    if (bone == humanBodyBone)
                    {
                        boneFound = true;
                        break;
                    }
                }

                return boneFound;
            }

            public void PrepareRetargetingProcessor()
            {
                _originalHandPosition = _armBones[0].position;
            }

            public void ProcessRetargetingLayer(RetargetingPostProcessor postProcessor, Vector3 targetHandPosition,
                CustomRetargetingProcessorCorrectHand parentProcessor)
            {
                // Handle blend hand.
                // The blend hand weight can be used to reduce its effect.
                if (BlendHandWeight > float.Epsilon &&
                    TryComputeCurrentBlendWeight(postProcessor, parentProcessor, out var blendWeight))
                {
                    HandIKWeight = blendWeight * BlendHandWeight;
                }

                // Handle correct hand.
                var handIKWeight = HandIKWeight * parentProcessor.Weight;
                if (_useWorldHandPosition)
                {
                    var localScale = postProcessor.transform.localScale;
                    // Divide by absolute value of scale to avoid sign of scale.
                    localScale = new Vector3(Mathf.Abs(localScale.x), Mathf.Abs(localScale.y), Mathf.Abs(localScale.z));
                    targetHandPosition = new Vector3(targetHandPosition.x / localScale.x,
                        targetHandPosition.y / localScale.y, targetHandPosition.z / localScale.z);
                }

                if (_useCustomHandTargetPosition && _customHandTargetPosition.HasValue)
                {
                    targetHandPosition = _customHandTargetPosition.Value;
                }

                var handBone = _armBones[0];

                // Rotate upper arm toward the tracked lower arm.
                if (_useSecondaryBoneId)
                {
                    var upperArm = _armBones[2];
                    var upperArmPos = upperArm.position;
                    var lowerArmPos = _armBones[1].position;
                    var targetLowerArmPos = postProcessor.TryGetSourceBonePose(
                        (int)_fullBodySecondBoneIdToTest, out var lowerArmPose) ? lowerArmPose.position : lowerArmPos;
                    var rotationChange =
                        IKUtilities.GetRotationChange(upperArmPos, lowerArmPos,
                            upperArmPos, targetLowerArmPos);
                    upperArm.rotation = Quaternion.Slerp(Quaternion.identity,
                        rotationChange, handIKWeight) * upperArm.rotation;
                }
                else
                {
                    handBone.position = _originalHandPosition;
                }

                // Reset hand bone local position to account for twist bone offset
                _armBones[0].localPosition = CustomHandPositionOffset;

                var handRotation = UseCustomHandTargetRotation ? (CustomHandTargetRotation ?? Quaternion.identity) * Quaternion.Euler(_customHandRotationOffset) : handBone.rotation;
                var targetPosition = Vector3.Lerp(handBone.position, targetHandPosition, handIKWeight);
                var solvedIK = false;
                if (handIKWeight > 0.0f)
                {
                    if (parentProcessor.HandIKType == IKType.CCDIK)
                    {
                        solvedIK = SolveCCDIK(
                            _armBones, targetPosition, parentProcessor.IKTolerance, parentProcessor.IKIterations);
                    }
                    else if (parentProcessor.HandIKType == IKType.FABRIK)
                    {
                        UpdateBoneDistances();
                        solvedIK = IKUtilities.SolveFABRIK(
                            _armBonesEndEffectorLast,
                            _distanceToNextBoneEndEffectorLast,
                            targetPosition,
                            parentProcessor.IKTolerance,
                            parentProcessor.IKIterations,
                            true);
                    }
                }

                // Correct elbow and twist bone (not handled correctly by IK)

                var handBonePosition = handBone.position; // Remember hand bone position as it will change when adjusting elbow and twist bones
                var arm = _armBones[^2];
                var elbow = _armBones[1];
                var elbowTwist = elbow.GetChild(0);
                var left = this == parentProcessor.LeftHandProcessor;
                var elbowCorrectionQuaternion = Quaternion.Euler(-90, left ? 90 : -90, 0);
                var elbowToWrist = (elbow.position - handBonePosition).normalized;

                // Distribute wrist rotation along elbow and twist bones
                elbow.rotation = Quaternion.LookRotation(elbowToWrist, arm.forward) * elbowCorrectionQuaternion;
                elbowTwist.rotation = Quaternion.LookRotation(elbowToWrist, Vector3.Lerp(arm.forward, handRotation * Vector3.forward, 0.5f)) * elbowCorrectionQuaternion;

                handBone.position = Vector3.MoveTowards(handBonePosition, targetPosition, parentProcessor.MaxHandStretch);
                handBone.rotation = handRotation;

                if (!solvedIK && parentProcessor.MaxShoulderStretch > 0.0f)
                {
                    var shoulderStretchDirection = targetPosition - handBone.position;
                    var shoulderStretchMagnitude = Mathf.Clamp(
                        shoulderStretchDirection.magnitude, 0, parentProcessor.MaxShoulderStretch);
                    var shoulderStretchVector = shoulderStretchDirection.normalized * shoulderStretchMagnitude;
                    _armBones[^1].position += shoulderStretchVector;
                }
            }

            public void DrawGizmos(HeadView headView)
            {
                if (!_hasCachedPoses)
                {
                    return;
                }

                var viewVector = GetViewVector(headView);
                var viewOriginToPointVector = GetViewOriginToPointVector(_cachedBonePosition);

                Gizmos.color = new Color(_cachedWeight, _cachedWeight, _cachedWeight);
                Gizmos.DrawRay(_cachedHeadPose.position, viewOriginToPointVector);

                Gizmos.color = headView == HeadView.BodyTracking ? Color.white : Color.blue;
                Gizmos.DrawRay(_cachedHeadPose.position, 0.7f * viewVector);
            }

            /// <summary>
            /// Computes the current blend hand weight.
            /// </summary>
            /// <param name="skeleton">The skeleton to check.</param>
            /// <param name="parentProcessor">The parent processor.</param>
            /// <param name="weight">The blend hand weight.</param>
            /// <returns>True if the tracked bones needed for the weight are available.</returns>
            private bool TryComputeCurrentBlendWeight(RetargetingPostProcessor skeleton,
                CustomRetargetingProcessorCorrectHand parentProcessor, out float weight)
            {
                weight = 0.0f;
                var boneIdToTest = parentProcessor.IsFullBody ? (int)_fullBodyBoneIdToTest : (int)_boneIdToTest;
                var headBoneId = parentProcessor.IsFullBody ?
                    (int)OVRSkeleton.BoneId.FullBody_Head :
                    (int)OVRSkeleton.BoneId.Body_Head;
                if (!skeleton.TryGetSourceBonePose(boneIdToTest, out var bonePose))
                {
                    return false;
                }

                _cachedBonePosition = bonePose.position;
                if (parentProcessor.HeadViewType == HeadView.BodyTracking)
                {
                    if (!skeleton.TryGetSourceBonePose(headBoneId, out _cachedHeadPose))
                    {
                        return false;
                    }
                }
                else if (parentProcessor.HeadViewType == HeadView.OVRCameraRig)
                {
                    if (_ovrCameraRigHead == null)
                    {
                        return false;
                    }

                    _cachedHeadPose = new Pose(_ovrCameraRigHead.position, _ovrCameraRigHead.rotation);
                }

                _hasCachedPoses = true;
                var boneDistanceToViewVector =
                    GetDistanceToViewVector(_cachedBonePosition, parentProcessor.HeadViewType);

                _cachedWeight = 0.0f;
                var lossyScale = skeleton.transform.lossyScale;
                var scaledMaxDistance = parentProcessor.MaxDistance * lossyScale.x;
                var scaledMinDistance = parentProcessor.MinDistance * lossyScale.x;

                // If the hand is close enough to the view vector, start to increase the
                // weight.
                if (boneDistanceToViewVector <= scaledMaxDistance)
                {
                    if (boneDistanceToViewVector <= scaledMinDistance)
                    {
                        _cachedWeight = 1.0f;
                    }
                    else
                    {
                        var lerpValue = (scaledMaxDistance - boneDistanceToViewVector) /
                                        (scaledMaxDistance - scaledMinDistance);
                        var curveValue = parentProcessor.BlendCurve.Evaluate(lerpValue);
                        // Amplify lerping before clamping it.
                        _cachedWeight = Mathf.Clamp01(curveValue);
                    }
                }

                weight = _cachedWeight;
                return true;
            }

            /// <summary>
            /// This is solved via the cross product method, as seen here:
            /// https://qc.edu.hk/math/Advanced%20Level/Point_to_line.htm.
            /// What this function does is create a parallelogram that is located
            /// at the view origin, and has two properties: the base (view vector)
            /// and height (distance from view vector to point passed as an
            /// argument). The magnitude of the cross product of the view vector
            /// and (point - viewOrigin) gives us the area of the parallelogram.
            /// To solve for the height, we divide the area by the magnitude of the base
            /// vector.
            /// </summary>
            /// <param name="point">Point to evaluate.</param>
            /// <param name="headView">The head view type.</param>
            /// <returns>The distance to the view vector.</returns>
            private float GetDistanceToViewVector(Vector3 point, HeadView headView)
            {
                var viewVector = GetViewVector(headView);
                var viewOriginToPointVector = GetViewOriginToPointVector(point);

                var parallelogramArea = Vector3.Cross(viewVector, viewOriginToPointVector).magnitude;
                var parallelogramBaseLength = viewVector.magnitude;
                return parallelogramArea / parallelogramBaseLength;
            }

            private Vector3 GetViewVector(HeadView headView)
            {
                if (headView == HeadView.BodyTracking)
                {
                    // The local up is what points forward for the OVRSkeleton head.
                    return _cachedHeadPose.up;
                }

                return _cachedHeadPose.forward;
            }

            private Vector3 GetViewOriginToPointVector(Vector3 point)
            {
                var viewOrigin = _cachedHeadPose.position;
                return point - viewOrigin;
            }

            /// <summary>
            /// Cyclic Coordinate Descent IK on the arm transforms: rotates each bone so that the effector (the first
            /// bone) reaches the target. Works on the transforms, so it takes the character's scale into account.
            /// </summary>
            /// <param name="bones">The bones in the chain, effector first.</param>
            /// <param name="targetPosition">The target position.</param>
            /// <param name="tolerance">The maximum squared distance between the effector and the target.</param>
            /// <param name="maxIterations">The maximum number of iterations.</param>
            /// <returns>True if the effector reached the target.</returns>
            private static bool SolveCCDIK(Transform[] bones, Vector3 targetPosition, float tolerance, int maxIterations)
            {
                if (bones.Length < 2)
                {
                    Debug.LogError("Please run CCDIK on at least two joints.");
                    return false;
                }

                var effector = bones[0];
                for (var iteration = 0; iteration < maxIterations; iteration++)
                {
                    for (var i = 1; i < bones.Length; i++)
                    {
                        var bone = bones[i];
                        var bonePosition = bone.position;
                        bone.rotation = Quaternion.FromToRotation(effector.position - bonePosition,
                            targetPosition - bonePosition) * bone.rotation;
                        if ((effector.position - targetPosition).sqrMagnitude <= tolerance)
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            private void UpdateBoneDistances()
            {
                for (var i = 0; i < _armBonesEndEffectorLast.Length; i++)
                {
                    var lastJoint = i == _armBonesEndEffectorLast.Length - 1;
                    _distanceToNextBoneEndEffectorLast[i] = lastJoint
                        ? 0f
                        : (_armBonesEndEffectorLast[i + 1].position -
                                                                 _armBonesEndEffectorLast[i].position).magnitude;
                }
            }
        }

        /// <summary>
        /// Container for settings to sync OVRControllers and Hands.
        /// </summary>
        [Serializable]
        public class SyncOvrControllersAndHandsSettings
        {
            [SerializeField]
            private SyncOvrOption _syncOvrOption;

            /// <inheritdoc cref="_syncOvrOption"/>
            public SyncOvrOption SyncOption
            {
                get => _syncOvrOption;
                set => _syncOvrOption = value;
            }

            /// <summary>
            /// The offset to get the hand position from the OVR controller root position.
            /// This offset value is taken from Interaction SDK.
            /// </summary>
            [SerializeField]
            private Vector3 _ovrHandControllerPositionOffset = new(0.04f, -0.04f, -0.11f);

            /// <inheritdoc cref="_ovrHandControllerPositionOffset"/>
            public Vector3 OvrHandControllerPositionOffset
            {
                get => _ovrHandControllerPositionOffset;
                set => _ovrHandControllerPositionOffset = value;
            }

            /// <summary>
            /// The offset to get the hand rotation from the OVR controller root rotation.
            /// This offset value is taken from Interaction SDK.
            /// </summary>
            [SerializeField]
            private Quaternion _ovrHandControllerOrientationOffset = Quaternion.Euler(89.4f, 197.7f, 96.3f);

            /// <inheritdoc cref="_ovrHandControllerOrientationOffset"/>
            public Quaternion OvrHandControllerOrientationOffset
            {
                get => _ovrHandControllerOrientationOffset;
                set => _ovrHandControllerOrientationOffset = value;
            }

            /// <summary>
            /// True if the hand controller offsets should be mirrored for the left hand.
            /// </summary>
            [SerializeField]
            private bool _mirrorHandControllerOffsets = true;

            /// <inheritdoc cref="_mirrorHandControllerOffsets"/>
            public bool MirrorHandControllerOffsets
            {
                get => _mirrorHandControllerOffsets;
                set => _mirrorHandControllerOffsets = value;
            }
        }

        /// <summary>
        /// Enum used to determine which type of head should be used to blend hands.
        /// </summary>
        public enum HeadView
        {
            BodyTracking,
            OVRCameraRig
        }

        /// <summary>
        /// The types of IK available to be used.
        /// </summary>
        public enum IKType
        {
            None,
            CCDIK,
            FABRIK,
        }

        /// <summary>
        /// The type of syncing that should be done if syncing OVR data.
        /// </summary>
        public enum SyncOvrOption
        {
            None,
            Positions,
            Rotations,
            PositionsAndRotations
        }

        /// <summary>
        /// The type of IK that should be applied to modify the arm bones toward the
        /// correct hand target.
        /// </summary>
        [SerializeField, Header("IK Settings")]
        private IKType _handIKType = IKType.None;

        /// <inheritdoc cref="_handIKType" />
        public IKType HandIKType
        {
            get => _handIKType;
            set => _handIKType = value;
        }

        /// <summary>
        /// The maximum distance between the resulting position and target position that is allowed.
        /// </summary>
        [SerializeField]
        private float _ikTolerance = 1e-6f;

        /// <inheritdoc cref="_ikTolerance" />
        public float IKTolerance
        {
            get => _ikTolerance;
            set => _ikTolerance = value;
        }

        /// <summary>
        /// The maximum number of iterations allowed for the IK algorithm.
        /// </summary>
        [SerializeField]
        private int _ikIterations = 10;

        /// <inheritdoc cref="_ikIterations" />
        public int IKIterations
        {
            get => _ikIterations;
            set => _ikIterations = value;
        }

        /// <summary>
        /// The maximum stretch for the hand to reach the target position that is allowed.
        /// </summary>
        [SerializeField]
        private float _maxHandStretch = 0.01f;

        /// <inheritdoc cref="_maxHandStretch" />
        public float MaxHandStretch
        {
            get => _maxHandStretch;
            set => _maxHandStretch = value;
        }

        /// <summary>
        /// The maximum stretch for the shoulder to help the hand reach the target position that is allowed.
        /// </summary>
        [SerializeField]
        private float _maxShoulderStretch;

        /// <inheritdoc cref="_maxShoulderStretch" />
        public float MaxShoulderStretch
        {
            get => _maxShoulderStretch;
            set => _maxShoulderStretch = value;
        }

        /// <summary>
        /// Distance where weight is set to 1.0.
        /// </summary>
        [SerializeField, Header("Blend Settings")]
        private float _minDistance = 0.2f;

        /// <inheritdoc cref="_minDistance"/>
        public float MinDistance
        {
            get => _minDistance;
            set => _minDistance = value;
        }

        /// <summary>
        /// Distance where weight is set to 0.0.
        /// </summary>
        [SerializeField]
        private float _maxDistance = 0.5f;

        /// <inheritdoc cref="_maxDistance"/>
        public float MaxDistance
        {
            get => _maxDistance;
            set => _maxDistance = value;
        }

        /// <summary>
        /// Multiplier that influences weight interpolation based on distance.
        /// </summary>
        [SerializeField]
        private AnimationCurve _blendCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        /// <inheritdoc cref="_blendCurve"/>
        public AnimationCurve BlendCurve
        {
            get => _blendCurve;
            set => _blendCurve = value;
        }

        /// <summary>
        /// The type of head that should be used to blend hands.
        /// </summary>
        [SerializeField]
        private HeadView _headView = HeadView.BodyTracking;

        /// <inheritdoc cref="_headView"/>
        public HeadView HeadViewType
        {
            get => _headView;
            set => _headView = value;
        }

        /// <summary>
        /// Specifies if this is full body or not.
        /// </summary>
        [SerializeField]
        private bool _isFullBody = true;

        /// <inheritdoc cref="_isFullBody"/>
        public bool IsFullBody
        {
            get => _isFullBody;
            set => _isFullBody = value;
        }

        /// <summary>
        /// Settings for syncing with OVRControllers and OVRHands.
        /// </summary>
        [SerializeField]
        private SyncOvrControllersAndHandsSettings _syncOvrControllersAndHandsSettings;

        /// <inheritdoc cref="_syncOvrControllersAndHandsSettings" />
        public SyncOvrControllersAndHandsSettings SyncOvrSettings
        {
            get => _syncOvrControllersAndHandsSettings;
            set => _syncOvrControllersAndHandsSettings = value;
        }

        /// <summary>
        /// Left hand processor.
        /// </summary>
        [SerializeField, Header("Processors")]
        private HandProcessor _leftHandProcessor;

        /// <inheritdoc cref="_leftHandProcessor" />
        public HandProcessor LeftHandProcessor
        {
            get => _leftHandProcessor;
            set => _leftHandProcessor = value;
        }

        /// <summary>
        /// Right hand processor.
        /// </summary>
        [SerializeField]
        private HandProcessor _rightHandProcessor;

        /// <inheritdoc cref="_rightHandProcessor" />
        public HandProcessor RightHandProcessor
        {
            get => _rightHandProcessor;
            set => _rightHandProcessor = value;
        }

        private OVRCameraRig _cameraRig;
        private Pose _rightHandControllerPoseOffset;
        private Pose _leftHandControllerPoseOffset;
        private OVRSkeleton.IOVRSkeletonDataProvider _leftOvrHand;
        private OVRSkeleton.IOVRSkeletonDataProvider _rightOvrHand;
        // Wrist fixup rotation value from OVRSkeleton.
        private readonly Quaternion _wristFixupRotation = new(0.0f, 1.0f, 0.0f, 0.0f);

        /// <summary>
        /// Finds the arm bones of the retargeted character. Called once by <see cref="RetargetingPostProcessor"/>.
        /// </summary>
        public void SetupRetargetingProcessor(RetargetingPostProcessor postProcessor)
        {
            _leftHandProcessor.SetupRetargetingProcessor(postProcessor, this, Handedness.Left);
            _rightHandProcessor.SetupRetargetingProcessor(postProcessor, this, Handedness.Right);
            if (_syncOvrControllersAndHandsSettings.SyncOption != SyncOvrOption.None)
            {
                FindHandReferences();
            }
        }

        /// <summary>
        /// Caches the retargeted hand positions before processing.
        /// </summary>
        public void PrepareRetargetingProcessor()
        {
            _leftHandProcessor.PrepareRetargetingProcessor();
            _rightHandProcessor.PrepareRetargetingProcessor();
        }

        /// <summary>
        /// Moves the retargeted arms so that the hands reach their targets. Runs after the retargeted pose is applied.
        /// </summary>
        public void ProcessRetargetingLayer(RetargetingPostProcessor postProcessor)
        {
            if (Weight < float.Epsilon)
            {
                return;
            }

            var isFullBody = postProcessor.IsSourceFullBody;
            var leftHandWristIndex = isFullBody ?
                (int)OVRSkeleton.BoneId.FullBody_LeftHandWrist :
                (int)OVRSkeleton.BoneId.Body_LeftHandWrist;
            var rightHandWristIndex = isFullBody ?
                (int)OVRSkeleton.BoneId.FullBody_RightHandWrist :
                (int)OVRSkeleton.BoneId.Body_RightHandWrist;

            if (!postProcessor.TryGetSourceBonePose(leftHandWristIndex, out var leftTargetHand) ||
                !postProcessor.TryGetSourceBonePose(rightHandWristIndex, out var rightTargetHand))
            {
                return;
            }

            var leftHandTargetPosition = leftTargetHand.position;
            var rightHandTargetPosition = rightTargetHand.position;
            var syncOption = _syncOvrControllersAndHandsSettings.SyncOption;

            if (syncOption != SyncOvrOption.None)
            {
                var leftTargetPosition = leftHandTargetPosition;
                var rightTargetPosition = rightHandTargetPosition;
                var leftTargetRotation = leftTargetHand.rotation;
                var rightTargetRotation = rightTargetHand.rotation;

                FindHandReferences();
                UpdateTargetHandData(postProcessor,
                    ref leftTargetPosition, ref rightTargetPosition,
                    ref leftTargetRotation, ref rightTargetRotation);
                if (syncOption is SyncOvrOption.Rotations or SyncOvrOption.PositionsAndRotations)
                {
                    _leftHandProcessor.HandBone.rotation = leftTargetRotation;
                    _rightHandProcessor.HandBone.rotation = rightTargetRotation;
                }
                if (syncOption is SyncOvrOption.Positions or SyncOvrOption.PositionsAndRotations)
                {
                    leftHandTargetPosition = leftTargetPosition;
                    rightHandTargetPosition = rightTargetPosition;
                }
            }

            _leftHandProcessor.ProcessRetargetingLayer(postProcessor, leftHandTargetPosition, this);
            _rightHandProcessor.ProcessRetargetingLayer(postProcessor, rightHandTargetPosition, this);
        }

        /// <summary>
        /// Draws the blend hand gizmos.
        /// </summary>
        public void DrawGizmos()
        {
            _leftHandProcessor.DrawGizmos(_headView);
            _rightHandProcessor.DrawGizmos(_headView);
        }

        private void FindHandReferences()
        {
            // Check if we have the references we need already.
            if (_leftOvrHand != null && _rightOvrHand != null)
            {
                return;
            }

            // Set the hand controller pose offsets.
            _leftHandControllerPoseOffset = _rightHandControllerPoseOffset =
                new Pose(_syncOvrControllersAndHandsSettings.OvrHandControllerPositionOffset,
                    _syncOvrControllersAndHandsSettings.OvrHandControllerOrientationOffset);
            if (_syncOvrControllersAndHandsSettings.MirrorHandControllerOffsets)
            {
                _leftHandControllerPoseOffset.position.x = -_leftHandControllerPoseOffset.position.x;
                _leftHandControllerPoseOffset.rotation =
                    Quaternion.Euler(180f, 0f, 0f) * _rightHandControllerPoseOffset.rotation;
            }

            // Camera rig reference.
            _cameraRig = OVRManager.instance.GetComponent<OVRCameraRig>();
            _leftOvrHand = _cameraRig.leftHandAnchor.GetComponentInChildren<OVRHand>(true);
            _rightOvrHand = _cameraRig.rightHandAnchor.GetComponentInChildren<OVRHand>(true);
        }

        private void UpdateTargetHandData(RetargetingPostProcessor postProcessor,
            ref Vector3 leftHandTargetPosition, ref Vector3 rightHandTargetPosition,
            ref Quaternion leftHandTargetRotation, ref Quaternion rightHandTargetRotation)
        {
            if (_leftOvrHand == null || _rightOvrHand == null)
            {
                return;
            }

            var leftHandData = _leftOvrHand.GetSkeletonPoseData();
            var rightHandData = _rightOvrHand.GetSkeletonPoseData();
            var leftHandPosition = leftHandData.RootPose.Position.FromFlippedZVector3f();
            var leftHandRotation = leftHandData.RootPose.Orientation.FromFlippedZQuatf();
            var rightHandPosition = rightHandData.RootPose.Position.FromFlippedZVector3f();
            var rightHandRotation = rightHandData.RootPose.Orientation.FromFlippedZQuatf();
            // With the OpenXR hand skeleton, the hand root pose uses the OpenXR wrist axes; the fixup and correction
            // rotations below expect the OVR hand root axes.
            if (OVRPlugin.HandSkeletonVersion == OVRHandSkeletonVersion.OpenXR)
            {
                leftHandRotation = SyntheticHandRetargetingProcessor.ToOVRRootRotation(leftHandRotation, Handedness.Left);
                rightHandRotation = SyntheticHandRetargetingProcessor.ToOVRRootRotation(rightHandRotation, Handedness.Right);
            }
            var leftCorrectionQuaternion =
                postProcessor.GetCorrectionQuaternion(HumanBodyBones.LeftHand);
            var rightCorrectionQuaternion =
                postProcessor.GetCorrectionQuaternion(HumanBodyBones.RightHand);
            if (leftCorrectionQuaternion == null || rightCorrectionQuaternion == null)
            {
                return;
            }

            // Ensure that the hands have valid non-identity rotations.
            if (leftHandRotation != Quaternion.identity && rightHandRotation != Quaternion.identity)
            {
                leftHandTargetRotation =
                    leftHandRotation * _wristFixupRotation * leftCorrectionQuaternion.Value;
                rightHandTargetRotation =
                    rightHandRotation * _wristFixupRotation * rightCorrectionQuaternion.Value;
            }

            // Ensure that the hands have valid non-zero positions.
            if (leftHandPosition != Vector3.zero && rightHandPosition != Vector3.zero)
            {
                leftHandTargetPosition = leftHandPosition;
                rightHandTargetPosition = rightHandPosition;
                return;
            }

            // Ensure that the controllers have valid non-zero positions and valid non-identity rotations.
            if (_cameraRig.leftHandOnControllerAnchor.position == Vector3.zero ||
                _cameraRig.rightHandOnControllerAnchor.position == Vector3.zero ||
                _cameraRig.leftHandOnControllerAnchor.rotation == Quaternion.identity ||
                _cameraRig.rightHandOnControllerAnchor.rotation == Quaternion.identity)
            {
                return;
            }

            // Controller pose into hand pose.
            var leftHandPose = new Pose();
            var rightHandPose = new Pose();
            var leftHandControllerPose = new Pose(_cameraRig.leftHandOnControllerAnchor.position,
                _cameraRig.leftHandOnControllerAnchor.rotation);
            var rightHandControllerPose = new Pose(_cameraRig.rightHandOnControllerAnchor.position,
                _cameraRig.rightHandOnControllerAnchor.rotation);
            PoseUtils.Multiply(leftHandControllerPose, _leftHandControllerPoseOffset, ref leftHandPose);
            PoseUtils.Multiply(rightHandControllerPose, _rightHandControllerPoseOffset, ref rightHandPose);
            leftHandTargetPosition = leftHandPose.position;
            rightHandTargetPosition = rightHandPose.position;
            leftHandTargetRotation = leftHandPose.rotation * _wristFixupRotation * leftCorrectionQuaternion.Value;
            rightHandTargetRotation = rightHandPose.rotation * _wristFixupRotation * rightCorrectionQuaternion.Value;
        }
    }
}

