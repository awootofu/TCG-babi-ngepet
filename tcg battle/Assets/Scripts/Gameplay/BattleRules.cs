namespace TcgBattle.Gameplay
{
    /// <summary>
    /// Card forms, printed effects and match limits.
    /// No Unity APIs - all methods are static and side-effect free.
    /// </summary>
    public static class BattleRules
    {
        public const int BenchLimit = 3;
        public const int HandLimit = 10;
        public const int StartingHandSize = 5;
        public const int EnergyPerTurn = 1;
        public const int EnergyCap = 4;
        public const int PointsToWin = 3;

        // Printed card effects (KISATARA balance update).
        public const int PasukanOborEnergyGain = 1;
        public const int SilumanBabiRecoil = 80;
        public const int PasukanOborHealPerTurn = 20;
        public const int MbokSumiHealPerTurn = 30;
        public const int AmukanWargaRetaliation = 30;

        // Warga Desa > Pasukan Obor > Amukan Warga. The two evolved battle cards
        // may only enter the active slot through this line, never as a normal play.
        public const string WargaBasicId = "WD";
        public const string WargaEvolution1Id = "PO";
        public const string WargaEvolution2Id = "AW";

        // Pak Karta's evolution line: Pak Karta > Babi Ngepet > Siluman Babi.
        // Both transformations require Mbok Sumi on the Bench.
        public const string PakKartaId = "PK";
        public const string MbokSumiId = "MS";
        public const string BabiNgepetId = "BN";
        public const string SilumanBabiId = "SB";

        /// <summary>
        /// Evolution keeps the damage already taken, measured against the old card's
        /// printed maximum. The result is clamped to the evolved card's valid HP range.
        /// </summary>
        public static int EvolutionHpAfterDamage(int oldMaxHp, int oldCurrentHp, int newMaxHp)
        {
            int damageTaken = oldMaxHp - oldCurrentHp;
            int newCurrentHp = newMaxHp - damageTaken;
            if (newCurrentHp < 0)
                return 0;
            if (newCurrentHp > newMaxHp)
                return newMaxHp;
            return newCurrentHp;
        }

        public static string EvolutionSource(string cardId)
        {
            if (cardId == WargaEvolution1Id)
                return WargaBasicId;
            if (cardId == WargaEvolution2Id)
                return WargaEvolution1Id;
            if (cardId == BabiNgepetId)
                return PakKartaId;
            if (cardId == SilumanBabiId)
                return BabiNgepetId;
            return null;
        }

        public static string EvolutionTarget(string cardId)
        {
            if (cardId == WargaBasicId)
                return WargaEvolution1Id;
            if (cardId == WargaEvolution1Id)
                return WargaEvolution2Id;
            if (cardId == PakKartaId)
                return BabiNgepetId;
            if (cardId == BabiNgepetId)
                return SilumanBabiId;
            return null;
        }

        public static bool IsEvolutionOnly(CardInstance card)
        {
            return card != null && card.IsBattle && EvolutionSource(card.CardId) != null;
        }

        /// <summary>
        /// Cards that may be put into the active slot without an evolution. Basic
        /// cards qualify; PO/AW and BN/SB are evolution-only and must be played from
        /// hand onto their matching source card.
        /// </summary>
        public static bool CanEnterActiveDirectly(CardInstance card)
        {
            return card != null && card.IsCharacter && !card.IsKnockedOut && !IsEvolutionOnly(card);
        }

        public static int ComputeDamage(CardInstance attacker, CardInstance defender, int attackBonus, int skill = 0)
        {
            if (attacker?.Battle == null || defender == null || !defender.IsCharacter ||
                !attacker.Battle.HasAttack(skill))
                return 0;
            return attacker.Battle.SkillDamage(skill) + attackBonus;
        }
    }
}
