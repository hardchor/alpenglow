// Packages/dev.purrnet.cheetah.generated is purr's: purr unity writes it of the game's types, and an edit here
// doesn't last. Where it doesn't compile after dev.purrnet.cheetah or purr changed, run
// `purr unity Assets -o Library/Purr --assets Assets` in the project's folder, with a purr built from the
// package's sources: it writes the folder again. Deleting the folder does too, where the project compiles without it.
#pragma warning disable
namespace PurrNet.Cheetah.Game.SceneLoads
{
    public partial struct Scenes : global::PurrNet.Cheetah.ISingleton
    {
        public int current;
        public float loadedAt;
        public global::System.Collections.Generic.Dictionary<int, global::PurrNet.Cheetah.Entity> loaded;
        public global::PurrNet.PlayerID starter;
        public bool started;
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // What reads each data struct from the schema's bytes (PurrTypes.Data)
    static unsafe class PurrGameData
    {
        internal static global::PurrNet.Cheetah.Game.SceneLoads.Scenes Read0(byte* bytes, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner, global::PurrNet.Cheetah.Game.SceneLoads.Scenes had)
        {
            var v = (global::PurrNet.Cheetah.Authoring.SceneLoads.Scenes.Value*)bytes;
            var into = had;
            into.current = v->current;
            into.loadedAt = v->loadedAt;
            into.loaded = global::PurrNet.Cheetah.Unity.PurrRead.Map<int, global::PurrNet.Cheetah.Unity.PurrEntityId, int, global::PurrNet.Cheetah.Entity>(packet, runner, v->loaded.handle, (k0, p0, r0) => k0, (e0, p0, r0) => new global::PurrNet.Cheetah.Entity(e0.birth, e0.lineage), into.loaded);
            into.starter = global::PurrNet.Cheetah.Unity.PurrConvert.Player(v->starter, runner);
            into.started = v->started;
            return into;
        }

    }
}
