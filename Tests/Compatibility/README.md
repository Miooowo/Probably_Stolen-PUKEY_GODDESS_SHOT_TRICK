# 游戏版本兼容测试

在模组源码目录运行。需要 .NET 10 SDK、一份完整的测试模组目录，以及相应版本的游戏 Managed 目录。不要把游戏程序集放入模组包。

```powershell
dotnet run -c Release --project Tests/Compatibility -- "$managed15" "$candidate" absent
dotnet run -c Release --project Tests/Compatibility -- "$managed16" "$candidate" present
dotnet run -c Release --project Tests/Compatibility -- "$managed1022" "$candidate" present
dotnet run -c Release --project Tests/Counter -p:DefineConstants=LEGACY_MODHOOK%3BPGST_COUNTER_TEST
dotnet run -c Release --project Tests/Counter
dotnet run -c Release --project Tests/Rules.csproj
```

每次运行只载入一份游戏程序集。第一项要求游戏缺少保存前事件，第二、三项要求事件存在。把第一项的 `$candidate` 换成原故障模组目录，末尾参数改为 `repro`，仅在复现 `ModHook.add_OnGameSaving` 缺失异常时通过。

测试使用同一个候选 DLL，检查两轮订阅和清理、清单、两种来源的代码扫描、房间和酒吧注册、WebP 解码以及从小饮到第 7 轮 Overkill（240 → 1226 信用点） 的对决。扫描器在游戏外运行，显式提供游戏和 Unity 引用及 netstandard。对决使用种子 1046，普通难度，等级 12，六次胜利，灵魂 7、8、9 各一级，诅咒三级。

兼容检查还会核对酒精成瘾相关的本体接口，并从候选 DLL 执行双方同时醉倒的场景。玩家 25/25、梵 76/66 时，选酒获得 60 信用点，平局另获 404，重赛不重复结算。

这些测试不启动 Unity，也不读写玩家档案。实机还要在隔离档里核对地图入口、点击和暂停、结算后返回、出行次数、存档与再次载入。
