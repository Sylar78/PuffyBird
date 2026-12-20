using ElementalPhenix.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElementalPhenix.Rendering
{
    /// <summary>
    /// Voile des portes d'élément : des barreaux de lumière à la couleur de l'élément ferment
    /// l'ouverture, une moitié pendue au bord du haut, l'autre montant du bord du bas, avec au milieu
    /// la silhouette de l'élément qui tourne. Quand le phénix porte le bon élément, les barreaux se
    /// rétractent vers les bords et la silhouette s'efface : la porte est ouverte. Le voile occupe
    /// exactement l'ouverture, comme sa hitbox (<see cref="GameSimulation.HitsVeil"/>). Une instance
    /// par emplacement de paire, créée au chargement.
    /// </summary>
    public sealed class GateView
    {
        const int Bars = 5;
        const float OpenSpeed = 5f;

        sealed class Gate
        {
            public GameObject Root;
            public Transform Top;
            public Transform Bottom;
            public Transform Rune;
            public MeshRenderer TopRenderer;
            public MeshRenderer BottomRenderer;
            public MeshRenderer RuneRenderer;
            public MeshFilter RuneFilter;
            public PhoenixElement Element;
            public int Id = -1;
            public float Open;
        }

        readonly WorldSpace _space;
        readonly GameConfig _cfg;
        readonly ElementLook _look;
        readonly Gate[] _gates = new Gate[4];
        readonly float _runeSize;

        public GateView(Transform parent, ElementLook look, WorldSpace space)
        {
            _space = space;
            _cfg = space.Config;
            _look = look;
            var root = new GameObject("Portes").transform;
            root.SetParent(parent, false);

            // Barreaux de hauteur 1 qui descendent depuis l'origine, mis à l'échelle sur la moitié de l'ouverture.
            float w = WorldSpace.Length(_cfg.PipeWidth);
            var bars = new MeshBuilder();
            var bright = new Color(1f, 1f, 1f, 1f);
            var dim = new Color(0.7f, 0.7f, 0.7f, 0.6f);
            for (int i = 0; i < Bars; i++)
            {
                float x = -w * 0.5f + w * (i + 0.5f) / Bars;
                bars.AddBox(new Vector3(x, -0.5f, 0f), new Vector3(0.022f, 1f, 0.022f), bright);
            }
            // Traverse au bord et pointes au bout des barreaux.
            bars.AddBox(new Vector3(0f, -0.02f, 0f), new Vector3(w, 0.04f, 0.03f), dim);
            var mesh = bars.Build("Voile");
            _runeSize = WorldSpace.Length(_cfg.PipeGap) * 0.16f;

            for (int i = 0; i < _gates.Length; i++)
            {
                var g = new Gate { Root = new GameObject("Porte " + i) };
                g.Root.transform.SetParent(root, false);
                g.Top = Create(g.Root.transform, "Voile haut", mesh, look.Tinted(PhoenixElement.Fire), out g.TopRenderer, out _);
                g.Bottom = Create(g.Root.transform, "Voile bas", mesh, look.Tinted(PhoenixElement.Fire), out g.BottomRenderer, out _);
                g.Rune = Create(g.Root.transform, "Sceau", look.Icon(PhoenixElement.Fire), look.Tinted(PhoenixElement.Fire), out g.RuneRenderer, out g.RuneFilter);
                g.Element = PhoenixElement.Fire;
                g.Root.SetActive(false);
                _gates[i] = g;
            }
        }

        static Transform Create(Transform parent, string name, Mesh mesh, Material material, out MeshRenderer renderer, out MeshFilter filter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        public void Update(PipeField pipes, float pipeGap, PhoenixElement attunement, float alpha, float time, float deltaTime)
        {
            for (int i = 0; i < _gates.Length; i++)
            {
                var g = _gates[i];
                int found = -1;
                for (int k = 0; k < pipes.Count; k++)
                {
                    if (pipes[k].Gate != PhoenixElement.None && pipes[k].Id % _gates.Length == i)
                    {
                        found = k;
                        break;
                    }
                }
                if (found < 0)
                {
                    if (g.Root.activeSelf) g.Root.SetActive(false);
                    g.Id = -1;
                    continue;
                }
                ref var p = ref pipes[found];
                if (g.Id != p.Id)
                {
                    g.Id = p.Id;
                    g.Open = 0f;
                }
                if (g.Element != p.Gate)
                {
                    g.Element = p.Gate;
                    var m = _look.Tinted(p.Gate);
                    g.TopRenderer.sharedMaterial = m;
                    g.BottomRenderer.sharedMaterial = m;
                    g.RuneRenderer.sharedMaterial = m;
                    g.RuneFilter.sharedMesh = _look.Icon(p.Gate);
                }
                // Ouverte par le bon élément, ou traversable (étoile, feu, ombre) : les barreaux se rétractent.
                bool open = p.Gate == attunement || p.Pierced;
                g.Open = Mathf.MoveTowards(g.Open, open ? 1f : 0f, OpenSpeed * deltaTime);

                float x = Mathf.LerpUnclamped(p.PrevX, p.X, alpha) + _cfg.PipeWidth * 0.5f;
                float widen = Mathf.LerpUnclamped(p.PrevWiden, p.Widen, alpha);
                float gapTop = p.BaseTop + Mathf.LerpUnclamped(p.PrevShift, p.Shift, alpha) - widen * 0.5f;
                float gap = pipeGap + widen;
                float topY = _space.Y(gapTop);
                float bottomY = _space.Y(gapTop + gap);
                float half = (topY - bottomY) * 0.5f;
                float close = 1f - g.Open;
                close = close * close * (3f - 2f * close);
                g.Root.transform.localPosition = new Vector3(_space.X(x), 0f, 0f);
                g.Top.localPosition = new Vector3(0f, topY, 0f);
                g.Top.localScale = new Vector3(1f, Mathf.Max(0.001f, half * close), 1f);
                // Le bas est retourné : il monte depuis le bord du bas.
                g.Bottom.localPosition = new Vector3(0f, bottomY, 0f);
                g.Bottom.localScale = new Vector3(1f, -Mathf.Max(0.001f, half * close), 1f);
                float pulse = 1f + 0.08f * Mathf.Sin(time * 6f + i);
                float rune = _runeSize * pulse * (0.25f + 0.75f * close);
                g.Rune.localPosition = new Vector3(0f, (topY + bottomY) * 0.5f, -0.05f);
                g.Rune.localRotation = Quaternion.Euler(0f, time * 90f, 0f);
                g.Rune.localScale = new Vector3(rune, rune, rune);
                if (!g.Root.activeSelf) g.Root.SetActive(true);
            }
        }
    }
}
