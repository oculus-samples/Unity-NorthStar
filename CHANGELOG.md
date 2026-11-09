# Changelog
All notable changes to this project will be documented in this file.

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
