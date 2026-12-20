using System;

namespace ElementalPhenix.Core
{
    /// <summary>États de la machine de jeu (§5).</summary>
    public enum GameState
    {
        Title,
        Ready,
        Playing,
        Dying,
        Over,
        Paused,
    }

    public enum BirdColor
    {
        Yellow,
        Red,
        Blue,
    }

    /// <summary>Décors tirés au hasard à chaque partie (§8.2, étendu).</summary>
    public enum Theme
    {
        Day,
        Night,
        City,
        Japan,
        Storm,
        Snow,
        Jungle,
        Sky,
        Ocean,
    }

    public enum Medal
    {
        None,
        Bronze,
        Silver,
        Gold,
        Platinum,
    }

    /// <summary>
    /// Événements émis par la simulation pendant un ou plusieurs pas, consommés
    /// une fois par image par l'audio et le rendu.
    /// </summary>
    [Flags]
    public enum GameEvents
    {
        None = 0,
        Flap = 1 << 0,
        Point = 1 << 1,
        Hit = 1 << 2,
        Die = 1 << 3,
        Swoosh = 1 << 4,
        NewRun = 1 << 5,
        StateChanged = 1 << 6,
        Star = 1 << 7,
        /// <summary>L'oiseau a frôlé un tuyau sans le toucher.</summary>
        NearMiss = 1 << 8,
        /// <summary>Le score vient d'atteindre le seuil d'une médaille.</summary>
        Milestone = 1 << 9,
        /// <summary>Premier tap d'une partie : READY devient PLAYING.</summary>
        RunStarted = 1 << 10,
        /// <summary>L'oiseau a touché un tuyau sous l'effet d'une étoile : l'étoile est perdue, la partie continue.</summary>
        StarShield = 1 << 11,
        /// <summary>Objectif d'une étape du Voyage atteint.</summary>
        StageCleared = 1 << 12,
        /// <summary>Un éclat d'élément a été ramassé.</summary>
        Shard = 1 << 13,
        /// <summary>La jauge de braises est pleine : la prochaine chute sera une renaissance.</summary>
        EmbersFull = 1 << 14,
        /// <summary>Le phénix renaît de ses cendres : la partie reprend avec le même score.</summary>
        Rebirth = 1 << 15,
        /// <summary>Le gardien du monde apparaît (dernières paires d'une étape du Voyage).</summary>
        Guardian = 1 << 16,
        /// <summary>La jauge d'élément est pleine : le pouvoir du phénix se déclenchera à l'approche du prochain obstacle.</summary>
        PowerReady = 1 << 17,
        /// <summary>Le pouvoir d'élément vient de se déclencher (<see cref="GameSimulation.PowerPipeId"/> : la paire visée).</summary>
        ElementPower = 1 << 18,
        /// <summary>Pas de l'ombre : le phénix a touché l'obstacle visé et réapparaît au milieu de l'ouverture.</summary>
        ShadowStep = 1 << 19,
        /// <summary>Le phénix a touché une orbe : il prend son élément (<see cref="GameSimulation.Attunement"/>).</summary>
        Attune = 1 << 20,
        /// <summary>Le phénix a franchi une porte d'élément ouverte par son élément.</summary>
        GateOpened = 1 << 21,
        /// <summary>Le gardien vient de lancer un projectile.</summary>
        GuardianAttack = 1 << 22,
        /// <summary>Une porte d'élément et ses orbes viennent d'apparaître.</summary>
        GateSpawned = 1 << 23,
    }

    public static class Medals
    {
        public static Medal For(int score, GameConfig cfg)
        {
            if (score >= cfg.MedalPlatinum) return Medal.Platinum;
            if (score >= cfg.MedalGold) return Medal.Gold;
            if (score >= cfg.MedalSilver) return Medal.Silver;
            if (score >= cfg.MedalBronze) return Medal.Bronze;
            return Medal.None;
        }
    }
}
