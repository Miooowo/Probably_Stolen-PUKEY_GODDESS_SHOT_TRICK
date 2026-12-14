# 周六来客开发记录

2026-12-14 · Probably Stolen 1.0.1.5 · SaturdayTrick 1.6.1

Afterglow 避开原生 CloseTopmostEscapeTarget 遍历的纸张窗口层。SoulInput 在 Esc、返回键、暂停和设置期间阻止灵魂交互并放行背包射线，原生 ResolveEscape 负责菜单。实机回归需分别在灵魂悬浮、购买确认、购买成功和取消后按 Esc，并检查恢复后未买的灵魂仍可点选。

## 每周一场与胜利后的流程

- Duel.Next 只接受 Reveal。正式来访通过 visit.day 防重，首胜后 TableController.FirstLoss 的 017–024 逐条交给原生 Dialogue。CounterView 保留醉酒立绘直到道别结束。后续胜利用随机败北台词。
- 柜台通过 ModEntry.DefeatPortrait 读取 pixelDefeat 设置。默认使用 pgst_defeat_pixel 和点采样，关闭后使用 pgst_defeat 和双线性采样。任一贴图缺失时自动使用另一张。后屋单独使用像素 CG。
- SoulStore 在更新旧档 duel.guestStep 前读取累计胜场。souls.wins 从旧档位迁移后独立计数，开战前 6 胜进入剧情等级 3。souls.awardDay 保证一天只结算一批奖励。souls.rank0 至 rank21 存购买进度，临时效果在第一次正式倒酒时消耗。预演只读快照。
- Afterglow 在离店、读档和开门后恢复待领取奖励。只从玩家拥有的可见物品中选择，保存各槽的物品编号。ShopLayout 计算安全区，CounterInputFilter 拦截背包穿透。关门、读档、结局和卸载时释放对象。
- NightRoom 注册夜间地点。souls.room 记录超醉胜利日，souls.visited 记录进门日，souls.night 只在第一次正式完成剧情时写入。F9 只模拟后屋事件。原生夜间出行仍会记录当天外出。

## 后屋全屏剧情

- NightReel 保存七段手动剧情。前两句共用沙发，衣襟和牵手共用第三句，接着是拥抱或锁链、暗场和灵魂。只有 Step 能推进剧情。点击跳过停在灵魂台词，再推进一次结算。进门时锁定 nightChains 配置。NightScreen 仅用帧间隔处理淡入、箭头和灵魂浮动。游戏默认使用 Unity 旧输入系统。空格取 GetKeyDown，鼠标左键取 IPointerClickHandler。同帧只接受一次输入。Esc、暂停、设置、出行黑幕与恢复首帧不接收推进。
- 片尾确认调用 MapUIManager.ReturnNow 一次。原生系统先关闭地点面板，再回调 Leave，最后清空 Current 和恢复店铺。离开地点时销毁播放组件。正式剧情完成时写入 souls.memoDay 为次日。OnWakingUpLate 和 OnGameLoadedLate 仅在目标日创建笔记，等晨报及黑幕关闭后显示，确认后清除标记。预演只在内存中记录日期。读档、结局和卸载会清除播放状态。
- Textures/Items/pgst_night_01.png 至 pgst_night_05.png 依次为沙发、衣襟、牵手、拥抱和锁链。均为原图集 1672 × 941 PNG，使用游戏 Items 的点采样，保持宽高比。NightFrame 绘制 400 × 225 画框，中央 368 × 207 留给 CG。锁链缺图回退到拥抱，其余缺图回退到沙发或旧背景。

## 台词维护

FemmeLines.cs 集中存放 155 条静态对白。FemmeVoice.cs 按当场状态选择回应，另有一句按左、中、右填词的选杯对白。固定结局句在 ModEntry.Line。台词优先参考原作对话集的 001–031、169–201、202–401、402–518、578–587 和 663。按情景选用原句和改写句，保留柜台自己的语境。

每组对白用独立的洗牌顺序，换一轮时避开上次的末句。模组持有正式与预演两个实例。随机抽句不会消耗拼酒的随机序列。读取现有 visit.day 和 duel.guestStep 判断初遇、未赢过的回访和已经熟识的来客，不额外写入对话进度。重复杯位只在这次来访内记录。

1.3.1 已移除醉酒值下方的 CounterNote 提示条。CounterNotes.cs 保留供模拟柜台读取的结算信息。它们不进入梵的对白或对话历史。柜台说过的结局前台词与原生结局句分开。

## 构建和测试

将项目放在游戏根目录下的 `Modding/PUKEY_GODDESS_SHOT_TRICK`。以下命令在项目内运行。主项目面向 netstandard2.1，并引用本地游戏的 Managed 目录。离线测试使用 .NET 10 SDK。

```powershell
dotnet build .\Saturday.csproj -c Release
dotnet run --project .\Tests\Rules.csproj -c Release
dotnet run --project .\Tests\Counter\Counter.csproj -c Release
dotnet build .\Saturday.csproj -c Release -t:Install
```

退出游戏后再执行最后一行。它把 DLL、manifest、README、Textures 和 Sounds 复制到游戏 Mods 下的同名文件夹。源码升级请使用空的同名项目目录，避免旧版 TableLayout.cs 与 UnityTable.cs 残留。无需 Harmony 补丁。

## 游戏接入

- ModEntry 沿用原模组 ID、换酒费、奖金与 visit.day，duel.intro130 仅在正式提示确认后置位。按游戏日历 dayCounter % 7 等于 6 排队。在 OnArrival 记录正式来访，并用真实 StoreClient.mainDialogue 创建开场。日语环境显示「ファム・スール」，对白仍为中文。
- TableController 通过 Dialogue.AddChoice 设置原生选项。SelectChoice 会先调用操作，再取玩家回答，稍后跟随 nextDialogue。按这个次序更新页面，并通过当前页面和待播回答防止重复结算。对话中只占用叫号和关门两个计数锁。离场、关闭模组、关门和读档时释放。
- CounterView 在到达柜台后把托盘放在角色下方。酒具不是库存物品。三只酒杯使用和铃相同的物理拾取层，只有选项可用时才开放碰撞。点击直接调用原生 SelectChoice。光标悬停、揭杯、举杯与表情切换均由场景对象负责。
- DuelReadout 挂在游戏对话画布下。首次弹窗全屏拦截，柜台卡片按实际矩形拦截。CounterInputFilter 在背包窗口根节点过滤穿透的射线，离场时解除。OK 走原生首项。Jump 只读已结算的数值，分左右两栏延时跳动，显示超过阈值的部分。暂停菜单打开时隐藏读数并冻结动画。
- 原生 TriggerEnding 会先发出 OnGameOver，再显示结局面板。仅当 ID 匹配时，临时替换 GameOverUIManager.uiPanel 下 Art 的 overrideSprite。关闭面板时还原插画和比例设置。图片为 Textures/Items/pgst_perdition.png，保留原始比例和完整构图。原生标题、台词、按钮和统计逻辑保持不变。

## 验证范围

- 在本机游戏 1.0.1.5 上核对了柜台层次、对话选项、结局 Art 槽，以及对话与结算的调用顺序。主项目使用实际程序集编译，独立进程使用游戏自带清单解析器和模组扫描器检查 DLL。
- Rules 运行 10,000 次来访模拟，检查每次一场、同时达到上限、反复点击及不同帧间隔下的跳字与归零。SoulsTests 另查 10,000 次抽取、7,500 组布局与等级、超醉边界。
- Counter 用模拟的游戏接口运行正式的 ModEntry、TableController 和 Duel，覆盖 500 场对话、点击入口、暂停与恢复、预演、错误结局隔离和停用。测试替身只在测试项目中编译。
- Mechanics 在固定种子下另跑 10,000 次三杯发酒，覆盖 12 种酒、7 种赠牌、15 条梵诡，以及各条规则的定向测试。宿醉、诡计税和手牌数量使用模组单独设定。两套测试入口都会把错误写到标准错误并返回 1，便于定位失败原因。

## 新版维护

- Cellar 中的编号等于贴图文件的三位尾号。结算时按三瓶的编号比较，基础点数乘以倍率的分子，再做一次整数除法。换成酒杯后独立洗牌，只有查验或翻牌时允许读取杯内信息。
- FemmeRules 维护五级规则池、手牌和梵诡进度。DrawRule 只抽取提案，Reroll 先检查余额再返回唯一扣款，Accept 才改变酒单、醉酒度或手牌。每轮的醉酒度更新和结果判定在 Duel.Drink 内完成。
- ChallengePanel 负责首访提示、挑战加成、手牌和规则说明。原生选择项的首行临时下移，其余行由 DialogUIManager.ApplyBubbleScale 重新对齐。暂停、插入其他对话和离场时恢复。若以后改动面板高度，需同步核对与首行之间的间隔。
- 规则测试不启动游戏。柜台测试使用模拟类替代 Unity 与玩家存档，不验证具体像素和实际鼠标射线。

## 实机检查

1. 在营业时用已开放的 F9 开发菜单预演。检查换酒、暂停、三只杯子高亮、左右两栏跳字和离场后的铃。检查不同界面缩放下对话和数字的重叠情况。
2. 正式档每周六只来访一次。首胜看完八句，确认离店后有三枚灵魂。测试移动、出售附着物、空柜台、暂停、读档与购买。若出现兔子，碰触一次核对余额。下周六检查双方醉酒值归零及免费换酒恢复。
3. 只在允许结束的测试局检查玩家达到当前酒量上限时的专属插画与统计。进入本局总结后确认其他结局仍使用原图。
4. 在累计六胜的测试局中分别超出上限 9 和 10 点获胜。仅后者应出现房门。进入后屋，交替用左键和空格推进，核对字幕、长按、暂停和跳过。再开锁链分支检查牵手后的镜头。首次完成后确认色欲解锁，点 OK 后应返店且不显示笔记。睡觉后关闭次日晨报，再确认笔记。再次完成只在次日显示笔记。用 F9 在没有正式胜利的当晚复测并核对灵魂进度。
