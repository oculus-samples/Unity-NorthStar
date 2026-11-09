## Optimizing Framerate

During development, we balanced framerate targets with visual fidelity, making tradeoffs to meet performance and aesthetic goals. Static environments with baked lighting are usually preferred for performance. However, the boat's movement and dynamic weather required us to optimize real-time lighting and shadows.

## Target Framerate Tradeoffs

Achieving a native 90Hz framerate was challenging. A 90Hz target allows only 11 milliseconds per frame for processing logic, animation, physics, sound, and rendering. This was difficult due to our extensive use of dynamic ocean, sky, time of day, lighting, and shadows. Instead, we aimed for:
- 72Hz natively (13.88ms per frame).
- 90Hz with Application Space Warp (ASW), which improved visual quality, including higher resolution textures, post-processing, and increased MSAA levels.

## Measuring Framerate

### OVR Metrics Tool

Gathering performance data is crucial for diagnosing and improving framerate issues. We used Meta’s OVR Metrics Tool (available on the Meta Quest store) to overlay detailed real-time statistics about the game’s performance. This helped us diagnose framerate issues.

![](./Images//OptimisingFramerate/Fig7.png)

We created a daily build from the development branch, tested by QA the next morning. The recorded playthrough was posted on a dedicated Slack channel. With the metrics overlay, we could see framerate fluctuations, detect performance regressions, and track frame spikes.

**RenderDoc Meta Fork**

For diagnosing specific issues related to individual draw calls, we used the Meta fork of RenderDoc to get frame timings directly.

![](./Images//OptimisingFramerate/Fig5.png)

**Unity Profiler**

The Unity profiler was invaluable for diagnosing CPU performance, although some calls can be opaque, making it difficult to identify the actual problem.

![](./Images//OptimisingFramerate/Fig2.png)

To find short hitches on the headset, a Development build can write Unity Profiler logs on the device (`Profiler.logFile` and `Profiler.enableBinaryLog`) for a few seconds around the moment to check, for example a story step or a teleport. Pull the `.raw` files and open them in the Editor's Profiler window. During the Unity 6.3 update, this showed that the hitches were pipeline creation (`CreateGraphicsPipelineImpl`) on the render thread, which led to the work in [Shader Compilation](#shader-compilation).

**Perfetto GPU Render Stages**

To compare the GPU passes of two builds, we captured Perfetto traces with the GPU render stages data source enabled. Each render pass shows its resolution, MSAA level, bins, and color/depth store costs, which shows where GPU time goes without a full RenderDoc capture. The GPU clock changes during a session, so compare GPU work (App GPU time × GPU clock, both in the VrApi logcat line) or switch the setting back and forth at the same view, rather than comparing two separate runs in milliseconds.

**Frame Budget**

Aiming for a 72Hz refresh rate gave us a frame budget of 13.88ms. It's crucial to keep the game within this budget to prevent noticeable slowdowns, which are problematic in VR due to potential comfort issues like simulator sickness.

**Fixed Costs**

Some fixed costs per frame cannot be optimized or removed as they are critical to the game’s functionality. These include the Meta SDK for device management, input, tracking, and PhaseSync.

**Meta SDK**

Certain Meta SDK features are expensive, such as Inside Out Full Body Tracking and using many grab points on an object. For instance, a large trigger volume intersecting with an object containing multiple grab points (like the ship’s steering wheel) caused unexpected framerate drops. We removed the large trigger volume to prevent intersection with grab points.

**PhaseSync**

PhaseSync, an automated frame pacing solution by Meta, synchronizes frame delivery to reduce latency. It works well when frames are delivered steadily. However, if framerate is unstable, it overestimates wait time, causing delays before frames can begin processing in Unity, worsening framerate issues. Consistently reaching the target refresh rate improves game feel and responsiveness by reducing latency between user input and frame rendering.

## Low Framerate Causes and Solutions

We identified several sources of frame spikes and implemented solutions:

**Asset Loading & Deserialization**
- Preloaded required assets to avoid unexpected asset loading.
- Used object pooling instead of instantiating prefabs at runtime.

**Expensive Calls**
- Avoided `FindObjectsOfType()` and `GetComponentsInChildren()`, replacing them with Meta’s [AutoSet](https://github.com/meta-quest/Unity-UtilityPackages/blob/main/com.meta.utilities/README.md) attribute for asynchronous component gathering.

**GameObject Activation and Start/Awake Callbacks**
These callbacks can be expensive when objects are activated. Disabled objects wait until first activation, causing in-game slowdowns. This was problematic during asynchronous scene loading. We pre-loaded scenes for transitions but scene activation was costly due to many objects/scripts. We used short fade-to-black transitions during screen blackouts to conform to VRC requirements.

**Expensive Calls**

Some Unity calls are expensive and should be avoided. They sometimes appear in production code, including Meta SDKs.

**Examples:**
- `FindObjectsOfType()`
- `GetComponentsInChildren()`

We used the [Meta Utilities Package attribute](https://github.com/meta-quest/Unity-UtilityPackages/blob/main/com.meta.utilities/README.md) `AutoSet` to gather components at build time for asynchronous deserialization, making activation cheaper. For `FindObjectsOfType`, we used `Singleton` and `Multiton` from the package.

**GC Collection**

Allocations are expensive and should be avoided. GC Allocations appeared in various places. We avoided them by rewriting code or ignoring small allocation amounts. Common patterns include using Unity’s NonAlloc versions of physics query functions, like `Physics.SphereCastNonAlloc()`.

**Reflection Probes and DynamicGI.UpdateEnvironment()**

To support dynamic environment profiles, reflection probes and environment lighting (IBL) need updates. Calls to `DynamicGI.UpdateEnvironment()` are expensive, as they are calculated on the GPU and read back synchronously by the CPU, stalling both. We created an offline editor tool to generate precomputed lighting data for all environment profiles. This data is fed to `DynamicGI.SetEnvironmentData()` as needed, allowing seamless environmental lighting interpolation.

Originally, we updated reflection probes dynamically when lighting changed significantly, but this was costly. We created a probe blending system to blend pre-baked start and end environment conditions smoothly.

## Shader Compilation

Near the project’s end, we noticed frame spikes from shader compilation. Modern graphics APIs, like Vulkan, render many draw calls with little overhead. However, each unique combination of shader variant and graphics state (vertex layout, render target formats and MSAA, blend and depth state) needs a pipeline state object (PSO), which the driver compiles the first time it is used. Complex shaders can take significant time, up to 500ms, and on Quest a heavy pipeline takes 40–50 ms, so a new area or a dialogue start can freeze the image for several hundred milliseconds while a dozen pipelines are created.

The project was first built with Unity 2022.3, where we wrote our own pre-warmer: it logged the shader variants used on device (Graphics settings, "Log Shader Compilation") and drew them as 1-pixel triangles during the loading screen with known mesh layouts and lighting combinations. That approach depends on recreating the exact keyword and render state combinations by hand, and it broke with the update to Unity 6.3 and URP 17.3, which set different global keywords and render passes.

Unity 6 records PSOs directly on device with a [`GraphicsStateCollection`](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Experimental.Rendering.GraphicsStateCollection.html), which we now use:

- **Record**: `GraphicsStateRecorder` traces every shader variant and graphics state used while you play, in a Development build. Start the app with the `record_graphics_states` intent extra and play through:

  ```
  adb shell am start -n com.meta.northstar/com.meta.northstar.NorthStarActivity --es record_graphics_states quest3_story
  adb pull /sdcard/Android/data/com.meta.northstar/files/quest3_story.graphicsstate
  ```

  The file is saved at every scene change and when the app is paused or closed. Release builds can't record (Unity saves an empty collection).
- **Cover the whole game**: a collection only contains what was on screen. Record the full story in order, a free-roam pass that visits every teleport point of each beat, Free Sail, and the menus (in one session or several).
- **Per quality preset**: PSOs depend on the render settings, so record on each headset type that has its own preset in `QualityData` (Quest 2, used by Quest 1 and Quest Pro too; Quest 3, used by Quest 3S too). Copy the `.graphicsstate` files to `Assets/NorthStar/Shaders/Collections` and add them to the preset's **Graphics States** list; `PrewarmGame` warms all of them. Keep the recordings as separate files: copying graphics states into another collection through the API drops some of them.
- **Warm up**: `PrewarmGame` creates the preset's pipeline states on worker threads during the loading screen (`GraphicsStateCollection.WarmUpProgressively`), and the loading bar follows the warm-up progress.
- **Check**: with "Log Shader Compilation" enabled, a Development build logs `Uploaded shader variant to the GPU driver: ...` for every shader compiled at runtime. After the loading screen there should be almost none.
- **Re-record** after changing shaders, materials, URP settings or the Unity/URP version. Missing entries aren't an error: they compile during gameplay, as before.

The **Check** step uses the "Log Shader Compilation" option in the Graphics settings:

![](./Images//OptimisingFramerate/Fig4.png)

Read the Unity log with logcat, for example with a custom command in Meta Quest Developer Hub:

![](./Images//OptimisingFramerate/Fig6.png)

Each shader compiled at runtime appears as a line like these (Unity 6 format):

![](./Images//OptimisingFramerate/Fig1.png)

**Vulkan pipeline cache**

Creating the recorded pipeline states still takes about 13 s on the first launch. To make it faster, the build ships a Vulkan pipeline cache for each headset type (`Assets/psocache.androidlib`), which `VulkanCacheInitializer` copies at startup to the app's internal cache folder, where Unity 6 reads it. With it, the warm-up takes about 1 s on the first launch (Quest 3 and Quest 2). Unity then saves its own cache in the same place whenever the app closes normally, so later launches stay fast.

| File in `Assets/psocache.androidlib/assets` | Used on | Saved with |
|---|---|---|
| `vulkan_pso_cache_quest3.bin` | Quest 3, Quest 3S | **Tools > PSO Cache > Save Vulkan PSO Cache (Quest 3)** |
| `vulkan_pso_cache_quest2.bin` | Quest 2, Quest Pro | **Tools > PSO Cache > Save Vulkan PSO Cache (Quest 2)** |

`VulkanCacheInitializer` picks the file from the headset's device name; Quest 3S and Quest Pro use the file of the headset with the same GPU (tested on Quest 3 and Quest 2 only).

The cache records the Unity version and the GPU driver version. Regenerate both files after a Unity update, after re-recording the graphics states, or after a headset system update that changes the GPU driver. An outdated cache is ignored, so nothing breaks: the first launch is just slower (about 13 s of warm-up), and Unity saves a new cache when the app closes.

To regenerate a cache, on a Quest 3 for `vulkan_pso_cache_quest3.bin`, then on a Quest 2 for `vulkan_pso_cache_quest2.bin`:

1. Install a Development build made with the project as it will ship (same Unity version and recordings). A Development build lets the tool read the cache without root; with a Release build, adb must run as root.
2. Connect the headset to the computer. The menu item only reads a headset of the matching model (a Quest 3 for **(Quest 3)**, a Quest 2 for **(Quest 2)**): if several headsets are connected it picks that one, and it refuses to save from a headset of another model. To save from a specific headset anyway, set the `ANDROID_SERIAL` environment variable to its serial number before starting Unity.
3. Clear the app data, so the saved cache comes from this build: `adb shell pm clear com.meta.northstar` (with several headsets connected, add the serial: `adb -s <serial> shell pm clear com.meta.northstar`; `adb devices` lists the serials).
4. Launch the game and wait until the first beat (Stranded at Sea) has loaded. The pipelines are created during the loading screen.
5. Close the game with **Exit** in the pause menu (open it with the Menu button or the hand menu gesture). Sending the headset Home (`adb shell input keyevent KEYCODE_HOME`) also closes it and saves the cache. Don't stop it with `adb shell am force-stop` or a "force stop" from Meta Quest Developer Hub: Unity only saves the cache when the game closes normally.
6. In the Editor, select **Tools > PSO Cache > Save Vulkan PSO Cache (Quest 3)** (or **(Quest 2)**). The Console shows `Vulkan PSO Cache (<size> bytes, made by Unity <version>) successfully saved to: .../vulkan_pso_cache_quest3.bin` and the headset it read. Check that the version is the project's Unity version and that it read the right headset. If it says no valid cache was found, the game wasn't closed in a way that saves the cache (step 5), or the build isn't a Development build.
7. Check the result with a Release build: install it, clear the app data again (step 3), launch the game, and look for `PrewarmGame: warmed up ... in <time> ms` in logcat. It should be about 1,000 ms on Quest 3 and 750 ms on Quest 2 (13–16 s without a valid cache).

## Sustained Low Framerate

Sustained low framerate occurs when the frame budget is exceeded each frame, due to CPU or GPU timings. If excessive CPU time causes this, it's called CPU bound. If the GPU is the cause, it's GPU bound. In our project, both CPU and GPU have been bottlenecks at different times, depending on the resources needed to render a frame.

**Script Callbacks – CPU**

Script callbacks are executed at predefined points during the frame, sequentially on the main thread. This means the frame processing speed is limited by the main thread's completion time. While some rendering tasks can run in parallel on separate threads, they eventually must wait for the main thread. Therefore, we must manage our single-threaded code budget carefully.

_Examples:_

- Update / LateUpdate
- FixedUpdate / OnTriggerStay / OnCollisionEnter

**Physics – CPU**

Managing physics was straightforward by avoiding too many complex dynamic objects or dense mesh colliders. More simulated objects and colliders increase physics costs. Collision and trigger script callbacks also add overhead and should be minimized.

Simulation and collision detection are multi-threaded via PhysX, but queries like Physics.SphereCastNonAlloc() still block the main thread. For the rope system, we used OverlapSphereCommand in Burst jobs.

**Burst Jobs - CPU**

We used Unity Burst Jobs to enhance performance in key areas like rope physics and ocean simulation. These jobs run on worker threads, freeing the main thread for parallel tasks.

To maximize the Job System, we start jobs at the beginning of Update() and complete them at the end of LateUpdate(). This allows jobs to run on worker threads without blocking the main thread.

**Render Thread - CPU**

Reducing active game objects by merging meshes and materials kept the render thread efficient.

**Rendering – GPU**

![](./Images//OptimisingFramerate/Fig8.png)
![](./Images/OptimisingFramerate/Fig3.png)

*Comparison of the same shader before and after optimization. Green is faster.*

## Rendering Optimizations

Rendering optimizations could fill an entire article, but here are some key actions we took:

**Shader Instructions**

A central shader node (WavesDefaultShader) handles texture data unpacking, weather features, object highlights, and more. This centralization allows for feature optimization and scene rendering tweaks. However, not all shaders need these features. We created several optimized master shaders for common feature sets, and a Material Editor facilitates easy shader switching to include only necessary features.

**Reducing Quad Overdraw**

Vertex processing is a minor part of GPU time in this game. However, small triangles from highly tessellated meshes, MSAA use, and rendering each triangle twice (once per eye) cause significant quad overdraw. We reduced triangle counts and ensured efficient triangulation. Mesh LODs also help reduce quad overdraw by lowering triangle counts for distant meshes.

**[URP Modifications](URPModifications.md)**

To optimize the device, we made minor URP code modifications. We replaced the Unity BRDF with a more accurate approximation, improving lighting on shiny surfaces. Shadowing improvements reduce shadow reception overhead and improve shadow texel density. Some MSAA targets were switched to non-MSAA for efficiency. Rotating reflection probes enhance reflection realism as the ship moves.

**[Ocean LODs](OceanSystemDesignAndImplementation.md)**

A quadtree is generated around the camera, with deeper subdivisions nearby. An 8x8 vertex ocean tile is drawn across each leaf node. To stitch tiles with neighbors, many tiles with varying edge tessellations are generated and selected to match edge vertices. Ocean displacement scales to 0 at the quadtree edge, with an ocean skirting mesh extending to the horizon.

![](./Images/OptimisingFramerate/Fig9.png)

### Relevant Files
- [QuadtreeRenderer.cs](https://github.com/meta-quest/Unity-UtilityPackages/blob/main/com.meta.utilities.environment/Runtime/Scripts/Water/QuadtreeRenderer.cs)

**[Shadow Importance Volumes](ShadowImportanceVolumes.md)**

By default, shadow maps cover the camera frustum, extending the far plane to the maximum shadow distance. The wide FOV (90 degrees or more) in VR means this range is large, often containing only ocean or sky. Shadow Importance Volumes let designers specify surfaces needing shadow coverage, clamping the shadow map projection to this space.

**URP Configuration**

Seemingly minor URP configuration options can greatly impact scene rendering performance.

Tile-based GPU architectures benefit from keeping resources in tile memory. Configuring Depth Texture Mode as After Opaques ends the render pass to copy the depth buffer to main memory. Setting depth as After Transparents defers depth resolve until scene rendering finishes.

Setting Post-processing Grading Mode to High Dynamic Range allows Unity to bake tonemapping into the Color Grading LUT, removing the tonemapper from the post-process pass.

To improve performance and control reflection probe sampling, probe blending is disabled, and probes are manually assigned to meshes. Each deck has its own Reflection Probe, and props on that deck sample the same probe.

Unity supports Light Layers for light filtering within shaders. This feature's cost is minor, but since it's unnecessary and increases shader variant counts, it was disabled.
