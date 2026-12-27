# WotR Service Bar · 扩展菜单栏

简体中文 | [English](README_EN.md)

[![下载 v0.1.0 安装包](https://img.shields.io/badge/Download-v0.1.0-blue?style=for-the-badge)](https://github.com/cccccjjjjoker/wotr-service-bar/releases/download/v0.1.0/WotRServiceBar-0.1.0.zip) [![全部发布记录](https://img.shields.io/badge/GitHub-Releases-24292e?style=for-the-badge)](https://github.com/cccccjjjjoker/wotr-service-bar/releases)

[本版更新说明](https://github.com/cccccjjjjoker/wotr-service-bar/releases/tag/v0.1.0) · [更新日志](CHANGELOG.md) · [开发者接入指南](docs/development.md) · [反馈问题](https://github.com/cccccjjjjoker/wotr-service-bar/issues)

> **我他妈连世界之伤都能关上，怎么就关不掉一个物品栏？！**
>
> 外观调整往右挪一挪！魔域往左让一让！义体改造……等会儿，你怎么也叫魔域？
>
> 我的地图呢？我的关闭按钮呢？！
>
> **指挥官，第一排真的坐满了。**
>
> 那就给我开第二排啊！！！

---

**WotR Service Bar** 是《开拓者：正义之怒》PC 版的扩展菜单栏。打开物品栏或法术书，原版标签和关闭键留在第一行，接入的 MOD 在下方各占一个位置。点进「魔域」，再从里面切换总览、魔道源流和能力工作台。

![两行菜单布局示意。上排保留原版菜单，下排显示外观调整、魔域、义体改造和设置。](docs/menu.svg)

*布局示意图，演示同时启用三个 MOD 时的菜单层级。实际按钮和字体从游戏界面读取。*

> [!IMPORTANT]
> **v0.1.0 是首个预发布版，已完成离线检查，尚未实机验证。** 本包只含框架。需要至少一个支持的页面才会出现第二行，单装 VA2 也不会触发。

## 如何安装

**前置要求**为 [Unity Mod Manager (UMM)](https://www.nexusmods.com/site/mods/21) 0.27.14 或更高版本，使用 PC 鼠标键盘界面。

1. 退出游戏，下载 [WotRServiceBar-0.1.0.zip](https://github.com/cccccjjjjoker/wotr-service-bar/releases/download/v0.1.0/WotRServiceBar-0.1.0.zip)。请选带版本号的安装包，跳过 GitHub 自动生成的 Source code。
2. 将 ZIP 拖入 UMM 的 Mods 页签。手动安装时，确保 `Mods/WotRServiceBar/` 下直接放着 `Info.json` 和 `WotRServiceBar.dll`。
3. 启用下表中的机械飞升或魔域，或其他已接入框架的 MOD。重启游戏后按 `Ctrl + F10` 确认框架已启用，打开物品栏查看第二行。

## 哪些 MOD 能用

| 模组 | 核对版本 | 入口与注意事项 |
| --- | --- | --- |
| [机械飞升](https://github.com/cccccjjjjoker/wotr-mechanical-augmentation-ascension) | DCE 0.6.1 | 在 DCE 设置中开启机械飞升和服务页签，点击「义体改造」进入。 |
| [魔域](https://github.com/sxl1216/CotW-Wrath) | CotW 0.14.106 · d557e23 **fix4-ui** | 保留默认 P 键和法术书入口。仍由 CotW 判断当前角色能否使用。 |
| [Visual Adjustments 2](https://github.com/BarleyFlour/VisualAdjustments2) | 1.2.11.3 | 可选兼容。第二行出现时一并收纳外观入口。进入编辑器后，这一行交给 VA2 的子菜单，点上方原版标签可返回。 |

**同时使用魔域和机械飞升时，请核对魔域修订版。** 部分旧版魔域与机械飞升共用窗口编号 51，会导致两个页面重叠。fix4-ui 已将魔域改为 52。仅凭 `0.14.106` 无法区分修订版，移动菜单按钮也无法消除编号冲突。表中链接指向各项目主页，具体修订包请向对应发布者确认。

## 我的菜单我做主

- 点第二行右侧的**设置**，用「上移」「下移」调整顺序，把常用的入口放到前面。
- 可以隐藏徽记，只保留文字。宽度不足时会收起徽记，入口再多就用左右箭头翻页。
- 框架保留原按钮的高亮、可用条件和点击行为。排序和徽记偏好写入框架自己的 `Settings.xml`，不写入角色存档。

<details>
<summary>没看到第二行、出现重叠或想恢复原布局？</summary>

先检查接入版本和服务页签是否启用，再查看 UMM 日志中是否出现 `WotRServiceBar` 和 `Second row`。大地图没有本地地图按钮，属于正常情况。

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
