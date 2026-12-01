"""The build and console locks: vitakit.downgrade.lock (docs/build.md, docs/vita.md)."""

import sys

from vitakit.downgrade.lock import main

if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
