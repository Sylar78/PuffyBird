using System.Collections.Generic;
using ElementalPhenix.Core;
using NUnit.Framework;

namespace ElementalPhenix.Tests
{
    /// <summary>Obstacles vivants : balancement, respiration, foudre et chute, propres à chaque monde (20/12/2026).</summary>
    public class LivingTests
    {
        GameConfig _cfg;

        [SetUp]
        public void SetUp() => _cfg = TestConfig.Spec();

        static readonly Living[] Kinds = { Living.Swing, Living.Breathe, Living.Pulse, Living.Drop };

        PipePair Pair(Living living, int top, float phase = 0f)
            => new PipePair { GapTop = top, BaseTop = top, Kind = PipeKind.Pair, Living = living, LivingPhase = phase };

        [Test]
        public void TheOpeningIsAlwaysFree()
        {
            const float pipeX = 120f;
            foreach (var living in Kinds)
            {
                foreach (int top in new[] { _cfg.GapTopMin, 150, _cfg.GapTopMax })
                {
                    var p = Pair(living, top, 0.7f);
                    for (float t = 0f; t < 6f; t += 0.05f)
                    {
                        for (float cx = pipeX - 80f; cx <= pipeX + _cfg.PipeWidth + 80f; cx += 4f)
                        {
                            for (float cy = top + _cfg.BirdRadius + 0.5f; cy <= top + _cfg.PipeGap - _cfg.BirdRadius - 0.5f; cy += 2f)
                            {
                                Assert.IsFalse(Collision.HitsObstacle(cx, cy, _cfg.BirdRadius, p, top, pipeX, t, _cfg),
                                    $"{living} : ouverture mordue à t = {t}, ({cx}, {cy})");
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void LivingObstaclesStillBlock()
        {
            const float pipeX = 120f;
            const int top = 150;
            float cx = pipeX + _cfg.PipeWidth * 0.5f;
            float above = top - 5f - _cfg.BirdRadius;
            // Balancement au repos (phase 0, t = 0) : le haut est vertical.
            Assert.IsTrue(Collision.HitsObstacle(cx, above, _cfg.BirdRadius, Pair(Living.Swing, top), top, pipeX, 0f, _cfg));
            // Respiration au plus serré (t = 0).
            Assert.IsTrue(Collision.HitsObstacle(cx, above, _cfg.BirdRadius, Pair(Living.Breathe, top), top, pipeX, 0f, _cfg));
            Assert.IsTrue(Collision.HitsObstacle(cx, top + _cfg.PipeGap + 5f + _cfg.BirdRadius, _cfg.BirdRadius, Pair(Living.Breathe, top), top, pipeX, 0f, _cfg));
            // Chute : posé quand le phénix arrive dessous.
            Assert.IsTrue(Collision.HitsObstacle(cx, above, _cfg.BirdRadius, Pair(Living.Drop, top), top, pipeX, 0f, _cfg));
        }

        [Test]
        public void TheBoltOnlyHitsWhileLit()
        {
            const float pipeX = 120f;
            const int top = 150;
            var p = Pair(Living.Pulse, top);
            float cx = pipeX + _cfg.PipeWidth * 0.5f;
            float y = top - _cfg.PulseLift * 0.5f;
            float on = _cfg.PulsePeriod * _cfg.PulseOnRatio * 0.5f;
            float off = _cfg.PulsePeriod * (1f + _cfg.PulseOnRatio) * 0.5f;
            Assert.IsTrue(p.PulseOn(on, _cfg));
            Assert.IsFalse(p.PulseOn(off, _cfg));
            Assert.IsTrue(Collision.HitsObstacle(cx, y, _cfg.BirdRadius, p, top, pipeX, on, _cfg));
            Assert.IsFalse(Collision.HitsObstacle(cx, y, _cfg.BirdRadius, p, top, pipeX, off, _cfg));
        }

        [Test]
        public void TheDropLandsBeforeThePhoenixArrives()
        {
            var p = Pair(Living.Drop, 150);
            Assert.AreEqual(_cfg.DropHeight, p.DropAt(_cfg.DropDistance + 10f, _cfg));
            Assert.AreEqual(0f, p.DropAt(_cfg.DropDistance - _cfg.DropFall, _cfg));
            Assert.Greater(_cfg.DropDistance - _cfg.DropFall, _cfg.BirdRadius * 4f, "posé bien avant que le phénix l'atteigne");
        }

        [Test]
        public void TheSwingMovesTheBottomByItsAmplitude()
        {
            var p = Pair(Living.Swing, 150);
            float length = 150f - _cfg.SwingClearance - _cfg.SwingPivotY;
            float quarter = _cfg.SwingPeriod * 0.25f;
            float a = p.SwingAngle(quarter, length, _cfg);
            Assert.AreEqual(_cfg.SwingAmplitude, length * (float)System.Math.Sin(a), 0.01f);
        }

        [Test]
        public void EachWorldHasItsMovement()
        {
            var kinds = new HashSet<Living>();
            for (int i = 0; i < _cfg.ThemeCount; i++)
            {
                var living = GameSimulation.LivingOf((Theme)i);
                Assert.AreNotEqual(Living.None, living);
                kinds.Add(living);
            }
            Assert.AreEqual(4, kinds.Count);
        }

        [TestCase(0)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void LivingObstaclesAppearInEachStageAndCanBeCrossed(int stage)
        {
            var theme = _cfg.Journey[stage].Theme;
            for (uint seed = 1; seed <= 3; seed++)
            {
                var sim = new GameSimulation(_cfg, new MemoryScoreStorage(), seed);
                sim.StartJourney(stage);
                for (int i = 0; i < 60 && (sim.State != GameState.Ready || sim.IsFadingOut); i++) sim.Step();
                var seen = new HashSet<int>();
                for (int i = 0; i < 60 * 120 && sim.State != GameState.Over; i++)
                {
                    if (AutoPilot.ShouldFlap(sim)) sim.Press();
                    sim.Step();
                    for (int k = 0; k < sim.Pipes.Count; k++)
                    {
                        if (sim.Pipes[k].Living == Living.None) continue;
                        Assert.AreEqual(GameSimulation.LivingOf(theme), sim.Pipes[k].Living);
                        seen.Add(sim.Pipes[k].Id);
                    }
                }
                Assert.IsTrue(sim.StageCleared, $"étape {stage}, graine {seed} : mort à {sim.Score} / {sim.JourneyGoal}");
                Assert.Greater(seen.Count, 0);
            }
        }

        [Test]
        public void LivingObstaclesKeepTheOtherSequences()
        {
            var still = TestConfig.Spec();
            still.LivingChance = 0f;
            var a = Record(still);
            var b = Record(_cfg);
            int compared = 0;
            foreach (var pair in a)
            {
                if (!b.TryGetValue(pair.Key, out var other)) continue;
                Assert.AreEqual(pair.Value, other, $"paire {pair.Key}");
                compared++;
            }
            Assert.Greater(compared, 10);
        }

        /// <summary>Ouverture, forme et mouvement de chaque paire apparue en 25 s de pilote automatique.</summary>
        static Dictionary<int, (int, PipeKind, float)> Record(GameConfig cfg)
        {
            var seen = new Dictionary<int, (int, PipeKind, float)>();
            var sim = new GameSimulation(cfg, new MemoryScoreStorage(), 11, startOnTitle: false);
            sim.Press();
            sim.Step();
            for (int i = 0; i < 60 * 25 && sim.State == GameState.Playing; i++)
            {
                if (AutoPilot.ShouldFlap(sim)) sim.Press();
                sim.Step();
                for (int k = 0; k < sim.Pipes.Count; k++)
                {
                    ref var p = ref sim.Pipes[k];
                    seen[p.Id] = (p.GapTop, p.Kind, p.MoveAmplitude);
                }
            }
            return seen;
        }
    }
}
