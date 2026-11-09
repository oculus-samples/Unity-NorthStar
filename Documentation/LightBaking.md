## Light Baking

Most of North Star's lighting is realtime, because the boat moves and the weather changes, but interiors and the Beat 7 seabed use baked lightmaps, light probes and reflection probes. Most beats can be baked as they are saved, using **Window > Rendering > Lighting > Generate Lighting**. Beat 3 and 4 and Beat 7 cannot: their lighting was baked with objects, lights or an environment profile that differ from the saved scene. For these scenes, use their menu items under **Tools > NorthStar > Lighting**.

### Baked Scenes

| Scene | Lighting settings | What is baked | Setup needed |
|---|---|---|---|
| Beat1 | None (scene defaults) | Ambient lighting and reflection probe textures (no lightmaps) | No |
| Beat2 | Beat2CabinLighting | The captain's cabin interior, its lights (window light, lanterns) and its reflection probe | No |
| Beat3and4 | Beat4CabinLighting | The storm cabin (`Boat/Art_Cabin Beat4 Variant`) | Yes |
| Beat5 | Beat4CabinLighting | The cabin after the storm (`Boat/Art_Cabin_B5Variant`) | No |
| Beat7 | Beat7LightmapSettings | The seabed (terrain, rocks, coral, shells), with a shadowmask and 526 light probes | Yes |

FreeSailing and BakingScenes/EnvironmentCubemapBakingScene reference Beat3and4's lighting data. Do not generate lighting in them: it replaces Beat3and4's lightmaps.

Generating lighting sets the lightmaps' texture compression (in their `.meta` files) from the lighting settings. All the lighting settings use High Quality, the compression of the committed lightmaps, so baking does not change the `.meta` files. Without compression, a cabin lightmap and its directional map take four times the memory.

### Baking a Scene That Needs a Setup

1. Open the scene on its own.
2. Select **Tools > NorthStar > Lighting > Set Up Beat 7 for Baking** (or **Set Up Beat 3 and 4 for Baking**), and wait for the console to report that the scene is ready to bake. The menu items are only enabled when their scene is open.
3. Generate the lighting.
4. Select **Tools > NorthStar > Lighting > Revert Beat 7 Baking Setup** (or **Revert Beat 3 and 4 Baking Setup**).
5. Commit the scene's lighting folder (for example `Assets/NorthStar/Scenes/#GameplayBeats/Beat7/`). The scene file itself should not change.

The setup is recorded in Undo, and a warning is logged if the scene is saved while it is applied. The menu items are implemented in [LightBakeSetup.cs](../Assets/NorthStar/Scripts/Editor/LightBakeSetup.cs); to add a scene, add a setup and its menu items there.

#### Beat 3 and 4

The storm cabin is inactive in the saved scene and is enabled during the beat. Inactive objects are not baked, so generating lighting with the scene as saved removes the cabin's lightmap, its light probes and its reflection probe. The setup enables the cabin.

#### Beat 7

The setup:
- Applies the **Beat 7 Day 002 Below Water** environment profile (which also sets the sun's intensity to 0) and renders a frame.
- Disables the caustics directional light (`Beat_7_Environment_Remaster/Beat_7_Environment_Lighting/Lighting/Directional Light`).
- Disables the Global Default Reflection Probe.

The seabed uses Unlit Shader Graphs (`PBR_TerrainUnderwater`, `PBR_N_Underwater`) with custom lighting, marked as Baked Emissive. The lightmapper bakes the color of Unlit materials as emission, so the seabed partly lights itself, and that color depends on the underwater fog and tint of the environment profile. The environment system sets these as shader globals only when a camera renders, which is why the setup renders a frame after applying the profile: without it, the bake uses the previous profile's values. The sky itself is not baked (Realtime Environment Lighting is enabled in Beat7LightmapSettings).

The Global Default Reflection Probe blends between two baked cubemaps at runtime (`BlendedReflectionProbe`), so it has no baked texture of its own. It is disabled during the bake so that the bake does not add one.

When the project was updated to Unity 6 (January 2026), the indirect multiplier of the Beat 7 lights was divided by 100 to keep the same look; this change is saved in `Beat_7_Environment_Lighting.prefab`. Baked with the setup, Unity 6000.0 reproduces the committed lighting within 1%. Unity 6000.3 gives the same light probes, and the same lightmaps on average, but packs the objects differently: the second lightmap is 1024x1024 instead of 2048x2048 (the committed one used only 10% of its area). 218 of the 224 lightmapped objects keep the same texel density; 6 coral objects get a different resolution.

### Checking a Bake

A bake never gives exactly the committed files. With Unity 6000.3, baking the same scene twice gives slightly different lightmaps, and can number the reflection probe files in a different order: the same probe texture can be written as `ReflectionProbe-2.png` in one bake and `ReflectionProbe-3.png` in the next, which replaces the `.meta` files of the renamed files. A different Unity version, or a changed renderer, can also pack the lightmaps differently, so comparing lightmap files texel by texel doesn't work. Commit a bake only when the lighting changed, and compare the light probes, or the rendered scene. When comparing renders in the Editor, open the scene again after baking: right after a bake, the Editor shows probe-lit and metallic objects lit in a way that does not match what loads from disk.

### Relevant Files
- [LightBakeSetup.cs](../Assets/NorthStar/Scripts/Editor/LightBakeSetup.cs)
- [Beat7LightmapSettings.lighting](../Assets/NorthStar/Settings/Beat7LightmapSettings.lighting)
- [Beat2CabinLighting.lighting](../Assets/NorthStar/Scenes/LightingData/Beat2CabinLighting.lighting)
- [Beat4CabinLighting.lighting](../Assets/NorthStar/Scenes/LightingData/Beat4CabinLighting.lighting)
- [Beat_7_Environment_Lighting.prefab](../Assets/NorthStar/Prefabs/Art/Environment/Scene%20Sets/Beat_7_Environment_Lighting.prefab)
