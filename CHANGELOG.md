# 更新日志 · Changelog

## v0.3.2　第二排层级、斜翼收边与文字居中优化

- 第二排覆盖第一排向下越界的选中装饰，保留原生 Canvas 排序和两排独立的点击区域。
- 居中悬挂改用原版桌面纹理绘制斜翼、金属描边与内收投影。全宽与 VA2 子栏保留原版矩形护角。
- 普通页签、翻页箭头与 VA2 子栏按皮革内框对齐字形和悬停光效，解绑时恢复 VA2 布局。

## v0.3.1　原生双层菜单与 VA2 退出适配

- 按第一排可见横梁计算行高，默认 48.99 个 UI 单位，底框、按钮与 VA2 共用相同的上下边界，居中分隔线，并将两排重叠处的点击热区交给第二排。
- 关闭窗口时恢复 VA2 子栏原始可见性；VA2 适配器不存在或编辑器未绑定（如选中宠物）时保留模组入口。
- 清除翻页箭头继承的选中图层，补充标签与按钮组件缺失时的备用控件。
- 已完成实机验证（含居中悬挂、选中态互斥与 VA2 子栏接管/下排 × 返回）。

## 0.3.0　原生双层菜单测试版

- 从原版 Top 与 Inventory 生成第二排。默认一至三项居中悬挂，四项起全宽均分，空间不足时翻页。
- 移除旧通栏、徽记和行内设置，布局、高度、对齐、别名、隐藏和排序统一由 UMM 管理。沿用旧版排序键。
- VA2 可单独接入。子栏原位替换模组列表，右侧 × 返回上次原版页签。
- 保留四个公开入口和原页面组件接口。已做离线验证，尚待游戏内验收。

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
