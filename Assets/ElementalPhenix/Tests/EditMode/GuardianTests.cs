using System.Collections.Generic;
using ElementalPhenix.Core;
using NUnit.Framework;

namespace ElementalPhenix.Tests
{
    /// <summary>Combats de gardiens : projectiles à esquiver (depuis le 20/12/2026).</summary>
    public class GuardianTests
    {
        GameConfig _cfg;

        [SetUp]
        public void SetUp() => _cfg = GameConfig.CreateDefault();

        GameSimulation StartClassic(uint seed, PhoenixElement element = PhoenixElement.None, GameConfig cfg = null)
        {
            var sim = new GameSimulation(cfg ?? _cfg, new MemoryScoreStorage(), seed, startOnTitle: false) { Element = element };
            sim.Press();
            sim.Step();
            sim.ConsumeEvents();
            return sim;
        }


        /// <summary>Garde le phénix à hauteur fixe, au milieu de l'ouverture, sans battre des ailes.</summary>
        static GameEvents Hold(GameSimulation sim, float y, int steps)
        {
            var all = GameEvents.None;
            for (int i = 0; i < steps && sim.State == GameState.Playing; i++)
            {
                sim.Bird.Y = y;
                sim.Bird.Vy = 0f;
                sim.Step();
                all |= sim.ConsumeEvents();
            }
            return all;
        }

        static void PlayWithBot(GameSimulation sim, float seconds, System.Action<GameSimulation> each = null)
        {
            int steps = (int)(seconds * 60f);
            for (int i = 0; i < steps && sim.State == GameState.Playing; i++)
            {
                if (AutoPilot.ShouldFlap(sim)) sim.Press();
                sim.Step();
                each?.Invoke(sim);
            }
        }

        [Test]
        public void ProjectileHitEndsTheRunUnlessShielded()
        {
            var sim = StartClassic(7);
            sim.Pipes.Clear();
            float y = sim.Bird.CenterY(_cfg);
            sim.Projectiles.Spawn(_cfg.BirdCenterX + 30f, y);
            Hold(sim, sim.Bird.Y, 30);
            Assert.AreEqual(GameState.Dying, sim.State);
            Assert.AreEqual(-1, sim.HitPipeId);

            var shielded = StartClassic(7);
            shielded.Pipes.Clear();
            shielded.ForceBoost(_cfg.StarBoostDuration);
            shielded.Projectiles.Spawn(_cfg.BirdCenterX + 30f, y);
            var events = Hold(shielded, shielded.Bird.Y, 30);
            Assert.AreEqual(GameState.Playing, shielded.State);
            Assert.IsTrue((events & GameEvents.StarShield) != 0);
            Assert.AreEqual(0, shielded.Projectiles.ActiveCount);
        }

        [Test]
        public void ProjectilesOutrunTheScenery()
        {
            var sim = StartClassic(7);
            sim.Pipes.Clear();
            sim.Projectiles.Spawn(200f, 40f);
            sim.Step();
            float moved = 200f - sim.Projectiles[0].X;
            Assert.AreEqual(_cfg.ScrollSpeed * _cfg.Step * (1f + _cfg.ProjectileSpeedRatio), moved, 0.01f);
        }

        [TestCase(0)]
        [TestCase(4)]
        public void GuardianThrowsOneProjectilePerPairAndCanBeBeaten(int stage)
        {
            for (uint seed = 1; seed <= 3; seed++)
            {
                var sim = new GameSimulation(_cfg, new MemoryScoreStorage(), seed);
                sim.StartJourney(stage);
                for (int i = 0; i < 60 && (sim.State != GameState.Ready || sim.IsFadingOut); i++) sim.Step();
                sim.ConsumeEvents();
                int attacks = 0;
                for (int i = 0; i < 60 * 120 && sim.State != GameState.Over; i++)
                {
                    if (AutoPilot.ShouldFlap(sim)) sim.Press();
                    sim.Step();
                    if ((sim.ConsumeEvents() & GameEvents.GuardianAttack) != 0) attacks++;
                }
                Assert.IsTrue(sim.StageCleared, $"étape {stage}, graine {seed} : mort à {sim.Score} / {sim.JourneyGoal}");
                Assert.AreEqual(_cfg.GuardianPairs, attacks);
                Assert.AreEqual(0, sim.Projectiles.ActiveCount, "les projectiles disparaissent quand l'étape est réussie");
            }
        }

        [Test]
        public void NoProjectileOutsideTheJourney()
        {
            var sim = StartClassic(2);
            var all = GameEvents.None;
            PlayWithBot(sim, 40f, s => all |= s.ConsumeEvents());
            Assert.AreEqual(GameEvents.None, all & GameEvents.GuardianAttack);
        }

        [Test]
        public void GuardianElementsCycleThroughTheFive()
        {
            var seen = new HashSet<PhoenixElement>();
            for (int i = 0; i < 5; i++) seen.Add(GameSimulation.GuardianElement(i));
            Assert.AreEqual(5, seen.Count);
            Assert.IsFalse(seen.Contains(PhoenixElement.None));
        }
    }
}
