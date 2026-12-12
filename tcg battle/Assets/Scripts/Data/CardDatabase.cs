using System;
using System.Collections.Generic;
using UnityEngine;

namespace TcgBattle.Data
{
    public enum Element { Dark, Fire }
    public enum CardKind { Battle, Support }
    public enum SupportEffect { MbokSumiBenchPassive, TumbalAnakSingleShot, KucingLiarSingleShot, PurnamaJumatLegiSingleShot }

    [Serializable]
    public class BattleCardDef
    {
        public string id;
        public string displayName;
        public Element element;
        public string artResource;          // path under Assets/Resources, no extension
        public int maxHp;
        public int attack;
        public string attackName;
        public string attackEffectText;     // effect of this attack, when the data carries one
        public string passiveText;          // battle-card passive/special ability (not the attack)
        public int attackEnergyCost;
        public int retreatEnergyCost;
        public string alternateAttackName;
        public int alternateAttack;
        public int alternateAttackEnergyCost;
        public string alternateAttackEffectText;

        public bool HasAttack(int skill) => skill == 0 || skill == 1 && !string.IsNullOrEmpty(alternateAttackName);
        public string SkillName(int skill) => skill == 0 ? attackName : alternateAttackName;
        public int SkillDamage(int skill) => skill == 0 ? attack : alternateAttack;
        public int SkillCost(int skill) => skill == 0 ? attackEnergyCost : alternateAttackEnergyCost;
    }

    [Serializable]
    public class SupportCardDef
    {
        public string id;
        public string displayName;
        public string artResource;
        public int maxHp;                   // 0 for support cards that never sit on the board
        public SupportEffect effect;
        public int effectValue;             // damage / bonus amount for single-shot cards
        public string description;          // concise Indonesian effect text for the preview
    }

    [Serializable]
    public class DeckEntry                 // id + copy count for one deck (bot deck may differ)
    {
        public string cardId;
        public int copies;
    }

    /// <summary>
    /// Central card database. Stats were transcribed from the artist's baked card artwork -
    /// edit values here to rebalance. Deck composition (copies per card, per player) is below.
    /// </summary>
    [CreateAssetMenu(menuName = "TCG Battle/Card Database", fileName = "CardDatabase")]
    public class CardDatabase : ScriptableObject
    {
        public const int DeckSize = 20;

        [Header("Battle cards - stats transcribed from the card artwork")]
        public BattleCardDef[] battleCards =
        {
            new BattleCardDef
            {
                id = "BN", displayName = "Babi Ngepet", element = Element.Dark,
                artResource = "Cards/Babi Ngepet", maxHp = 200, attack = 60,
                attackName = "Mencuri Kekayaan",
                attackEffectText = "Lempar koin. Jika hasilnya gambar, curi 1 Energi dari lawan.",
                attackEnergyCost = 1, retreatEnergyCost = 0,
            },
            new BattleCardDef
            {
                id = "PK", displayName = "Pak Karta", element = Element.Dark,
                artResource = "Cards/Pak Karta", maxHp = 150, attack = 20,
                attackName = "Ingin Kaya", attackEffectText = "Ambil 1 kartu dari draw pile.",
                passiveText = "Kemanusiaan: Mbok Sumi harus ada di Cadangan untuk berubah wujud.",
                attackEnergyCost = 1, retreatEnergyCost = 0,
            },
            new BattleCardDef
            {
                id = "SB", displayName = "Siluman Babi", element = Element.Dark,
                artResource = "Cards/Siluman Babi", maxHp = 300, attack = 120,
                attackName = "Membabi Buta",
                attackEffectText = "Serangan ini juga memberikan 80 damage kepada diri sendiri.",
                attackEnergyCost = 2, retreatEnergyCost = 0,
                alternateAttackName = "Mencuri Kekayaan", alternateAttack = 40, alternateAttackEnergyCost = 1,
                alternateAttackEffectText = "Lempar koin. Jika hasilnya gambar, curi 1 Energi dari lawan.",
            },
            new BattleCardDef
            {
                id = "WD", displayName = "Warga Desa", element = Element.Fire,
                artResource = "Cards/Warga Evo 1", maxHp = 200, attack = 20,
                attackName = "Pukul", attackEffectText = "",
                attackEnergyCost = 1, retreatEnergyCost = 0,
            },
            new BattleCardDef
            {
                id = "PO", displayName = "Pasukan Obor", element = Element.Fire,
                artResource = "Cards/Warga Evo 2", maxHp = 220, attack = 45,
                attackName = "Obor Api", attackEffectText = "Dapatkan 1 energi.",
                passiveText = "Menyelidiki: Menyembuhkan darah sebanyak 20 HP setiap giliran.",
                attackEnergyCost = 1, retreatEnergyCost = 0,
            },
            new BattleCardDef
            {
                id = "AW", displayName = "Amukan Warga", element = Element.Fire,
                artResource = "Cards/Warga Evo 3", maxHp = 240, attack = 60,
                attackName = "Balas Dendam",
                attackEffectText = "Damage bertambah 30 jika lawan berhasil mencuri energi.",
                attackEnergyCost = 2, retreatEnergyCost = 0,
                alternateAttackName = "Serang Balik", alternateAttack = 30, alternateAttackEnergyCost = 1,
            },
        };

        [Header("Support cards - effects from the card artwork")]
        public SupportCardDef[] supportCards =
        {
            new SupportCardDef
            {
                id = "MS", displayName = "Mbok Sumi", artResource = "Cards/Mbok Sumi",
                maxHp = 50,
                effect = SupportEffect.MbokSumiBenchPassive, effectValue = 0,
                description = "Mendukung: Menyembuhkan Babi Ngepet sebanyak 30 HP setiap giliran. Efek ini tidak dapat ditumpuk.",
            },
            new SupportCardDef
            {
                id = "TA", displayName = "Tumbal Anak", artResource = "Cards/Anak",
                maxHp = 0,
                effect = SupportEffect.TumbalAnakSingleShot, effectValue = 0,
                description = "Serangan Babi Ngepet selanjutnya pasti mencuri energi.",
            },
            new SupportCardDef
            {
                id = "KL", displayName = "Kucing Liar", artResource = "Cards/Kucing",
                maxHp = 0,
                effect = SupportEffect.KucingLiarSingleShot, effectValue = 30,
                description = "Menyerang Mbok Sumi yang berada dalam Cadangan lawan sebanyak 30 damage.",
            },
            new SupportCardDef
            {
                id = "PJ", displayName = "Purnama Jumat Legi", artResource = "Cards/Punarma",
                maxHp = 0,
                effect = SupportEffect.PurnamaJumatLegiSingleShot, effectValue = 50,
                description = "Menaikkan serangan Warga berikutnya sebanyak 50 damage. Kartu ini hanya dapat digunakan ketika Babi Ngepet berada di dalam slot aktif lawan.",
            },
        };

        [Header("Player deck: 'Babi Ngepet' series, all Dark (+ support cards)")]
        public DeckEntry[] playerDeck =
        {
            new DeckEntry { cardId = "PK", copies = 4 },
            new DeckEntry { cardId = "BN", copies = 4 },
            new DeckEntry { cardId = "SB", copies = 4 },
            new DeckEntry { cardId = "MS", copies = 4 },
            new DeckEntry { cardId = "TA", copies = 4 },
        };

        [Header("Bot deck: 'Warga' series, all Fire (+ support cards)")]
        public DeckEntry[] botDeck =
        {
            new DeckEntry { cardId = "WD", copies = 4 },
            new DeckEntry { cardId = "PO", copies = 4 },
            new DeckEntry { cardId = "AW", copies = 4 },
            new DeckEntry { cardId = "PJ", copies = 4 },
            new DeckEntry { cardId = "KL", copies = 4 },
        };

        // Canonical deck lists from the requirements sheet. BattleManager validates the
        // serialized lists above against these and falls back to these lists if an asset
        // was edited or left stale, so a match can never start with an illegal deck.
        public static readonly DeckEntry[] RequiredPlayerDeck =
        {
            new DeckEntry { cardId = "PK", copies = 4 },
            new DeckEntry { cardId = "BN", copies = 4 },
            new DeckEntry { cardId = "SB", copies = 4 },
            new DeckEntry { cardId = "MS", copies = 4 },
            new DeckEntry { cardId = "TA", copies = 4 },
        };

        public static readonly DeckEntry[] RequiredBotDeck =
        {
            new DeckEntry { cardId = "WD", copies = 4 },
            new DeckEntry { cardId = "PO", copies = 4 },
            new DeckEntry { cardId = "AW", copies = 4 },
            new DeckEntry { cardId = "PJ", copies = 4 },
            new DeckEntry { cardId = "KL", copies = 4 },
        };

        [TextArea(3, 8)] public string rulesText =
            "Start with 5 cards, 1 Basic Active character and up to 3 Basic Benched characters.\n" +
            "The first player skips drawing, gaining energy and attacking on the first turn.\n" +
            "Draw 1 and gain 1 energy per turn. Hold up to 10 cards and 4 energy.\n" +
            "Retreat once per turn for free. An attack ends your turn.\n" +
            "Knockouts score 1 point. Reach 3 points or leave your opponent with no characters to win.";

        public BattleCardDef GetBattleCard(string id)
        {
            foreach (var def in battleCards)
                if (def.id == id)
                    return def;
            return null;
        }

        public SupportCardDef GetSupportCard(string id)
        {
            foreach (var def in supportCards)
                if (def.id == id)
                    return def;
            return null;
        }

        /// <summary>Total copies of every card in one deck list (should equal deckSize).</summary>
        public static int CountDeckCopies(DeckEntry[] entries)
        {
            int total = 0;
            if (entries != null)
                foreach (var e in entries)
                    if (e != null)
                        total += e.copies;
            return total;
        }

        /// <summary>Returns a fresh copy of the requirements' 20-card list for one side.</summary>
        public static DeckEntry[] CreateRequiredDeck(bool playerSide)
        {
            var source = playerSide ? RequiredPlayerDeck : RequiredBotDeck;
            var copy = new DeckEntry[source.Length];
            for (int i = 0; i < source.Length; i++)
                copy[i] = new DeckEntry { cardId = source[i].cardId, copies = source[i].copies };
            return copy;
        }

        /// <summary>
        /// Validates an exact 20-card list against the requirements: total size, exact
        /// per-card copies, no duplicate entries, and no cards from the opposing roster.
        /// Returns null when valid, otherwise a human-readable error.
        /// </summary>
        public static string ValidateDeck(DeckEntry[] entries, bool playerSide)
        {
            if (entries == null)
                return "Deck list is null.";
            if (CountDeckCopies(entries) != DeckSize)
                return $"Deck has {CountDeckCopies(entries)} cards; expected {DeckSize}.";

            var expected = playerSide ? RequiredPlayerDeck : RequiredBotDeck;
            var counts = new Dictionary<string, int>();
            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.cardId))
                    return "Deck contains an entry with no card id.";
                if (counts.ContainsKey(entry.cardId))
                    return $"Deck contains duplicate entries for '{entry.cardId}'.";
                counts[entry.cardId] = entry.copies;
            }

            foreach (var required in expected)
            {
                if (!counts.TryGetValue(required.cardId, out int actual) || actual != required.copies)
                {
                    counts.TryGetValue(required.cardId, out actual);
                    return $"Deck has {actual} x '{required.cardId}'; expected {required.copies}.";
                }
                counts.Remove(required.cardId);
            }

            if (counts.Count > 0)
            {
                foreach (var unexpected in counts.Keys)
                    return $"Deck contains card from outside the required roster: '{unexpected}'.";
            }
            return null;
        }
    }
}
