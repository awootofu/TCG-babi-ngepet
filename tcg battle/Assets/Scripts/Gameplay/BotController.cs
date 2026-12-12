using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TcgBattle.Data;

namespace TcgBattle.Gameplay
{
    public class BotController : MonoBehaviour
    {
        private BattleManager battle;

        [Header("Bot pacing (seconds)")]
        public float actionDelay = 0.7f;
        public bool IsPaused { get; set; }

        public void Bind(BattleManager manager)
        {
            battle = manager;
            IsPaused = false;
        }

        public IEnumerator RunBotTurn()
        {
            var match = battle;
            if (match == null || match.Phase != Phase.BotTurn)
                yield break;
            int turn = match.TurnNumber;
            yield return WaitForAction();

            foreach (var card in new List<CardInstance>(match.Bot.Hand))
            {
                if (!StillPlaying(match, turn))
                    yield break;
                if (BattleRules.IsEvolutionOnly(card) && match.BotEvolve(card))
                    yield return WaitForAction();
            }

            foreach (var card in new List<CardInstance>(match.Bot.Hand))
            {
                if (!StillPlaying(match, turn))
                    yield break;
                if (BattleRules.CanEnterActiveDirectly(card) && match.BotPlayToBench(card))
                    yield return WaitForAction();
            }

            foreach (var card in new List<CardInstance>(match.Bot.Hand))
            {
                if (!StillPlaying(match, turn))
                    yield break;
                if (!BattleManager.IsOneShotSupport(card))
                    continue;
                var effect = card.Support.effect;
                bool targetPresent = effect == SupportEffect.KucingLiarSingleShot
                    && BattleManager.BenchContainsMbokSumi(match.Player);
                bool purnamaReady = effect == SupportEffect.PurnamaJumatLegiSingleShot
                    && match.Player.Active?.CardId == BattleRules.BabiNgepetId && match.CanBotAttack();
                if ((targetPresent || purnamaReady) && match.BotPlayToBench(card))
                    yield return WaitForAction();
            }

            if (!StillPlaying(match, turn))
                yield break;
            if (match.CanBotRetreat() && match.Bot.Active.CurrentHp <= match.Bot.Active.MaxHp * 0.35f
                && match.Bot.Bench[0].CurrentHp > match.Bot.Active.CurrentHp)
                match.BotRetreat();

            if (!match.BotAttack())
                match.EndBotTurn();
        }

        private IEnumerator WaitForAction()
        {
            yield return new WaitForSecondsRealtime(actionDelay);
            while (IsPaused)
                yield return null;
        }

        private bool StillPlaying(BattleManager match, int turn)
            => match == battle && match.Phase == Phase.BotTurn && match.TurnNumber == turn;
    }
}
