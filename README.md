# TrueVolumetrics

**True Volumetrics(tm): every cloud has a volume. We measured it: 1 block.**

![The rocket on the launch pad at sunset, under the clouds](art/sunset-1.jpg)

Volumetric clouds for Kerbal Space Program 1.12.x, all around the home world, from the launch pad to the map. No shader to compile, no other mod needed, and next to no frame rate to give up.

## Features

- **Volumetric density field.** A block is there, or it is not.
- **Raymarched lighting.** One sample per block. Five shades of grey.
- **Self-shadowing.** Clouds cast shadows on themselves. The ground is left as you found it.
- **Atmospheric scattering.** We scattered five colours across the day.
- **Silver lining.** On the edges near the sun, as in nature.
- **Wind simulation.** To the east, always. 20 m/s at the equator, less towards the poles.
- **Seamless level of detail.** Distant clouds use bigger blocks, so you never lose sight of them.
- **Planetary scale.** From orbit and in the map, the planet wears the same clouds in larger blocks.
- **Immersive cloud interiors.** Fly into a cloud and see everything there is to see. With audio.
- **Real-time ray debugging.** Shows every ray. See below.
- **Extraterrestrial clouds.** Cloud coverage now reaches the Mun. One cloud.
- **Cinematic setting.** The top setting. You will see the difference at once.

![The planet in the map, with day, sunset, dusk and night on the clouds](art/map.jpg)

![Cloud coverage on the Mun](art/mun.jpg)

## Raycasted volumetrics

"Enable single Raycasted Volumetrics" casts the ray from the camera and leaves it on screen, in red, with a cube where it meets a cloud. The dialog keeps count: "Rays: 1 / 1".

![The ray, and the cloud it hit](art/ray.jpg)

## Performance

| Measured | Result |
|---|---|
| The mod's own time per frame, clouds settled | 0.021 to 0.026 ms on average |
| The same under time warp, worst case | 0.058 ms on average |
| Its longest single frame in any run, on the way back from the map | 4.50 ms, once. The other six returns of that run took no more than 0.68 ms |
| Whole frame, with the clouds against without, clouds settled | From 0.10 ms shorter to 0.14 ms longer. The clouds do not make the game faster: this is the noise |
| Whole frame, with the clouds against without, time warp from 100x to 100,000x | From 0.02 ms shorter to 0.30 ms longer |
| Garbage made per frame by the mod's update, clouds settled | 0 bytes |

On the pad, at 8 km, in orbit and in the map, at 1920 x 1080 with no window open, with the released build of the mod on the development player of KSP 1.12.5, on a home world 3.2 times the stock size. The PC has a Ryzen 7 9800X3D and a GeForce RTX 4090. The graphics card's share was not measured by itself.

## Installation

Copy `GameData/TrueVolumetrics` from the zip into the game's `GameData` folder. To remove the mod, delete that folder.

A white cloud in the toolbar, in the Space Center, in flight, in the map and in the Tracking Station, opens the settings: "Enable True Volumetrics(tm)", "Quality preset" and "Enable single Raycasted Volumetrics". They are saved in `GameData/TrueVolumetrics/PluginData/settings.cfg`.

## Building

`dotnet build -c Release` makes `release/TrueVolumetrics-<version>.zip`. It needs the game's DLLs: `-p:KspManaged=<the game's KSP_x64_Data/Managed folder>`.

## Licence

MIT, see `LICENSE`.
