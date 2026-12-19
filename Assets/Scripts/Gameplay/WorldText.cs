using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>
    /// Schrift in der Welt. Der eingebaute Schrift-Shader zeichnet durch Wände, deshalb ein eigenes
    /// Material, das die Zeichentextur der Schriftart übernimmt.
    /// </summary>
    [RequireComponent(typeof(TextMesh))]
    public sealed class WorldText : MonoBehaviour
    {
        [SerializeField] Material material;
        static Material shared;

        void Awake()
        {
            // Kopie statt Projekt-Asset, gemeinsam für alle Schilder: sie nutzen dieselbe Schrift.
            if (shared == null) shared = new Material(material);
            shared.mainTexture = GetComponent<TextMesh>().font.material.mainTexture;
            GetComponent<MeshRenderer>().sharedMaterial = shared;
        }
    }
}
