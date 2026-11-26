// Copyright (c) Meta Platforms, Inc. and affiliates.
using Meta.XR.Movement;
using Meta.XR.Movement.Retargeting;
using Meta.XR.Samples;
using Unity.Collections;
using UnityEngine;

namespace NorthStar
{
    /// <summary>
    /// Body tracking source for the player character.
    ///
    /// The Movement SDK provides body tracking poses in world space and expects the character to be placed at the world
    /// origin. The player character is a child of the camera rig instead (it moves with the boat and teleports), and
    /// PlayerCalibration scales and offsets it to match the player's height. This provider expresses the tracked
    /// joints relative to the tracking space and scaled like the character, so the retargeted body stays where the
    /// tracked body is, in the character's own space. The character's parent must have the tracking space's pose,
    /// with no scale above the character (the CharacterRetargeter divides by the character's local scale).
    /// </summary>
    [MetaCodeSample("NorthStar")]
    public class PlayerBodySourceDataProvider : MetaSourceDataProvider
    {
        private float m_tPoseScale = -1.0f;

        private float CharacterScale => transform.localScale.x;

        /// <inheritdoc />
        public override NativeArray<MSDKUtility.NativeTransform> GetSkeletonPose()
        {
            var worldPose = base.GetSkeletonPose();
            var trackingSpace = SkeletonUtilities.GetTrackingSpaceTransform();
            if (!IsPoseValid() || trackingSpace == null)
            {
                return worldPose;
            }

            var scale = CharacterScale;
            var inverseTrackingRotation = Quaternion.Inverse(trackingSpace.rotation);
            var pose = new NativeArray<MSDKUtility.NativeTransform>(worldPose.Length, Allocator.Temp);
            for (var i = 0; i < worldPose.Length; i++)
            {
                var joint = worldPose[i];
                pose[i] = new MSDKUtility.NativeTransform(
                    inverseTrackingRotation * joint.Orientation,
                    inverseTrackingRotation * (joint.Position - trackingSpace.position) * scale,
                    joint.Scale);
            }

            return pose;
        }

        /// <inheritdoc />
        public override NativeArray<MSDKUtility.NativeTransform> GetSkeletonTPose()
        {
            var tPose = base.GetSkeletonTPose();
            m_tPoseScale = CharacterScale;
            for (var i = 0; i < tPose.Length; i++)
            {
                var joint = tPose[i];
                joint.Position *= m_tPoseScale;
                tPose[i] = joint;
            }

            return tPose;
        }

        /// <inheritdoc />
        public override bool IsNewTPoseAvailable()
        {
            // The T-pose is scaled like the character, so it changes when the player's height calibration changes.
            var changed = base.IsNewTPoseAvailable();
            return changed || !Mathf.Approximately(m_tPoseScale, CharacterScale);
        }
    }
}
