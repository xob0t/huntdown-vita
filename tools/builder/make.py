"""The PS Vita player without the Unity editor, in one go: vitakit.builder.make (docs/builder.md)."""

import sys

from vitakit.builder.make import main, make  # noqa: F401  (pipeline.py's build calls make.make)

if __name__ == '__main__':
    sys.exit(main())
