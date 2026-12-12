#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using TcgBattle.Data;
using TcgBattle.Gameplay;
using TcgBattle.UI;
using UnityEditor;
using UnityEngine;

namespace TcgBattle.EditorTools
{
    public static class BalanceTestRunner
    {
        private static readonly StringBuilder Report = new StringBuilder();
        private static int passed;
        private static int failed;

        [MenuItem("TCG Battle/Run Balance Tests")]
        public static void RunAll()
        {
            passed = failed = 0;
            Report.Clear();
            var db = AssetDatabase.LoadAssetAtPath<CardDatabase>("Assets/Resources/CardDatabase.asset");
            Check(db != null, "Database asset exists");
            if (db != null)
            {
                CheckData(db);
                CheckSetup(db, true);
                CheckSetup(db, false);
                CheckTurns(db);
                CheckEvolution(db);
                CheckItemsAndPassives(db);
                CheckAttackEffects(db);
                CheckKnockouts(db);
            }

            Report.AppendLine($"RESULT: {passed} passed, {failed} failed");
            string path = Path.Combine(Application.dataPath, "..", ".stage1-tests", "balance_results.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, Report.ToString());
            if (failed > 0)
                Debug.LogError(Report.ToString());
            else
                Debug.Log($"[BalanceTestRunner] {passed} passed. Report: {path}");
            if (Application.isBatchMode && failed > 0)
                EditorApplication.Exit(1);
        }

        private static void CheckData(CardDatabase db)
        {
            Check(CardDatabase.ValidateDeck(db.playerDeck, true) == null, "Dark deck has four of every card");
            Check(CardDatabase.ValidateDeck(db.botDeck, false) == null, "Fire deck has four of every card");
            CheckCard(db, "PK", 150, 20, 1, "Ingin Kaya");
            CheckCard(db, "BN", 200, 60, 1, "Mencuri Kekayaan");
            CheckCard(db, "SB", 300, 120, 2, "Membabi Buta", 40, "Mencuri Kekayaan");
            CheckCard(db, "WD", 200, 20, 1, "Pukul");
            CheckCard(db, "PO", 220, 45, 1, "Obor Api");
            CheckCard(db, "AW", 240, 60, 2, "Balas Dendam", 30, "Serang Balik");
            Check(db.GetSupportCard("MS").maxHp == 50, "Mbok Sumi has 50 HP");
            Check(db.GetSupportCard("TA").maxHp == 0, "Tumbal Anak is an item");
            Check(db.GetSupportCard("KL").effectValue == 30, "Kucing Liar hits for 30");
            Check(db.GetSupportCard("PJ").effectValue == 50, "Purnama adds 50");
            foreach (var card in db.battleCards)
                CheckTexture(card.artResource, 630, 880);
            foreach (var card in db.supportCards)
                CheckTexture(card.artResource, 630, 880);
            CheckTexture("Cards/Back Side", 630, 880);
            Check(ArtLibrary.GetElement(Element.Dark) != null && ArtLibrary.GetElement(Element.Fire) != null,
                "Both types of energy artwork load");
            Check(ArtLibrary.GetPlaymat("Desktop") != null && ArtLibrary.GetPlaymat("Tablet") != null
                && ArtLibrary.GetPlaymat("Phone") != null, "All three playmats load");
        }

        private static void CheckCard(CardDatabase db, string id, int hp, int damage, int cost, string skill,
            int alternateDamage = 0, string alternateSkill = null)
        {
            var card = db.GetBattleCard(id);
            Check(card != null && card.maxHp == hp && card.SkillName(0) == skill && card.SkillDamage(0) == damage
                && card.SkillCost(0) == cost, $"{id} HP and primary skill match the card face");
            Check(card != null && (alternateSkill == null ? !card.HasAttack(1)
                : card.HasAttack(1) && card.SkillName(1) == alternateSkill && card.SkillDamage(1) == alternateDamage
                && card.SkillCost(1) == 1), $"{id} alternate skill matches the card face");
        }

        private static void CheckTexture(string path, int width, int height)
        {
            var resource = Resources.Load<Texture2D>(path);
            Check(resource != null && resource.width == width && resource.height == height, "Artwork: " + path);
        }

        private static BattleManager Opening(CardDatabase db, bool playerFirst)
        {
            for (int attempt = 0; attempt < 64; attempt++)
            {
                var battle = new BattleManager(db);
                battle.StartBattle();
                if (battle.PlayerStartsFirst == playerFirst)
                    return battle;
            }
            throw new InvalidOperationException("Could not select the opening side.");
        }

        private static BattleManager Match(CardDatabase db)
        {
            var match = Opening(db, false);
            match.ConfirmStartingActive(match.Player.Hand.Find(BattleRules.CanEnterActiveDirectly));
            match.FinishSetup();
            match.EndBotTurn();
            match.Player.Active = Character(db, "PK");
            match.Bot.Active = Character(db, "WD");
            match.Player.Bench.Clear();
            match.Bot.Bench.Clear();
            match.Player.Hand.Clear();
            match.Bot.Hand.Clear();
            return match;
        }

        private static CardInstance Character(CardDatabase db, string id)
            => CardInstance.CreateBattle(db.GetBattleCard(id));

        private static CardInstance Support(CardDatabase db, string id)
            => CardInstance.CreateSupport(db.GetSupportCard(id));

        private static CardInstance AddToHand(PlayerState owner, CardInstance card)
        {
            owner.Hand.Add(card);
            return card;
        }

        private static void CheckSetup(CardDatabase db, bool playerFirst)
        {
            var match = Opening(db, playerFirst);
            Check(match.Player.Hand.Count == 5 && match.Player.Deck.Count == 15, "Player opens with 5 cards");
            Check(match.Bot.Hand.Count + match.Bot.Bench.Count == 4 && match.Bot.Deck.Count == 15,
                "Bot opens with 5 cards and places a Basic Active");
            Check(match.Bot.Active.FaceDown, "Opponent's setup is hidden");
            var starter = match.Player.Hand.Find(BattleRules.CanEnterActiveDirectly);
            var bench = AddToHand(match.Player, Support(db, "MS"));
            match.ConfirmStartingActive(starter);
            Check(match.Phase == Phase.Setup && starter.FaceDown, "Active is set face down during setup");
            Check(match.PlayCardFromHand(bench) && bench.FaceDown, "Setup allows a Basic on the Bench");
            Check(match.FinishSetup() && !starter.FaceDown && !match.Bot.Active.FaceDown && !bench.FaceDown,
                "Both sides reveal at the same time");
            var first = playerFirst ? match.Player : match.Bot;
            Check(first.Energy == 0 && first.Deck.Count == 15 && match.TurnNumber == 1,
                "Opening side skips draw and energy");
            first.Energy = 4;
            Check(playerFirst ? !match.Attack() : !match.BotAttack(), "Opening side cannot attack even with energy");
            if (playerFirst)
                match.EndPlayerTurn();
            else
                match.EndBotTurn();
            var second = playerFirst ? match.Bot : match.Player;
            Check(second.Energy == 1 && second.Deck.Count == 14, "Second side draws and gains energy normally");
        }

        private static void CheckTurns(CardDatabase db)
        {
            var match = Match(db);
            match.Player.Energy = 4;
            var previous = match.Player.Active;
            var firstBench = Support(db, "MS");
            var targetBench = Character(db, "BN");
            match.Player.Bench.Add(firstBench);
            match.Player.Bench.Add(targetBench);
            Check(match.RetreatTo(targetBench) && match.Player.Active == targetBench
                && match.Player.Bench[0] == firstBench && match.Player.Bench[1] == previous
                && match.Player.Energy == 4, "Retreat swaps the selected occupied slot for free");
            Check(!match.Retreat(), "Only one retreat per turn");
            Check(match.Attack() && match.Phase == Phase.BotTurn && match.Bot.Active.CurrentHp == 140,
                "Attack applies printed damage and ends the turn");
            match.Player.Deck.Clear();
            match.Player.Energy = BattleRules.EnergyCap;
            match.EndBotTurn();
            Check(match.Phase == Phase.PlayerTurn && match.Player.Energy == 4, "An empty deck is safe and the pool caps at four");
            for (int i = 0; i < BattleRules.HandLimit; i++)
                match.Player.Hand.Add(Character(db, "PK"));
            var overdraw = Character(db, "PK");
            match.Player.Deck.Add(overdraw);
            match.EndPlayerTurn();
            match.EndBotTurn();
            Check(match.Player.Hand.Count == 10 && match.Player.Discard.Contains(overdraw),
                "Full-hand draws go directly to discard");
        }

        private static void CheckEvolution(CardDatabase db)
        {
            var match = Match(db);
            var karta = match.Player.Active;
            var babi = AddToHand(match.Player, Character(db, "BN"));
            var siluman = AddToHand(match.Player, Character(db, "SB"));
            Check(!match.Evolve(babi), "Pak Karta requires Mbok Sumi");
            var mbok = Support(db, "MS");
            match.Player.Bench.Add(mbok);
            karta.CurrentHp -= 37;
            karta.PlacedTurn = match.TurnNumber;
            Check(!match.Evolve(babi), "Newly placed characters cannot evolve");
            karta.PlacedTurn = 0;
            Check(match.Evolve(babi) && babi.CurrentHp == 163 && babi.PreviousForms.Contains(karta),
                "Wujud 2 carries damage and retains the prior form");
            Check(!match.Evolve(siluman), "A character cannot transform twice on one turn");
            match.EndPlayerTurn();
            match.EndBotTurn();
            match.Player.Bench.Remove(mbok);
            Check(!match.Evolve(siluman), "Wujud 3 also requires Mbok Sumi");
            match.Player.Bench.Add(mbok);
            Check(match.Evolve(siluman) && siluman.PreviousForms.Count == 2, "Wujud 3 stacks both previous forms");

            match.Bot.Active = Character(db, "PO");
            var warga = Character(db, "WD");
            match.Bot.Bench.Add(warga);
            var obor = AddToHand(match.Bot, Character(db, "PO"));
            match.EndPlayerTurn();
            Check(match.BotEvolve(obor) && match.Bot.Bench.Contains(obor), "A benched character can transform");
        }

        private static void CheckItemsAndPassives(CardDatabase db)
        {
            var match = Match(db);
            var babi = Character(db, "BN");
            match.Player.Active = babi;
            var anak = AddToHand(match.Player, Support(db, "TA"));
            var mbok = Support(db, "MS");
            match.Player.Bench.Add(mbok);
            match.Player.Bench.Add(Support(db, "MS"));
            match.Bot.Energy = 2;
            Check(match.PlayCardFromHand(anak) && match.Player.Discard.Contains(anak), "Tumbal Anak is played and discarded");
            Check(match.Attack() && match.LastBabiNgepetStealGuaranteed && match.LastBabiNgepetStealHeads
                && !match.Player.GuaranteedSteal, "Tumbal guarantees exactly the next Babi Ngepet theft");

            var moon = AddToHand(match.Bot, Support(db, "PJ"));
            Check(match.BotPlayToBench(moon) && match.Bot.NextAttackBonus == 50 && match.Bot.Discard.Contains(moon),
                "Purnama applies +50 against an active Babi Ngepet");
            var cat = AddToHand(match.Bot, Support(db, "KL"));
            Check(match.BotPlayToBench(cat) && mbok.CurrentHp == 20, "Kucing Liar does 30 to benched Mbok Sumi");
            cat = AddToHand(match.Bot, Support(db, "KL"));
            Check(match.BotPlayToBench(cat) && match.Bot.Points == 1 && match.Player.Discard.Contains(mbok),
                "Bench character KO scores and discards the character");

            match.Player.Bench.Add(Support(db, "MS"));
            babi.CurrentHp = 120;
            Check(match.BotAttack() && babi.CurrentHp == 80,
                "Purnama bonus is applied once, then Mendukung heals 30 without stacking");
            Check(match.Bot.NextAttackBonus == 0, "Purnama bonus is spent");
        }

        private static void CheckAttackEffects(CardDatabase db)
        {
            var match = Match(db);
            var obor = Character(db, "PO");
            obor.CurrentHp = 170;
            match.Bot.Active = obor;
            int handSize = match.Player.Hand.Count;
            Check(match.Attack() && match.Player.Hand.Count == handSize + 1 && obor.CurrentHp == 170,
                "Ingin Kaya draws a card, and Pasukan Obor heals 20 on its turn");
            int botEnergy = match.Bot.Energy;
            Check(match.BotAttack() && match.Bot.Energy == botEnergy, "Obor Api refunds one energy");

            match.Player.Active = Character(db, "SB");
            match.Player.Energy = 1;
            Check(!match.CanAttack(0, out _) && match.Attack(1) && match.Player.Active.CurrentHp == 300,
                "Siluman Babi's cheaper skill costs 1 and has no recoil");

            match.Bot.Active = Character(db, "AW");
            match.Bot.Energy = 2;
            match.Bot.EnergyStolenOnTurn = match.TurnNumber - 1;
            Check(match.BotAttack() && match.Player.Active.CurrentHp == 210,
                "Balas Dendam adds 30 after successful theft");

            match.EndPlayerTurn();
            match.Bot.Energy = 1;
            Check(match.BotAttack() && match.Player.Active.CurrentHp == 180,
                "Amukan Warga can use Serang Balik with one energy");
        }

        private static void CheckKnockouts(CardDatabase db)
        {
            var match = Match(db);
            var siluman = Character(db, "SB");
            siluman.CurrentHp = 80;
            match.Player.Active = siluman;
            match.Bot.Active.CurrentHp = 120;
            match.Player.Energy = 2;
            match.Player.Points = match.Bot.Points = 2;
            Check(match.Attack() && match.Player.Points == 3 && match.Bot.Points == 3
                && match.Phase == Phase.GameOver && !match.Winner.HasValue, "Double KO at three points is a tie");
            Check(match.Player.Discard.Contains(siluman) && match.Bot.Discard.Count == 1,
                "Both simultaneous knockouts are discarded");

            match = Match(db);
            var successor = Support(db, "MS");
            match.Player.Bench.Add(successor);
            match.Player.Active.CurrentHp = 1;
            match.EndPlayerTurn();
            Check(match.BotAttack() && match.Phase == Phase.Promotion, "Player selects a replacement after a KO");
            Check(match.PromotePlayer(successor) && match.Player.Active == successor && match.Phase == Phase.PlayerTurn,
                "A Basic passive character can be promoted");

            match = Match(db);
            match.Player.Active.CurrentHp = 1;
            match.Player.Hand.Add(Character(db, "PK"));
            match.EndPlayerTurn();
            Check(match.BotAttack() && match.Phase == Phase.GameOver && match.Winner == Side.Bot,
                "Cards in hand cannot replace the last defeated character");
        }

        private static void Check(bool result, string message)
        {
            if (result)
                passed++;
            else
                failed++;
            Report.AppendLine((result ? "PASS " : "FAIL ") + message);
        }
    }
}
#endif
