using UnityEngine;

namespace TcgBattle.UI
{
    // Positions measured from the three frames in Figma. Coordinates start at the top left.
    internal sealed class BattleBoardLayout
    {
        internal readonly string Name;
        internal readonly Vector2 Size;
        internal readonly Vector2 PlayerHand;
        internal readonly Vector2 BotHand;
        internal readonly float HandCardWidth;
        internal readonly float HandSpread;
        internal readonly float Divider;
        internal readonly Rect[] BotZones;
        internal readonly Rect[] PlayerZones;
        internal readonly Vector2[] BotEnergy;
        internal readonly Vector2[] PlayerEnergy;
        internal readonly float EnergyDiameter;
        internal readonly Rect Settings;
        internal readonly Rect Pause;
        internal readonly Rect EndTurn;

        // Each zone array is Active, three Bench slots, Deck, then Discard.
        private BattleBoardLayout(string name, Vector2 size, Vector2 playerHand, Vector2 botHand,
            float handCardWidth, float handSpread, float divider, Rect[] botZones, Rect[] playerZones,
            Vector2[] botEnergy, Vector2[] playerEnergy, float energyDiameter, Rect settings, Rect pause, Rect endTurn)
        {
            Name = name;
            Size = size;
            PlayerHand = playerHand;
            BotHand = botHand;
            HandCardWidth = handCardWidth;
            HandSpread = handSpread;
            Divider = divider;
            BotZones = botZones;
            PlayerZones = playerZones;
            BotEnergy = botEnergy;
            PlayerEnergy = playerEnergy;
            EnergyDiameter = energyDiameter;
            Settings = settings;
            Pause = pause;
            EndTurn = endTurn;
        }

        internal static BattleBoardLayout ForAspect(float aspect)
            => aspect >= 1.2f ? Desktop : aspect >= 0.60f ? Tablet : Phone;

        private static readonly BattleBoardLayout Desktop = new BattleBoardLayout(
            "Desktop", new Vector2(1250, 667), new Vector2(217, 566), new Vector2(1033, 101), 94, 306, 335,
            new[] { Z(578, 189, 88, 124), Z(473, 38, 88, 124), Z(578, 38, 88, 124), Z(682, 38, 88, 124),
                Z(240, 189, 88, 124), Z(915, 189, 88, 124) },
            new[] { Z(575, 360, 88, 119), Z(478, 501, 88, 119), Z(575, 501, 88, 119), Z(672, 501, 88, 119),
                Z(911, 358, 88, 124), Z(237, 358, 88, 124) },
            Grid(256, 72, 57, 57), Grid(926, 541, 57, 57), 36,
            Z(23, 15, 45, 45), Z(81, 15, 46, 46), Z(1027, 361, 185, 45));

        private static readonly BattleBoardLayout Tablet = new BattleBoardLayout(
            "Tablet", new Vector2(750, 1000), new Vector2(375, 924), new Vector2(373, 51), 133, 432, 504,
            new[] { Z(312, 316, 130, 176), Z(168, 124, 130, 177), Z(312, 124, 130, 177), Z(455, 124, 131, 177),
                Z(105, 315, 127, 177), Z(520, 315, 127, 177) },
            new[] { Z(309, 516, 131, 177), Z(167, 706, 130, 178), Z(310, 706, 131, 178), Z(454, 706, 131, 178),
                Z(520, 516, 127, 177), Z(105, 516, 127, 177) },
            Grid(53, 180, 66, 66), Grid(632, 763, 66, 65), 50,
            Z(16, 853, 55, 56), Z(16, 920, 55, 55), Z(16, 712, 138, 33));

        private static readonly BattleBoardLayout Phone = new BattleBoardLayout(
            "Phone", new Vector2(463, 1000), new Vector2(231, 925), new Vector2(232, 70), 95, 293, 506,
            new[] { Z(184, 369, 96, 130), Z(79, 200, 96, 130), Z(184, 200, 96, 130), Z(289, 200, 96, 130),
                Z(337, 369, 95, 130), Z(34, 369, 93, 130) },
            new[] { Z(184, 514, 96, 130), Z(79, 668, 96, 130), Z(184, 668, 96, 130), Z(289, 668, 96, 130),
                Z(337, 514, 95, 130), Z(34, 514, 93, 130) },
            Grid(420, 167, 0, 50), Grid(420, 695, 0, 50), 37,
            Z(13, 689, 51, 50), Z(13, 748, 51, 50), Z(159, 815, 141, 34));

        private static Rect Z(float x, float y, float width, float height) => new Rect(x, y, width, height);

        // The frames place the first token in the last socket.
        private static Vector2[] Grid(float x, float y, float dx, float dy)
            => dx == 0 ? new[] { new Vector2(x, y + 3 * dy), new Vector2(x, y + 2 * dy),
                new Vector2(x, y + dy), new Vector2(x, y) }
                : new[] { new Vector2(x + dx, y + dy), new Vector2(x, y + dy),
                    new Vector2(x + dx, y), new Vector2(x, y) };
    }
}
