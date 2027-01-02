# v1.12.2 属性测试对照表

共 44 条属性，107,340 组输入。其中 100,000 组用于穷举磁带拾荒票号。旧版接口重复运行不重复计数。
每条测试失败时给出名称和 seed，按序从 0 开始。规则测试和模拟柜台测试分别在模组源码目录运行以下命令。

    dotnet run --project Tests/Rules.csproj -c Release
    dotnet run --project Tests/Counter -c Release

前两份 before 日志保留修复前的失败记录。installed.log 来自本地 Mods 实际 DLL。旧版 1.0.1.5 使用补齐的 Unity 依赖。测试未启动游戏，不覆盖实际渲染和存档读写。

| 属性 | 验证内容 | 输入数 |
| --- | --- | ---: |
| coin.ignore-global.water | 硬币换水不继承全局倍率，替换前的祝福清除 | 180 |
| coin.ignore-global.spirit | 硬币换生命之水不继承全局倍率，之后可单独祝福 | 180 |
| gate.no-key | 未领女神碎片时不会进入等级 4 | 180 |
| gate.no-banked-jumps | 迟领钥匙不会因累计胜场跳档 | 180 |
| rules.stage4-only.Blessing | 梵的祝福只在剧情等级 4 出现，重抽不重复 | 180 |
| rules.stage4-only.Astar | 阿斯塔龙舌兰只在剧情等级 4 且醉意足够时出现 | 180 |
| souls.lowest-upgrade | 优先提供最低阶七宗罪卡牌升级 | 180 |
| souls.temporary-limit | 长期奖励足够时每组三份最多一份一次性增益 | 180 |
| blessing.passives-before-comparison | 梵的祝福比较双方实际度数，计入每杯被动 | 180 |
| round.refresh-free-reroll | 每轮恢复免费更改次数 | 180 |
| round.pay-only-on-confirm | 确认酒单立即到账且只结算一次 | 180 |
| card.target-only-and-cap | 单杯祝福只影响目标杯，显示与结算一致，最高 99 | 180 |
| payout.overkill-and-multipliers | 超醉奖励和信用点倍率一起结算 | 180 |
| tie.fresh-rematch-same-buffs | 平局保留一次性增益，清空旧牌和醉意，免费重赛 | 180 |
| draw.gifts-and-sources | 双杯饮酒按酒种发专属牌，并保留来源 | 180 |
| draw.no-guest-or-terminal-gift | 梵喝的酒和结束对局的回合不发牌 | 180 |
| draw.pair-reweights-second | 双杯第二抽计入第一抽拿到的同名牌 | 180 |
| draw.dynamic-weights | 基础牌按手牌数量动态降权 | 180 |
| discard.only-overflow-and-pay-once | 仅超限时弃牌，每张 20 点 | 180 |
| passive.two-turns-and-discard.Liver | 恶魔之肝逐张计时两轮，弃掉立即失效 | 180 |
| passive.two-turns-and-discard.Drunk | 烂醉逐张计时两轮，弃掉立即失效 | 180 |
| cool.local-limit-only | 冷静按等级计算惩罚，不延续到下一局 | 180 |
| trait.capacity-and-fraction | 酒精成瘾酒量只加一次，经验小数保留 | 180 |
| tape.search-threshold | 磁带拾荒概率逐个票号核对 | 100000 |
| ui.escape-priority | ESC 和暂停菜单优先，关闭后恢复 | 100 |
| ui.portrait-fallback | 立绘偏好与资源缺失时的回退 | 8 |
| debug.overflow-closes-guide | F9 超限时关闭酒单，优先弃牌 | 180 |
| shop.mirror-single-purchase | 镜中交易自愿，单次扣费 | 180 |
| key.tie-rematch-no-carry | 平局前使用呕吐之吻不能跨场获得碎片 | 180 |
| tape.one-delivery-after-retry | 背包满后延迟补发首胜磁带，防止重复 | 32 |
| night.one-visit-and-memo | 每晚只进一次房间，次日笔记和色欲开放 | 180 |
| night.overkill-stage-boundary | 后屋入口受剧情等级、超醉和预演限制 | 180 |
| shop.reject-collect-once | 拒绝灵魂不收费，兔子只领一次 | 180 |
| shop.temporary-buff-consumed-once | 一次性增益不重复消耗，重赛保留 | 180 |
| debug.grant-is-local | F9 指定卡只在当前对局生效 | 180 |
| bar.acceleration-stops-before-choice | 连续加速不穿透到下一个选择 | 180 |
| bar.rack-never-follows-cups | 回看原始酒单不会跟随洗杯或换杯泄露位置 | 180 |
| bar.card-rank-vs-unlock | 恶魔的祝福显示解锁等级、醉酒度门槛或当前生效等级 | 180 |
| shop.key-same-duel | 持有呕吐之吻不等于使用，只有正式获胜才掉落碎片 | 180 |
| loss.candles-and-curse | 低等级无蜡烛，普通败北、休闲和三阶诅咒分支 | 180 |
| tie.no-restroom-no-spending | 平局不进洗手间，不耗蜡烛 | 180 |
| trait.native-relief | 饮酒缓解本体交易惩罚，不缩短已有缓解 | 180 |
| bar.guide-preserves-selection | 三语酒单靠左，洗杯后保留三杯且不可点，返回时保留目标、双喝选择和余额 | 180 |
| bar.hover-and-disabled | 悬停只有可用项变粉，其他保持灰色 | 180 |
