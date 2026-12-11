"""Crop the Open Data tile for the visual ridges surrounding the Unity map.

Usage: python crop-hwayang-height.py N36E127.hgt.gz HwayangRelief.bytes
Mapzen Global Terrain Tiles via AWS Open Data, accessed 2026-12-11.
https://registry.opendata.aws/terrain-tiles/
SRTM terrain data courtesy of the U.S. Geological Survey.
https://github.com/tilezen/joerd/blob/master/docs/attribution.md
"""
from pathlib import Path
import gzip
import math
import struct
import sys

input_path, output_path = map(Path, sys.argv[1:3])
source = gzip.decompress(input_path.read_bytes())
tile_size = math.isqrt(len(source) // 2)
if tile_size != 3601 or len(source) != tile_size ** 2 * 2:
    raise ValueError("Expected a 1 arc-second N36E127 Skadi tile")

latitude, longitude = 36.6686921, 127.8111139
size = 261
radius = size // 2
row = round((37 - latitude) * 3600) - radius
column = round((longitude - 127) * 3600) - radius
north = 37 - row / 3600
west = 127 + column / 3600
header = struct.pack("<idddd", size, north, west, latitude, longitude)
rows = []
for offset in range(size):
    start = ((row + offset) * tile_size + column) * 2
    values = struct.unpack_from(f">{size}h", source, start)
    if -32768 in values:
        raise ValueError("Elevation crop contains an unresolved void")
    rows.append(struct.pack(f"<{size}h", *values))
output_path.write_bytes(header + b"".join(rows))
