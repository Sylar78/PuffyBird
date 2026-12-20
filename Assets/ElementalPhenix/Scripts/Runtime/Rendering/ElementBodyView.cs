using ElementalPhenix.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElementalPhenix.Rendering
{
    /// <summary>
    /// Orbes d'élément et projectiles du gardien : une silhouette d'élément (<see cref="ElementLook"/>)
    /// par emplacement de la <see cref="StarField"/>, créée au chargement, dont le maillage et le
    /// matériau changent selon <see cref="Star.Kind"/>. Les orbes apparaissent en grossissant et
    /// pulsent sur place (aucun flottement : leur position est celle de la hitbox, le choix doit être net).
    /// Les projectiles tournent sur eux-mêmes et traînent une comète derrière eux. La hitbox reste le
    /// cercle de la simulation.
    /// </summary>
    public sealed class ElementBodyView
    {
        const float GrowTime = 0.25f;

        readonly WorldSpace _space;
        readonly ElementLook _look;
        readonly bool _projectile;
        readonly float _size;
        readonly GameObject[] _bodies;
        readonly MeshFilter[] _filters;
        readonly MeshRenderer[] _renderers;
        readonly MeshRenderer[] _tails;
        readonly int[] _ids;
        readonly PhoenixElement[] _kinds;
        readonly float[] _age;

        /// <param name="radius">Rayon de la hitbox en px logiques.</param>
        /// <param name="projectile">Vrai : projectile du gardien (rotation et comète), faux : orbe.</param>
        public ElementBodyView(Transform parent, ElementLook look, WorldSpace space, int capacity, float radius, bool projectile, string name)
        {
            _space = space;
            _look = look;
            _projectile = projectile;
            _size = WorldSpace.Length(radius) * (projectile ? 1.05f : 1.15f);
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            // Comète : cône couché vers la droite, derrière le projectile (il file vers la gauche).
            Mesh tail = null;
            if (projectile)
            {
                tail = new MeshBuilder()
                    .AddCone(Vector3.zero, 0.55f, 2.6f, new Color(0.8f, 0.8f, 0.8f, 0.8f), 10)
                    .Build("Comète");
            }

            _bodies = new GameObject[capacity];
            _filters = new MeshFilter[capacity];
            _renderers = new MeshRenderer[capacity];
            _tails = new MeshRenderer[capacity];
            _ids = new int[capacity];
            _kinds = new PhoenixElement[capacity];
            _age = new float[capacity];
            for (int i = 0; i < capacity; i++)
            {
                var go = new GameObject(name + " " + i);
                go.transform.SetParent(root, false);
                _filters[i] = go.AddComponent<MeshFilter>();
                _filters[i].sharedMesh = look.Icon(PhoenixElement.Fire);
                _renderers[i] = go.AddComponent<MeshRenderer>();
                _renderers[i].sharedMaterial = look.Tinted(PhoenixElement.Fire);
                _renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                if (projectile)
                {
                    var t = new GameObject("Comète");
                    t.transform.SetParent(go.transform, false);
                    t.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                    t.transform.localPosition = new Vector3(0.3f, 0f, 0.05f);
                    t.AddComponent<MeshFilter>().sharedMesh = tail;
                    _tails[i] = t.AddComponent<MeshRenderer>();
                    _tails[i].sharedMaterial = look.Tinted(PhoenixElement.Fire);
                    _tails[i].shadowCastingMode = ShadowCastingMode.Off;
                }
                _ids[i] = -1;
                _kinds[i] = PhoenixElement.Fire;
                go.SetActive(false);
                _bodies[i] = go;
            }
        }

        public void Update(StarField field, float alpha, float time, float deltaTime)
        {
            for (int i = 0; i < _bodies.Length; i++)
            {
                var go = _bodies[i];
                ref var s = ref field[i];
                if (!s.Active)
                {
                    if (go.activeSelf) go.SetActive(false);
                    _ids[i] = -1;
                    continue;
                }
                if (_ids[i] != s.Id)
                {
                    _ids[i] = s.Id;
                    _age[i] = 0f;
                }
                if (_kinds[i] != s.Kind)
                {
                    _kinds[i] = s.Kind;
                    _filters[i].sharedMesh = _look.Icon(s.Kind);
                    _renderers[i].sharedMaterial = _look.Tinted(s.Kind);
                    if (_tails[i] != null) _tails[i].sharedMaterial = _look.Tinted(s.Kind);
                }
                _age[i] += deltaTime;
                float grow = Mathf.Clamp01(_age[i] / GrowTime);
                grow = grow * grow * (3f - 2f * grow);

                float x = Mathf.LerpUnclamped(s.PrevX, s.X, alpha);
                var t = go.transform;
                t.localPosition = _space.ToWorld(x, s.Y, 0f);
                float size;
                if (_projectile)
                {
                    t.localRotation = Quaternion.Euler(0f, 0f, time * 420f + i * 40f);
                    size = _size * (1f + 0.12f * Mathf.Sin(time * 18f + i));
                }
                else
                {
                    t.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 2.2f + i) * 35f, Mathf.Sin(time * 1.6f + i) * 8f);
                    size = _size * (1f + 0.1f * Mathf.Sin(time * 5f + i * 1.9f));
                }
                size *= grow;
                t.localScale = new Vector3(size, size, size);
                // La comète reste couchée derrière le projectile malgré sa rotation.
                if (_tails[i] != null)
                {
                    var tail = _tails[i].transform;
                    tail.rotation = t.parent.rotation * Quaternion.Euler(0f, 0f, -90f);
                    tail.position = t.position + t.parent.rotation * new Vector3(size * 0.3f, 0f, size * 0.05f);
                }
                if (!go.activeSelf) go.SetActive(true);
            }
        }
    }
}
