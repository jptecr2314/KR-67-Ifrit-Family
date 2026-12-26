"""Inspect the local package without a game installation. No model is reconstructed."""
import io
import json
import struct
import sys
import zipfile
from pathlib import Path


class Reader(io.BytesIO):
    def take(self, n):
        if not 0 <= n <= 32000000:
            raise ValueError("invalid block length")
        data = self.read(n)
        if len(data) != n:
            raise EOFError()
        return data

    def num(self, fmt="i"):
        return struct.unpack("<" + fmt, self.take(struct.calcsize("<" + fmt)))[0]

    def label(self):
        return self.take(self.num("H")).decode()


def wing(data):
    r = Reader(data)
    assert r.take(4) == b"KRW1"
    pool = [r.take(r.num()) for _ in range(r.num())]
    version = r.take(4)
    sections = []
    for _ in range(r.num()):
        part = Reader(r.take(r.num()))
        label, owner, mode = part.label(), part.label(), part.label()
        assert label.startswith(("X | ", "EKT | "))
        part.take(36)
        part.take(8 * part.num())
        vertices, indices = part.num(), part.num()
        stride = 56 if version == b"X216" and mode in ("levcon", "levconLip") else 32
        part.take(vertices * stride)
        layout = r.num("H")
        assert not part.read() and len(pool[layout]) == indices * 2
        assert indices % 3 == 0 and max(v[0] for v in struct.iter_unpack("<H", pool[layout])) < vertices
        sections.append(dict(label=label, owner=owner, mode=mode, vertices=vertices, layout=layout))
    assert not r.read()
    return dict(layouts=len(pool), authored=sections)


def parts(data):
    r = Reader(data)
    assert r.take(4) == b"KRP1"
    kind = chr(r.num("B"))
    length = r.num()
    assert r.num("B") == 0
    header = Reader(r.take(r.num()))
    assert header.take(4).decode() in ("KB01", "KA02", "KN02")
    total = header.num()
    decoded = len(header.getvalue())
    direct, edits, generated = [], [], []
    for _ in range(total):
        assert r.num("B") == 0
        block = r.take(r.num())
        decoded += len(block)
        metadata = Reader(block)
        name = metadata.label()
        replace = ""
        if kind == "A":
            metadata.label()
            replace = metadata.label()
            metadata.take(2)
            metadata.take(24 + 28 * metadata.num("B"))
        if kind == "N":
            metadata.take(46)
        if metadata.read(1):
            assert not replace
            if kind == "B":
                assert "WSO" in name
            if kind == "N":
                assert name.startswith(("NGAD ", "Bocal | "))
            direct.append(name)
            continue
        op = r.num("B")
        if op == 2:
            generated.append(name)
            decoded += 4
            continue
        assert op == 1
        donor = r.take(r.num("B")).decode()
        source_size, source_indices, count = r.num(), r.num(), r.num()
        changed = 0
        for _ in range(count):
            assert r.num("H") < source_size
            flags = r.num("B")
            changed += flags & 1
            r.take(sum(n for i, n in enumerate([12,12,8,12,4,8]) if flags & (1 << i)))
        decoded += 4 + count * (32 if kind == "B" else 44) + (4 if kind == "N" else 2)
        reuse = faces = 0
        for _ in range(r.num()):
            material = r.take(r.num("H"))
            indices = r.num()
            decoded += 6 + len(material) + 4 * indices
            assert indices % 3 == 0
            for _ in range(indices // 3):
                a = r.num()
                if a < 0:
                    assert ~a < source_indices
                    reuse += 1
                else:
                    b, c = r.num(), r.num()
                    assert max(a,b,c) < count and min(b,c) >= 0
                faces += 1
        edits.append(dict(part=name, source=donor, anchors=count, moved=changed,
                          donor_faces=reuse, new_faces=faces-reuse))
    tail = r.num("B")
    if tail == 0:
        decoded += len(r.take(r.num()))
        tail = r.num("B")
    assert tail == 255 and not r.read() and decoded == length
    return dict(authored=direct, edits=edits, procedural=generated)


if __name__ == "__main__":
    if not __debug__:
        raise SystemExit("Run with assertions enabled")
    result = {}
    with zipfile.ZipFile(sys.argv[1]) as package:
        assert package.testzip() is None
        for path in package.namelist():
            assert not path.endswith((".mesh","ifrit-uv.bin","pylon-seats.bin"))
            if path.endswith((".wing",".parts")):
                result[Path(path).name] = (wing if path.endswith(".wing") else parts)(package.read(path))
    assert len(result) == 5
    print(json.dumps(result, indent=2))
