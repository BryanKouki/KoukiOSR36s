# Adapter: PySquashfsImage calls lzo.decompress(src, False, outsize); python-lzo has no wheel for Windows.
from lzallright import LZOCompressor

_c = LZOCompressor()


def decompress(src, header=False, outsize=0):
    return _c.decompress(src, output_size_hint=outsize)
