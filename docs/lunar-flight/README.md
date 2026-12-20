# Moon and Sun in SampleScene

These matched offline renders use the same lunar direction, lighting, distance and angular framing in each pair. The previous flat surface is on the left and the reused data with globe projection is on the right. The comparison uses a north-up, wide-angle view from the cylinder axis without foreground geometry, stars or Unity postprocessing. In flight the windows and the 75° vertical field of view reveal a portion of the Moon.

**At 21.146 seconds**

![Uniform Moon and shaded LROC near side with bright crater rays](day.jpg)

**At 1,550 seconds**

![Uniform Moon and shaded crater relief in partial phase](quarter.jpg)

## Check in Unity 2022.3

1. Reopen Assets/Scenes/SampleScene.unity after import and press Play. Run **Tools → O'Neill → Check lunar lighting in Play Mode**. The check now verifies LROC color, LOLA height, map wrapping and solar visibility in addition to orbit and shadows.
2. Select ONeillWorld in Play Mode. Set Simulation Seconds to 21 and look through a glass stripe toward the Moon. From near the axis the Moon is roughly at 330° around Z, slightly toward +Z. The local landscape may block this view from the drone spawn. Try 1550 for an oblique terminator.
3. At 0 seconds look inward from the initial drone position toward the opposite glass band (210° around Z and about 14° toward +Z). The Sun is a small bright disc with a warm halo. At 3533 the Moon covers it. At 7066 direct sunlight has returned. A wall can block the view independently of eclipse.
4. **Show Lunar Globe** widens the mapped surface within the existing limb so recognizable maria fit the very close view. It samples the normalized surface normal minus three times the eye ray before transforming into lunar coordinates. This is an artistic projection. Turn it off for a literal surface patch, which can look soft at this altitude. **Close Moon** independently sets the apparent distance. Neither control changes orbital timing or player physics. The original sphere intersection always masks the 0.533° Sun.

## Source and reuse

The original Moon Planet delivery credits [NASA Scientific Visualization Studio's CGI Moon Kit](https://svs.gsfc.nasa.gov/4720/), Ernie Wright, NASA Goddard, with LRO LROC reflectance and LOLA elevation. Respect the [NASA media usage guidelines](https://www.nasa.gov/nasa-brand-center/images-and-media/) and retain source credit. No endorsement is implied. The preview images here are derived illustrations.

Only the two original raster files and their Unity metadata were copied from local commit 9ea32ba9bdf14ca78f2f309db67f954229d49b2f under Assets/OneillMoonPlanet/Resources/OneillMoon. No prototype scene, scripts or additional texture copies are required.

| Original project file | Origin and encoding | SHA-256 |
|---|---|---|
| Albedo2048x1024.bytes | lroc_color_poles_2k.tif, RGB24 sRGB | 57b3e864757569e4ec1ba649691519eddf77efd8af611939662cd3ea56d63e9e |
| Lola1440x720.bytes | ldem_4_uint.tif, linear little-endian R16, 0.5 m per count with 20000 offset | d1f607e938a4a38ca06fe4b81be98ba9cda410f1598b1a1177bf096a163a6a1b |

Both rasters store north first and zero longitude at the center. In the Z-north flight frame, east at +X points toward −Y for a north-up Unity camera. Longitude repeats with seam-corrected gradients and latitude clamps. Linear-space shading samples the same inertial Sun as the flight light. Central differences of the elevation raster tilt the shading normal. The silhouette remains spherical.
