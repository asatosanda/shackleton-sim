# Rover modeling spec

Dimensions for the Blender model. The size is close to NASA's VIPER rover, whose outer envelope is
[1.7 × 1.7 × 2.5 m](https://assets.science.nasa.gov/content/dam/science/psd/lunar-science/documents/VIPER_Technical_Information_AFPP.pdf).
The details are this project's own, so the design is yours apart from the fixed numbers.

## Fixed numbers

The simulation uses these, so please match them exactly.

| Part | Size |
| --- | --- |
| Wheels | 0.50 m diameter, 0.20 m wide |
| Front axle to back axle | 1.30 m |
| Left wheel center to right wheel center | 1.40 m |
| Space under the body | 0.35 m |

## Suggested sizes

| Part | Size |
| --- | --- |
| Body | 1.30 m long, 1.10 m wide, 0.55 m high |
| Mast with cameras, near the front | Top at 2.20 m |
| Digging blade, drawn by the simulator | 0.80 m wide, edge 0.95 m ahead of the center |
| Solar panels on the left, right and back | About 0.9 m high |
| Whole rover | 1.80 m long, 1.60 m wide |

## Blender setup

- Units: metric, scale 1.0.
- The front of the rover faces −Y, and Z is up.
- The origin is on the ground, at the center of the four wheels.
- Keep these as separate objects with exactly these names: `Body`, `Wheel_FL`, `Wheel_FR`,
  `Wheel_BL`, `Wheel_BR`. FL is front left, as seen by a driver.
- Put each wheel's origin at the center of its axle. Wheels spin around X.
- Apply rotation and scale to everything (Ctrl+A) before export.
- Stay under about 30,000 triangles in total, with 4,000 or fewer per wheel. Use up to four
  materials.

## Export

File > Export > FBX, with Forward set to −Z, Up set to Y, and Apply Transform checked. Save it as
`unity/Assets/View/Resources/Rover.fbx`. The simulator uses it in place of the stand-in.
The stand-in uses the same numbers, so you can compare against it.

This path has not been tried with a real model yet. Send an early rough version, such as plain
boxes with the right names, so any axis mix-up shows before you add detail.
