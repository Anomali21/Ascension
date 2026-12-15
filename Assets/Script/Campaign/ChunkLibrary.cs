using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// LA LISTE DES BOUTS DE MAP que le générateur peut utiliser (un fichier .asset).
/// Créer : clic droit dans Project > Create > Campagne > Bibliothèque de bouts de map,
/// ou menu Campagne > Ranger tous les bouts dans la bibliothèque.
/// </summary>
[CreateAssetMenu(menuName = "Campagne/Bibliothèque de bouts de map", fileName = "ChunkLibrary")]
public class ChunkLibrary : ScriptableObject
{
    public List<MapChunk> chunks = new List<MapChunk>();

    public List<MapChunk> OfType(MapChunk.ChunkType type) => chunks.FindAll(c => c != null && c.Type == type);
}
