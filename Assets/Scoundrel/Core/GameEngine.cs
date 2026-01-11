using System;
using System.Collections.Generic;

namespace Scoundrel.Core
{
    public sealed class ApplyResult
    {
        public bool StateChanged { get; }
        public bool RunEnded { get; }
        public bool PlayerWon { get; }
        public IReadOnlyList<string> Log { get; }

        public ApplyResult(bool stateChanged, bool runEnded, bool playerWon, IReadOnlyList<string> log)
        {
            StateChanged = stateChanged;
            RunEnded = runEnded;
            PlayerWon = playerWon;
            Log = log;
        }
    }

    public sealed class GameEngine
    {
        public RunState State { get; private set; }

        public GameEngine(RunState state) => State = state;

        public static GameEngine CreateNew(int seed)
        {
            var s = new RunState();
            var deck = DeckBuilder.BuildClassicDeck().ToArray();
            ShuffleUtil.ShuffleInPlace(deck, new SystemRng(seed));
            s.Deck.AddRange(deck);

            DealFreshRoom(s);
            return new GameEngine(s);
        }

        public bool CanRunNow()
        {
            // Classic: you choose run vs face at the start of a turn with 4 cards,
            // and you cannot run twice in a row.
            return State.Room.Count == 4 && State.ActionsRemaining == 3 && !State.RanPreviousRoom;
        }

        public bool HasWeapon => State.EquippedWeapon != null;

        public bool WouldWeaponBreakOn(Card monster)
        {
            if (!HasWeapon) return false;
            if (State.WeaponLastDefeatedValue == null) return false;
            return monster.Value >= State.WeaponLastDefeatedValue.Value;
        }

        public ApplyResult Apply(Move move)
        {
            var log = new List<string>();
            bool changed = false;

            switch (move.Type)
            {
                case MoveType.RunRoom:
                    changed = TryRunRoom(log);
                    break;

                case MoveType.PlayCard:
                    changed = TryPlayCard(move.RoomIndex, move.Mode, log);
                    break;

                case MoveType.NewRun:
                    State = CreateNew(move.Seed).State;
                    changed = true;
                    log.Add($"New run (seed {move.Seed}).");
                    break;

                default:
                    log.Add("Unknown move.");
                    break;
            }


            // End checks
            bool ended = false;
            bool won = false;

            if (State.Hp <= 0)
            {
                ended = true;
                won = false;
                log.Add("You died. Game over.");
            }
            else if (State.Deck.Count == 0 && State.Room.Count == 0 && State.ActionsRemaining == 0)
            {
                ended = true;
                won = true;
                log.Add("Dungeon cleared! You win.");
            }

            return new ApplyResult(changed, ended, won, log);
        }

        private static void DealFreshRoom(RunState s)
        {
            s.Room.Clear();
            DrawIntoRoom(s, 4);

            // Starting a turn resets potion rule
            s.PotionUsedThisTurn = false;

            // If we got 4 cards, we resolve 3 and carry 1.
            // If the deck is short and we got fewer than 4, resolve all of them.
            s.ActionsRemaining = (s.Room.Count == 4) ? 3 : s.Room.Count;
        }

        private bool TryRunRoom(List<string> log)
        {
            if (!CanRunNow())
            {
                log.Add("Cannot run right now.");
                return false;
            }

            // Put all 4 room cards at bottom of the deck
            State.Deck.AddRange(State.Room);
            State.Room.Clear();

            State.RanPreviousRoom = true;
            State.PotionUsedThisTurn = false;

            DrawIntoRoom(State, 4);
            State.ActionsRemaining = (State.Room.Count == 4) ? 3 : State.Room.Count;

            log.Add("You ran from the room (cards moved to bottom).");
            return true;
        }

        private bool TryPlayCard(int roomIndex, CombatMode? mode, List<string> log)
        {
            if (roomIndex < 0 || roomIndex >= State.Room.Count)
            {
                log.Add("Invalid card selection.");
                return false;
            }
            if (State.ActionsRemaining <= 0)
            {
                log.Add("No actions remaining right now.");
                return false;
            }

            var card = State.Room[roomIndex];

            // You have chosen to face the room, so you are no longer "consecutively running".
            // This matters only for the next room’s run permission.
            State.RanPreviousRoom = false;

            // Remove from room (we’ll discard/stack it depending on resolution)
            State.Room.RemoveAt(roomIndex);

            switch (card.Kind)
            {
                case CardKind.Weapon:
                    ResolveWeapon(card, log);
                    break;

                case CardKind.Potion:
                    ResolvePotion(card, log);
                    break;

                case CardKind.Monster:
                    ResolveMonster(card, mode ?? CombatMode.BareHands, log);
                    break;

                default:
                    log.Add("Unknown card kind.");
                    break;
            }

            State.ActionsRemaining--;

            // If turn completed, advance
            AdvanceIfTurnComplete(log);

            return true;
        }

        private void ResolveWeapon(Card weapon, List<string> log)
        {
            // Discard previous weapon + trophies
            if (State.EquippedWeapon != null)
            {
                State.Discard.Add(State.EquippedWeapon.Value);
                State.Discard.AddRange(State.WeaponTrophies);
                State.WeaponTrophies.Clear();
                State.WeaponLastDefeatedValue = null;
            }

            State.EquippedWeapon = weapon;
            State.WeaponLastDefeatedValue = null;
            State.WeaponTrophies.Clear();

            log.Add($"Equipped weapon {weapon.ToShortString()} (value {weapon.Value}).");
        }

        private void ResolvePotion(Card potion, List<string> log)
        {
            if (State.PotionUsedThisTurn)
            {
                State.Discard.Add(potion);
                log.Add($"Potion {potion.ToShortString()} discarded (already used a potion this turn).");
                return;
            }

            int before = State.Hp;
            State.Hp = Math.Min(RunState.MaxHealth, State.Hp + potion.Value);
            int healed = State.Hp - before;

            State.PotionUsedThisTurn = true;
            State.Discard.Add(potion);

            log.Add($"Used potion {potion.ToShortString()} (healed {healed}, HP {before} → {State.Hp}).");
        }

        private void ResolveMonster(Card monster, CombatMode mode, List<string> log)
        {
            int m = monster.Value;

            if (mode == CombatMode.UseWeapon && State.EquippedWeapon != null)
            {
                int w = State.EquippedWeapon.Value.Value;
                int damage = Math.Max(0, m - w);

                bool breaks = (State.WeaponLastDefeatedValue != null && m >= State.WeaponLastDefeatedValue.Value);

                State.Hp -= damage;

                if (breaks)
                {
                    // Weapon breaks: discard weapon + trophies + this monster
                    State.Discard.Add(State.EquippedWeapon.Value);
                    State.Discard.AddRange(State.WeaponTrophies);
                    State.Discard.Add(monster);

                    State.EquippedWeapon = null;
                    State.WeaponTrophies.Clear();
                    State.WeaponLastDefeatedValue = null;

                    log.Add($"Fought {monster.ToShortString()} with weapon (took {damage}). Weapon broke!");
                }
                else
                {
                    // Weapon survives: stack monster on weapon
                    State.WeaponTrophies.Add(monster);
                    State.WeaponLastDefeatedValue = m;
                    log.Add($"Slayed {monster.ToShortString()} with weapon (took {damage}).");
                }
            }
            else
            {
                // Barehanded
                State.Hp -= m;
                State.Discard.Add(monster);
                log.Add($"Fought {monster.ToShortString()} barehanded (took {m}).");
            }
        }

        private void AdvanceIfTurnComplete(List<string> log)
        {
            if (State.ActionsRemaining > 0) return;

            // If deck empty: resolve all remaining room cards to finish.
            if (State.Deck.Count == 0)
            {
                if (State.Room.Count > 0)
                {
                    State.PotionUsedThisTurn = false;
                    State.ActionsRemaining = State.Room.Count;
                    log.Add("End of deck: resolve remaining cards.");
                }
                return;
            }

            // Deck still has cards: start next room/turn.
            State.PotionUsedThisTurn = false;

            if (State.Room.Count == 0)
            {
                // If we somehow emptied the room (only happens when the room had <4 near deck end),
                // deal a full new room.
                DrawIntoRoom(State, 4);
                State.ActionsRemaining = (State.Room.Count == 4) ? 3 : State.Room.Count;
                log.Add("New room dealt.");
                return;
            }

            // Normal case: carry 1 card, deal 3 new (or fewer if deck runs out)
            int need = Math.Max(0, 4 - State.Room.Count); // should be 3 when room has 1
            DrawIntoRoom(State, need);

            // If we successfully made a 4-card room, resolve 3; otherwise resolve all remaining.
            State.ActionsRemaining = (State.Room.Count == 4) ? 3 : State.Room.Count;

            log.Add("Advanced to next room.");
        }

        private static void DrawIntoRoom(RunState s, int count)
        {
            for (int i = 0; i < count && s.Deck.Count > 0; i++)
            {
                s.Room.Add(s.Deck[0]);
                s.Deck.RemoveAt(0);
            }
        }
    }
}
