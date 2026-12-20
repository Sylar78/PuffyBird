using System.Collections.Generic;
using ElementalPhenix.Core;
using NUnit.Framework;

namespace ElementalPhenix.Tests
{
    /// <summary>Portes d'élément, orbes et projectiles du gardien (cœur du jeu depuis le 20/12/2026).</summary>
    public class GateTests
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

        /// <summary>Une seule paire, juste devant le phénix, ouverture centrée sur lui et scellée par <paramref name="gate"/>.</summary>
        GameSimulation FacingAGate(PhoenixElement element, PhoenixElement gate)
        {
            var sim = StartClassic(4, element);
            sim.Pipes.Clear();
            sim.Orbs.Clear();
            sim.Stars.Clear();
            sim.Shards.Clear();
            int top = (int)(sim.Bird.CenterY(_cfg) - _cfg.PipeGap * 0.5f);
            sim.Pipes.Spawn(_cfg.BirdCenterX + _cfg.BirdRadius + 4f, top);
            sim.Pipes.Last.Gate = gate;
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
        public void ClosedGateStopsThePhoenix()
        {
            var sim = FacingAGate(PhoenixElement.Fire, PhoenixElement.Water);
            int id = sim.Pipes.Last.Id;
            Hold(sim, sim.Bird.Y, 60);
            Assert.AreEqual(GameState.Dying, sim.State);
            Assert.AreEqual(id, sim.HitPipeId);
        }

        [Test]
        public void MatchingElementOpensTheGate()
        {
            var sim = FacingAGate(PhoenixElement.Water, PhoenixElement.Water);
            var events = Hold(sim, sim.Bird.Y, 60);
            Assert.AreEqual(GameState.Playing, sim.State);
            Assert.AreEqual(1, sim.Score);
            Assert.IsTrue((events & GameEvents.GateOpened) != 0);
        }

        [Test]
        public void StarShieldsAgainstAClosedGate()
        {
            var sim = FacingAGate(PhoenixElement.Fire, PhoenixElement.Shadow);
            sim.ForceBoost(_cfg.StarBoostDuration);
            var events = Hold(sim, sim.Bird.Y, 60);
            Assert.AreEqual(GameState.Playing, sim.State);
            Assert.IsTrue((events & GameEvents.StarShield) != 0);
        }

        [Test]
        public void TouchingAnOrbAttunesAndRemovesItsPartner()
        {
            var sim = StartClassic(6, PhoenixElement.Fire);
            sim.Pipes.Clear();
            sim.Orbs.Clear();
            Assert.AreEqual(PhoenixElement.Fire, sim.Attunement);
            float x = _cfg.BirdCenterX + 2f;
            float y = sim.Bird.CenterY(_cfg);
            sim.Orbs.Spawn(x, y, PhoenixElement.Light);
            sim.Orbs.Spawn(x, y + 60f, PhoenixElement.Shadow);
            var events = Hold(sim, sim.Bird.Y, 1);
            Assert.AreEqual(PhoenixElement.Light, sim.Attunement);
            Assert.IsTrue((events & GameEvents.Attune) != 0);
            Assert.AreEqual(0, sim.Orbs.ActiveCount, "le choix est fait : l'autre orbe disparaît");
        }

        [Test]
        public void EveryGateComesWithTwoDifferentOrbsAndNeedsANewElement()
        {
            int gates = 0;
            for (uint seed = 1; seed <= 4; seed++)
            {
                var sim = StartClassic(seed, PhoenixElement.Wind);
                var planned = PhoenixElement.Wind;
                int lastId = -1;
                PlayWithBot(sim, 40f, s =>
                {
                    ref var p = ref s.Pipes.Last;
                    if (p.Id == lastId) return;
                    lastId = p.Id;
                    if (p.Gate == PhoenixElement.None) return;
                    gates++;
                    Assert.AreEqual(PipeKind.Pair, p.Kind);
                    Assert.AreEqual(0f, p.MoveAmplitude);
                    Assert.AreNotEqual(planned, p.Gate, "une porte demande toujours de changer d'élément");
                    planned = p.Gate;
                    var kinds = new List<PhoenixElement>();
                    float x = float.NaN;
                    for (int i = 0; i < s.Orbs.Capacity; i++)
                    {
                        ref var o = ref s.Orbs[i];
                        if (!o.Active || o.X >= p.X || o.X < p.X - _cfg.PipeSpacing) continue;
                        kinds.Add(o.Kind);
                        if (!float.IsNaN(x)) Assert.AreEqual(x, o.X, 0.001f);
                        x = o.X;
                    }
                    Assert.AreEqual(2, kinds.Count, $"graine {seed} : deux orbes avant la porte");
                    Assert.Contains(p.Gate, kinds);
                    Assert.AreNotEqual(kinds[0], kinds[1]);
                });
                Assert.AreEqual(GameState.Playing, sim.State, $"graine {seed} : le pilote franchit les portes");
            }
            Assert.Greater(gates, 10);
        }

        [Test]
        public void GatesKeepTheOtherRandomSequences()
        {
            var noGates = GameConfig.CreateDefault();
            noGates.GateChance = 0f;
            var a = StartClassic(9, PhoenixElement.None, noGates);
            var b = StartClassic(9, PhoenixElement.None);
            var seqA = new List<string>();
            var seqB = new List<string>();
            int lastA = -1, lastB = -1;
            // Les deux pilotes survivent : chaque paire est relevée à son apparition.
            PlayWithBot(a, 30f, s => { if (s.Pipes.Last.Id != lastA) { lastA = s.Pipes.Last.Id; seqA.Add(Describe(s.Pipes.Last)); } });
            PlayWithBot(b, 30f, s => { if (s.Pipes.Last.Id != lastB) { lastB = s.Pipes.Last.Id; seqB.Add(Describe(s.Pipes.Last)); } });
            int n = System.Math.Min(seqA.Count, seqB.Count);
            Assert.Greater(n, 15);
            for (int i = 0; i < n; i++) Assert.AreEqual(seqA[i], seqB[i], $"paire {i}");
        }

        static string Describe(in PipePair p) => $"{p.GapTop} {p.Kind} {p.MoveAmplitude} {p.SpacingBefore}";

        [Test]
        public void WithoutGateChanceNoOrbAppears()
        {
            var cfg = GameConfig.CreateDefault();
            cfg.GateChance = 0f;
            var sim = StartClassic(3, PhoenixElement.None, cfg);
            int orbs = 0;
            PlayWithBot(sim, 30f, s => orbs += s.Orbs.ActiveCount);
            Assert.AreEqual(0, orbs);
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
