第一关背景视差与房屋变化 — 2026-10-22

场景：Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity
背景根：_MirrorWorld/_ChildTown_Level01/_SunnyPass/_BackgroundParallax
重建入口仍为 ChildTownSunnyPass.Apply（会调用 ChildTownBackgroundPass.Build）。

完成内容
- 5个独立视差层：远山、远处住宅、后街房屋、云层、太阳。
- 镜头每向右移动10m，远山在屏幕内相对移动1.5m、远处房屋4m、后街房屋6.8m；玩法地形保持正常10m滚动。
- 27栋背景建筑采用8种原生资产轮廓，混合单层住宅、带车库住宅、高低翼双层住宅、独立车库、花园小棚、两种商铺。另将左延伸街区房屋换成带车库款式。
- 背景建筑按高度与宽度限制缩放，保留轮廓比例；不同配色和远近雾化用于区分深度。
- 云在视差父组的局部坐标漂移与循环，避免父组跟随镜头造成云循环相位累积。
- 地形、道路水平面、砖墙、空气墙、玩家、门和开关位置保持不变；新背景没有Collider。

验证
- Runtime_Checks.txt：自动LateUpdate位置误差0，前景保持静止；左侧到学校再返回无累积偏移；房间与镜中相机同步。
- 云的实际时间位移匹配速度；局部循环检查通过。
- Current/Saved保护检查通过：原玩法、房间、相机镜头及光照参数保留。
- 没有把完整解谜流程作为本轮验证范围。

查看效果
- Parallax_Preview.gif：Unity渲染的镜头横移预览，24个位置往返播放，用于观察视差；不是玩家连续行走录屏。
- Town_Parallax_Overview.png：6个区域的最新截图拼图。
- 01_Left.png至06_School.png：单区域原始截图。
- Before_Parallax.unity.txt：本轮前的场景备份。

调节：在上述背景根下各层的ChildTownParallaxLayer组件中修改followFactor。X越接近1，该层在屏幕上滚动越慢；镜头参考点固定，不随启停或镜子切换重新捕获。
