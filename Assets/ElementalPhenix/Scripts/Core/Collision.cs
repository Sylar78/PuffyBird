namespace ElementalPhenix.Core
{
    /// <summary>Tests géométriques purs (§9).</summary>
    public static class Collision
    {
        /// <summary>Hauteur utilisée pour rendre le tuyau du haut infini vers le haut.</summary>
        public const float InfiniteHeight = 10000f;

        public static bool CircleRect(float cx, float cy, float r, float rx, float ry, float rw, float rh)
        {
            float nx = cx < rx ? rx : (cx > rx + rw ? rx + rw : cx);
            float ny = cy < ry ? ry : (cy > ry + rh ? ry + rh : cy);
            float dx = cx - nx;
            float dy = cy - ny;
            return dx * dx + dy * dy < r * r;
        }

        /// <summary>
        /// Collision entre l'oiseau (cercle) et une paire : le tuyau du haut est infini, on ne
        /// peut donc pas passer au-dessus ; le tuyau du bas descend jusqu'au sol. Un tuyau seul
        /// (<paramref name="kind"/>) n'a que l'un des deux.
        /// </summary>
        /// <param name="gap">Hauteur de l'ouverture (<see cref="PipePair.Gap"/>) ; négative = <see cref="GameConfig.PipeGap"/>.</param>
        public static bool HitsPipe(float cx, float cy, float radius, float gapTop, float pipeX, GameConfig cfg, PipeKind kind = PipeKind.Pair, float gap = -1f)
        {
            if (gap < 0f) gap = cfg.PipeGap;
            return (kind != PipeKind.BottomOnly && CircleRect(cx, cy, radius, pipeX, -InfiniteHeight, cfg.PipeWidth, InfiniteHeight + gapTop))
                || (kind != PipeKind.TopOnly && CircleRect(cx, cy, radius, pipeX, gapTop + gap, cfg.PipeWidth, cfg.GroundY));
        }

        /// <summary>
        /// Collision entre l'oiseau et une paire, obstacles vivants compris (<see cref="PipePair.Living"/>) :
        /// même géométrie que <see cref="HitsPipe"/>, avec le haut relevé, balancé ou prolongé par
        /// l'éclair et le bas reculé. L'ouverture <paramref name="gapTop"/> à <paramref name="gapTop"/> + gap
        /// reste toujours libre. Partagée par la simulation et le pilote automatique.
        /// </summary>
        /// <param name="pipeX">Bord gauche de la paire à cet instant.</param>
        /// <param name="time">Temps de simulation (balancement, respiration, éclair).</param>
        public static bool HitsObstacle(float cx, float cy, float radius, in PipePair p, float gapTop, float pipeX, float time, GameConfig cfg)
        {
            float gap = p.Gap(cfg);
            switch (p.Living)
            {
                case Living.Swing:
                {
                    if (CircleRect(cx, cy, radius, pipeX, gapTop + gap, cfg.PipeWidth, cfg.GroundY)) return true;
                    // Haut balancé : on ramène l'oiseau dans le repère du haut, tourné autour du pivot.
                    float px = pipeX + cfg.PipeWidth * 0.5f;
                    float length = gapTop - cfg.SwingClearance - cfg.SwingPivotY;
                    float a = p.SwingAngle(time, length, cfg);
                    float c = (float)System.Math.Cos(a), s = (float)System.Math.Sin(a);
                    float dx = cx - px, dy = cy - cfg.SwingPivotY;
                    float lx = dx * c - dy * s;
                    float ly = dx * s + dy * c;
                    return CircleRect(lx, ly, radius, -cfg.PipeWidth * 0.5f, -InfiniteHeight, cfg.PipeWidth, InfiniteHeight + length);
                }
                case Living.Breathe:
                {
                    float b = p.BreatheAt(time, cfg);
                    return HitsPipe(cx, cy, radius, gapTop - b, pipeX, cfg, PipeKind.Pair, gap + 2f * b);
                }
                case Living.Pulse:
                    if (HitsPipe(cx, cy, radius, gapTop - cfg.PulseLift, pipeX, cfg, PipeKind.Pair, gap + cfg.PulseLift)) return true;
                    return p.PulseOn(time, cfg)
                        && CircleRect(cx, cy, radius, pipeX + (cfg.PipeWidth - cfg.PulseBoltWidth) * 0.5f, gapTop - cfg.PulseLift, cfg.PulseBoltWidth, cfg.PulseLift);
                case Living.Drop:
                {
                    float d = p.DropAt(pipeX - cx, cfg);
                    return HitsPipe(cx, cy, radius, gapTop - d, pipeX, cfg, PipeKind.Pair, gap + d);
                }
                default:
                    return HitsPipe(cx, cy, radius, gapTop, pipeX, cfg, p.Kind, gap);
            }
        }

        /// <summary>
        /// Écart entre le bord du cercle et le rectangle (0 s'ils se touchent ou se recouvrent).
        /// </summary>
        public static float CircleRectGap(float cx, float cy, float r, float rx, float ry, float rw, float rh)
        {
            float nx = cx < rx ? rx : (cx > rx + rw ? rx + rw : cx);
            float ny = cy < ry ? ry : (cy > ry + rh ? ry + rh : cy);
            float dx = cx - nx;
            float dy = cy - ny;
            float gap = (float)System.Math.Sqrt(dx * dx + dy * dy) - r;
            return gap > 0f ? gap : 0f;
        }

        /// <summary>Écart entre l'oiseau et le tuyau le plus proche d'une paire (même géométrie que <see cref="HitsPipe"/>).</summary>
        public static float PipeGap(float cx, float cy, float radius, float gapTop, float pipeX, GameConfig cfg, PipeKind kind = PipeKind.Pair, float gap = -1f)
        {
            if (gap < 0f) gap = cfg.PipeGap;
            float top = kind == PipeKind.BottomOnly ? float.MaxValue
                : CircleRectGap(cx, cy, radius, pipeX, -InfiniteHeight, cfg.PipeWidth, InfiniteHeight + gapTop);
            float bottom = kind == PipeKind.TopOnly ? float.MaxValue
                : CircleRectGap(cx, cy, radius, pipeX, gapTop + gap, cfg.PipeWidth, cfg.GroundY);
            return top < bottom ? top : bottom;
        }

        public static bool CircleCircle(float ax, float ay, float ar, float bx, float by, float br)
        {
            float dx = ax - bx;
            float dy = ay - by;
            float r = ar + br;
            return dx * dx + dy * dy < r * r;
        }
    }
}
