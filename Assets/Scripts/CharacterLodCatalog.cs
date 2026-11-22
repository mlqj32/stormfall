using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class CharacterLodCatalog : ScriptableObject
{
    [Serializable] public sealed class Entry {public Mesh source,medium,far;public TextAsset hairIndices;}
    public List<Entry> entries=new List<Entry>();
    public bool hairCoveragePreserved;
}
