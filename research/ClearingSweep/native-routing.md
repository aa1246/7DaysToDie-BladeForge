# 开山刀：原版主击和擦击入口（V3.5.0 PC）

[Windows Actions 49707018116](https://github.com/aa1246/7DaysToDie-BladeForge/actions/runs/49707018116) 在锁定 Steam build 27247313 验证：

| 动作入口 | 调用 | 标记 |
|---|---|---|
| ItemActionDynamicMelee.GrazeCast（偏移 205） | ItemActionDynamic.hitTarget | _isGrazingHit=true |
| ItemActionDynamicMelee.Raycast（偏移 378） | ItemActionDynamic.hitTarget | _isGrazingHit=false |
| ItemActionDynamic.hitTarget（偏移 1267） | ItemActionAttack.Hit | 进入原版攻击处理 |

这两条是不同的原版调用点，不是一个命中事件拆成两次。OnHoldingUpdate 的偏移 381 会进入 GrazeCast，但这些证据不能断言同一挥砍跨帧的实际先后，也不能保证筛掉次目标时原版尚未发出相关流血事件。现阶段不挂钩、不以普通主击取代擦击；重跑的 2,464 个规则组合不能代替游戏实测。

隔离测试要观察同一挥砍的两条入口与事件，包括先擦后主、只擦不主、同目标擦后主、第二目标被墙挡、次目标原版没有损伤。身份、先后及副作用未验证之前不启用。不发安装包。
