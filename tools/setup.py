"""Install and check what the build needs: vitakit.setup (docs/build.md).

uv run tools/setup.py --vita       # install for the PS Vita build
uv run tools/setup.py doctor       # check the machine, change nothing
"""

from vitakit.setup import main

if __name__ == '__main__':
    main()
