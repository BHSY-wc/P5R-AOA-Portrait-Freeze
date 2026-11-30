# -*- coding: utf-8 -*-
"""从参考帧里抠出 Joker（含背后的白色卡纸剪影），把左后方那个灰色人物涂成背景红，
再按原版立绘的构图缩放贴到 1024x1024 红底上。

用法: python aoa_joker_cut.py <源图> [输出.DDS] [--scale 1.08] [--head 110] [--dry]
"""
import sys, os
import numpy as np
from PIL import Image

RED = (218, 48, 33)
TOP_SAFE = 540          # 白卡顶边以上，灰衣人最靠右到约 520，留点余量
BAND_MIN_W = 15         # 白卡描边厚度 ~23-55px，用 15 排除细白线
BAND_MAX_X = 460        # 只认左半边的那条描边，别被手臂上的白块带跑


def runs(row):
    idx = np.where(row)[0]
    if not len(idx):
        return []
    brk = np.where(np.diff(idx) > 1)[0]
    st = np.concatenate(([0], brk + 1))
    ln = np.diff(np.concatenate((st, [len(idx)])))
    return [(int(idx[s]), int(n)) for s, n in zip(st, ln)]


def band_edge(white):
    """每行取最左、宽度 >= BAND_MIN_W 的白色笔画起点 = 白卡的左边界。"""
    H = white.shape[0]
    X = np.full(H, -1, np.float64)
    for y in range(H):
        for s, n in runs(white[y]):
            if s > BAND_MAX_X:
                break
            if n >= BAND_MIN_W and s >= 40:
                X[y] = s
                break
    ok = X >= 0
    yy = np.arange(H)
    X = np.interp(yy, yy[ok], X[ok])
    # 去掉个别行被细白线带偏的毛刺
    med = np.array([np.median(X[max(0, y - 15):y + 16]) for y in range(H)])
    bad = np.abs(X - med) > 30
    X[bad] = med[bad]
    X[:170] = TOP_SAFE
    return X.astype(np.int32)


def main():
    a = sys.argv[1:]
    src = a[0]
    scale, head, face, ext, dry = 1.22, 10, 500, 70, '--dry' in a
    for i, t in enumerate(a):
        if t == '--scale':
            scale = float(a[i + 1])
        if t == '--head':
            head = int(a[i + 1])
        if t == '--face':
            face = int(a[i + 1])
        if t == '--ext':
            ext = int(a[i + 1])

    im = Image.open(src).convert('RGB')
    W, H = im.size
    arr = np.asarray(im).astype(np.int16)
    r, g, b = arr[..., 0], arr[..., 1], arr[..., 2]
    red = (r > 150) & (g < 100) & (b < 100)
    white = (r > 190) & (g > 190) & (b > 190)

    X = band_edge(white)
    print('左边界采样:', [(y, int(X[y])) for y in range(0, H, 110)])

    xs = np.arange(W)[None, :].repeat(H, 0)
    wipe = (xs < X[:, None]) & ~white          # 白色一律保护，避免削掉白卡
    # 白卡顶边上方那一小块灰（夹在深红横带和头发白描边之间）单独清掉
    ys = np.arange(H)[:, None].repeat(W, 1)
    lum = arr.mean(-1)
    spread = arr.max(-1) - arr.min(-1)
    greyish = (spread < 26) & (lum > 55) & (lum < 206)
    box = (xs >= 440) & (xs <= 620) & (ys >= 30) & (ys <= 230)
    wipe |= box & greyish
    out = arr.copy()
    out[wipe] = RED
    art = Image.fromarray(out.astype(np.uint8))
    if ext > 0:
        # 参考帧头顶被画面切平了，把最上面 ext 行镜像翻上去，补出自然的发梢
        top = art.crop((0, 0, W, ext)).transpose(Image.FLIP_TOP_BOTTOM)
        canvas0 = Image.new('RGB', (W, H + ext), RED)
        canvas0.paste(top, (0, 0))
        canvas0.paste(art, (0, ext))
        art = canvas0
        H += ext
        print(f'头顶镜像补 {ext} 行 -> {art.size}')
    art.save('_joker_art.png')

    # 残留检查：左上区域还有多少「灰」像素
    l = out[:200, :460]
    grey = ((np.abs(l[..., 0] - l[..., 1]) < 30) & (np.abs(l[..., 1] - l[..., 2]) < 30)
            & (l[..., 0] > 60) & (l[..., 0] < 190))
    print('左上残留灰像素:', int(grey.sum()))

    # 脸的中心（取脸那块白色像素的重心），用来对齐原版构图
    fw = white[180:520, 560:1000]
    ys_, xs_ = np.where(fw)
    fcx, fcy = 560 + xs_.mean(), 180 + ys_.mean()
    print(f'脸重心 ({fcx:.0f},{fcy:.0f})')

    tw, th = int(round(W * scale)), int(round(H * scale))
    big = art.resize((tw, th), Image.LANCZOS)
    x = int(round(face - fcx * scale))
    y = int(round(head - 8 * scale))
    print(f'源 {W}x{H} -> {tw}x{th}，贴 ({x},{y})')
    canvas = Image.new('RGB', (1024, 1024), RED)
    canvas.paste(big, (x, y))
    canvas.save('_joker_1024.png')
    canvas.resize((1920, 1080), Image.LANCZOS).save('_joker_1080p.png')
    print(f'画布 1024^2，内容 {tw}x{th} 贴在 ({x},{y})')

    if dry:
        return 0
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from aoa_build import write_dds
    size, mips = write_dds(a[1], canvas)
    print(f'{a[1]}  {size:,} 字节  {mips} 级 mip')
    return 0


if __name__ == '__main__':
    sys.exit(main())
