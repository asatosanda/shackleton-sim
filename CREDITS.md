# Credits

## Terrain data

Lunar Orbiter Laser Altimeter (LOLA) height maps, NASA Goddard Space Flight Center,
[Planetary Geodynamics Data Archive](https://pgda.gsfc.nasa.gov/).

- 5 m Shackleton rim map, Site04 ([product 78](https://pgda.gsfc.nasa.gov/products/78)).
  Barker et al. (2021), "Improved LOLA elevation maps for south pole landing sites: Error
  estimates and their impact on illumination conditions", Planetary and Space Science.
- 20 m south pole mosaic ([product 90](https://pgda.gsfc.nasa.gov/products/90)).
  Barker et al. (2023), Planetary Science Journal 4, 183,
  [doi:10.3847/PSJ/acf3e1](https://doi.org/10.3847/PSJ/acf3e1).
  Data: [doi:10.60903/gsfcpgda-lola-spole](https://doi.org/10.60903/gsfcpgda-lola-spole).
- Average sunlight and permanent shadow maps ([product 69](https://pgda.gsfc.nasa.gov/products/69)),
  used only for checking. Mazarico et al. (2011), Icarus 211, 1066–1081.

The download pages ask for a citation and state no license. NASA's Planetary Data System
says its archived data sets [are in the public domain](https://pds-geosciences.wustl.edu/faq.html).

## Sun position

DE440 ephemeris and lunar orientation files from NASA's
[Navigation and Ancillary Information Facility](https://naif.jpl.nasa.gov/), read with SpiceyPy.

## Wheel tests and soil values

- Single-wheel tests by Ding et al. (2011), J. Terramechanics 48, 27–45, read from the paper's figures by
  [RoverDevKit](https://huggingface.co/datasets/PINNeAPPle-Labs/single-wheel-tests) (Duke University, MIT
  license). Used only for checking.
- Lunar soil values: Mitchell et al. (1974), "Apollo soil mechanics experiment S-200", NASA CR-134306.

NASA does not endorse this project.
