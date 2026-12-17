#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Alpenglow
{
    // Local editor builds and forks ship without a feed. Only a packaged
    // release contains this bridge, alongside its own public verification key.
    static class MacUpdates
    {
        [DllImport("AlpenglowUpdates")]
        static extern int AlpenglowUpdate(int manual);

        public static bool Available {get; private set;}

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start()
        {
            if(!File.Exists(Path.Combine(Application.dataPath,"PlugIns","libAlpenglowUpdates.dylib"))) return;
            try { Available=AlpenglowUpdate(0)!=0; }
            catch(Exception e) { Debug.LogWarning("Updates unavailable: "+e.Message); }
        }

        public static void Check() => AlpenglowUpdate(1);
    }
}
#endif
