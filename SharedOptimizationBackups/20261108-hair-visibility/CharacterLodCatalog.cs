using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class CharacterLodCatalog : ScriptableObject
{
    [Serializable] public sealed class Entry {public Mesh source,medium,far;}
    public List<Entry> entries=new List<Entry>();
}
