namespace Scoundrel.Core
{
    public enum CombatMode { BareHands, UseWeapon }

    public enum MoveType { RunRoom, PlayCard, NewRun }

    public sealed class Move
    {
        public MoveType Type { get; private set; }

        // For PlayCard
        public int RoomIndex { get; private set; }
        public CombatMode? Mode { get; private set; }

        // For NewRun
        public int Seed { get; private set; }

        private Move() { }

        public static Move RunRoom() => new Move { Type = MoveType.RunRoom };

        public static Move PlayCard(int roomIndex, CombatMode? mode = null) =>
            new Move { Type = MoveType.PlayCard, RoomIndex = roomIndex, Mode = mode };

        public static Move NewRun(int seed) => new Move { Type = MoveType.NewRun, Seed = seed };
    }
}
