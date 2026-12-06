using HarmonyLib;
using System;
using System.Collections;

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

        // OHK
        [HarmonyPatch(typeof(InGameEntity), "ChangeHealth", new Type[] { typeof(DamageReceiver) })]
        [HarmonyPrefix]
        private static bool PatchRequestDamage(InGameEntity __instance, ref DamageReceiver damageReceiver)
        {
            if (__instance is EnemyInGameEntity || __instance is BossInGameEntity)
            {
                float max = __instance.GetMaxHealth();
                float remainingHp = UnityEngine.Mathf.Max(0f, __instance.Health - damageReceiver.Result.Amount);

                DebugInfoView.SetLastEnemyInfo(
                    $"<color=red>[Hit]</color> {__instance.name}\n" +
                    $"HP: {remainingHp:F0}/{max:F0} | Dmg: {damageReceiver.Result.Amount:F0}");

                if (DebugMod.IsOHKEnabeld.Value)
                {
                    var playerEntity = Singleton<GameManager>.Instance?._playerStateMachine?.Entity;
                    if (playerEntity != null && damageReceiver.Sender.Source == playerEntity)
                    {
                        // 加上額外值,確保即使有 Defence 減免也能打光
                        damageReceiver.Result.Amount = max + 1f;
                    }
                }
            }
            return true;
        }

        // Skip Timeline 
        // Intro 
        [HarmonyPatch(typeof(TimelineModulePlayer), "Play")]
        [HarmonyPrefix]
        private static bool PatchTimelineModulePlayer(TimelineModulePlayer __instance)
        {
            if (!DebugMod.IsSkip.Value) return true;
            //DebugMod.Logger.LogInfo($"[DebugMod] 偵測到 Timeline: {__instance.gameObject.name}，準備處理...");

            // 2. 啟動協程（不論是不是 HUB 都進去，由協程內部判斷速度）
            __instance.StartCoroutine(AutoSkipRoutine(__instance));

            return true;
        }

        // --- Skip Timeline ---
        private static IEnumerator AutoSkipRoutine(TimelineModulePlayer player)
        {
            yield return null;
            if (player == null) yield break;

            string name = player.gameObject.name;

            // 特例排除
            if (name.Contains("CUTSCENE_Captain_Simple") || name.Contains("CUTSCENE_Captain_Finish"))
            {
                yield break;
            }

            if (player.CanSkip)
            {
                player.pressedSkip = true;
                player.keyHoldTimer = 2.0f;
            }
            else
            {
                player.SetPlaybackSpeed(100f);
            }
        }

        // Enemy Dialogue Skip

        private struct DialogueFlags
        {
            public bool StopOnComplete;
            public bool AllowFullTextSkip;
            public bool Changed;
        }

        [HarmonyPatch(typeof(DialogueClipBehaviour), "ProcessFrame")]
        [HarmonyPrefix]
        private static void PatchDialogueProcess(DialogueClipBehaviour __instance, out DialogueFlags __state)
        {
            __state = default;
            if (!DebugMod.IsSkip.Value) return;

            var data = __instance.DialogueData;
            if (data == null) return;

            __state = new DialogueFlags
            {
                StopOnComplete = data.StopOnComplete,
                AllowFullTextSkip = data.AllowFullTextSkip,
                Changed = true
            };

            data.StopOnComplete = false;
            data.AllowFullTextSkip = false;   // 兩個都 false，StopsAtEnd 才會是 false
        }

        [HarmonyPatch(typeof(DialogueClipBehaviour), "ProcessFrame")]
        [HarmonyPostfix]
        private static void PatchDialogueProcessPost(DialogueClipBehaviour __instance, DialogueFlags __state)
        {
            if (!__state.Changed) return;

            var data = __instance.DialogueData;
            if (data == null) return;

            data.StopOnComplete = __state.StopOnComplete;
            data.AllowFullTextSkip = __state.AllowFullTextSkip;
        }

        [HarmonyPatch(typeof(DialogueClipBehaviour), "OnInput")]
        [HarmonyPrefix]
        private static bool PatchDialogueInput(DialogueClipBehaviour __instance)
        {
            if (!DebugMod.IsSkip.Value) return true;

            var director = __instance.Director;
            if (director != null)
            {
                director.time = __instance.EndTime;
                director.Play();
            }

            Singleton<GameManager>.Instance?.DialogueManager?.EndDialogue(__instance);
            return false;
        }
    }
}