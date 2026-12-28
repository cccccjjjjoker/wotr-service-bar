# 更新日志 · Changelog

## 0.2.0　可选页面接入测试版

- 支持机械飞升 0.6.2 通过 RegisterHosted 注册，替换旧适配入口。支持按菜单避让已占用编号，保留原排序键。
- 识别旧版魔域和 fix4 的不同编号，统一处理页面关闭、切换队友和内容区留白。单个页面出错时可切换其他页面。
- 仅离线验证，未在游戏中安装或运行。

## v0.1.0 · 模组菜单，另开一排

**首个公开测试版，适用于 PC 鼠标键盘界面。** 下载 [WotRServiceBar-0.1.0.zip](https://github.com/cccccjjjjoker/wotr-service-bar/releases/download/v0.1.0/WotRServiceBar-0.1.0.zip)，用 Unity Mod Manager 0.27.14 或更高版本安装。框架不含其他 MOD。

- 保留原版首行，将支持的 MOD 入口放在第二行。支持调整顺序、隐藏徽记和分页。
- 内置机械飞升 0.6.1 和魔域 0.14.106 d557e23 fix4-ui 的适配。使用这两个 MOD 时请核对魔域修订版，旧版窗口编号可能冲突。
- 已有第二行时可收纳 Visual Adjustments 2 的入口。仅安装框架或仅搭配 VA2 时不会显示第二行。
- 为开发者提供新页面注册、已有窗口接入、原版字体和通用组件。[查看工坊示例](https://github.com/cccccjjjjoker/wotr-service-bar/blob/v0.1.0/examples/Workshop.cs)

**测试范围**　已完成离线编译、207 项路由及布局断言、补丁目标签名与两个发布包的接口核对。Unity 内的实际挂载、渲染、输入和跨 MOD 切换仍待实机验证。[反馈问题](https://github.com/cccccjjjjoker/wotr-service-bar/issues)

---

**First public prerelease for the PC mouse and keyboard UI.** Install the versioned ZIP with Unity Mod Manager. Enable a supported provider to see the second row. Offline checks passed. In-game behavior still needs testing. [English instructions](https://github.com/cccccjjjjoker/wotr-service-bar/blob/v0.1.0/README_EN.md)
