// Copyright (c) Meta Platforms, Inc. and affiliates.
using System;
using System.Collections.Generic;
using Meta.XR.Samples;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;

namespace NorthStar
{
    /// <summary>
    /// Performs some post-processing on elbow, wrist and finger joints to more closely match the player's hand tracking while also correcting twist bones and elbow orientation.
    /// Run by <see cref="RetargetingPostProcessor"/> after the Movement SDK CharacterRetargeter.
    /// </summary>
    [MetaCodeSample("NorthStar")]
    [CreateAssetMenu(fileName = "Synthetic Hand", menuName = "Data/Retargeting Processors/Synthetic Hand",
        order = 1)]
    public class SyntheticHandRetargetingProcessor : ScriptableObject
    {
        /// <summary>
        /// The weight of this processor.
        /// </summary>
        [Range(0.0f, 1.0f)]
        public float Weight = 1.0f;

        public struct FingerBoneMapping
        {
            public HumanBodyBones HumanBone;
            public HandJointId HandJoint;
        }

        public class HandMappingData
        {
            public List<FingerBoneMapping> Mapping;
        }

        private readonly Tuple<HumanBodyBones, HandJointId>[] m_leftHandBonePairs =
        {
            new (HumanBodyBones.LeftThumbProximal, HandJointId.HandThumb1),
            new (HumanBodyBones.LeftThumbIntermediate, HandJointId.HandThumb2),
            new (HumanBodyBones.LeftThumbDistal, HandJointId.HandThumb3),
            new (HumanBodyBones.LeftIndexProximal, HandJointId.HandIndex1),
            new (HumanBodyBones.LeftIndexIntermediate, HandJointId.HandIndex2),
            new (HumanBodyBones.LeftIndexDistal, HandJointId.HandIndex3),
            new (HumanBodyBones.LeftMiddleProximal, HandJointId.HandMiddle1),
            new (HumanBodyBones.LeftMiddleIntermediate, HandJointId.HandMiddle2),
            new (HumanBodyBones.LeftMiddleDistal, HandJointId.HandMiddle3),
            new (HumanBodyBones.LeftRingProximal, HandJointId.HandRing1),
            new (HumanBodyBones.LeftRingIntermediate, HandJointId.HandRing2),
            new (HumanBodyBones.LeftRingDistal, HandJointId.HandRing3),
            new (HumanBodyBones.LeftLittleProximal, HandJointId.HandPinky1),
            new (HumanBodyBones.LeftLittleIntermediate, HandJointId.HandPinky2),
            new (HumanBodyBones.LeftLittleDistal, HandJointId.HandPinky3),
        };

        private readonly Tuple<HumanBodyBones, HandJointId>[] m_rightHandBonePairs =
{
            new (HumanBodyBones.RightThumbProximal, HandJointId.HandThumb1),
            new (HumanBodyBones.RightThumbIntermediate, HandJointId.HandThumb2),
            new (HumanBodyBones.RightThumbDistal, HandJointId.HandThumb3),
            new (HumanBodyBones.RightIndexProximal, HandJointId.HandIndex1),
            new (HumanBodyBones.RightIndexIntermediate, HandJointId.HandIndex2),
            new (HumanBodyBones.RightIndexDistal, HandJointId.HandIndex3),
            new (HumanBodyBones.RightMiddleProximal, HandJointId.HandMiddle1),
            new (HumanBodyBones.RightMiddleIntermediate, HandJointId.HandMiddle2),
            new (HumanBodyBones.RightMiddleDistal, HandJointId.HandMiddle3),
            new (HumanBodyBones.RightRingProximal, HandJointId.HandRing1),
            new (HumanBodyBones.RightRingIntermediate, HandJointId.HandRing2),
            new (HumanBodyBones.RightRingDistal, HandJointId.HandRing3),
            new (HumanBodyBones.RightLittleProximal, HandJointId.HandPinky1),
            new (HumanBodyBones.RightLittleIntermediate, HandJointId.HandPinky2),
            new (HumanBodyBones.RightLittleDistal, HandJointId.HandPinky3),
        };

        [SerializeField] private HandMappingData m_leftHandData;
        [SerializeField] private HandMappingData m_rightHandData;

        [NonSerialized] public HandVisual LeftHandVisual;
        [NonSerialized] public HandVisual RightHandVisual;

        /// <summary>
        /// Hand visual joints follow the OpenXR hand skeleton axes, while the retargeting correction quaternions expect
        /// the OVR hand skeleton axes: rotate between the two conventions.
        /// </summary>
        public static Quaternion ToOVRJointRotation(Quaternion rotation, Handedness handedness)
        {
#if ISDK_OPENXR_HAND
            return rotation * HandTranslationUtils.openXRHands[handedness].rotation *
                Quaternion.Inverse(HandTranslationUtils.ovrHands[handedness].rotation);
#else
            return rotation;
#endif
        }

        /// <summary>
        /// Hand root poses and converted grab poses follow the OpenXR wrist axes, while the physical hands (HandWristPoint)
        /// and the retargeting expect the OVR hand root axes: same offsets as the Interaction SDK HandGrabPose OVR offset.
        /// </summary>
        public static Quaternion ToOVRRootRotation(Quaternion rotation, Handedness handedness)
        {
#if ISDK_OPENXR_HAND
            return rotation * (handedness == Handedness.Left ? Quaternion.Euler(0, 90, 180) : Quaternion.Euler(0, 90, 0));
#else
            return rotation;
#endif
        }

        private void RetargetHand(RetargetingPostProcessor postProcessor, HandVisual hand, Tuple<HumanBodyBones, HandJointId>[] handBonePairs)
        {
            var left = hand == LeftHandVisual;
            var handedness = left ? Handedness.Left : Handedness.Right;
            var animator = postProcessor.GetAnimatorTargetSkeleton();
            var targetWrist = hand.GetTransformByHandJointId(HandJointId.HandWristRoot);
            var visualWrist = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);

            // Retarget finger bones to match synthetic hand visuals
            foreach (var pair in handBonePairs)
            {
                var correctionQuaternion = postProcessor.GetCorrectionQuaternion(pair.Item1);

                var pose = hand.GetJointPose(pair.Item2, Space.World);
                var t = animator.GetBoneTransform(pair.Item1);

                t.position = pose.position - targetWrist.position + visualWrist.position;
                t.rotation = ToOVRJointRotation(pose.rotation, handedness) * correctionQuaternion ?? Quaternion.identity;
            }
        }

        /// <summary>
        /// Matches the retargeted fingers to the synthetic hand visuals. Runs after the retargeted pose is applied.
        /// </summary>
        public void ProcessRetargetingLayer(RetargetingPostProcessor postProcessor)
        {
            if (Weight < float.Epsilon)
            {
                return;
            }

            // Only retarget if a hand/controller is actually available/connected
            if (OVRInput.IsControllerConnected(OVRInput.Controller.LHand) || OVRInput.IsControllerConnected(OVRInput.Controller.LTouch))
                RetargetHand(postProcessor, LeftHandVisual, m_leftHandBonePairs);

            if (OVRInput.IsControllerConnected(OVRInput.Controller.RHand) || OVRInput.IsControllerConnected(OVRInput.Controller.RTouch))
                RetargetHand(postProcessor, RightHandVisual, m_rightHandBonePairs);
        }
    }
}
