namespace AutoEverything.Core
{
    /// <summary>
    /// 玩家侧战斗信号判定纯逻辑（ADR 0002 D1）。
    /// 与 <c>ContextDetector.GetContext</c> 的狩猎优先口径一致：
    /// 已征召，或正在执行「非狩猎的 alwaysShowWeapon Job」才算战斗；
    /// 原版 Hunt / PredatorHunt 的 JobDef 也带 alwaysShowWeapon=true，但属于狩猎而非战斗。
    /// </summary>
    public static class CombatSignalRules
    {
        public static bool IsCombatJob(bool alwaysShowWeapon, bool isHuntingJob, bool drafted)
        {
            return drafted || (alwaysShowWeapon && !isHuntingJob);
        }
    }
}