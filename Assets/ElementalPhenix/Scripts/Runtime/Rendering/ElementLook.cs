using ElementalPhenix.Core;
using UnityEngine;

namespace ElementalPhenix.Rendering
{
    /// <summary>
    /// Formes et matériaux des cinq éléments, partagés par les orbes, les portes, les projectiles du
    /// gardien et l'élément porté par le phénix. Chaque élément a sa couleur et sa silhouette
    /// (flamme, cristal, lame de vent, étoile, épines), pour rester lisible sans distinguer les
    /// couleurs. Maillages de rayon 1, mis à l'échelle par les vues. Créé au chargement.
    /// </summary>
    public sealed class ElementLook
    {
        readonly Mesh[] _icons = new Mesh[6];
        readonly Material[] _materials = new Material[6];

        public ElementLook(MaterialLibrary materials)
        {
            for (int e = 1; e <= 5; e++)
            {
                var element = (PhoenixElement)e;
                _icons[e] = BuildIcon(element);
                var m = materials.Lit("Élément " + element, Color.white, 0.8f, 0.1f, 0.8f);
                m.SetColor(MaterialLibrary.BaseColor, Palette.ElementTint(element));
                m.SetFloat(MaterialLibrary.VertexEmission, 1.8f);
                _materials[e] = m;
            }
            _icons[0] = _icons[(int)PhoenixElement.Light];
            _materials[0] = _materials[(int)PhoenixElement.Light];
        }

        /// <summary>Silhouette de l'élément (rayon 1).</summary>
        public Mesh Icon(PhoenixElement element) => _icons[Index(element)];

        /// <summary>Matériau lumineux à la couleur de l'élément.</summary>
        public Material Tinted(PhoenixElement element) => _materials[Index(element)];

        static int Index(PhoenixElement element)
        {
            int i = (int)element;
            return i >= 0 && i <= 5 ? i : 0;
        }

        static Mesh BuildIcon(PhoenixElement element)
        {
            var bright = new Color(1f, 1f, 1f, 1f);
            var soft = new Color(0.8f, 0.8f, 0.8f, 0.7f);
            var b = new MeshBuilder();
            switch (element)
            {
                case PhoenixElement.Fire:
                    // Flamme : goutte pointée vers le haut, deux languettes sur les côtés.
                    b.AddSphere(new Vector3(0f, -0.25f, 0f), 0.62f, bright, 14, 10)
                        .AddCone(new Vector3(0f, -0.05f, 0f), 0.55f, 1.05f, bright, 12)
                        .Append(new MeshBuilder().AddCone(Vector3.zero, 0.22f, 0.55f, soft, 8),
                            Matrix4x4.TRS(new Vector3(-0.42f, -0.2f, 0f), Quaternion.Euler(0f, 0f, 25f), Vector3.one))
                        .Append(new MeshBuilder().AddCone(Vector3.zero, 0.22f, 0.55f, soft, 8),
                            Matrix4x4.TRS(new Vector3(0.42f, -0.2f, 0f), Quaternion.Euler(0f, 0f, -25f), Vector3.one));
                    break;
                case PhoenixElement.Water:
                    // Cristal de glace : double pointe taillée.
                    b.AddPrism(Vector3.zero, 0.6f, 0f, 0.95f, bright, 6)
                        .Append(new MeshBuilder().AddPrism(Vector3.zero, 0.6f, 0f, 0.95f, soft, 6),
                            Matrix4x4.Rotate(Quaternion.Euler(180f, 0f, 0f)));
                    break;
                case PhoenixElement.Wind:
                    // Lame de vent : deux croissants inclinés autour d'un noyau.
                    b.AddSphere(Vector3.zero, 0.4f, bright, 12, 8)
                        .Append(new MeshBuilder().AddEllipsoid(Vector3.zero, new Vector3(0.95f, 0.22f, 0.22f), soft, 14, 8),
                            Matrix4x4.TRS(new Vector3(0f, 0.32f, 0f), Quaternion.Euler(0f, 0f, 18f), Vector3.one))
                        .Append(new MeshBuilder().AddEllipsoid(Vector3.zero, new Vector3(0.95f, 0.22f, 0.22f), soft, 14, 8),
                            Matrix4x4.TRS(new Vector3(0f, -0.32f, 0f), Quaternion.Euler(0f, 0f, 18f), Vector3.one));
                    break;
                case PhoenixElement.Light:
                    // Étoile à quatre branches et noyau.
                    b.AddStar(Vector3.zero, 1f, 0.32f, 0.4f, bright, 4)
                        .AddSphere(Vector3.zero, 0.35f, bright, 12, 8);
                    break;
                default:
                    // Ombre : noyau sombre hérissé d'épines.
                    b.AddSphere(Vector3.zero, 0.55f, soft, 14, 10);
                    for (int i = 0; i < 6; i++)
                    {
                        var rot = Quaternion.Euler(0f, 0f, i * 60f);
                        b.Append(new MeshBuilder().AddCone(Vector3.zero, 0.18f, 0.55f, bright, 6),
                            Matrix4x4.TRS(rot * new Vector3(0f, 0.45f, 0f), rot, Vector3.one));
                    }
                    break;
            }
            return b.Build("Icône " + element);
        }
    }
}
