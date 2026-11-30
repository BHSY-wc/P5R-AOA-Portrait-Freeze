# P5R 总攻击立绘替换 · 0:07 定格

> ⚠️ **本 Mod 完全免费，禁止任何形式倒卖。** 付费买到的一律是二道贩子，作者不会以任何形式收费。使用前请阅读 [免责声明](DISCLAIMER.md)。

《女神异闻录5 皇家版》PC 版的总攻击（All-Out Attack）里，0:07 那一下「全员定格」的红底立绘卡，
整套换成手绘的**比目鱼脸 + 惊讶张嘴**风格。

只动贴图，不动演出逻辑：9 张 1024×1024 DXT1 红底卡，规格与原版槽位**逐字节一致**
（11 级 mip，每张 699,192 字节），所以不会跑位、不会缩水。

和 0:13 的演出立绘是两套东西，见配套项目
[P5R-AOA-Portrait-Event](https://github.com/BHSY-wc/P5R-AOA-Portrait-Event)。
两个 mod 互相独立，可以只装一个、也可以都装。

![九张卡的总览](docs/preview.png)

## 装法

需要 [Reloaded-II](https://github.com/Reloaded-Project/Reloaded-II)（P5R 用 **BF** 版文件模拟）。

1. 把 `mods/p5r.aoa.portrait07` 整个文件夹拖进 `Reloaded-II\Mods\`
2. 勾上它，前置依赖：

   - `reloaded.universal.fileemulationframework`
   - `reloaded.universal.fileemulationframework.bf`
   - `crifs.v2.hook`
   - `p5rpc.modloader`

3. 启动游戏，总攻击定格时生效。

## 九张卡

`P5REssentials/CPK/AOA_PORTRAIT07.CPK/BATTLE/GUI/` 下：

| 文件 | 角色 | 成品 |
|---|---|---|
| `BKSK_P_BC0001.DDS` | Joker | [png](docs/cards/BKSK_P_BC0001.png) |
| `BKSK_P_BC0002.DDS` | 坂本龙司 | [png](docs/cards/BKSK_P_BC0002.png) |
| `BKSK_P_BC0003.DDS` | 摩尔加纳 | [png](docs/cards/BKSK_P_BC0003.png) |
| `BKSK_P_BC0004.DDS` | 高卷杏 | [png](docs/cards/BKSK_P_BC0004.png) |
| `BKSK_P_BC0005.DDS` | 喜多川祐介 | [png](docs/cards/BKSK_P_BC0005.png) |
| `BKSK_P_BC0006.DDS` | 新岛真 | [png](docs/cards/BKSK_P_BC0006.png) |
| `BKSK_P_BC0007.DDS` | 奥村春 | [png](docs/cards/BKSK_P_BC0007.png) |
| `BKSK_P_BC0009.DDS` | 明智吾郎 | [png](docs/cards/BKSK_P_BC0009.png) |
| `BKSK_P_BC0010.DDS` | 芳泽霞 | [png](docs/cards/BKSK_P_BC0010.png) |

`BC0008` 是 Joker 的重复槽、`BC0000` 是 8×8 空槽，两个都不动。

## 构图：鼻底压在卡片中线上

原版九个槽位的构图规矩是**人物的鼻子最下缘正好落在卡片的水平中线上**（`y = 512`），
不是头顶留白、也不是底边对齐。九张全部按这条线做：

1. 新图先按 alpha 轮廓裁掉透明边（阈值 `alpha >= 128` —— 有些源图有 alpha 8~60 的灰边残留，
   按小块裁会把整张画布算进去，人物就缩成一条）
2. 缩放到 1024 画布，让**鼻底**落在 `y = 512`；横向按**人脸中心**落在 `x = 512`
3. 两个自动收缩保护：宽度上限 `0.94 × 1024`；脸偏在一侧时 `twmax = 500 / max(r, 1-r)`，
   避免横构图（龙司/明智/霞 张开双手）从左右切掉 100~170px
4. 脸偏得很厉害的角色（明智右手横伸，自动认头会把手当脑袋）单独手填人脸中心比例

鼻底位置是逐张量出来的，不是估的：先按目测出图，再在成品 1024 卡上读残差、按
`r += 残差 × 1024 / 图高` 修正，两轮收敛。数值在 `tools/aoa_all.py` 的 `NOSE_CY` / `FACE_CX`。

## 自己改

`tools/aoa_all.py` 是完整流水线，`python tools/aoa_all.py --only07` 只重出这 9 张卡。

注意需要先有 0:13 那套的环境（解出的原版 EPL 在 `cte_dec/`、`gfdtool` 编译好在
`tools/gfdtool/bin/Debug/net8.0/`）—— 因为脚本是同一份，0:07 的贴图槽和 0:13 的角色段共用一张角色表。
只改 0:07 的话，把 `CHARS` 里各角色的 `bc` 和 `NOSE_CY` 调好就行。

`art/` 里是九张源图（2048 高，透明背景）。

## 已知问题

- **Joker 那张有白块**：`art/joker.png` 自带约 32% 不透明的近白像素（背景白块 + 右侧白色笔触），
  合成到红底上会显出一片白。其它角色的升级图是白色描边，这张是白衣服式的大白块，
  自动抠会误伤人物身上的白色部分，所以没动 —— 换成干净抠图的版本就能消掉。
- 卡片是硬切边框，超出 1024 的部分直接切掉（春、Joker、摩尔加纳有少量下切）。
- 只测过 Steam 版 P5R（1.03）。

## 许可

代码（`tools/`）MIT。`art/` 与 `docs/cards/` 里的图是自己的画，也按 MIT 放出来。
游戏本体与角色形象版权归 ATLUS / SEGA，本 mod 不含任何游戏资源。
