using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The list of map chunks the campaign generator can use (stored as a .asset file).
/// </summary>
/// <remarks>
/// Create one via right-click in the Project window > Create > Campaign > Map chunk library,
/// or with the menu Campaign > Add all chunks to the library.
/// </remarks>
[CreateAssetMenu(menuName = "Campaign/Map chunk library", fileName = "ChunkLibrary")]
public class ChunkLibrary : ScriptableObject
{
    /// <summary>All chunk prefabs available to the generator (null entries are ignored).</summary>
    public List<MapChunk> chunks = new List<MapChunk>();

    /// <summary>Returns the chunks of a given type.</summary>
    /// <param name="type">Chunk type to filter on.</param>
    /// <returns>A new list containing the non-null chunks of that type.</returns>
    public List<MapChunk> OfType(MapChunk.ChunkType type) => chunks.FindAll(c => c != null && c.Type == type);
}
