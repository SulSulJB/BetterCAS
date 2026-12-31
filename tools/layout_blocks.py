"""Keeps Better CAS layouts readable by the game: nothing of the XML sits across a block end.

The game reads a layout that is stored uncompressed in a package in blocks of 32768 bytes,
and what sits across the end of a block is read wrong: a property name cut in two is not
known any more, a value cut in two is lost. Found on 2026-11-17 with two layouts:
  - the menu: "CaptionColors" of the "Edit uniform" row was cut at byte 32768, the row had
    no caption colours and its text was never drawn;
  - the Category window: the first of the eight icon colours of the Outerwear button was cut
    at byte 65536, the icon was not drawn in its normal state (only under the mouse).
Layouts stored compressed (the way S3PE stores them) are read in one piece.

This script moves the lines so that every block end falls in the blanks between two tags:
it adds spaces at the start of a line, nothing else changes. Every multiple of 4096 is
treated (the game's block is 32768; the smaller step costs a few spaces and stays right
if the block ever turns out smaller).

Usage:
  python3 layout_blocks.py check <layout.xml> [...]     says which files have a cut
  python3 layout_blocks.py fix   <layout.xml> [...]     rewrites the files that have one

Run "fix" on a layout after every change to it, before it goes into the package.
"check" looks at the game's real block (32768) only.

The menu layout (BetterCASMenu.xml) is laid out by hand instead: no
indentation, and its only block end (32768) sits in blanks between two rows of the menu,
so that no window of the menu has a block end inside it. Do not run "fix" on it.
"""
import sys

BLOCK = 4096
GAME_BLOCK = 32768
MARGIN = 48          # blanks kept on each side of a block end
BLANKS = b' \t\r\n'


def cuts(data, block=BLOCK):
    """The block ends that do not fall in blanks."""
    found = []
    for end in range(block, len(data), block):
        around = data[max(0, end - MARGIN):end + MARGIN]
        if around.strip(BLANKS):
            found.append(end)
    return found


def _between_tags(data, start):
    """True when a line starting at 'start' begins between two tags."""
    before = data[:start].rstrip(BLANKS)
    after = data[start:start + 4096].lstrip(BLANKS)
    return before.endswith(b'>') and after.startswith(b'<')


def fix(data):
    """The same layout with every block end in blanks."""
    end = BLOCK
    while end < len(data):
        around = data[max(0, end - MARGIN):end + MARGIN]
        if around.strip(BLANKS):
            start = data.rfind(b'\n', 0, end - MARGIN) + 1
            while start > 0 and not _between_tags(data, start):
                start = data.rfind(b'\n', 0, start - 1) + 1
            if start <= end - BLOCK + MARGIN:
                raise ValueError('no line start between two tags before byte %d' % end)
            data = data[:start] + b' ' * (end + MARGIN - start) + data[start:]
        end += BLOCK
    return data


def main(argv):
    if len(argv) < 3 or argv[1] not in ('check', 'fix'):
        print(__doc__)
        return 2
    bad = 0
    for path in argv[2:]:
        with open(path, 'rb') as f:
            data = f.read()
        found = cuts(data, GAME_BLOCK if argv[1] == 'check' else BLOCK)
        if not found:
            continue
        bad += 1
        if argv[1] == 'check':
            print('%s: cut at byte %s' % (path, ', '.join(str(x) for x in found)))
        else:
            with open(path, 'wb') as f:
                f.write(fix(data))
            print('%s: %d block end(s) moved into blanks' % (path, len(found)))
    if argv[1] == 'check':
        print('%d file(s) with a cut' % bad if bad else 'no cut')
    return 1 if (bad and argv[1] == 'check') else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
