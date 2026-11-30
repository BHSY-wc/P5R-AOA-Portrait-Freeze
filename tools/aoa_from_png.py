# -*- coding: utf-8 -*-
"""把人工抠好的透明立绘 PNG 做成 P5R 总攻击立绘 DDS（1024x1024 / DXT1 / 11 级 mip）。

用法:
    python aoa_from_png.py <前景PNG(带alpha)> <输出.DDS>
           [--bg DA3021] [--height 0.93] [--offx 0] [--offy 0] [--dry]

- --height 是「人物高度占画布的比例」，0.93 约等于原版 Joker 立绘的胸像大小
- 人物按 alpha 包围盒缩放，水平按 alpha 重心居中，底边贴画布底（可 --offy 微调）
- 输出 <输出>.preview.png（1024²）、.if_stretch.png（16:9 拉伸）、.if_cover.png（裁切）
"""
import sys, os
import numpy as np
from PIL import Image


def main():
    a = sys.argv[1:]
    src, dst = a[0], a[1]
    bg = (218, 48, 33)
    height, offx, offy, dry = 0.93, 0, 0, '--dry' in a
    for i, t in enumerate(a):
        if t == '--bg':
            bg = tuple(int(a[i + 1][k:k + 2], 16) for k in (0, 2, 4))
        elif t == '--height':
            height = float(a[i + 1])
        elif t == '--offx':
            offx = int(a[i + 1])
        elif t == '--offy':
            offy = int(a[i + 1])

    fg = Image.open(src).convert('RGBA')
    bb = fg.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox()
    if bb:
        fg = fg.crop(bb)
    fw, fh = fg.size

    th = int(round(1024 * height))
    tw = max(1, int(round(fw * th / fh)))
    fg = fg.resize((tw, th), Image.LANCZOS)

    # 水平按 alpha 重心居中
    al = np.asarray(fg.getchannel('A')).astype(np.float32)
    cx = (al * np.arange(tw)[None, :]).sum() / max(al.sum(), 1)
    x = int(round(512 - cx)) + offx
    y = 1024 - th + offy
    canvas = Image.new('RGB', (1024, 1024), bg)
    canvas.paste(fg, (x, y), fg)
    canvas.save(dst + '.preview.png')
    canvas.resize((1920, 1080), Image.LANCZOS).save(dst + '.if_stretch.png')
    canvas.resize((1920, 1920), Image.LANCZOS).crop((0, 420, 1920, 1500)).save(dst + '.if_cover.png')
    print(f'前景 {fw}x{fh} -> {tw}x{th}，贴 ({x},{y})')

    if dry:
        return 0
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from aoa_build import write_dds
    size, mips = write_dds(dst, canvas)
    print(f'{dst}  {size:,} 字节  {mips} 级 mip')
    return 0


if __name__ == '__main__':
    sys.exit(main())
