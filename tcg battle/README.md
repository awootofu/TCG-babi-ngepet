# KISATARA battle prototype

Open this Unity 2022.3 project, load `Assets/Scenes/BattleScene.unity`, and press Play. The scene assigns you Babi Ngepet and the bot Warga Desa. The board selects the Desktop, iPad, or Phone composition from the available screen aspect.

## Controls

- Pick a Basic character for **Aktif**. Add up to three more Basics to **Cadangan**, then press **Mulai** to reveal both sides.
- Click or drag a Basic from your hand to place it in Cadangan. Click an evolution card to use the first eligible character, or drag it onto a specific character to choose the target.
- Click an Item in your hand or drag it to **Buang**. The effect resolves immediately or is queued for the attack specified on the card.
- To retreat, drag a Cadangan character onto Aktif or drag the Aktif character onto an occupied Cadangan slot. After a KO, tap or drag the Cadangan character you want to promote. Select your Aktif character and choose an attack to end your turn, or select **Akhiri giliran** to pass.

## Battle rules

Each side has 20 cards, with four copies of each of its five cards. The opening hand contains five cards and at least one Basic. The first player starts in the main phase on their first turn and skips drawing, gaining energy, and attacking. Later turns draw one card and add one energy. The shared pool holds four energy and the hand holds ten cards. Excess draws go to Buang. An empty deck simply skips the draw.

Retreat is free once per turn. A character can evolve once per turn starting after the turn it was placed. Evolution is unavailable on the first turn of the match and preserves damage already taken. The Pak Karta line requires Mbok Sumi in Cadangan for both changes of form.

An attack uses the printed damage and ends the turn. A defeated character and its previous forms go to Buang. Each knockout scores one point, including a knockout in Cadangan. A player wins at three points or when the opponent runs out of characters in play. Simultaneously reaching three points is a tie.

## Card effects

| Card | HP | Skills and effects |
|---|---:|---|
| Pak Karta | 150 | Ingin Kaya costs 1, deals 20, and draws a card. |
| Babi Ngepet | 200 | Mencuri Kekayaan costs 1 and deals 60. Heads steals one energy. |
| Siluman Babi | 300 | Membabi Buta costs 2, deals 120, and deals 80 recoil. Mencuri Kekayaan costs 1, deals 40, and steals one energy on heads. |
| Warga Desa | 200 | Pukul costs 1 and deals 20. |
| Pasukan Obor | 220 | Obor Api costs 1, deals 45, and grants one energy. Menyelidiki heals 20. |
| Amukan Warga | 240 | Balas Dendam costs 2 and deals 60 plus 30 after a successful opposing theft. Serang Balik costs 1 and deals 30. |
| Mbok Sumi | 50 | Mendukung heals Babi Ngepet by 30 while Mbok Sumi is in play. Extra copies of Mendukung do not stack. |
| Tumbal Anak | | Guarantees the next Babi Ngepet theft when the opponent has energy. |
| Kucing Liar | | Deals 30 to Mbok Sumi in the opponent's Cadangan. |
| Purnama Jumat Legi | | Grants +50 to the next Warga attack. Requires an opposing active Babi Ngepet when played. |

Healing passives resolve at the start of their owner's turn. Balas Dendam checks whether energy was stolen on the immediately preceding opposing turn. Stolen energy enters the attacker's side-specific pool. Kucing Liar hits the first eligible Mbok Sumi in Cadangan.

## Assets and checks

The three playmats, card faces, card back, and energy icons come from the Figma device layouts and **Da Cards & Energy**. The Unity project serves them from `Assets/Resources`.

Balance data lives in `Assets/Scripts/Data/CardDatabase.cs` and `Assets/Resources/CardDatabase.asset`. Use **TCG Battle → Refresh Card Database Asset** after changing the defaults. **TCG Battle → Run Balance Tests** checks the current game rules and writes `.stage1-tests/balance_results.txt` inside this project.
