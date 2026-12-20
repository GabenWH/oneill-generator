# O’Neill cylinder integration

On the Harbor Island branch, select **Moon → Cylinder A → Harbor Island → Frame harbor** before Play. See the [editor guide, offline views and geometry budget](docs/harbor/README.md). The default drone launch is above the landing.

Open `Assets/Scenes/SampleScene.unity` in Unity **2022.3.62f3**, Built-in rendering. Use **Tools → O'Neill → Frame editable Moon** before Play. See the [Moon editor walkthrough](docs/lunar-flight/editor.md) for cylinder settings and flight selection. If this scene was already open while the files changed, stop Play and reopen it after imports finish.

The scene uses three continuous land bands alternating with three glass bands. Land, glass and water share `CylinderChunk`; terrain has a solid outer shell and exposed side walls, while adjacent glass tiles omit their internal boundary faces. Regeneration replaces the previous generated world.

`Assets/Prefabs/Drone50Updated.prefab` uses the updated 50-wide model from `BlenderWIP/fanbody-cargo-50-updated.blend`, imported at **3.29 × 1.85 × 4.36 metres** with two actual fan hubs and ten blades. Its cockpit faces flight-forward and has transparent custom canopy glass. The original drone prefab remains available.

Controls: WASD movement, Space/C vertical, mouse pitch/yaw, Q/E roll, Shift boost, Escape release mouse.

Custom VWater uses the existing solver, height response and downwash functions from the local `vwatertest` project. `CylinderWaterSimulation` maps them into a continuous unwrapped cylinder chart and emits fan ripples, foam, mist and droplets. The detail region is **320 m wide**, five times the former width, with dense geometry near the craft and expanding outer rings. A circular fade blends it into the coarse water. Distant water fades out expensive detail and uses a small depth bias at overlapping edges.

Spray inherits actual fan-point velocity, then slows under strong habitat-space air drag. Wave births and GPU forcing sweep between successive positions to keep wakes continuous at speed. The saved `vwatertest` profile is unchanged; the original height curves, particle sampling, lifetimes and emission rates drive both mist and droplets. Mist is faint in shade and gains visibility in direct sunlight. Foam has a **0.3-second half-life**; old waves no longer continuously regenerate it. Sources, MIT license and provenance for the water remain in this repository; the old flat-water handoff documentation under `docs/vwater-original-unity` is historical.

Land, craft, glass and water share cylinder sunlight occlusion. Transparent water, spray and canopy sample directional shadows at their world positions, and the canopy does not cast an opaque shadow. Broad housing shadows include the thick terrain walls and faceted outer shell independently of camera shadow distance; local terrain and craft shadows use Unity's shadow atlas. This prevents a camera-following dark circle where realtime wall shadows previously faded into a thinner housing approximation.

`CylinderBuoyancy` is attached to the craft at runtime. Twelve samples of the box hull produce partial immersion, restoring torque and water drag under radial gravity. With the fans off, the craft settles roughly one-third submerged. Tune `relativeDensity`, `linearWaterDrag` and `angularWaterDrag` on the runtime component; the default density ratio is 0.35. This approximates hull volume using its box collider.

The scene directly references the prepared assets. The explicit `Tools > O’Neill > Prepare Updated Drone and Materials` command rebuilds the prepared drone/material assets if needed; it does not edit an open scene.

Earlier flight baseline validation used a temporary project copy: native Unity C# compilation, chunk/neighbor/coordinate assertions, actual FBX import, moving and floating Play tests, custom shader rendering on GTX 1070/OpenGL, and GPU readback of fan-driven displacement and foam. Player builds and other graphics APIs were not tested. Details: `docs/superpowers/plans/2026-11-03-cylinder-integration.md` and `docs/superpowers/plans/2026-11-04-water-surface-physics.md`.

## Lunar orbit in the flight scene

For the flight camera comparison, press Play and choose **Tools → O'Neill → Pause and frame Moon in Scene view**. The command selects **ONeillWorld → Moon** and pauses the clock. Orbit it in Scene view, then unpause to fly again. Leave the LunarBody layer visible in Scene view. If manual clipping is enabled there, turn on Dynamic Clipping.

See [Earth from the cylinder](docs/lunar-flight/README.md#earth-from-the-cylinder) for the opening viewing direction and occultation times.

`SampleScene` is also build index 0. Press Play and look through the glass while flying. The Sun starts over a window at 210° around the cylinder. The Moon starts behind the opposite land band. After about 21 seconds the Moon faces a window and the Sun faces land, as measured from the axis. Actual shadows at the drone depend on terrain and position.

The sky adapts the runtime math and shader from `codex/lunar-orbit-sun-spin` at `5307902`. The clock uses a provisional 100 km circular orbit inclined at 20° to the lunar equator, with a fixed inertial Sun. The orbit takes 117.77 minutes at normal game speed. The Moon uses [the earlier Moon Planet LROC and LOLA data](docs/lunar-flight/README.md). The original star panorama rotates with the inertial sky. The 126.87-second spin comes from the world's positive Z angular velocity. The Moon, Sun and sky receive the inverse spin. The drone, water and cylinder stay in their existing local frame.

**Close Moon** is enabled by default. The 4 km target is a visual gap measured from the nearest projected shell over the orbit. At 4.3 km outer radius, 32 km length and 20° inclination, the conservative envelope includes 841.264 m of dome trim beyond each end. The displayed center altitude is about 13.80 km. This gives a roughly 166° lunar diameter at the axis. This presentation makes no claim of orbital stability or clearance over real terrain. Disable **Close Moon** on the saved Moon entry to use the clock's orbital distance. Disc, phase and eclipse coverage follow the visible Moon in both modes. The orbital period, gravity, flight and spin stay unchanged.

In Play Mode select **ONeillWorld** and change **Simulation Seconds** to about 3533 for a total eclipse or 7066 for daylight again. The camera position determines eclipse coverage for the single directional Sun across the habitat. The ambient night level and phase-dependent Moon fill are artistic controls. Neither changes physical distances, disc sizes or direct shadowing.

With real-time shadows enabled, run **Tools → O'Neill → Check lunar lighting in Play Mode** after startup. It renders the flight camera at four times, checks orbit closure, glass and land transmission, shadow state, ambient dimming and daylight recovery, then restores the clock. Inspect the rendered appearance separately.
