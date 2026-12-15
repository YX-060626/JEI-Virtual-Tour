# JEI: After Hours 设计与验证

项目从现有 JEI 虚拟导览场景改造，课程主题为 Thematic Project 16。游戏入口为 Unity 6000.3.27f2 的 `Assets/Scenes/JEI_Floor_Structure.unity`。

## 建筑设计

正立面以湖北大学武汉校区照片为依据。两侧为红砖孔洞式翼墙，浅灰板材入口在建筑中轴线上，深色玻璃和窗框连接各层。屋顶使用带出檐和立缝的深青蓝低坡屋面，檐下保留深色连续窗带。侧后立面、屋面剖面和精确尺寸属于近似设计。详见[建筑参考与来源](../BuildingReferences/README.md)。

第六层在原楼板、楼梯开口与电梯停靠点上改为封闭的档案阁楼。顶层灯具采用暖色无阴影照明，书架、文件柜、书本、纸箱、阅读桌与遮布旧家具塑造封存空间。档案室和夜间光照是艺术化设计。六层总览隐藏独立的屋顶网格，进入步行模式恢复屋面。

## 校园、侧门和楼梯

游戏校园地面延伸至四周围墙外。约 2.7 米高的围墙由红砖矮墙和立柱、黑色金属竖栏组成，四边和转角均设有连续碰撞。主入口轴线上另有一座校园大门，初始上锁，`JEICampusGate.Unlock()` 和 `TryOpen()` 留给后续剧情。灰色铺装连接主入口和四个侧门，外侧空地布置草坪、树木、路灯、长椅和垃圾桶。校园围合和景观按游戏通行需要设计。

东、西两侧共四个既有门洞各安装一扇向外开启的黑框玻璃门。每扇门有一整块浅蓝灰透明玻璃、双侧竖拉手和铰链，沿用 F 键交互和阻挡检测。门外短坡道衔接室内地坪和校园步道。

东西两座楼梯的 12 组折返梯共 24 段梯跑统一使用暖灰水磨石（`#B8B4AA`）、中灰立面（`#96938C`）和 42 毫米宽的深灰防滑条（`#454545`）。细颗粒纹理按实际米制坐标平铺。楼梯间暖白墙面（`#E3DFD6`）搭配深灰踢脚线，玻璃、胡桃木扶手、哑光黑栏杆和原有通行碰撞继续使用。六层档案室入口附近的平台采用水磨石，周边原有木地板保留。

## 菜单和后续扩展

主菜单以独立的动态相机拍摄实际场景。外观夜景使用场景已有的主光、色彩与薄雾设置，开始探索后还原导览光照。Development Team 展示六人分工，可点击姓名或用左右方向键翻页。How to Play 使用独立页面。按 Esc 暂停后，Restart Game 重新载入并开始一次探索，Quit Game 载入空白探索状态并显示主菜单。

UI 在 1600 × 900 的排版坐标系内通过 Canvas Scaler 等比缩放。1080p、2K 和 4K 的 16:9 游戏画面使用相同的相对布局。Shift 和 V 切换状态约 1.4 秒后淡出。

`JEITourHUD.TryBeginTour(TourMode)` 是未来模式选择入口。当前可开始 Free Exploration。Story Mode 保留枚举值供扩展。档案室下的定位点标记了房间介绍、档案阅读、线索、灯光切换、环境音和最终谜题位置。手电筒可在后续模式中挂接到现有角色的视角锚点。定位点属于预留设计，暂未绑定剧情。

## 生成与检查

在现有六层场景的 Edit Mode 使用 **Tools → JEI → After Hours → Apply Building and Campus**，生成并保存外立面、档案层、校园、侧门和楼梯饰面。对保有五层体育场前置结构的旧场景，**Add Sixth Floor Archive** 从楼板开始生成并接入同一份设计。

**Tools → JEI → After Hours → Apply Stair Finishes** 只更新楼梯饰面，核对原栏杆网格和碰撞体，再保存场景。

**Tools → JEI → After Hours → Verify and Capture Play Mode** 运行物理通行和菜单交互验证，输出到 `Documentation/AfterHours/Runtime`。

## Unity 实拍

| 内容 | 截图 |
| --- | --- |
| 外观 | [正面](Runtime/Front.png) · [侧面](Runtime/Side.png) · [建筑与校园总览](Runtime/Overview.png) · [屋顶](Runtime/Roof.png) |
| 通行与细节 | [校园大门](Runtime/Campus_Gate.png) · [单扇玻璃侧门](Runtime/Side_Glass_Door.png) · [胡桃木扶手和铁栏杆](Runtime/Walnut_Stairs.png) · [六楼档案室](Runtime/Attic_Archive.png) |
| 楼梯饰面 | [踏步与防滑条近景](Runtime/Stair_Treads_Closeup.png) · [楼梯间全景](Runtime/Stairwell_Overview.png) · [低照度材质检查](Runtime/Stair_Treads_Low_Light.png) |
| 游戏界面 | [主菜单](Runtime/Main_Menu.png) · [暂停菜单](Runtime/Pause_Menu.png) |

[Play Mode 验证报告](Runtime/Verification.txt)

## 修改文件

| 项目部分 | 文件 |
| --- | --- |
| 六层主场景 | `Assets/Scenes/JEI_Floor_Structure.unity` |
| 生成、更新和检查 | `Assets/Editor/JEIAfterHoursBuild.cs`、`JEIAfterHoursVerification.cs`、`JEIStructureBlockout.cs`、`JEIRoofGardenExpansion.cs`、`JEISportsHallPolish.cs`、`JEIRoofAndTour.cs` |
| 建筑及校园生成模块 | `Assets/Editor/JEIAfterHoursExterior.cs`、`JEIAfterHoursAttic.cs`、`JEIAfterHoursCampus.cs`、`JEIAfterHoursSideDoors.cs`、`JEIAfterHoursStairs.cs` |
| 楼梯饰面 | `Assets/Editor/JEIAfterHoursStairFinishes.cs`、`JEIAfterHoursStairWalls.cs`、`JEIAfterHoursStairFinishBuild.cs`、`JEIAfterHoursStairPreview.cs`、`Assets/JEI_AfterHours/Stairs/` |
| 游戏菜单及门禁 | `Assets/Scripts/JEITourHUD.cs`、`JEIAfterHoursMenuCamera.cs`、`JEIStructureView.cs`、`JEITourController.cs`、`JEICampusGate.cs` |
| 美术资源 | `Assets/JEI_AfterHours/`、`Assets/JEI_Fitout/SportsOptimized_AfterHours_*.asset`、`Assets/Resources/AfterHours/` |
| 产品名称和说明 | `ProjectSettings/ProjectSettings.asset`、`README.md`、`Documentation/AfterHours/`、`Documentation/BuildingReferences/` |
