# Moon, Sun and Earth in SampleScene

[Edit the Moon and cylinders before Play](editor.md)

## Inspect the globe in flight

Open SampleScene and press Play. Choose **Tools → O'Neill → Pause and frame Moon in Scene view**. The command pauses Play Mode, selects **ONeillWorld → Moon** and points the Scene camera toward the near side. Orbit the selection or use F to frame it again. Enable the LunarBody layer, Scene picking and Dynamic Clipping if you have disabled them. A tiny cylinder can cross the line of sight. Resume Play to continue flight.

The original backdrop always used the drone's eye position. Translating a Scene camera therefore left the same patch filling the screen. The new Moon is an opaque, selectable cube-sphere. Its Scene transform is in metres. The drone camera excludes layer 30 (LunarBody) and draws the very same mesh in camera-relative kilometres after the sky and opaque habitat, before transparent glass and water. It writes no flight depth and tests against the far depth, so local surfaces stay in front. Flight clipping stays 0.1–50,000 m. There is no lunar surface in the skybox. The lit globe covers the Sun and Earth directly. The single sunlight uses its spherical angular limb for the eclipse calculation.

**Offline camera comparisons** use the same pose within each pair. Left is the previous background and right is the new globe. These CPU ray projections use the original maps and spherical limb, without Unity, foreground habitat, stars, mesh tessellation or postprocessing.

![Same camera pulled back along the opening Moon sightline](scene-parallax.jpg)

The inspection camera looks north-up along the opening lunar sightline from three lunar radii away. The old sky kept the drone distance even after the camera backed away.

![Same forward view at flight startup](flight-parallax.jpg)

The startup approximation uses the prefab camera's +Z forward direction, inward up, 75° vertical field of view, 16:9 aspect and a nominal 3,921 m radial position before terrain correction. From this close the globe spans roughly 166°. The real 2K map resolves broad regions, and is soft at low altitude. This flight pass has no landing terrain or collider.

## Check in Unity 2022.3

1. Reopen Assets/Scenes/SampleScene.unity after import and press Play. Run **Tools → O'Neill → Check lunar lighting in Play Mode**. The check now verifies LROC color, LOLA height, map wrapping and solar visibility in addition to orbit and shadows.
2. Select ONeillWorld in Play Mode. Set Simulation Seconds to 21 and look through a glass stripe toward the Moon. From near the axis the Moon is roughly at 330° around Z, slightly toward +Z. The local landscape may block this view from the drone spawn. Try 1550 for an oblique terminator.
3. At 0 seconds look inward from the initial drone position toward the opposite glass band (210° around Z and about 14° toward +Z). The Sun is a small bright disc with a warm halo. At 3533 the Moon covers it. At 7066 direct sunlight has returned. A wall can block the view independently of eclipse.
4. The check also aims a temporary 64 × 64 flight-camera render at the Moon, comparing the central pixels with the Moon renderer disabled and enabled. It restores the camera and time. Use **Close Moon** to switch between the 4 km minimum visual gap from the projected shell and the 100 km center-altitude model. The clock stays at the nominal 100 km orbit.

## Source and reuse

The original Moon Planet delivery credits [NASA Scientific Visualization Studio's CGI Moon Kit](https://svs.gsfc.nasa.gov/4720/), Ernie Wright, NASA Goddard, with LRO LROC reflectance and LOLA elevation. Respect the [NASA media usage guidelines](https://www.nasa.gov/nasa-brand-center/images-and-media/) and retain source credit. No endorsement is implied. The preview images here are derived illustrations.

The original MoonTerrain.cs cube-face generator, patch builder, MoonSurface.shader and both unchanged rasters come from OneillMoonPlanet at local commit 9ea32ba9bdf14ca78f2f309db67f954229d49b2f. The flight mesh combines six 128 × 128 grids at the mean radius. The prototype's displaced, skirted patch path remains available for future close terrain. Neither the demo scene nor its controller is loaded. The shader samples the original LROC and LOLA rasters in the prototype's Y-north, Z-east body coordinates.

| Original project file | Origin and encoding | SHA-256 |
|---|---|---|
| Albedo2048x1024.bytes | lroc_color_poles_2k.tif, RGB24 sRGB | 57b3e864757569e4ec1ba649691519eddf77efd8af611939662cd3ea56d63e9e |
| Lola1440x720.bytes | ldem_4_uint.tif, linear little-endian R16, 0.5 m per count with 20000 offset | d1f607e938a4a38ca06fe4b81be98ba9cda410f1598b1a1177bf096a163a6a1b |

Both rasters store north first and zero longitude at the center. In the Z-north flight frame, east at +X points toward −Y for a north-up Unity camera. Longitude repeats with seam-corrected gradients and latitude clamps. Linear-space shading samples the same inertial Sun as the flight light. Central differences of the elevation raster tilt the shading normal. The silhouette remains spherical.

## Earth from the cylinder

At Simulation Seconds 0, look from the initial drone position toward the glass at about 90° around the cylinder. The viewing ray points toward 150° around Z and about 6° toward −Z. Earth appears as a blue and white crescent about 1.9° across, roughly 3.6 times the Sun's diameter. Pause before setting the clock for a steady view, then advance one frame. The cylinder frame turns nearly 3° per second. An opaque band can hide Earth even when the Moon is clear.

With the default Close Moon setting, the lunar limb crosses Earth around 774–813 seconds and 4028–4067 seconds as measured from the cylinder axis. At 3533 seconds the Moon covers the entire Earth. At 7066 seconds Earth has cleared the Moon again. The Play Mode check verifies the panorama, angular size and occultation geometry at startup, half an orbit and one orbit. Check pixels through the glass separately.

The sky uses a **fixed illustrative Moon-to-Earth bearing** in the inertial frame, with a mean distance of 384,400 km, Earth radius of 6,371 km and a parallel Z rotation axis. The texture spins once per 86,164.1 seconds. There is no dated ephemeris or weather simulation. The observer offset comes from the physical orbit and flight camera. The visible Moon masks Earth per ray. Sunlight and the lit atmospheric edge use the same inertial Sun as the lunar surface. No gameplay transforms or lights are added.

**Image credit** — NASA Earth Observatory, [The Blue Marble (2002)](https://science.nasa.gov/earth/earth-observatory/the-blue-marble-true-color-global-imagery-at-1km-resolution/), Reto Stöckli (land, shallow water, clouds) and Robert Simmon (ocean color and compositing). The [land, ocean, ice and cloud composite](https://assets.science.nasa.gov/content/dam/science/esd/eo/content-feature/bluemarble/images/land_ocean_ice_cloud_2048.jpg) was reduced from 2048 × 1024 to 512 × 256 sRGB for this small disc. Original SHA-256 is fb67ac030214c1891994c8f976e7f6c9cd5b0f21586aba8567250781a4fe708e. Retain credit and follow [NASA imagery usage guidelines](https://www.nasa.gov/nasa-brand-center/images-and-media/). This is an independent visualization.
