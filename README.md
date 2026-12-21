# Justachae's Clip-on Sight

SPT 4.1.6 的夹式瞄具模组。它加入三种夹式夜视仪和热像仪，装在倍率白光瞄具前方的导轨上，与白光瞄具同轴使用：通过白光瞄具看到的画面会变成夜视或热成像，倍率仍由白光瞄具提供。

Clip-on night vision and thermal sights for SPT 4.1.6. They mount on the rail in front of a magnified day scope, and the view through that scope becomes night vision or thermal while the scope keeps its own magnification.

## 物品

三种夹式瞄具都在同一个模组里。

| 物品 | 类型 | 适配白光瞄具 | 实物参数 | 模型 |
|---|---|---|---|---|
| AN/PVS-30 夹式狙击夜视瞄具 | 夜视（P45 白色荧光屏） | 最高 20 倍 | 长 244 mm，1.32 kg，视场 9° | **随模组附带** |
| AN/PVS-27 MUNS 马格南通用夜视瞄具（黑色、沙色） | 夜视（P43 绿色荧光屏） | 3 到 20 倍 | 长 221 mm，1.42 kg，视场 10° | **随模组附带** |
| Trijicon UTC XII 通用夹式热成像瞄具（黑色、沙色） | 白热/黑热热成像 | 最高 10 倍 | 长 158 mm，0.57 kg，视场 6°×4.5° | **随模组附带** |

**导轨增高座**（短 79 mm、中 111 mm、长 143 mm，黑色、沙色）：把夹式瞄具垫高 13 mm，UTC XII 的中心高从 32 mm 升到 45 mm，与 EXPS3 这类全息或红点对齐。可装的槽位与夹式瞄具相同，上面可以装夹式瞄具，也可以叠加同样长度或更短的增高座。

物品都在 Peacekeeper 一级出售，也可以在跳蚤市场买到。

## 安装

1. 从 [Releases](https://github.com/UstAchae/K-ClipOnSight/releases) 下载 `JustachaesClipOnSight-<版本>.zip`。
2. 解压到游戏根目录（有 `EscapeFromTarkov.exe` 的那个文件夹）。模组会放到两个地方：
   - `SPT_Runtime/user/mods/UstAchae-ClipOnSight/`：服务端模组、物品数据和三种瞄具的模型 bundle。
   - `BepInEx/plugins/UstAchae-ClipOnSight/`：游戏插件。
3. 启动服务端和游戏。三种瞄具装好就能用，不需要再购买模型或运行脚本。

卸载时删除这两个 `UstAchae-ClipOnSight` 文件夹即可。删除前请先把这些物品从仓库和角色身上拿掉。

### 从 0.2.0 升级

0.2.1 起 AN/PVS-27 和 UTC XII 的模型随模组附带（模型作者 Akinaro 同意以游戏资源包形式发布）。关闭服务端和游戏，解压覆盖即可。旧文件夹里的 `templates` 文件夹、`build_pvs27.py`、`build_utc.py` 和它们的日志已经用不上，可以删掉。

### 从 0.1.0 升级

0.1.0 是每种夹式瞄具一个模组，0.2.0 合并成了一个，并且不再包含 AN/PVS-22（它的模型授权只允许编辑用途，不能用于游戏）。

1. **先在游戏里**把 AN/PVS-22 从仓库、枪上和角色身上拿掉并卖掉或丢弃，否则卸载后存档里会留下找不到的物品。
2. 关闭服务端和游戏，删除 `SPT_Runtime/user/mods/` 下旧的 `UstAchae-ClipOnSight-PVS22`、`UstAchae-ClipOnSight-PVS27`、`UstAchae-ClipOnSight-PVS30`、`UstAchae-ClipOnSight-UTC` 四个文件夹。不删的话，同一个物品会被加入两次。
3. 按上面的步骤安装新版本。

## 功能

- **装在哪里：** 能装在"激光器可以正装在顶上"的导轨槽位上，也就是护木、导轨座、机匣、导气箍、枪托的顶部槽位；不能装在瞄具的镜圈和底座上，也不能装在侧面导轨上。哪些槽位在顶部，是从每个原版物品的预制体里实测槽位位置得出的；其他模组新加的槽位按槽位名和是否接受 NcStar MPR45 来判断。
- **自动定位：** 装上后会自动前后滑动，贴到后方瞄具的物镜前面，换瞄具、换镜圈时会重新贴合，物品图标里也一样。
- **和斜边座互斥：** 带瞄具的 45° 斜边座（如 NcStar MPR45）在夹式瞄具的光路里，两者不能同时装在一把枪上。
- **夜视画面：** 自己实现的像增强管画面，包括读出和散粒噪声、颗粒、固定图案噪声、闪烁、P43 绿色或 P45 白色荧光屏。三款夜视仪按各自公布的参数区分亮度、噪声和颗粒。
- **热成像：** 按 UTC XII 的规格成像：640×480 传感器、6°×4.5° 矩形视场、60 Hz，瞄准时按 ←/→ 切换白热和黑热，亮度和对比度随画面自动调整，热量按形状、朝向和材质计算，不看表面颜色（油漆、印刷和贴图花纹不会显出来），人体按各部位的温度显示，尸体会慢慢变凉。日间瞄具视野比它大时，画面外是黑的。
- **分划：** 日间瞄具的分划保持自己的颜色和清晰度，不会被夹式瞄具染色。
- **清晰度随倍率变化：** 夹式瞄具自己的分辨率是固定的，后面的白光瞄具倍率越高，就把它的模糊放得越大，所以画面从低倍起就随倍率逐渐变软。超过额定倍率后，画面还会变暗、噪声变多；热像仪会显出传感器的像素格。
- **目镜画面：** 自己枪上的夹式瞄具后面没有倍率瞄具时，从目镜看进去能看到实时的夜视或热成像画面，按实物的 1 倍无焦光路成像：画面和外界同方向，视线偏离光轴超过半视场就被视场光阑挡成黑色，所以瞄准时能看到完整的圆形视场，腰射时只剩一点荧光屏的微光。热成像用游戏自带的热成像处理。画面只在看得见时才渲染，不画阴影。
- **镜片反光：** 物镜和目镜的镀膜玻璃反射所在位置的环境（反射探针），并按实际照到镜片的光源（太阳、灯、手电）出现高光，中间被墙挡住的光源不算。散落在地图里或装在别人枪上的夹式瞄具，目镜就是一块深色镀膜玻璃。
- **没有开关：** 装上就工作，像实物一样，白天使用时把它拆下来。

## 配置

插件设置在 `BepInEx/config/com.ustachae.cliponsight.cfg`：

| 分组 | 项目 | 默认 | 说明 |
|---|---|---|---|
| Night vision | Gain | 30 | 像增强管增益（基准值，AN/PVS-27 和 AN/PVS-30 按各自公布的参数在此基础上调整） |
| Night vision | Noise | 1 | 噪声强度，0 为关闭 |
| Night vision | Gain knob up / down | ↑ / ↓ | 增益旋钮：瞄准时调亮、调暗，点一下微调，按住连续变化 |

## 模型来源

| 物品 | 来源 | 授权 | 说明 |
|---|---|---|---|
| AN/PVS-30 | [3D Military Assets（3DMA）：KAC AN/PVS-30 Night Vision Device](https://www.3dmilitaryassets.com/products/kac-an-pvs-30-night-vision-device) | 作者按 3DMA Personal 许可购买；该许可允许用于免费的塔科夫模组 | 模型由 3DMA（www.3dmilitaryassets.com）制作，随模组附带 |
| AN/PVS-27 | [CGTrader：PVS27 Magnum Universal Night Sight](https://www.cgtrader.com/3d-models/military/other/pvs27-magnum-universal-night-sight) | CGTrader Royalty Free；作者 Akinaro 同意用于模组（2026-11-26） | 含黑色和沙色贴图；模型由 Akinaro 制作，以游戏资源包形式随模组附带 |
| Trijicon UTC XII | [CGTrader：UTCx Thermal Weapon Sight](https://www.cgtrader.com/3d-models/military/other/utcx-thermal-weapon-sight) | CGTrader Royalty Free；作者 Akinaro 同意用于模组（2026-11-26） | 原模型是 UTCx，本模组按 UTC XII 的参数使用；含黑色和沙色贴图；模型由 Akinaro 制作，以游戏资源包形式随模组附带 |
| 导轨增高座 | [CGTrader：Picatinny Rail Deck](https://www.cgtrader.com/free-3d-models/military/other/picatinny-rail-deck) | CGTrader Royalty Free（no AI），免费；作者同样是 Akinaro |

模型的版权归各自作者所有。请勿从本模组提取或转发任何模型。感谢 3DMA 和 Akinaro。

## 开发

| 路径 | 内容 |
|---|---|
| `pvs22/ClientSource` | BepInEx 插件：瞄具画面效果、目镜画面、镜片光照、自动定位、图标 |
| `pvs22/ServerSource` | SPT 服务端模组：加入物品、导轨槽位、互斥规则、商人；没有 bundle 的物品不加载 |
| `pvs22/UnityProject` | Unity 工程：生成预制体和着色器、打包 bundle（`Assets/Editor`），以及游戏组件的占位脚本（`Assets/PVS22Stubs`） |
| `clipons/*.py` | 作者用的完整处理流程：网格、贴图、材质、物品数据、安装 |
| `pvs22/top_rails.py` | 从游戏的物品预制体里测量导轨槽位，生成 `pvs22/package/db/top_rails.json`（仓库里已附带测好的结果） |
| `mods.py` | 模组包含哪些物品、哪些 bundle 随包附带 |
| `converter/build_pvs27.py`、`converter/build_utc.py` | 0.2.0 及以前玩家用的生成脚本（0.2.1 起不再随模组发布），由 `converter/make_scripts.py` 从 `converter/parts/` 生成 |
| `converter/make_templates.py` | 从作者构建的 bundle 生成不含模型的模板 |
| `converter/templates/` | 模板 |
| `make_release.py` | 打包发布文件 |
| `common/game_refs.py` | 游戏共享着色器和环境贴图的引用 |

作者的完整构建需要 Unity 2022.3.43f1、Python（`UnityPy`、`numpy`、`Pillow`）、.NET SDK 和 Roslyn 编译器；脚本里的路径按作者自己的目录写死（游戏在 `D:/games/SPT-4.1.6`，Unity 在 `D:/Unity 2022.3.43f1`）。

1. 模型解压到 `clipons/src/<pvs27|pvs30|utc>`（路径见 `clipons/items.py`），运行 `clipons/prepare.py`。
2. 在 Unity 里执行 `ClipOnBuilder.Build`，再运行 `clipons/finalize_clipons.py`。
3. 物品数据：`clipons/make_catalogs.py`。
4. 编译：`pvs22/build_client.sh`；`pvs22/ServerSource/build.sh`。
5. 发布包：`python make_release.py`。
6. 自己测试时，关闭服务端和游戏后运行 `clipons/install.py`。

## 授权

本仓库的代码和脚本保留所有权利（All rights reserved）。
