# -*- coding: utf-8 -*-
"""把一张 RGBA 立绘合成为 P5R 总攻击立绘 DDS（1024x1024 / DXT1 / 11 级 mip）。

用法:
    python aoa_build.py <前景PNG(可带alpha)> <输出.DDS> [--bg RRGGBB] [--height 0.78]
                        [--anchor left|center] [--offx 0] [--offy 0] [--dry]

前景 PNG 里 alpha=0 的地方透出背景色；不带 alpha 的图会按 --bg 做红键。
输出同时写一份 <输出>.preview.png，按 16:9 拉伸/居中裁切各预览一次（只是给人看）。
"""
import struct, sys, os
import numpy as np
from PIL import Image

RED = (255, 0, 0)


# ---------- BC1(DXT1) 编码 ----------
def rgb_to_565(c):
    r = (c[..., 0] >> 3).astype(np.uint16)
    g = (c[..., 1] >> 2).astype(np.uint16)
    b = (c[..., 2] >> 3).astype(np.uint16)
    return (r << 11) | (g << 5) | b


def from_565(v):
    r = ((v >> 11) & 0x1F) * 255 // 31
    g = ((v >> 5) & 0x3F) * 255 // 63
    b = (v & 0x1F) * 255 // 31
    return np.stack([r, g, b], -1).astype(np.int16)


def encode_bc1(rgb):
    """rgb: HxWx3 uint8。小于 4 的边补齐到 4（DXT1 最小一个块）。"""
    h, w, _ = rgb.shape
    if h % 4 or w % 4:
        ph, pw = (-h) % 4, (-w) % 4
        rgb = np.pad(rgb, ((0, ph), (0, pw), (0, 0)), mode='edge')
        h, w, _ = rgb.shape
    img = rgb.reshape(h // 4, 4, w // 4, 4, 3).transpose(0, 2, 1, 3, 4)
    blocks = img.reshape(-1, 16, 3).astype(np.int16)
    n = blocks.shape[0]
    out = np.zeros((n, 8), np.uint8)

    # 端点取块内最小/最大亮度方向上的两像素（range fit）
    lum = blocks @ np.array([299, 587, 114], np.int32)
    i_min = lum.argmin(1)
    i_max = lum.argmax(1)
    c0 = blocks[np.arange(n), i_max]          # 亮点 -> color0
    c1 = blocks[np.arange(n), i_min]
    v0 = rgb_to_565(c0)
    v1 = rgb_to_565(c1)

    same = v0 == v1
    # 4 色模式要求 c0 > c1
    swap = (~same) & (v0 < v1)
    v0[swap], v1[swap] = v1[swap].copy(), v0[swap].copy()

    p0 = from_565(v0).astype(np.float32)
    p1 = from_565(v1).astype(np.float32)
    pal = np.stack([p0,
                    p1,
                    (2 * p0 + p1) / 3.0,
                    (p0 + 2 * p1) / 3.0], 1)     # n,4,3
    d = ((blocks[:, None, :, :] - pal[:, :, None, :]) ** 2).sum(-1)  # n,4,16
    idx = d.argmin(1).astype(np.uint8)

    # 若 color0 == color1，DXT1 退化为 3 色 + 透明，索引需压到 0/1
    idx = np.where(same[:, None], np.clip(idx, 0, 1), idx)

    out[:, 0:2] = v0.astype('<u2').view(np.uint8).reshape(n, 2)
    out[:, 2:4] = v1.astype('<u2').view(np.uint8).reshape(n, 2)
    bits = np.zeros(n, np.uint32)
    for j in range(16):
        bits |= idx[:, j].astype(np.uint32) << (2 * j)
    out[:, 4:8] = bits.astype('<u4').view(np.uint8).reshape(n, 4)
    return out.tobytes()


def dds_header(w, h, mips, linear):
    return (b'DDS ' + struct.pack('<I', 124) +
            struct.pack('<I', 0x000A1007) +          # CAPS|HEIGHT|WIDTH|PIXELFORMAT|LINEARSIZE|MIPMAPCOUNT
            struct.pack('<II', h, w) +
            struct.pack('<I', linear) +              # linear size = 顶层字节数
            struct.pack('<I', 0) +
            struct.pack('<I', mips) +
            b'\0' * 44 +
            struct.pack('<I', 32) + struct.pack('<I', 0x4) + b'DXT1' +
            struct.pack('<I', 0) + b'\0' * 16 +
            struct.pack('<I', 0x401008) +            # TEXTURE|COMPLEX|MIPMAP（与原版一致）
            struct.pack('<I', 0) * 4)


def write_dds(path, img, max_mips=11):
    w, h = img.size
    cur = img.convert('RGB')
    levels = []
    n = 1
    while True:
        levels.append(cur)
        if n >= max_mips or cur.size[0] == 1 or cur.size[1] == 1:
            break
        cur = cur.resize((max(1, cur.size[0] // 2), max(1, cur.size[1] // 2)), Image.LANCZOS)
        n += 1
    payload = b''.join(encode_bc1(np.asarray(lv)) for lv in levels)
    hdr = dds_header(w, h, len(levels), w * h // 2)
    with open(path, 'wb') as f:
        f.write(hdr + payload)
    return len(hdr) + len(payload), len(levels)


def main():
    a = sys.argv[1:]
    if len(a) < 2:
        print(__doc__); return 1
    src, dst = a[0], a[1]
    bg = RED
    height = 0.78
    anchor = 'left'
    offx = offy = 0
    i = 2
    while i < len(a):
        if a[i] == '--bg':
            bg = tuple(int(a[i + 1][k:k + 2], 16) for k in (0, 2, 4)); i += 2
        elif a[i] == '--height':
            height = float(a[i + 1]); i += 2
        elif a[i] == '--anchor':
            anchor = a[i + 1]; i += 2
        elif a[i] == '--offx':
            offx = int(a[i + 1]); i += 2
        elif a[i] == '--offy':
            offy = int(a[i + 1]); i += 2
        else:
            i += 1

    raw = '--raw' in a
    fg = Image.open(src).convert('RGBA')
    if raw:
        canvas = fg.convert('RGB').resize((1024, 1024), Image.LANCZOS)
        size, mips = write_dds(dst, canvas)
        canvas.save(dst + '.preview.png')
        canvas.resize((1920, 1080), Image.LANCZOS).save(dst + '.if_stretch.png')
        canvas.resize((1920, 1920), Image.LANCZOS).crop((0, 420, 1920, 1500)).save(dst + '.if_cover.png')
        print(f'{dst}  {size:,} 字节  {mips} 级 mip (raw)')
        return 0

    # 去掉全透明边
    bb = fg.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox()
    if bb:
        fg = fg.crop(bb)
    fw, fh = fg.size
    th = int(1024 * height)
    tw = max(1, int(round(fw * th / fh)))
    fg = fg.resize((tw, th), Image.LANCZOS)

    canvas = Image.new('RGB', (1024, 1024), bg)
    x = (1024 - tw) // 2 if anchor == 'center' else max(0, (1024 - tw) // 2 - 190)
    x += offx
    y = 1024 - th + offy
    canvas.paste(fg, (x, y), fg)

    size, mips = write_dds(dst, canvas)
    canvas.save(dst + '.preview.png')
    # 两种显示假设的预览
    canvas.resize((1920, 1080), Image.LANCZOS).save(dst + '.if_stretch.png')
    cover = canvas.resize((1920, 1920), Image.LANCZOS).crop((0, 420, 1920, 1500))
    cover.save(dst + '.if_cover.png')
    print(f'{dst}  {size:,} 字节  {mips} 级 mip  前景 {fw}x{fh} -> 贴到 ({x},{y}) {tw}x{th}')
    return 0


if __name__ == '__main__':
    sys.exit(main())
