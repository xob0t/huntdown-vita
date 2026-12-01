"""Build Huntdown for the PS Vita and/or Windows from your copy of the game: vitakit.build (docs/build.md).

uv run build.py              # the VPK: builds/hunt-2018.2.19f1-vita.vpk
uv run build.py --help       # the targets and options
"""

from vitakit.build import entry

if __name__ == '__main__':
    entry()
