# Ceramic Kiln Shelf Load Plan

Place pieces on model shelves from a synthetic inventory and flag clearance failures for an existing layout.

![Excerpt of the sample command output](docs/demo.webp)

## Run

Install the .NET 8 SDK and run these commands from the repository root.

```sh
dotnet build --nologo -c Release
dotnet bin/Release/net8.0/App.dll sample.json
```

## Describe the shelf model

All dimensions and clearances are in millimeters. Enter each shelf's usable
rectangle and overhead height, each piece's rectangular bounding box, and
one placement for each piece you want to assess. Coordinates locate the
top-left corner of the placed footprint from the shelf's top-left corner.
Quarter turns are counted clockwise from zero through three. Rotating a
piece by one or three quarter turns swaps its width and depth.

The report flags rectangular footprint overlap, edge and overhead
shortfalls, and distance between neighboring pieces. Diagonal gaps use
the closest pair of footprint points. Empty shelves and unplaced pieces
are allowed. The model covers geometric clearance only.

## Verify

After building, run `python check.py` with Python 3.11 or newer.
The checks cover the sample, edge cases, and invalid inputs.
