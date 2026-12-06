using HarmonyLib;
using System;

namespace DebugMod
{
    [HarmonyPatch]
    public class Patches
    {
        //No Decrease Stamina
        [HarmonyPatch(typeof(PlayerRunTimeData), "AddStamina")]
        [HarmonyPrefix]
        private static bool PatchAddStamina(PlayerRunTimeData __instance, float _value, bool _isKill = false)
        {
            if (_value < 0 && DebugMod.IsNoCostStaminaEnabled.Value)
                return false;

            return true;
        }

        //No Decrease Health
        [HarmonyPatch(typeof(PlayerRunTimeData), "AddPlayerHp")]
        [HarmonyPrefix]
        private static bool PatchAddPlayerHp(PlayerRunTimeData __instance, int _value)
        {
            if (_value < 0 && DebugMod.IsNoDecreaseHpEnabled.Value)
                return false;

            return true;
        }

        [HarmonyPatch(typeof(InGameEntity), "ChangeHealth", new Type[] { typeof(DamageReceiver) })]
        [HarmonyPrefix]
        private static bool PatchRequestDamage(InGameEntity __instance, ref DamageReceiver damageReceiver)
        {
            if (__instance is EnemyInGameEntity enemy)
            {
                // 避免血量顯示為負數
                float remainingHp = UnityEngine.Mathf.Max(0f, enemy.Health - damageReceiver.Result.Amount);

                // 更新 UI 資訊
                DebugInfoView.SetLastEnemyInfo(
                    $"<color=red>[Hit]</color> {enemy.name}\n" +
                    $"HP: {remainingHp:F0}/{enemy.MaximumHealth:F0} | Dmg: {damageReceiver.Result.Amount:F0}"
                );

                if (DebugMod.IsOHKEnabeld.Value)
                {
                    var playerEntity = Singleton<GameManager>.Instance?._playerStateMachine?.Entity;

                    if (playerEntity != null && damageReceiver.Sender.Source == playerEntity)
                    {
                        // 秒殺：直接設為最大血量
                        damageReceiver.Result.Amount = enemy.MaximumHealth;
                    }
                }
            }
            return true;
        }
    }
}