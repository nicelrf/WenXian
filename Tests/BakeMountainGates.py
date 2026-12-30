"""Blender 4.5 LTS. Rebuild the two map props from their own source geometry.

blender -b --python-exit-code 1 -P Tests/BakeMountainGates.py -- Art/MountainGates ../Checks/GreatWildGates/MoonPass/Models
Optional: --kind jade|stone --facing 0 1 2 3 --workshop <Checks> --proof
The two resulting .blends have local meshes, pigments and lighting; no linked libraries.
"""
import argparse
import sys
from pathlib import Path


cli = argparse.ArgumentParser()
cli.add_argument("output", type=Path)
cli.add_argument("models", type=Path)
cli.add_argument("--kind", choices=["jade", "stone"])
cli.add_argument("--facing", type=int, choices=range(4), nargs="+", default=range(4))
cli.add_argument("--workshop", type=Path, default=Path(__file__).resolve().parents[2] / "Checks")
cli.add_argument("--proof", action="store_true")
args = cli.parse_args(sys.argv[sys.argv.index("--")+1:])
out, models, workshop = (d.resolve() for d in (args.output, args.models, args.workshop))
for directory in (out, models):
    directory.mkdir(parents=True, exist_ok=True)

# The human pass is a standalone model. Only the mountain-side ruins need
# the original scenery workshop. Both use the same map anchor and camera.
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
if args.kind != "stone":
    from JadePass import bake_pass
    bake_pass(out, models, args.facing, args.proof)

if args.kind != "jade":
    from StoneGate import bake_stone
    bake_stone(out, models, workshop, args)

