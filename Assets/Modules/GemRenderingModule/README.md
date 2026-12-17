# Gem Rendering Module

Draws a faceted stone the way light goes through it: the view ray is refracted into the stone, bounces off its inner
walls, splits into colours and leaves towards the lamps of a studio environment. The walls are those of the mesh itself,
also while it is being ground.

## Setting it up

1. A material with the **Game/Gem** shader. `Assets/Gameplay/Art/Materials/Amethyst.mat` is ready to use or to copy.
2. `GemInterior` on the stone, next to its `MeshRenderer`. Without it the inside is taken for a ball.
3. For **Transparency**: **Opaque Texture** on, on the camera or in the pipeline asset. It is what is seen through the
   stone.

`GemInterior` follows a `GrindableMesh` on the same object. After changing a mesh from other code call `Refresh()`.

## The material

| Property | What it does |
| --- | --- |
| Colour, Colour Depth | The colour white light has after going this far through the stone. Less depth, darker stone. |
| Transparency | Opens the dark facets to the background; the bright ones stay, so a clear stone still sparkles. |
| Refraction Index | More keeps more light inside: deeper and more brilliant. Amethyst is 1.54, diamond 2.42. |
| Fire | How far the colours split. |
| Brilliance, Sparkle | Light of the environment inside the stone; flashes of the main light. |
| Inner Bounces | Quality against cost: every bounce is about seven texture reads. Try 2 or 3 on weak devices. |
| Softness | Blurs the inner walls. |
| Iridescence | Thin film colours on the surface. |
| Inner facets | Facets that are not in the mesh, only inside: they make a rough stone with a few large faces play. |
| Environment | The lamps. `Textures/GemStudio.exr` is a dark studio made for stones. |

A rough stone: the values of `Amethyst.mat`. A cut one has enough facets of its own: Inner facets Strength 0, Softness
1.5, Inner Bounces 3.

Bloom only picks up the flashes with HDR on in the pipeline asset.

## How it works

* `GemInterior` draws the mesh from its centre of mass into a small cube map: normals and distances of the walls. Only
  when the shape, the scale or the material changes.
* `GemForwardPass` looks up the plane of the wall ahead in that map, corrects the guess a few times, and goes on from
  there: Fresnel and total internal reflection, absorption along the way, a direction of its own for red, green and blue.
* Where neighbouring pixels see different parts of the environment, a blurred level of it is read, so that small facets
  do not flicker.

## Limits

* A wall that another one hides from the centre is not seen: the stone may be rough, but not hollow.
* Other transparent objects are not visible through the stone, and its shadow is that of an opaque object.
* Static batching moves the mesh to world space and breaks the walls: leave the stone out of it.
* The assembly is not in the list of Obfuz on purpose: its job is compiled by Burst.
