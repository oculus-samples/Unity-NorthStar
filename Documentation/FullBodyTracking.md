# Full Body Tracking

NorthStar supports full-body tracking using the [Meta Movement SDK](https://developers.meta.com/horizon/documentation/unity/move-overview/). The SDK provides a solid foundation, and we have implemented additional logic to meet the project's needs.

![](./Images/FullBodyTracking/Fig1.png)

## Meta Movement SDK Setup

The player character (SK_PlayerCharacter in the PlayerModelWithBodyTrackingV2 prefab) uses the Movement SDK's CharacterRetargeter, with upper body tracking. It was set up with the default retargeting setup:
- Right-click the character model (Assets/NorthStar/Meshes/Characters/SK_PlayerCharacter.fbx) in the Project window and select **Movement SDK > Body Tracking > Run Default Retargeting Setup**. This creates the retargeting config (SK_PlayerCharacter.json) next to the model.
- Right-click the character in the prefab's Hierarchy and select **Movement SDK > Body Tracking > Add Character Retargeter**, which adds the CharacterRetargeter and a body tracking data provider.
- Then adjust the components for North Star: replace the data provider's script with PlayerBodySourceDataProvider and set its **Provided Skeleton Type** to **Upper Body** (the setup sets Full Body), turn off the CharacterRetargeter's **Apply Root Scale** and **Apply Head Scale**, and add RetargetingPostProcessor with its references (retargeter, data provider, animator, leg rig, Correct Hand and Synthetic Hand processors, hips target).

The player character is a child of the camera rig, so that it moves with the boat, and it's scaled to the player's height. The Movement SDK expects a character at the world origin, so the character uses PlayerBodySourceDataProvider, a MetaSourceDataProvider that gives the retargeter the tracked joints in the character's own space. The CharacterRetargeter's **Apply Root Scale** and **Apply Head Scale** are off, since PlayerCalibration scales the character.

#### Relevant Files
- [PlayerBodySourceDataProvider.cs](../Assets/NorthStar/Scripts/Player/PlayerBodySourceDataProvider.cs)
- [RetargetingPostProcessor.cs](../Assets/NorthStar/Scripts/Player/RetargetingPostProcessor.cs)

## Calibration

**Avatar Scaling**

After the player calibrates their height in the menu, we scale the player avatar to match. We adjust the player rig based on the initial height versus the player's height, accounting for any height offset.

#### Relevant Files
- [PlayerCalibration.cs](../Assets/NorthStar/Scripts/Player/PlayerCalibration.cs)

**Seated vs Standing**

NorthStar supports both seated and standing play. We added an offset to the player rig to ensure the player appears standing in the game, even when seated. This offset is calculated from the difference between the player's calibrated standing and seated height, adjustable in the menu.

The full-body tracking system does not support manual offsets, causing the player rig to crouch regardless of skeleton adjustments. To address this, we use only upper body tracking and manage leg placement ourselves.

**Custom Leg Solution**

![](./Images/FullBodyTracking/Fig2.png)

Initially, we used the built-in full-body tracking leg solution from the Movement SDK, which worked for standing play but not for seated play. We developed an alternative leg-IK solution using two bone IK constraints from Unity's rigging package, providing similar functionality for foot placement, stepping, and crouching. The constraints are solved by RetargetingPostProcessor after the CharacterRetargeter has applied the retargeted pose.

#### Relevant Files
- [BodyPositions.cs](../Assets/NorthStar/Scripts/Player/BodyPositions.cs)

## Postprocessors

RetargetingPostProcessor runs these processors (and the leg IK) every frame, after the CharacterRetargeter has applied the retargeted pose.

**Physics Hands Retargeting**

Using physically simulated hands required a processor to retarget the hands with IK. The CustomRetargetingProcessorCorrectHand is a modified version of the original from Meta, supporting hand rotation and position overrides.

#### Relevant Files
- [CustomRetargetingProcessorCorrectHand.cs](../Assets/NorthStar/Scripts/Player/CustomRetargetingProcessorCorrectHand.cs)

**Hands, Elbow, and Twist Bone Correction**

After retargeting the hand and arm bones, the elbow and twist bones may misalign. We introduced a processor to correct their orientation, keeping the elbow locked to one axis relative to the shoulder and distributing wrist rotation along the twist and wrist bones. This processor also aligns the tracked finger bones with the player's tracked hands.

#### Relevant Files
- [SyntheticHandRetargetingProcessor.cs](../Assets/NorthStar/Scripts/Player/SyntheticHandRetargetingProcessor.cs)

## Tracking Failure

Full-body tracking can fail in several cases, such as failing to initialize, especially during Oculus Link testing. When tracking failure is detected, we switch off the full-body rig and revert to standard floating ghost hands. We also attempt to restart body tracking when the headset wakes from sleep or is put back on.

A persistent bug remains where the player's body is squished into the floor without any SDK-reported tracking failure. The cause is currently unknown.

## Future Improvements

The full-body tracking implementation has issues that need improvement, such as slight alignment problems with the avatar's head and feet floating off the ground in seated mode.
