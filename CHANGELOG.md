# Changelog
All notable changes to this project will be documented in this file.

## 12/22/2026
### Update
* Update Meta XR Core, Interaction, Interaction OVR, and Movement to 210.0.0. Unity and the Audio SDK are unchanged.
* Update the Meta Tutorial Framework to 1.0.7 and refresh the in-Editor Introduction and Dependencies content.

## 11/26/2026
### Update
* Update the Meta XR Movement SDK from v74 to v209 (com.meta.xr.sdk.movement). The player character now uses the Movement SDK CharacterRetargeter, which replaced the Animation Rigging retargeting in v76; its retargeting config was made with the default retargeting setup. North Star's physical hands, elbow, twist and finger corrections and the custom leg IK for seated and standing play now run after the retargeter (RetargetingPostProcessor). See Full Body Tracking.

## 11/05/2026
### Update
* Restore the Quest 2 render scale (1.0), the Quest 3 quality preset on Quest Pro, landscape orientation and late latching, which changed with the move to Unity OpenXR.
* Apply the Meta XR SDK 207 Project Setup Tool fixes: target Android 14 (API level 34), declare the Horizon OS SDK versions, turn on the Meta XR Subsampled Layout feature and turn off the legacy mapping of hand pinches to buttons. GPU skinning and Graphics Jobs stay off, since North Star is GPU-bound.
* Remove unused Android features and permissions: the AR Foundation Meta OpenXR features (they made passthrough required and requested the scene and anchor permissions) and the microphone permission.
* Register the profiling command receiver as exported, as Android 14 requires.
* Fix black areas and stretched shards in Beat 7 with Application SpaceWarp: the ocean and the debris particles are now left out of the SpaceWarp motion vectors.
* Remove a duplicate orb monument in Beat 7.

## 11/01/2026
### Update
* Add Tools > NorthStar > Lighting > Set Up Beat 7 for Baking and Set Up Beat 3 and 4 for Baking, with matching Revert menu items. Beat 3 and 4 and Beat 7 were baked with objects, lights or an environment profile that differ from the saved scene; the setup puts the scene in that state so that generating lighting reproduces the committed bake. The Beat 2 and cabin (Beat 3 and 4, Beat 5) lighting settings now use High Quality lightmap compression, the compression of the committed lightmaps, so baking no longer changes the lightmaps' import settings. See Light Baking.
* Update the Meta Tutorial Framework to 1.0.6: tables in the in-Editor tutorial pages, and Generate All (on the tutorial config) and Meta > Tutorial Hub > Edit Tutorials > Regenerate All Configs to regenerate the pages.

## 10/28/2026
### Update
* Switch URP from Compatibility Mode to Render Graph (Compatibility Mode is being removed from URP). The Meta URP modifications that only existed on the Compatibility Mode code path are ported to Render Graph (eye texture MSAA, SpaceWarp motion vectors, the default depth texture), and the sphere mask and telescope passes of the Meta utility packages implement Render Graph (Meta Utilities Environment and Viewport Renderer 1.1.0). See URP Modifications.
* Re-record the Quest 2 and Quest 3 graphics states and Vulkan pipeline caches for Render Graph.
* Fix the telescope view going black on the headset when held close to the eye: with Render Graph, Application SpaceWarp sends the compositor a depth buffer, and the telescope's eye ring and lens, a few centimetres from the eye, showed black. They are now left out of the SpaceWarp depth and motion vectors.

## 10/27/2026
### Update
* Fix the bundled Vulkan pipeline cache on Unity 6: it is now copied to the app's internal cache folder, where Unity 6 reads it, and regenerated with Unity 6000.3.13 for Quest 2 and Quest 3. The first launch's shader warm-up drops from about 13 s to about 1 s.
* Update Meta Utilities to 1.1.4 (Tools > PSO Cache > Save Vulkan PSO Cache reads the cache from where Unity 6 saves it, from the connected headset of the matching model).

## 10/26/2026
### Update
* Replace the shader prewarm with Unity 6 GraphicsStateCollection: pipeline states recorded on Quest 2 and Quest 3 are created during the loading screen, which removes most gameplay hitches from shader and pipeline compilation (dialogue starts, scene loads, teleports). See Optimizing Framerate > Shader Compilation for how to record them.

## 10/23/2026
### Update
* Update to Unity 6000.3.13f1 and URP 17.3.0 (the Meta modifications are ported to the embedded URP package).
* Update to Meta XR SDKs v207 (Core, Interaction) and Meta XR Audio SDK 85.
* Migrate hands to the OpenXR hand skeleton (Interaction SDK hand poses, hand visuals and hand retargeting).
* Update Meta Utilities Environment to 1.0.2, which fixes the sky reflections and the ocean fog on Unity 6000.3.
* Remove the Meta XR Simulator package; use the standalone Meta XR Simulator app.
* Add the Unity Pipeline package (Editor only), so the Unity CLI can drive the Editor.

## 01/23/2026
### Update
Update to Unity 6 (6000.0.59f2)
Update to URP 17.0.4 (Include the Meta modifications in custom URP package in Packages)

## 10/31/2025
### Update
* Update to Meta XR SDKs v77.
* Update to use Unity OpenXR.

## 10/03/2025
### Update
* Update In-Editor documentation.
* Update all documentation.
