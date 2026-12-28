# WotR Service Bar 开发指南

[返回首页](../README.md) · [示例代码](../examples/Workshop.cs) · [组件实现](../src/NativeUI.cs)

独立 UMM 框架。PC 服务菜单按 MOD 分组。面向两类接入方，已有窗口可以保留原始选择实体和生命周期，新页面可直接使用框架提供的容器和控件。

## 新页面

1. 在自己的 UMM 清单 Requirements 中加入 WotRServiceBar，编译时引用 WotRServiceBar.dll，设置 Private=false。发布时让玩家单独安装框架，不要在自己的包中内嵌第二份 DLL。
2. 在 Unity 主线程、首次打开服务菜单前调用一次注册方法。完整示例见 examples/Workshop.cs。示例工程是接入示范库，默认不注册进正式包。
3. key 采用稳定的 mod.page 格式。标题回调在菜单绑定时执行，可从当前语言表读取。order 越小越靠前，用户排序优先。emblem 参数保留以兼容既有程序集，框架不调用它。

```csharp
using WotRServiceBar;

ServiceBar.Register("myMod.tools", () => "工具", page =>
{
    var text = page.UI.Text(page.Root, "");
    page.Refresh = () => text.text = page.Unit?.CharacterName ?? "未选择角色";
    page.Closed = () => { /* 停止本页订阅 */ };
}, order: 80);
```

首次选择才构建页面。同一次打开服务菜单期间切换子页会保留页面，重新进入或更换队友时调用 Refresh。切出时调用 Closed，整个菜单关闭时销毁页面。若在 Refresh 中建立订阅，需要自行保证幂等并在 Closed 中释放。若保留了当前 ServiceWindowsVM，可调用 ServiceBar.Open("myMod.tools", windows) 直达注册的新页面。原有 MOD 的快捷键仍由原作者管理。没有全局按键轮询或强制改键。

## 通用组件

| API | 用途 |
| --- | --- |
| NativeUI.Box / Place / Paint | 创建和定位 RectTransform，复用 Image 的精灵和材质 |
| page.UI.Text / ActionButton | 当前菜单的 TMP 字体，常规字重，游戏按钮贴图和 UGUI 点击回调 |
| page.UI.Columns / Tabs | 三栏、分隔线、分类选择 |
| page.UI.List / NativeUI.Row | 裁剪、滚动、按内容高度排版 |
| page.UI.Search / Stepper / Confirm | 输入变化回调、整数上下限、确认遮罩 |

控件默认铺满父容器，用 Place 指定锚点和内边距。原生页签保留 OwlcatMultiButton 和原生 ViewModel。普通操作按钮复用可用的游戏贴图，缺失时使用深色底。正文沿用当前场景的 TMP 字体资源，不打包外部字体。运行包不分发游戏资源。

## 可选接入

机械飞升 0.6.2 通过 UMM 获取已启用的框架程序集，再反射调用以下方法。提供方只引用游戏与系统类型，便于在未安装框架时独立工作。

```csharp
public static Action RegisterHosted(string key, Func<string> title, Func<bool> enabled,
    Action<RectTransform> refresh, Action<RectTransform> close, int order, Func<Sprite> emblem)
```

在首次服务菜单创建前或 CreateEntities 前置补丁中调用一次。成功时返回用于道具直达的委托，提供方应停用自己的菜单注册。框架不存在、尚未就绪或接口不可用时，提供方可走独立模式。refresh 在进入和切换队员时调用，使用传入的根节点按需创建页面。close 在离开时负责清理。不要为同一个页面同时订阅队友切换。

dce.mech 沿用旧的排序键，注册成功时替换框架内置的 DCE 0.6.1 适配项。重复注册会抛出 ArgumentException。框架的 LoadAfter 允许先加载机械飞升，再在首个菜单创建时完成注册。

## 已有服务窗口

```csharp
ServiceBar.RegisterExisting("other.tools", 83, "OtherToolsTab", "OtherToolsPage", order: 60);
```

示例编号只是占位值，接入前自行检查冲突。要求提供方已将对应的窗口类型和按钮注册给游戏选择器。按钮位于 ServiceWindowMenuPCView/Top 下，内容为 Background/Windows 下的独立节点。框架仅在按钮名、绑定类型及页面节点匹配时收纳。已有页面仍由原 MOD 负责开关、切换角色与存档。原按钮留在原位并隐藏。第二排克隆 Inventory 并绑定同一实体，解绑时清理克隆并恢复可见性和上边距。

| 提供方 | 类型 | 按钮 | 页面 |
| --- | --- | --- | --- |
| CotW fix3-ui（无旧版 DCE 占位时） | 51 | Spheres | CotW_SpheresServicePage |
| CotW fix4-ui | 52 | Spheres | CotW_SpheresServicePage |
| DCE 0.6.1 | 51 | DCE_MechAugmentTab | DCE_MechAugmentWindowPCView |
| VA2 兼容入口 | 50 | Map(Clone) | 保留 VA2 编辑器 |

以上已内置，请勿重复注册。框架新页面共用一个内容宿主，每个页面有自己的原版选择器条目。会话内编号从 12000 分配，每次创建菜单都检查已占用编号，冲突时重新分配并按页面键解析直达请求。不要将会话编号写入存档。对接第三方自定义窗口时仍需协调编号。

## 离线构建和验证

使用 .NET 9 SDK 和 .NET Framework 4.8.1 引用程序集。将 WOTR_GAME_PATH 指向游戏根目录。项目仅引用 Wrath_Data/Managed 和其中的 UnityModManager，不包含部署步骤。

```powershell
dotnet build ./examples/Workshop.csproj -c Release
python ./pack.py ./dist
dotnet build ./tests/Smoke.csproj
dotnet ./tests/bin/Debug/net9.0/Smoke.dll $env:WOTR_GAME_PATH "$pwd/bin/Release/net481/WotRServiceBar.dll"
```

可在最后一条命令后依次追加从包内提取的 DCE.dll、CallOfTheWild.Wrath.Prototype.dll 和 examples/bin/Release/net481/Workshop.dll 的绝对路径做集成契约检查。再追加 VisualAdjustments2.dll 的绝对路径可核对 VA2 字段。测试验证 Harmony 目标签名、原版单选组、布局、注册与设置迁移，不调用游戏入口。实际布局、第三方补丁执行顺序及引擎内输入仍需玩家验收。
