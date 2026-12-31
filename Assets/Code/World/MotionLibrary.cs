using System;
using UnityEngine;

namespace Alpenglow
{
    // One Resources entry holds direct references. Unity can strip the unused FBX takes.
    public sealed class MotionLibrary : ScriptableObject
    {
        [Serializable] public sealed class Entry
        {
            public string id;
            public GameObject[] levels;
            public Vector3 chairOffset;
            public Vector3 placement;
            public Mesh party;
        }
        public Entry[] entries;
        public Entry Find(string id)
        {
            foreach(var entry in entries) if(entry.id==id) return entry;
            throw new InvalidOperationException("Missing motion asset "+id);
        }
    }
}
