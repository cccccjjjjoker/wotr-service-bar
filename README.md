# WotR Service Bar · 扩展菜单栏

简体中文 | [English](README_EN.md)

[更新日志](CHANGELOG.md) · [开发者接入指南](docs/development.md) · [反馈问题](https://github.com/cccccjjjjoker/wotr-service-bar/issues)

**WotR Service Bar** 是《开拓者：正义之怒》PC 版的菜单扩展框架。它将接入的 MOD 入口集中到第二行，保留原版菜单和关闭按钮的位置。每个 MOD 使用一个独立标签，子页面在各自的界面内切换。

框架提供页面注册接口和通用 UI 组件。开发者可以接入已有窗口，也可以使用游戏的字体和按钮样式创建新页面。

![两行菜单布局示意。上排保留原版菜单，下排显示外观调整、魔域和义体改造。](docs/menu.svg)

*布局示意图，演示同时启用三个 MOD 时的菜单层级。实际按钮和字体从游戏界面读取。*

> [!IMPORTANT]
> **v0.3.2 为 PC 鼠标键盘界面原生双层菜单更新版（基于已实机验证的 v0.3.1，优化了选框层级、斜翼收边与文字垂直居中）。** 本包只含框架。需要至少一个支持的页面才会出现第二行，只接入 VA2 时也会出现。

## 如何安装

**前置要求**为 [Unity Mod Manager (UMM)](https://www.nexusmods.com/site/mods/21) 0.27.14 或更高版本，使用 PC 鼠标键盘界面。

1. 退出游戏，前往 [Releases](https://github.com/cccccjjjjoker/wotr-service-bar/releases/latest) 下载 [WotRServiceBar-0.3.2.zip](https://github.com/cccccjjjjoker/wotr-service-bar/releases/download/v0.3.2/WotRServiceBar-0.3.2.zip)。
2. 将 ZIP 拖入 UMM 的 Mods 页签。手动安装时，确保 `Mods/WotRServiceBar/` 下直接放着 `Info.json` 和 `WotRServiceBar.dll`。
3. 启用下表中的机械飞升、魔域或 VA2，或其他已接入框架的 MOD。重启游戏后按 `Ctrl + F10` 确认框架已启用，打开物品栏查看第二行。

## 哪些 MOD 能用

| 模组 | 核对版本 | 入口与注意事项 |
| --- | --- | --- |
| [机械飞升](https://github.com/cccccjjjjoker/wotr-mechanical-augmentation-ascension) | DCE 0.6.2 | 在 DCE 设置中开启机械飞升和服务页签，点击「义体改造」进入。 |
| [魔域](https://github.com/sxl1216/CotW-Wrath) | CotW 0.14.106 · d557e23 **fix4-ui** | 保留默认 P 键和法术书入口。仍由 CotW 判断当前角色能否使用。 |
| [Visual Adjustments 2](https://github.com/BarleyFlour/VisualAdjustments2) | 1.2.11.3 | 可选兼容。第二行出现时一并收纳外观入口。进入编辑器后，这一行交给 VA2 的子菜单，点第二排 × 返回上次原版页，点第一排 × 关闭整个窗口。 |

**机械飞升 0.6.2 可独立使用。** 启用本框架后，义体改造由框架统一管理。已经安装魔域的玩家无需更换魔域。本轮离线检查覆盖使用 51 的 fix3-ui 和使用 52 的 fix4-ui。若仍使用机械飞升 0.6.1 与旧魔域，请先升级机械飞升。

## 菜单设置

打开一次服务窗口后，按 **Ctrl + F10**，展开 **WotR Service Bar**。可设布局、高度、居中基准、排序、别名或单独隐藏。点击「应用并保存」刷新。隐藏只影响入口，原模组的直达功能保留。

默认一至三项时居中悬挂，四项起全宽均分。高度默认为第一排可见横梁高度的 92%，可在 85% 至 100% 间调整。入口过多时用箭头翻页。偏好写入 `Settings.xml`，旧排序自动沿用。

<details>
<summary>没看到第二行、出现重叠或想恢复原布局？</summary>

先检查接入版本和服务页签是否启用，再查看 UMM 日志中是否出现 `WotRServiceBar`。大地图没有本地地图按钮，属于正常情况。

如要[反馈问题](https://github.com/cccccjjjjoker/wotr-service-bar/issues)，请附上 MOD 版本、地图类型、分辨率、UI 缩放、完整界面截图及相关日志片段。发出前请隐去个人路径等隐私信息。

恢复原布局时，先确认没有其他 MOD 强制依赖本框架，再退出游戏并移走 `Mods/WotRServiceBar/`，保留原 MOD 及其配置，重启即可。

</details>

## 高级配置与开发

已有服务窗口可以通过 `RegisterExisting` 接入。新页面可以直接注册，框架提供三栏布局、分类标签、滚动列表、搜索框、数量调节和确认弹窗。

```csharp
using WotRServiceBar;

ServiceBar.Register("myMod.workshop", () => "装备工坊", page =>
{
    var columns = page.UI.Columns(page.Root);
    page.UI.Text(columns[0], "装备分类");
    page.UI.Text(columns[1], "可用装备");
    page.UI.Text(columns[2], "装备详情");
});
```

[开发者接入指南](docs/development.md) · [工坊示例](examples/Workshop.cs) · [通用组件源码](src/NativeUI.cs) · [实机复测清单](使用说明.md)

<details>
<summary>本地构建与离线检查</summary>

准备 .NET 9 SDK、.NET Framework 4.8.1 引用程序集和 Python 3。将 `WOTR_GAME_PATH` 指向已安装 UMM 的游戏根目录，在项目根目录运行以下命令。

```powershell
dotnet build ./examples/Workshop.csproj -c Release
python ./pack.py ./dist
```

输出位于 `dist/`，构建过程不会向游戏目录写入文件。离线检查命令见[开发文档](docs/development.md#离线构建和验证)。

</details>
