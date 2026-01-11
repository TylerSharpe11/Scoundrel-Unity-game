using System;

namespace Scoundrel.Core
{
    public enum Suit { Clubs, Diamonds, Hearts, Spades }
    public enum CardKind { Monster, Weapon, Potion }

    /// <summary>
    /// Rank: 2-14 (Ace = 14). In classic Scoundrel, Hearts/Diamonds only use 2-10.
    /// Compatible with Unity projects compiling under C# 9 (no record struct).
    /// </summary>
    public readonly struct Card : IEquatable<Card>
    {
        public Suit Suit { get; }
        public int Rank { get; }

        public Card(Suit suit, int rank)
        {
            Suit = suit;
            Rank = rank;
        }

        public CardKind Kind => Suit switch
        {
            Suit.Clubs or Suit.Spades => CardKind.Monster,
            Suit.Diamonds => CardKind.Weapon,
            Suit.Hearts => CardKind.Potion,
            _ => throw new ArgumentOutOfRangeException()
        };

        public int Value => Rank;

        public static string RankToString(int rank) => rank switch
        {
            <= 10 => rank.ToString(),
            11 => "J",
            12 => "Q",
            13 => "K",
            14 => "A",
            _ => "?"
        };

        public static char SuitToChar(Suit s) => s switch
        {
            Suit.Clubs => '♣',
            Suit.Spades => '♠',
            Suit.Diamonds => '♦',
            Suit.Hearts => '♥',
            _ => '?'
        };

        public string ToShortString() => $"{RankToString(Rank)}{SuitToChar(Suit)}";

        public bool Equals(Card other) => Suit == other.Suit && Rank == other.Rank;
        public override bool Equals(object obj) => obj is Card other && Equals(other);

        public override int GetHashCode()
        {
            unchecked { return ((int)Suit * 397) ^ Rank; }
        }

        public static bool operator ==(Card a, Card b) => a.Equals(b);
        public static bool operator !=(Card a, Card b) => !a.Equals(b);
    }
}
