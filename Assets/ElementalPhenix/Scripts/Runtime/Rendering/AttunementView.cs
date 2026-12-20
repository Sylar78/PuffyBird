using ElementalPhenix.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElementalPhenix.Rendering
{
    /// <summary>
    /// Élément porté par le phénix (<see cref="GameSimulation.Attunement"/>) : trois petites silhouettes
    /// de cet élément tournent autour de lui. Quand il touche une orbe, elles prennent la nouvelle
    /// forme et la nouvelle couleur et s'écartent d'un coup : on voit quelles portes il peut ouvrir.
    /// Purement visuel, créé au chargement.
    /// </summary>
    public sealed class AttunementView
    {
        const int Count = 3;
        const float Radius = 0.2f;
        const float Size = 0.035f;
        const float PulseTime = 0.45f;

        readonly ElementLook _look;
        readonly Transform _root;
        readonly MeshFilter[] _filters = new MeshFilter[Count];
        readonly MeshRenderer[] _renderers = new MeshRenderer[Count];
        readonly Transform[] _items = new Transform[Count];
        PhoenixElement _shown = PhoenixElement.None;
        float _pulse;

        public AttunementView(Transform parent, ElementLook look)
        {
            _look = look;
            _root = new GameObject("Élément porté").transform;
            _root.SetParent(parent, false);
            for (int i = 0; i < Count; i++)
            {
                var go = new GameObject("Élément " + i);
                go.transform.SetParent(_root, false);
                _filters[i] = go.AddComponent<MeshFilter>();
                _renderers[i] = go.AddComponent<MeshRenderer>();
                _renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                _items[i] = go.transform;
            }
            _root.gameObject.SetActive(false);
        }

        public void Update(GameSimulation sim, Vector3 birdWorld, bool visible, float time, float deltaTime)
        {
            var element = sim.Attunement;
            bool show = visible && element != PhoenixElement.None
                && (sim.State == GameState.Ready || sim.State == GameState.Playing || sim.State == GameState.Paused);
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show) return;
            if (element != _shown)
            {
                // Premier affichage d'une partie : pas d'éclat ; changement d'élément en vol : il s'écarte.
                if (_shown != PhoenixElement.None && sim.State == GameState.Playing) _pulse = PulseTime;
                _shown = element;
                var mesh = _look.Icon(element);
                var material = _look.Tinted(element);
                for (int i = 0; i < Count; i++)
                {
                    _filters[i].sharedMesh = mesh;
                    _renderers[i].sharedMaterial = material;
                }
            }
            if (_pulse > 0f) _pulse = Mathf.Max(0f, _pulse - deltaTime);
            float burst = Mathf.Sin(_pulse / PulseTime * Mathf.PI);
            float radius = Radius * (1f + burst * 0.6f);
            float size = Size * (1f + burst * 0.8f);
            _root.position = birdWorld;
            for (int i = 0; i < Count; i++)
            {
                float a = time * 2.4f + i * (Mathf.PI * 2f / Count);
                // Orbite inclinée : passe devant et derrière le phénix.
                _items[i].localPosition = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * 0.45f, Mathf.Sin(a) * radius * 0.6f);
                _items[i].localRotation = Quaternion.Euler(0f, time * 120f + i * 40f, 0f);
                _items[i].localScale = new Vector3(size, size, size);
            }
        }
    }
}
