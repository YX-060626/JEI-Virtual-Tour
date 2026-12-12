# 角色、跑步和跳跃

在 `Assets/Scenes/JEI_Floor_Structure.unity` 中以第一人称移动。

- **WASD** 移动，鼠标控制观察方向。
- **Shift 按一下切换跑步，再按一下恢复步行**，左右 Shift 均可。步行 3.2 m/s、跑步 5.8 m/s，屏幕短暂显示 RUNNING 或 WALKING。
- **Space** 跳跃，高度约 0.9 m。着地时可以起跳，碰到天花板会停止上升。
- **Tab** 切换建筑总览，**Esc** 打开暂停菜单，**F1** 打开操作指南。

人物模型由项目内的关节模型和程序动画生成，可在 Unity 编辑器中预览。控制参数可在 `JEITourController` 组件中调整。

旧人偶保留为玩家下的 `Previous mannequin__inactive`，默认停用；新角色为 `Tour Avatar__articulated_student`。

`Verification.txt` 记录早期角色版本的 Unity 运行测试，PNG 为模型及姿态预览。
