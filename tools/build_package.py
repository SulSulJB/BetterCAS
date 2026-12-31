"""Makes BetterCAS.package from this repository. No other file is needed.

    python tools/build_package.py [OUTPUT.package]        (default: BetterCAS.package)

Compile the DLL first (tools/build_win.ps1): it is read from
src/bin/BetterCAS.dll.

resources/package.json lists what goes into the package: the type, group and instance of each
resource, its name (shown by s3pe) and its file. Two things are made here:
- the texts: resources/strings/<Language>.json holds {key: text}. The game finds a text by the
  FNV64 hash of its key; a key written 0x... is a text whose name was lost. A text missing in a
  language is taken from English;
- the script: the DLL, in the wrapper the game expects.
The version shown in the reports is BuildStamp, in src/BetterCASReport.cs.
"""
import json
import os
import re
import struct
import sys
from xml.etree import ElementTree

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
RESOURCES = os.path.join(ROOT, 'resources')
DLL = os.path.join(ROOT, 'src', 'bin', 'BetterCAS.dll')

NAME_MAP = 0x0166038C
STRINGS = 0x220557DA
SCRIPT = 0x073FAA07
LAYOUT = 0x025C95B6
STAMP_KEY = 'BetterCAS/Package:Stamp'


def read(path, mode='rb', **options):
    with open(path, mode, **options) as f:
        return f.read()


def fnv64(text):
    value = 0xCBF29CE484222325
    for char in text.lower().encode('utf-8'):
        value = (value * 0x100000001B3) & 0xFFFFFFFFFFFFFFFF
        value ^= char
    return value


def key_hash(key):
    return int(key, 16) if key.startswith('0x') else fnv64(key)


def load_texts(name):
    return json.loads(read(os.path.join(RESOURCES, name), 'r', encoding='utf-8'))


def string_table(texts, english, stamp):
    merged = dict(english)
    merged.update(texts)
    merged[STAMP_KEY] = stamp
    unknown = [key for key in texts if key not in english]
    if unknown:
        raise SystemExit('texts that English does not have: ' + ', '.join(unknown[:5]))
    out = bytearray(b'STBL' + struct.pack('<BHI', 2, 0, len(merged)) + bytes(6))
    for key in sorted(merged):
        encoded = merged[key].encode('utf-16-le')
        out += struct.pack('<QI', key_hash(key), len(encoded) // 2) + encoded
    return bytes(out)


def script_resource(header, dll):
    """The header, the number of 512-byte blocks, 8 bytes per block (zero: not encrypted), the DLL."""
    blocks = (len(dll) + 511) // 512
    return header + struct.pack('<H', blocks) + bytes(8 * blocks) + dll + bytes(blocks * 512 - len(dll))


def name_map(names):
    out = bytearray(struct.pack('<II', 1, len(names)))
    for instance in sorted(names, key=lambda i: names[i].lower()):
        raw = names[instance].encode('utf-8')
        out += struct.pack('<QI', instance, len(raw)) + raw
    return bytes(out)


def packed(data):
    """The game's compressed form (RefPack), written without looking for repeats. A layout
    stored this way is read in one piece (see layout_blocks.py)."""
    out = bytearray(b'\x10\xFB' + struct.pack('>I', len(data))[1:])
    position = 0
    while len(data) - position > 3:
        count = min(112, (len(data) - position) // 4 * 4)
        out.append(0xE0 + count // 4 - 1)
        out += data[position:position + count]
        position += count
    out.append(0xFC + len(data) - position)
    return bytes(out + data[position:])


def write_package(path, entries):
    out = bytearray(96)
    index = bytearray(struct.pack('<I', 0))
    for kind, group, instance, data, compressed in entries:
        stored = packed(data) if compressed else data
        index += struct.pack('<IIIIIIIHH', kind, group, instance >> 32, instance & 0xFFFFFFFF, len(out),
                             len(stored) | 0x80000000, len(data), 0xFFFF if compressed else 0, 1)
        out += stored
    position = len(out)
    out += index
    out[0:4] = b'DBPF'
    struct.pack_into('<II', out, 4, 2, 0)
    struct.pack_into('<I', out, 36, len(entries))
    struct.pack_into('<I', out, 44, len(index))
    struct.pack_into('<I', out, 60, 3)
    struct.pack_into('<I', out, 64, position)
    with open(path, 'wb') as f:
        f.write(out)


def check_counts(path, data):
    """Every list of a layout says how many elements it has. With a wrong number the game
    drops the whole layout, without an error (2.2.1 test 12: the Attraction row was gone)."""
    for element in ElementTree.fromstring(data).iter():
        said = element.get('count')
        if said is not None and int(said) != len(element):
            raise SystemExit('%s: "%s" says %s elements and has %d' % (path, element.get('name'), said, len(element)))


def main():
    target = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, 'BetterCAS.package')
    if not os.path.exists(DLL):
        raise SystemExit('src/bin/BetterCAS.dll is missing: compile it first (tools/build_win.ps1)')
    report = read(os.path.join(ROOT, 'src', 'BetterCASReport.cs'), 'r', encoding='utf-8-sig')
    stamp = re.search(r'BuildStamp\s*=\s*"([^"]+)"', report).group(1)
    english = load_texts('strings/English.json')

    entries, names = [], {}
    for item in json.loads(read(os.path.join(RESOURCES, 'package.json'), 'r', encoding='utf-8')):
        kind, group, instance = (int(item[part], 16) for part in ('type', 'group', 'instance'))
        if kind == STRINGS:
            data = string_table(load_texts(item['file']), english, stamp)
        elif kind == SCRIPT:
            data = script_resource(bytes.fromhex(item['script_header']), read(DLL))
        else:
            data = read(os.path.join(RESOURCES, item['file']))
            if kind == LAYOUT:
                check_counts(item['file'], data)
        if item.get('name'):
            names[instance] = item['name']
        entries.append((kind, group, instance, data, item.get('compressed', False)))
    entries.insert(0, (NAME_MAP, 0, 0, name_map(names), False))
    write_package(target, entries)
    print('%s: %d resources, "%s"' % (target, len(entries), stamp))


if __name__ == '__main__':
    main()
