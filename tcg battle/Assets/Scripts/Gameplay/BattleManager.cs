using System;
using System.Collections.Generic;
using UnityEngine;
using TcgBattle.Data;

namespace TcgBattle.Gameplay
{
    /// <summary>Resolves legal actions and publishes the resulting match state.</summary>

    public class BattleManager
    {
        public CardDatabase Database { get; }
        public PlayerState Player { get; } = new PlayerState { Side = Side.Player, DisplayName = "Kamu" };
        public PlayerState Bot { get; } = new PlayerState { Side = Side.Bot, DisplayName = "Bot" };

        public Phase Phase { get; private set; } = Phase.Setup;
        public int TurnNumber { get; private set; }
        public Side? Winner { get; private set; }
        private Side nextTurnAfterPromotion;
        public bool PlayerStartsFirst { get; private set; }
        public string StatusMessage { get; private set; } = "";
        public bool LastBabiNgepetStealHeads { get; private set; }
        public bool LastBabiNgepetStealGuaranteed { get; private set; }

        // --- events consumed by the UI layer and bot controller ---
        public event Action<string> OnStatus;
        public event Action OnStateChanged;
        public event Action<CardInstance, Side> OnCardPlayedToBench;
        public event Action<CardInstance, Side> OnPromoted;      // bench/hand -> active
        public event Action<CardInstance, Side> OnRetreated;     // old active -> bench
        public event Action<CardInstance, Side, CardInstance, int, bool> OnAttack;
            // (attacker card, attacker side, defender card, final damage, wasSuperEffective)
        public event Action<CardInstance, Side> OnKnockedOut;
        public event Action<Side, int> OnScoreChanged;          // side, new points
        public event Action<CardInstance, Side> OnDrawn;
        public event Action<Side> OnEnergyChanged;
        public event Action<CardInstance, Side> OnSupportUsed;  // support consumed (one-shot or Tumbal Anak guarantee)
        public event Action<CardInstance, CardInstance, Side> OnEvolved; // old active, new active, side
        public event Action<CardInstance, Side> OnSupportDestroyed; // bench support reaching 0 HP
        public event Action<CardInstance, Side, int> OnSupportDamaged; // bench support, side, damage
        public event Action<CardInstance, Side, int> OnSelfDamaged;    // recoil, side, damage
        public event Action<CardInstance, Side, int> OnHealed;         // in-play heal, side, amount
        public event Action<bool> OnCoinFlipped;                // playerStartsFirst
        public event Action<Side?> OnGameOver;                   // winner

        public BattleManager(CardDatabase database)
        {
            Database = database != null
                ? database
                : ScriptableObject.CreateInstance<CardDatabase>();
        }

        // ------------------------------------------------------------------ setup

        public void StartBattle()
        {
            Phase = Phase.Setup;
            SetupPlayer(Player);
            SetupPlayer(Bot);

            TurnNumber = 0;
            Winner = null;
            LastBabiNgepetStealHeads = false;
            LastBabiNgepetStealGuaranteed = false;
            Bot.Active = FindFirstLegalActiveCardInList(Bot.Hand);
            if (Bot.Active != null)
            {
                Bot.Hand.Remove(Bot.Active);
                Bot.Active.FaceDown = true;
            }
            for (int i = Bot.Hand.Count - 1; i >= 0 && Bot.Bench.Count < BattleRules.BenchLimit; i--)
            {
                var card = Bot.Hand[i];
                if (BattleRules.CanEnterActiveDirectly(card))
                    PlaceOnBench(Bot, card, true);
            }

            PlayerStartsFirst = UnityEngine.Random.value < 0.5f;
            SetStatus("Koin dilempar...");
            OnCoinFlipped?.Invoke(PlayerStartsFirst);
            OnStateChanged?.Invoke();
        }

        private void SetupPlayer(PlayerState p)
        {
            p.Reset();
            bool playerSide = p.Side == Side.Player;
            var deckList = playerSide ? Database.playerDeck : Database.botDeck;
            string deckError = CardDatabase.ValidateDeck(deckList, playerSide);
            if (deckError != null)
            {
                Debug.LogError($"[BattleManager] Invalid {(playerSide ? "player" : "bot")} deck: {deckError} " +
                               "Using the required 20-card list instead.");
                deckList = CardDatabase.CreateRequiredDeck(playerSide);
            }

            foreach (var entry in deckList)
            {
                var battle = Database.GetBattleCard(entry.cardId);
                var support = Database.GetSupportCard(entry.cardId);
                for (int i = 0; i < entry.copies; i++)
                {
                    if (battle != null)
                        p.Deck.Add(CardInstance.CreateBattle(battle));
                    else if (support != null)
                        p.Deck.Add(CardInstance.CreateSupport(support));
                }
            }
            Shuffle(p.Deck);
            for (int i = 0; i < BattleRules.StartingHandSize && p.Deck.Count > 0; i++)
                DrawInternal(p);

            // Simple mulligan: guarantee at least one card that may legally start in
            // the active slot (Warga Desa, Pak Karta, or Mbok Sumi).
            int attempts = 0;
            while (!HandHasLegalStartingCard(p) && attempts < 10)
            {
                attempts++;
                var all = new List<CardInstance>(p.Hand);
                p.Hand.Clear();
                p.Deck.AddRange(all);
                Shuffle(p.Deck);
                for (int i = 0; i < BattleRules.StartingHandSize && p.Deck.Count > 0; i++)
                    DrawInternal(p);
            }
            EnsureLegalStartingCard(p);
        }

        private static bool HandHasLegalStartingCard(PlayerState p)
        {
            foreach (var c in p.Hand)
                if (BattleRules.CanEnterActiveDirectly(c))
                    return true;
            return false;
        }

        /// <summary>
        /// Extremely rare fallback after the normal mulligans: swap a non-legal card
        /// in hand with a legal starter from the deck so setup can never deadlock.
        /// </summary>
        private static void EnsureLegalStartingCard(PlayerState p)
        {
            if (HandHasLegalStartingCard(p) || p.Hand.Count == 0 || p.Deck.Count == 0)
                return;

            int deckIndex = -1;
            for (int i = 0; i < p.Deck.Count; i++)
            {
                if (BattleRules.CanEnterActiveDirectly(p.Deck[i]))
                {
                    deckIndex = i;
                    break;
                }
            }
            if (deckIndex < 0)
                return;

            int handIndex = -1;
            for (int i = 0; i < p.Hand.Count; i++)
            {
                if (!BattleRules.CanEnterActiveDirectly(p.Hand[i]))
                {
                    handIndex = i;
                    break;
                }
            }
            if (handIndex < 0)
                handIndex = 0;

            var deckCard = p.Deck[deckIndex];
            var handCard = p.Hand[handIndex];
            p.Deck[deckIndex] = handCard;
            p.Hand[handIndex] = deckCard;
        }

        public void ConfirmStartingActive(CardInstance card)
        {
            if (!CanSelectStartingActive(card))
                return;
            Player.Hand.Remove(card);
            Player.Active = card;
            card.FaceDown = true;
            SetStatus("Tambahkan kartu Basic ke Cadangan atau mulai permainan.");
            OnStateChanged?.Invoke();
        }

        public bool CanSelectStartingActive(CardInstance card)
        {
            return Phase == Phase.Setup && Player.Active == null
                && BattleRules.CanEnterActiveDirectly(card) && Player.Hand.Contains(card);
        }

        public bool FinishSetup()
        {
            if (Phase != Phase.Setup || Player.Active == null || Bot.Active == null)
                return false;
            foreach (var p in new[] { Player, Bot })
            {
                p.Active.FaceDown = false;
                foreach (var card in p.Bench)
                    card.FaceDown = false;
            }
            BeginTurn(PlayerStartsFirst ? Player : Bot);
            return true;
        }

        private void BeginPlayerTurn() => BeginTurn(Player);
        private void BeginBotTurn() => BeginTurn(Bot);

        private void BeginTurn(PlayerState p, bool keepStatus = false)
        {
            TurnNumber++;
            Phase = GetPhaseForSide(p.Side);
            p.HasAttackedThisTurn = false;
            p.HasRetreatedThisTurn = false;
            bool discarded = false;
            bool drew = false;
            int energyBefore = p.Energy;
            if (TurnNumber != 1)
            {
                drew = DrawInternal(p, out discarded);
                p.Energy = Mathf.Min(BattleRules.EnergyCap, p.Energy + BattleRules.EnergyPerTurn);
            }
            HealAtTurnStart(p);
            OnTurnStartedAnnounce(p.Side, p.Energy - energyBefore, drew, discarded, keepStatus);
            OnStateChanged?.Invoke();
        }

        private void OnTurnStartedAnnounce(Side side, int energyGained, bool drew, bool discarded, bool keepStatus)
        {
            OnTurnEvent?.Invoke(side);
            OnEnergyChanged?.Invoke(side);
            if (keepStatus)
                return;
            if (side == Side.Bot)
            {
                SetStatus("Giliran Bot...");
                return;
            }

            if (TurnNumber == 1)
            {
                SetStatus("Giliran pertama: langsung ke fase utama.");
                return;
            }

            string energy = energyGained > 0
                ? $"+{energyGained} energi"
                : $"energi penuh ({BattleRules.EnergyCap})";
            string draw = drew
                ? "1 kartu diambil"
                : discarded ? "tangan penuh, kartu dibuang" : "dek habis";
            SetStatus($"Giliranmu! {energy}, {draw}.");
        }

        private event Action<Side> OnTurnEvent;

        public event Action<Side> OnTurnStarted
        {
            add => OnTurnEvent += value;
            remove => OnTurnEvent -= value;
        }

        public void EndPlayerTurn()
        {
            if (Phase != Phase.PlayerTurn)
                return;
            BeginBotTurn();
        }

        public void EndBotTurn()
        {
            if (Phase != Phase.BotTurn)
                return;
            BeginPlayerTurn();
        }

        // ------------------------------------------------------------------ player actions

        public bool CanPlayToBench(CardInstance card, out string error)
        {
            error = null;
            if (card == null || !Player.Hand.Contains(card))
                error = "Kartu tidak ada di tangan.";
            else if (Phase != Phase.PlayerTurn && (Phase != Phase.Setup || Player.Active == null))
                error = "Pilih kartu Aktif terlebih dahulu.";
            else if (Phase == Phase.Setup && !BattleRules.CanEnterActiveDirectly(card))
                error = "Hanya kartu Basic yang bisa ditempatkan saat persiapan.";
            else if (BattleRules.IsEvolutionOnly(card))
                return CanEvolve(card, out error);
            else if (IsOneShotSupport(card))
                return CanUseOneShotSupport(card, out error);
            else if (Player.Bench.Count >= BattleRules.BenchLimit)
                error = "Cadangan sudah penuh.";
            return error == null;
        }

        public bool CanEvolve(CardInstance card, out string error)
            => CanEvolveForSide(Player, card, null, out error);

        public bool CanEvolveOnto(CardInstance card, CardInstance target)
            => CanEvolveForSide(Player, card, target, out _);

        private bool CanEvolveForSide(PlayerState p, CardInstance card, CardInstance target, out string error)
        {
            error = null;
            if (Phase != GetPhaseForSide(p.Side))
                error = "Bukan giliranmu.";
            else if (TurnNumber <= 1)
                error = "Tidak bisa berubah wujud pada giliran pertama.";
            else if (card == null || !p.Hand.Contains(card) || !BattleRules.IsEvolutionOnly(card))
                error = "Pilih kartu evolusi dari tangan.";
            else if ((card.CardId == BattleRules.BabiNgepetId || card.CardId == BattleRules.SilumanBabiId)
                && !BenchContainsMbokSumi(p))
                error = "Mbok Sumi harus ada di Cadangan untuk berubah wujud.";
            else if (target == null ? FindEvolutionSource(p, card) == null : !CanEvolveSource(p, target, card))
                error = "Pilih wujud sebelumnya yang sudah berada di arena sejak giliran lalu.";
            return error == null;
        }

        private CardInstance FindEvolutionSource(PlayerState p, CardInstance card)
        {
            if (CanEvolveSource(p, p.Active, card))
                return p.Active;
            return p.Bench.Find(target => CanEvolveSource(p, target, card));
        }

        private bool CanEvolveSource(PlayerState p, CardInstance target, CardInstance next)
        {
            return target != null && (target == p.Active || p.Bench.Contains(target)) && !target.IsKnockedOut
                && target.CardId == BattleRules.EvolutionSource(next.CardId)
                && target.PlacedTurn != TurnNumber && target.EvolvedTurn != TurnNumber
                && BattleRules.EvolutionHpAfterDamage(target.MaxHp, target.CurrentHp, next.MaxHp) > 0;
        }

        public bool Evolve(CardInstance card) => EvolveOnto(card, null);

        public bool EvolveOnto(CardInstance card, CardInstance target)
        {
            if (!CanEvolveForSide(Player, card, target, out string error))
            {
                SetStatus(error);
                return false;
            }
            return EvolveInternal(Player, card, target ?? FindEvolutionSource(Player, card));
        }

        private bool EvolveInternal(PlayerState p, CardInstance card, CardInstance previous)
        {
            p.Hand.Remove(card);
            card.CurrentHp = BattleRules.EvolutionHpAfterDamage(previous.MaxHp, previous.CurrentHp, card.MaxHp);
            card.PlacedTurn = previous.PlacedTurn;
            card.EvolvedTurn = TurnNumber;
            card.PreviousForms.AddRange(previous.PreviousForms);
            previous.PreviousForms.Clear();
            card.PreviousForms.Add(previous);
            if (p.Active == previous)
            {
                p.Active = card;
                OnEvolved?.Invoke(previous, card, p.Side);
                OnPromoted?.Invoke(card, p.Side);
            }
            else
            {
                p.Bench[p.Bench.IndexOf(previous)] = card;
                OnCardPlayedToBench?.Invoke(card, p.Side);
            }
            SetStatus($"{previous.DisplayName} berubah wujud menjadi {card.DisplayName}!");
            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Legacy transform entry point. Pak Karta now evolves only into Babi Ngepet;
        /// Babi Ngepet then evolves into Siluman Babi. Kept so older callers fail
        /// cleanly instead of retaining a direct form-selection action.
        /// </summary>
        public bool CanTransformPakKarta(out string error)
        {
            error = "Pak Karta berevolusi menjadi Babi Ngepet. Mainkan kartu Babi Ngepet dari tangan.";
            return false;
        }

        /// <summary>Legacy transform entry point; Pak Karta uses the evolution path now.</summary>
        public bool TransformPakKarta(string formId)
        {
            SetStatus("Pak Karta berevolusi menjadi Babi Ngepet. Mainkan kartu Babi Ngepet dari tangan.");
            return false;
        }

        public bool PlayCardFromHand(CardInstance card)
        {
            if (!CanPlayToBench(card, out string error))
            {
                SetStatus(error);
                return false;
            }
            if (BattleRules.IsEvolutionOnly(card))
                return Evolve(card);
            if (IsOneShotSupport(card))
                return UseItem(Player, Bot, card);
            PlaceOnBench(Player, card, Phase == Phase.Setup);
            return true;
        }

        private void PlaceOnBench(PlayerState p, CardInstance card, bool faceDown)
        {
            p.Hand.Remove(card);
            card.FaceDown = faceDown;
            card.PlacedTurn = TurnNumber;
            p.Bench.Add(card);
            if (!faceDown || p == Player)
            {
                OnCardPlayedToBench?.Invoke(card, p.Side);
                SetStatus($"{card.DisplayName} diletakkan di Cadangan.");
                OnStateChanged?.Invoke();
            }
        }

        public bool CanRetreat(out string error)
        {
            error = null;
            if (Phase != Phase.PlayerTurn || Player.Active == null)
                error = "Bukan fase utamamu.";
            else if (Player.HasRetreatedThisTurn)
                error = "Sudah mundur giliran ini.";
            else if (Player.Bench.Count == 0)
                error = "Cadangan kosong.";
            return error == null;
        }

        public bool Retreat()
            => RetreatTo(Player.Bench.Count > 0 ? Player.Bench[0] : null);

        public bool RetreatTo(CardInstance target)
        {
            if (!CanRetreat(out string error))
            {
                SetStatus(error);
                return false;
            }
            if (target == null || !Player.Bench.Contains(target))
                return false;
            return RetreatInternal(Player, target);
        }

        private bool RetreatInternal(PlayerState p, CardInstance target)
        {
            var previous = p.Active;
            p.HasRetreatedThisTurn = true;
            p.Bench[p.Bench.IndexOf(target)] = previous;
            p.Active = target;
            OnPromoted?.Invoke(target, p.Side);
            OnRetreated?.Invoke(previous, p.Side);
            SetStatus($"{target.DisplayName} kini Aktif.");
            OnStateChanged?.Invoke();
            return true;
        }

        public bool CanAttack(out string error) => CanAttack(0, out error);

        public bool CanAttack(int skill, out string error) => CanAttack(Player, Bot, skill, out error);

        private bool CanAttack(PlayerState p, PlayerState opponent, int skill, out string error)
        {
            error = null;
            if (Phase != GetPhaseForSide(p.Side) || p.HasAttackedThisTurn)
                error = "Bukan fase utamamu.";
            else if (TurnNumber <= 1)
                error = "Tidak bisa menyerang pada giliran pertama.";
            else if (p.Active?.Battle == null || !p.Active.Battle.HasAttack(skill) || opponent.Active == null)
                error = "Skill serangan tidak tersedia.";
            else if (p.Energy < p.Active.Battle.SkillCost(skill))
                error = $"Butuh {p.Active.Battle.SkillCost(skill)} energi.";
            return error == null;
        }

        public bool Attack() => Attack(0);

        public bool Attack(int skill)
        {
            if (!CanAttack(skill, out string error))
            {
                SetStatus(error);
                return false;
            }
            ResolveAttack(Player, Bot, skill);
            return true;
        }

        public bool BotPlayToBench(CardInstance card)
        {
            if (Phase != Phase.BotTurn || card == null || !Bot.Hand.Contains(card))
                return false;
            if (IsOneShotSupport(card))
                return UseItem(Bot, Player, card);
            if (!BattleRules.CanEnterActiveDirectly(card) || Bot.Bench.Count >= BattleRules.BenchLimit)
                return false;
            PlaceOnBench(Bot, card, false);
            return true;
        }

        public bool BotEvolve(CardInstance card)
        {
            return CanEvolveForSide(Bot, card, null, out _)
                && EvolveInternal(Bot, card, FindEvolutionSource(Bot, card));
        }

        public bool BotRetreat()
            => CanBotRetreat() && RetreatInternal(Bot, Bot.Bench[0]);

        public bool BotAttack()
        {
            int skill = ChooseBotSkill();
            if (skill < 0)
                return false;
            ResolveAttack(Bot, Player, skill);
            return true;
        }

        private int ChooseBotSkill()
        {
            for (int skill = 0; skill <= 1; skill++)
                if (CanAttack(Bot, Player, skill, out _))
                    return skill;
            return -1;
        }

        public bool CanBotAttack() => ChooseBotSkill() >= 0;

        public bool CanBotRetreat() => Phase == Phase.BotTurn && Bot.Active != null
            && !Bot.HasRetreatedThisTurn && Bot.Bench.Count > 0;

        public void BotEndTurn() => EndBotTurn();

        private Phase GetPhaseForSide(Side side) => side == Side.Player ? Phase.PlayerTurn : Phase.BotTurn;

        private void ResolveAttack(PlayerState attacker, PlayerState defender, int skill)
        {
            var atkCard = attacker.Active;
            var defCard = defender.Active;
            attacker.HasAttackedThisTurn = true;
            attacker.Energy -= atkCard.Battle.SkillCost(skill);
            OnEnergyChanged?.Invoke(attacker.Side);

            int bonus = attacker.NextAttackBonus;
            attacker.NextAttackBonus = 0;
            if (atkCard.CardId == BattleRules.WargaEvolution2Id && skill == 0
                && attacker.EnergyStolenOnTurn == TurnNumber - 1)
                bonus += BattleRules.AmukanWargaRetaliation;

            int damage = BattleRules.ComputeDamage(atkCard, defCard, bonus, skill);
            OnAttack?.Invoke(atkCard, attacker.Side, defCard, damage, false);
            defCard.CurrentHp = Mathf.Max(0, defCard.CurrentHp - damage);
            string effectNote = ApplyAttackEffects(attacker, defender, atkCard, skill);
            SetStatus($"{atkCard.Battle.SkillName(skill)}: {damage} damage. {effectNote}".TrimEnd());

            if (defCard.IsKnockedOut)
                KnockOut(defender, attacker, defCard);
            if (atkCard.IsKnockedOut)
                KnockOut(attacker, defender, atkCard);

            if (CheckMatchEnd())
                return;
            FinishAction(defender.Side);
        }

        private string ApplyAttackEffects(PlayerState attacker, PlayerState defender, CardInstance card, int skill)
        {
            switch (card.CardId)
            {
                case BattleRules.PakKartaId:
                    if (DrawInternal(attacker, out bool discarded))
                        return "Pak Karta mengambil 1 kartu.";
                    return discarded ? "Tangan penuh: kartu dibuang." : "Dek kosong.";
                case BattleRules.WargaEvolution1Id:
                    attacker.Energy = Mathf.Min(BattleRules.EnergyCap,
                        attacker.Energy + BattleRules.PasukanOborEnergyGain);
                    OnEnergyChanged?.Invoke(attacker.Side);
                    return "Pasukan Obor mendapatkan 1 energi.";
                case BattleRules.BabiNgepetId:
                    return ResolveBabiNgepetSteal(attacker, defender, true);
                case BattleRules.SilumanBabiId when skill == 1:
                    return ResolveBabiNgepetSteal(attacker, defender, false);
                case BattleRules.SilumanBabiId:
                    int recoil = BattleRules.SilumanBabiRecoil;
                    card.CurrentHp = Mathf.Max(0, card.CurrentHp - recoil);
                    OnSelfDamaged?.Invoke(card, attacker.Side, recoil);
                    return $"{card.DisplayName} menerima {recoil} damage.";
                default:
                    return "";
            }
        }

        private string ResolveBabiNgepetSteal(PlayerState attacker, PlayerState defender, bool canUseTumbal)
        {
            LastBabiNgepetStealGuaranteed = canUseTumbal && attacker.GuaranteedSteal;
            if (canUseTumbal)
                attacker.GuaranteedSteal = false;
            LastBabiNgepetStealHeads = LastBabiNgepetStealGuaranteed || UnityEngine.Random.value < 0.5f;
            if (!LastBabiNgepetStealHeads)
                return "Lempar koin: angka.";
            if (defender.Energy == 0)
                return "Lawan tidak punya energi untuk dicuri.";

            defender.Energy--;
            defender.EnergyStolenOnTurn = TurnNumber;
            attacker.Energy = Mathf.Min(BattleRules.EnergyCap, attacker.Energy + 1);
            OnEnergyChanged?.Invoke(defender.Side);
            OnEnergyChanged?.Invoke(attacker.Side);
            return "1 energi lawan dicuri.";
        }

        private void KnockOut(PlayerState owner, PlayerState opponent, CardInstance card)
        {
            bool active = owner.Active == card;
            if (active)
                OnKnockedOut?.Invoke(card, owner.Side);
            else
                OnSupportDestroyed?.Invoke(card, owner.Side);

            if (active)
                owner.Active = null;
            else
                owner.Bench.Remove(card);
            owner.Discard.AddRange(card.PreviousForms);
            card.PreviousForms.Clear();
            owner.Discard.Add(card);
            opponent.Points++;
            OnScoreChanged?.Invoke(opponent.Side, opponent.Points);
        }

        private bool CheckMatchEnd()
        {
            bool playerScores = Player.Points >= BattleRules.PointsToWin;
            bool botScores = Bot.Points >= BattleRules.PointsToWin;
            if (playerScores || botScores)
            {
                EndGame(playerScores && botScores ? (Side?)null : playerScores ? Side.Player : Side.Bot);
                return true;
            }

            bool playerOut = Player.Active == null && Player.Bench.Count == 0;
            bool botOut = Bot.Active == null && Bot.Bench.Count == 0;
            if (!playerOut && !botOut)
                return false;
            EndGame(playerOut && botOut ? (Side?)null : playerOut ? Side.Bot : Side.Player);
            return true;
        }

        private void FinishAction(Side nextSide)
        {
            if (Bot.Active == null)
                PromoteToActive(Bot, Bot.Bench[0]);
            if (Player.Active == null)
            {
                nextTurnAfterPromotion = nextSide;
                Phase = Phase.Promotion;
                SetStatus("Pilih karakter Cadangan untuk maju ke posisi Aktif.");
                OnStateChanged?.Invoke();
                return;
            }
            BeginTurn(nextSide == Side.Player ? Player : Bot, keepStatus: true);
        }

        public bool PromotePlayer(CardInstance card)
        {
            if (Phase != Phase.Promotion || card == null || !Player.Bench.Contains(card))
                return false;
            PromoteToActive(Player, card);
            BeginTurn(nextTurnAfterPromotion == Side.Player ? Player : Bot);
            return true;
        }

        private void PromoteToActive(PlayerState p, CardInstance card)
        {
            p.Bench.Remove(card);
            p.Active = card;
            OnPromoted?.Invoke(card, p.Side);
        }

        public static bool IsOneShotSupport(CardInstance card)
            => card != null && card.IsSupport && !card.IsCharacter;

        public bool CanUseOneShotSupport(CardInstance card, out string why)
            => CanUseItem(Player, Bot, card, out why);

        private bool CanUseItem(PlayerState p, PlayerState opponent, CardInstance card, out string why)
        {
            why = null;
            if (Phase != GetPhaseForSide(p.Side) || !IsOneShotSupport(card) || !p.Hand.Contains(card))
                why = "Kartu Item hanya bisa dimainkan dari tangan pada fase utama.";
            else if (card.Support.effect == SupportEffect.PurnamaJumatLegiSingleShot
                && opponent.Active?.CardId != BattleRules.BabiNgepetId)
                why = "Purnama hanya bisa dipakai jika Babi Ngepet aktif di sisi lawan.";
            else if (card.Support.effect == SupportEffect.KucingLiarSingleShot
                && !BenchContainsMbokSumi(opponent))
                why = "Kucing Liar membutuhkan Mbok Sumi di Cadangan lawan.";
            else if (card.Support.effect == SupportEffect.TumbalAnakSingleShot && p.GuaranteedSteal)
                why = "Tumbal Anak sudah aktif untuk serangan Babi Ngepet berikutnya.";
            return why == null;
        }

        private bool UseItem(PlayerState p, PlayerState opponent, CardInstance card)
        {
            if (!CanUseItem(p, opponent, card, out string why))
            {
                SetStatus(why);
                return false;
            }
            p.Hand.Remove(card);
            p.Discard.Add(card);
            OnSupportUsed?.Invoke(card, p.Side);

            switch (card.Support.effect)
            {
                case SupportEffect.KucingLiarSingleShot:
                    var target = FindBenchSupport(opponent, BattleRules.MbokSumiId);
                    int damage = card.Support.effectValue;
                    target.CurrentHp = Mathf.Max(0, target.CurrentHp - damage);
                    OnSupportDamaged?.Invoke(target, opponent.Side, damage);
                    SetStatus($"Kucing Liar: {damage} damage ke Mbok Sumi.");
                    if (target.IsKnockedOut)
                    {
                        KnockOut(opponent, p, target);
                        if (CheckMatchEnd())
                            return true;
                    }
                    break;
                case SupportEffect.PurnamaJumatLegiSingleShot:
                    p.NextAttackBonus += card.Support.effectValue;
                    SetStatus($"Serangan Warga berikutnya +{card.Support.effectValue} damage!");
                    break;
                case SupportEffect.TumbalAnakSingleShot:
                    p.GuaranteedSteal = true;
                    SetStatus("Serangan Babi Ngepet berikutnya pasti berhasil mencuri energi.");
                    break;
            }
            OnStateChanged?.Invoke();
            return true;
        }

        public static bool BenchContainsMbokSumi(PlayerState p)
        {
            return FindBenchSupport(p, BattleRules.MbokSumiId) != null;
        }

        public static bool HandContainsSupport(PlayerState p, Data.SupportEffect effect)
        {
            return FindHandSupport(p, effect) != null;
        }

        private static CardInstance FindHandSupport(PlayerState p, Data.SupportEffect effect)
        {
            foreach (var c in p.Hand)
                if (c.IsSupport && c.Support.effect == effect)
                    return c;
            return null;
        }

        private static CardInstance FindBenchSupport(PlayerState p, string cardId)
        {
            foreach (var c in p.Bench)
                if (c.IsSupport && c.CardId == cardId && !c.IsKnockedOut)
                    return c;
            return null;
        }

        private void HealAtTurnStart(PlayerState p)
        {
            bool mendukung = p.Active?.CardId == BattleRules.MbokSumiId || BenchContainsMbokSumi(p);
            HealCharacter(p, p.Active, mendukung);
            foreach (var card in p.Bench)
                HealCharacter(p, card, mendukung);
        }

        private void HealCharacter(PlayerState p, CardInstance card, bool mendukung)
        {
            if (card == null || card.IsKnockedOut)
                return;
            int amount = card.CardId == BattleRules.WargaEvolution1Id ? BattleRules.PasukanOborHealPerTurn
                : card.CardId == BattleRules.BabiNgepetId && mendukung ? BattleRules.MbokSumiHealPerTurn : 0;
            int healed = Mathf.Min(amount, card.MaxHp - card.CurrentHp);
            if (healed <= 0)
                return;
            card.CurrentHp += healed;
            OnHealed?.Invoke(card, p.Side, healed);
        }

        // ------------------------------------------------------------------ helpers

        private static CardInstance FindFirstLegalActiveCardInList(List<CardInstance> list)
        {
            foreach (var c in list)
                if (BattleRules.CanEnterActiveDirectly(c))
                    return c;
            return null;
        }

        private static void Shuffle(List<CardInstance> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        private bool DrawInternal(PlayerState p)
        {
            bool discarded;
            return DrawInternal(p, out discarded);
        }

        /// <summary>
        /// Draw the top card. A full ten-card hand still consumes the deck card, but the
        /// new card is discarded (no hand entry, no draw event) and the excess is lost.
        /// </summary>
        private bool DrawInternal(PlayerState p, out bool discarded)
        {
            discarded = false;
            if (p.Deck.Count == 0)
                return false;
            var card = p.Deck[p.Deck.Count - 1];
            p.Deck.RemoveAt(p.Deck.Count - 1);
            if (p.Hand.Count >= BattleRules.HandLimit)
            {
                p.Discard.Add(card);
                discarded = true;
                return false;
            }
            p.Hand.Add(card);
            OnDrawn?.Invoke(card, p.Side);
            return true;
        }

        private void EndGame(Side? winner)
        {
            Phase = Phase.GameOver;
            Winner = winner;
            SetStatus(winner == null ? "SERI!" : winner == Side.Player ? "KAMU MENANG!" : "BOT MENANG!");
            OnGameOver?.Invoke(winner);
            OnStateChanged?.Invoke();
        }

        private void SetStatus(string message)
        {
            StatusMessage = message;
            OnStatus?.Invoke(message);
        }

        /// <summary>UI hook: post a helper message without changing battle state.</summary>
        public void PostLocalStatus(string message)
        {
            SetStatus(message);
        }
    }
}
