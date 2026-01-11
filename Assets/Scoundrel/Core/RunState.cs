using System.Collections.Generic;

namespace Scoundrel.Core
{
    public sealed class RunState
    {
        public const int MaxHealth = 20;

        public int Hp { get; set; } = MaxHealth;

        // Top of deck is index 0 for simplicity.
        public List<Card> Deck { get; } = new();
        public List<Card> Room { get; } = new();
        public List<Card> Discard { get; } = new();

        // Turn/room constraints
        public bool RanPreviousRoom { get; set; } = false;
        public bool PotionUsedThisTurn { get; set; } = false;

        // How many card resolutions remain in the current turn.
        // Usually 3 when room has 4, but at end-of-deck we may resolve all remaining.
        public int ActionsRemaining { get; set; } = 0;

        // Weapon + trophies (monsters stacked on weapon in physical play)
        public Card? EquippedWeapon { get; set; } = null;
        public int? WeaponLastDefeatedValue { get; set; } = null;
        public List<Card> WeaponTrophies { get; } = new();
    }
}
