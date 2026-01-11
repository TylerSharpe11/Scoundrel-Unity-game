using System.Collections.Generic;

namespace Scoundrel.Core
{
    public static class DeckBuilder
    {
        /// <summary>
        /// Classic rules: remove all Jokers, red face cards, and red aces.
        /// Result: Monsters (♣♠ 2-A), Weapons (♦ 2-10), Potions (♥ 2-10).
        /// </summary>
        public static List<Card> BuildClassicDeck()
        {
            var deck = new List<Card>(44);

            // Monsters: Clubs + Spades 2..Ace(14)
            foreach (var suit in new[] { Suit.Clubs, Suit.Spades })
            {
                for (int r = 2; r <= 14; r++)
                    deck.Add(new Card(suit, r));
            }

            // Weapons: Diamonds 2..10
            for (int r = 2; r <= 10; r++)
                deck.Add(new Card(Suit.Diamonds, r));

            // Potions: Hearts 2..10
            for (int r = 2; r <= 10; r++)
                deck.Add(new Card(Suit.Hearts, r));

            return deck;
        }
    }
}
