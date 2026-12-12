using System.Collections.Generic;

namespace TcgBattle.Gameplay
{
    public enum Side { Player, Bot }
    public enum Phase { Setup, PlayerTurn, BotTurn, Promotion, GameOver }

    /// <summary>One physical card in play: either a battle card or a support card.</summary>
    public class CardInstance
    {
        public string CardId;
        public Data.BattleCardDef Battle;      // null for support cards
        public Data.SupportCardDef Support;    // null for battle cards
        public int CurrentHp;                  // starts at MaxHp; support cards may have 0 max HP
        public int PlacedTurn;
        public int EvolvedTurn;
        public readonly List<CardInstance> PreviousForms = new List<CardInstance>();
        public bool FaceDown;                  // setup cards are hidden until both sides reveal

        public bool IsBattle => Battle != null;
        public bool IsSupport => Support != null;
        public bool HasHp => MaxHp > 0;
        public bool IsCharacter => HasHp;
        public bool IsKnockedOut => HasHp && CurrentHp <= 0;
        public int MaxHp => IsBattle ? Battle.maxHp : Support != null ? Support.maxHp : 0;
        public int AttackPower => IsBattle ? Battle.attack : 0;
        public int AttackCost => IsBattle ? Battle.attackEnergyCost : 0;
        public int RetreatCost => IsBattle ? Battle.retreatEnergyCost : 0;
        public Data.Element Element => IsBattle ? Battle.element : Data.Element.Dark;
        public string DisplayName => IsBattle ? Battle.displayName : Support.displayName;
        public string ArtResource => IsBattle ? Battle.artResource : Support.artResource;

        public static CardInstance CreateBattle(Data.BattleCardDef def)
        {
            return new CardInstance { CardId = def.id, Battle = def, CurrentHp = def.maxHp };
        }

        public static CardInstance CreateSupport(Data.SupportCardDef def)
        {
            return new CardInstance { CardId = def.id, Support = def, CurrentHp = def.maxHp };
        }
    }

    /// <summary>Everything that belongs to one player during a battle.</summary>
    public class PlayerState
    {
        public Side Side;
        public string DisplayName;
        public List<CardInstance> Deck = new List<CardInstance>();
        public List<CardInstance> Hand = new List<CardInstance>();
        public List<CardInstance> Discard = new List<CardInstance>();
        public List<CardInstance> Bench = new List<CardInstance>();   // max 3
        public CardInstance Active;
        public int Energy;
        public int Points;
        public bool HasAttackedThisTurn;
        public bool HasRetreatedThisTurn;
        public bool GuaranteedSteal;
        public int EnergyStolenOnTurn = -1;
        public int NextAttackBonus;            // Purnama item bonus (persists until the next attack)

        public bool HasBenchBattleCard
        {
            get
            {
                foreach (var c in Bench)
                    if (c.IsCharacter && !c.IsKnockedOut)
                        return true;
                return false;
            }
        }

        public void Reset()
        {
            Deck.Clear();
            Hand.Clear();
            Bench.Clear();
            Discard.Clear();
            Active = null;
            Energy = 0;
            Points = 0;
            HasAttackedThisTurn = false;
            HasRetreatedThisTurn = false;
            GuaranteedSteal = false;
            EnergyStolenOnTurn = -1;
            NextAttackBonus = 0;
        }
    }
}
