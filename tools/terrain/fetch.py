"""Download the NASA source files.

The rim map is small, so it is downloaded whole and checked against a pinned
SHA-256. The regional map is 2.7 GB, so only the TIFF header and the internal
tiles that cover the requested window are fetched. They are written at their
original offsets in a sparse local file, which then opens like the original.
"""
import hashlib
import time
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import tifffile

HEADER_BYTES = 1 << 20
ATTEMPTS = 4


def get_range(url, start, length):
    """Return exactly `length` bytes of `url` from `start`, retrying short reads."""
    error = None
    for attempt in range(ATTEMPTS):
        try:
            request = urllib.request.Request(
                url, headers={"Range": f"bytes={start}-{start + length - 1}"})
            with urllib.request.urlopen(request, timeout=60) as response:
                if response.status != 206:
                    raise OSError(f"server ignored the range request ({response.status})")
                data = response.read()
            if len(data) == length:
                return data
            error = OSError(f"got {len(data)} of {length} bytes")
        except OSError as caught:
            error = caught
        time.sleep(2 ** attempt)
    raise OSError(f"{url} bytes {start}+{length}: {error}")


def sha256(path):
    with open(path, "rb") as file:
        return hashlib.file_digest(file, "sha256").hexdigest()


def fetch_whole(url, path, expected_sha256):
    path = Path(path)
    if path.exists() and sha256(path) == expected_sha256:
        return path
    path.parent.mkdir(parents=True, exist_ok=True)
    partial = path.with_suffix(".part")
    urllib.request.urlretrieve(url, partial)
    actual = sha256(partial)
    if actual != expected_sha256:
        raise ValueError(f"{url} changed: expected SHA-256 {expected_sha256}, got {actual}")
    partial.replace(path)
    return path


def fetch_window(url, path, size, bounds):
    """Fetch the internal tiles covering bounds (left, bottom, right, top), in meters."""
    path = Path(path)
    done = path.with_suffix(".done")
    key = f"{url} {size} {bounds}"
    if path.exists() and done.exists() and done.read_text() == key:
        return path
    path.parent.mkdir(parents=True, exist_ok=True)
    done.unlink(missing_ok=True)

    head = urllib.request.Request(url, method="HEAD")
    with urllib.request.urlopen(head, timeout=60) as response:
        actual = int(response.headers["Content-Length"])
    if actual != size:
        raise ValueError(f"{url} changed: expected {size} bytes, got {actual}")

    with open(path, "wb") as file:
        file.write(get_range(url, 0, HEADER_BYTES))
        file.truncate(size)

    with tifffile.TiffFile(path) as tiff:
        page = tiff.pages[0]
        res = page.tags["ModelPixelScaleTag"].value[0]
        tie = page.tags["ModelTiepointTag"].value
        left, top = tie[3], tie[4]
        across = -(-page.imagewidth // page.tilewidth)
        cols = range(int((bounds[0] - left) / res) // page.tilewidth,
                     int((bounds[2] - left) / res) // page.tilewidth + 1)
        rows = range(int((top - bounds[3]) / res) // page.tilelength,
                     int((top - bounds[1]) / res) // page.tilelength + 1)
        wanted = [(page.dataoffsets[r * across + c], page.databytecounts[r * across + c])
                  for r in rows for c in cols]

    with ThreadPoolExecutor(6) as pool, open(path, "r+b") as file:
        for (offset, _), data in zip(wanted, pool.map(lambda w: get_range(url, *w), wanted)):
            file.seek(offset)
            file.write(data)
    done.write_text(key)
    return path
