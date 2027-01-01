// Packages/dev.purrnet.cheetah.generated is purr's: purr unity writes it of the game's types, and an edit here
// doesn't last. Where it doesn't compile after dev.purrnet.cheetah or purr changed, run
// `purr unity Assets -o Library/Purr --assets Assets` in the project's folder, with a purr built from the
// package's sources: it writes the folder again. Deleting the folder does too, where the project compiles without it.
#pragma warning disable
[assembly: global::UnityEngine.Scripting.AlwaysLinkAssembly]
namespace PurrNet.Cheetah.Game
{
    // What this game's C# was made from: a game of other types isn't read by it.
    public static class PurrGameSchema
    {
        public static string Hash => "0C00BB79DCF0D471";
        public const string Game = "";
        public static readonly string[] Scenes = {  };
        public static readonly string[] Prefabs = {  };
    }

    // The game's components, singletons and events as the package's classes, for the runner to read their values into
    static unsafe class PurrGameTypes
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            global::PurrNet.Cheetah.Unity.PurrTypes.Register(PurrGameSchema.Hash, "Owner", typeof(global::PurrNet.Cheetah.Authoring.Owner));
            global::PurrNet.Cheetah.Unity.PurrTypes.Register(PurrGameSchema.Hash, "Time", typeof(global::PurrNet.Cheetah.Authoring.Time), () => new global::PurrNet.Cheetah.Authoring.Time());
            global::PurrNet.Cheetah.Unity.PurrTypes.Register(PurrGameSchema.Hash, "SceneLoads.Scenes", typeof(global::PurrNet.Cheetah.Authoring.SceneLoads.Scenes), () => new global::PurrNet.Cheetah.Authoring.SceneLoads.Scenes());
            global::PurrNet.Cheetah.Unity.PurrTypes.Register(PurrGameSchema.Hash, "PurrEmbedPlayers", typeof(global::PurrNet.Cheetah.Authoring.PurrEmbedPlayers), () => new global::PurrNet.Cheetah.Authoring.PurrEmbedPlayers());
            global::PurrNet.Cheetah.Unity.PurrTypes.Register(PurrGameSchema.Hash, "Alpenglow.SkiInputs", typeof(global::PurrNet.Cheetah.Authoring.Alpenglow.SkiInputs), () => new global::PurrNet.Cheetah.Authoring.Alpenglow.SkiInputs());
            global::PurrNet.Cheetah.Unity.PurrTypes.Register(PurrGameSchema.Hash, "Alpenglow.SkiCheck", typeof(global::PurrNet.Cheetah.Authoring.Alpenglow.SkiCheck), () => new global::PurrNet.Cheetah.Authoring.Alpenglow.SkiCheck());
            global::PurrNet.Cheetah.Unity.PurrTypes.Data<global::PurrNet.Cheetah.Game.SceneLoads.Scenes>("SceneLoads.Scenes", global::PurrNet.Cheetah.Authoring.PurrGameData.Read0);
        }
    }
}
namespace PurrNet.Cheetah.Game
{
    public enum Prediction : int
    {
        Rollback = 0,
        Delay = 1,
        Owned = 2,
    }
}
namespace PurrNet.Cheetah.Game
{
    public enum LateJoiners : int
    {
        Checked = 0,
        AlwaysChecked = 1,
        NeverChecked = 2,
    }
}
namespace PurrNet.Cheetah.Game
{
    public enum IOError : int
    {
        None = 0,
        NotFound = 1,
        AlreadyExists = 2,
        AccessDenied = 3,
        InvalidPath = 4,
        NotDirectory = 5,
        DirectoryNotEmpty = 6,
        OutOfSpace = 7,
        StorageUnavailable = 8,
        InvalidData = 9,
        Failed = 10,
    }
}
namespace PurrNet.Cheetah.Game
{
    public enum SessionState : int
    {
        Offline = 0,
        Connecting = 1,
        Connected = 2,
    }
}
namespace PurrNet.Cheetah.Game
{
    public enum DisconnectReason : int
    {
        Left = 0,
        TimedOut = 1,
        WrongBuild = 2,
        ServerLeft = 3,
        Failed = 4,
        Ended = 5,
        Kicked = 6,
        Banned = 7,
        Full = 8,
        Closed = 9,
        Denied = 10,
    }
}
namespace PurrNet.Cheetah.Game
{
    public enum Prefab : int
    {
        no_prefab = 0,
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's struct Vertex, as Unity code has it
    [global::System.Serializable]
    public unsafe partial struct Vertex
    {
        public global::UnityEngine.Vector2 position;
        public global::UnityEngine.Vector2 uv;
        public global::UnityEngine.Color color;

        public static Vertex From(Value v, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner, Vertex had = default)
        {
            var s = had;
            s.position = v.position;
            s.uv = v.uv;
            s.color = v.color;
            return s;
        }

        public Value Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.position = position;
            v.uv = uv;
            v.color = color;
            return v;
        }

        public unsafe void PutLocal(byte* into, global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            *(global::UnityEngine.Vector2*)(into + 0) = this.position;
            *(global::UnityEngine.Vector2*)(into + 8) = this.uv;
            *(global::UnityEngine.Color*)(into + 16) = this.color;
        }

        public unsafe Value PutLocal(global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            var v = new Value();
            PutLocal((byte*)&v, writer);
            return v;
        }

        // Purr's struct Vertex, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("Vertex")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 32)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public global::UnityEngine.Vector2 position;
            [global::System.Runtime.InteropServices.FieldOffset(8)] public global::UnityEngine.Vector2 uv;
            [global::System.Runtime.InteropServices.FieldOffset(16)] public global::UnityEngine.Color color;
        }
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's struct Vertex3, as Unity code has it
    [global::System.Serializable]
    public unsafe partial struct Vertex3
    {
        public global::UnityEngine.Vector3 position;
        public global::UnityEngine.Vector2 uv;
        public global::UnityEngine.Color color;

        public static Vertex3 From(Value v, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner, Vertex3 had = default)
        {
            var s = had;
            s.position = v.position;
            s.uv = v.uv;
            s.color = v.color;
            return s;
        }

        public Value Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.position = position;
            v.uv = uv;
            v.color = color;
            return v;
        }

        public unsafe void PutLocal(byte* into, global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            *(global::UnityEngine.Vector3*)(into + 0) = this.position;
            *(global::UnityEngine.Vector2*)(into + 12) = this.uv;
            *(global::UnityEngine.Color*)(into + 20) = this.color;
        }

        public unsafe Value PutLocal(global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            var v = new Value();
            PutLocal((byte*)&v, writer);
            return v;
        }

        // Purr's struct Vertex3, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("Vertex3")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 36)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public global::UnityEngine.Vector3 position;
            [global::System.Runtime.InteropServices.FieldOffset(12)] public global::UnityEngine.Vector2 uv;
            [global::System.Runtime.InteropServices.FieldOffset(20)] public global::UnityEngine.Color color;
        }
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's struct PurrLensSent, as Unity code has it
    [global::System.Serializable]
    public unsafe partial struct PurrLensSent
    {
        public int fieldOfView;
        public int aspect;
        public int nearClipPlane;
        public int farClipPlane;
        public int orthographicSize;
        public bool orthographic;

        public static PurrLensSent From(Value v, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner, PurrLensSent had = default)
        {
            var s = had;
            s.fieldOfView = v.fieldOfView;
            s.aspect = v.aspect;
            s.nearClipPlane = v.nearClipPlane;
            s.farClipPlane = v.farClipPlane;
            s.orthographicSize = v.orthographicSize;
            s.orthographic = v.orthographic;
            return s;
        }

        public Value Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.fieldOfView = fieldOfView;
            v.aspect = aspect;
            v.nearClipPlane = nearClipPlane;
            v.farClipPlane = farClipPlane;
            v.orthographicSize = orthographicSize;
            v.orthographic = orthographic;
            return v;
        }

        public unsafe void PutLocal(byte* into, global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            *(int*)(into + 0) = this.fieldOfView;
            *(int*)(into + 4) = this.aspect;
            *(int*)(into + 8) = this.nearClipPlane;
            *(int*)(into + 12) = this.farClipPlane;
            *(int*)(into + 16) = this.orthographicSize;
            *(bool*)(into + 20) = this.orthographic;
        }

        public unsafe Value PutLocal(global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            var v = new Value();
            PutLocal((byte*)&v, writer);
            return v;
        }

        // Purr's struct PurrLensSent, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("PurrLensSent")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 24)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public int fieldOfView;
            [global::System.Runtime.InteropServices.FieldOffset(4)] public int aspect;
            [global::System.Runtime.InteropServices.FieldOffset(8)] public int nearClipPlane;
            [global::System.Runtime.InteropServices.FieldOffset(12)] public int farClipPlane;
            [global::System.Runtime.InteropServices.FieldOffset(16)] public int orthographicSize;
            [global::System.Runtime.InteropServices.FieldOffset(20)] public bool orthographic;
        }
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's struct PurrCameraSent, as Unity code has it
    [global::System.Serializable]
    public unsafe partial struct PurrCameraSent
    {
        public global::UnityEngine.Vector3Int position;
        public global::UnityEngine.Vector3Int angles;
        public global::PurrNet.Cheetah.Authoring.PurrLensSent lens;

        public static PurrCameraSent From(Value v, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner, PurrCameraSent had = default)
        {
            var s = had;
            s.position = v.position;
            s.angles = v.angles;
            s.lens = global::PurrNet.Cheetah.Authoring.PurrLensSent.From(v.lens, packet, runner, s.lens);
            return s;
        }

        public Value Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.position = position;
            v.angles = angles;
            v.lens = lens.Pack(writer);
            return v;
        }

        public unsafe void PutLocal(byte* into, global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            *(global::UnityEngine.Vector3Int*)(into + 0) = this.position;
            *(global::UnityEngine.Vector3Int*)(into + 12) = this.angles;
            this.lens.PutLocal((into + 24), writer);
        }

        public unsafe Value PutLocal(global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            var v = new Value();
            PutLocal((byte*)&v, writer);
            return v;
        }

        // Purr's struct PurrCameraSent, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("PurrCameraSent")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 48)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public global::UnityEngine.Vector3Int position;
            [global::System.Runtime.InteropServices.FieldOffset(12)] public global::UnityEngine.Vector3Int angles;
            [global::System.Runtime.InteropServices.FieldOffset(24)] public global::PurrNet.Cheetah.Authoring.PurrLensSent.Value lens;
        }
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's struct PurrPlayerCamera, as Unity code has it
    [global::System.Serializable]
    public unsafe partial struct PurrPlayerCamera
    {
        public global::UnityEngine.Vector3 position;
        public global::UnityEngine.Quaternion rotation;
        public float fieldOfView;
        public float aspect;
        public float nearClipPlane;
        public float farClipPlane;
        public bool orthographic;
        public float orthographicSize;

        public static PurrPlayerCamera From(Value v, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner, PurrPlayerCamera had = default)
        {
            var s = had;
            s.position = v.position;
            s.rotation = v.rotation;
            s.fieldOfView = v.fieldOfView;
            s.aspect = v.aspect;
            s.nearClipPlane = v.nearClipPlane;
            s.farClipPlane = v.farClipPlane;
            s.orthographic = v.orthographic;
            s.orthographicSize = v.orthographicSize;
            return s;
        }

        public Value Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.position = position;
            v.rotation = rotation;
            v.fieldOfView = fieldOfView;
            v.aspect = aspect;
            v.nearClipPlane = nearClipPlane;
            v.farClipPlane = farClipPlane;
            v.orthographic = orthographic;
            v.orthographicSize = orthographicSize;
            return v;
        }

        public unsafe void PutLocal(byte* into, global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            *(global::UnityEngine.Vector3*)(into + 0) = this.position;
            *(global::UnityEngine.Quaternion*)(into + 12) = this.rotation;
            *(float*)(into + 28) = this.fieldOfView;
            *(float*)(into + 32) = this.aspect;
            *(float*)(into + 36) = this.nearClipPlane;
            *(float*)(into + 40) = this.farClipPlane;
            *(bool*)(into + 44) = this.orthographic;
            *(float*)(into + 48) = this.orthographicSize;
        }

        public unsafe Value PutLocal(global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            var v = new Value();
            PutLocal((byte*)&v, writer);
            return v;
        }

        // Purr's struct PurrPlayerCamera, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("PurrPlayerCamera")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 52)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public global::UnityEngine.Vector3 position;
            [global::System.Runtime.InteropServices.FieldOffset(12)] public global::UnityEngine.Quaternion rotation;
            [global::System.Runtime.InteropServices.FieldOffset(28)] public float fieldOfView;
            [global::System.Runtime.InteropServices.FieldOffset(32)] public float aspect;
            [global::System.Runtime.InteropServices.FieldOffset(36)] public float nearClipPlane;
            [global::System.Runtime.InteropServices.FieldOffset(40)] public float farClipPlane;
            [global::System.Runtime.InteropServices.FieldOffset(44)] public bool orthographic;
            [global::System.Runtime.InteropServices.FieldOffset(48)] public float orthographicSize;
        }
    }
}
namespace PurrNet.Cheetah.Authoring.UnityEngine
{
    // Purr's component UnityEngine.Source
    [global::PurrNet.Cheetah.Unity.PurrType("UnityEngine.Source")]
    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 8)]
    public unsafe partial struct Source
    {
        [global::System.Runtime.InteropServices.FieldOffset(0)] public int asset;
        [global::System.Runtime.InteropServices.FieldOffset(4)] public int node;
    }
}
namespace PurrNet.Cheetah.Authoring.UnityEngine
{
    // Purr's component UnityEngine.Inactive
    [global::PurrNet.Cheetah.Unity.PurrType("UnityEngine.Inactive")]
    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 1)]
    public unsafe partial struct Inactive
    {
    }
}
namespace PurrNet.Cheetah.Authoring.UnityEngine
{
    // Purr's component UnityEngine.Dormant
    [global::PurrNet.Cheetah.Unity.PurrType("UnityEngine.Dormant")]
    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 1)]
    public unsafe partial struct Dormant
    {
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's component Main
    [global::PurrNet.Cheetah.Unity.PurrType("Main")]
    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 1)]
    public unsafe partial struct Main
    {
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's component Transform
    [global::PurrNet.Cheetah.Unity.PurrType("Transform")]
    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 40)]
    public unsafe partial struct Transform
    {
        [global::System.Runtime.InteropServices.FieldOffset(0)] public global::UnityEngine.Vector3 localPosition;
        [global::System.Runtime.InteropServices.FieldOffset(12)] public global::UnityEngine.Quaternion localRotation;
        [global::System.Runtime.InteropServices.FieldOffset(28)] public global::UnityEngine.Vector3 localScale;
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's singleton Time, as Purr's views see it this frame: PurrRunner.Get (PurrSingleton)
    public sealed partial class Time : global::PurrNet.Cheetah.Unity.PurrSingleton
    {
        public float dt;
        public int tick;
        public float t;
        public int tickRate;

        public override string PurrName => "Time";

        protected override unsafe void ReadLive(byte* values, byte* locals, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner)
        {
            var v = *(Value*)values;
            this.dt = v.dt;
            this.tick = v.tick;
            this.t = v.t;
            this.tickRate = v.tickRate;
        }

        // Purr's singleton Time, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("Time")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 16)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public float dt;
            [global::System.Runtime.InteropServices.FieldOffset(4)] public int tick;
            [global::System.Runtime.InteropServices.FieldOffset(8)] public float t;
            [global::System.Runtime.InteropServices.FieldOffset(12)] public int tickRate;
        }
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's struct Session, as Unity code has it
    [global::System.Serializable]
    public unsafe partial struct Session
    {
        public global::PurrNet.Cheetah.Game.SessionState state;
        public uint player;
        public int ping;
        public bool server;
        public bool open;

        public static Session From(Value v, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner, Session had = default)
        {
            var s = had;
            s.state = v.state;
            s.player = v.player;
            s.ping = v.ping;
            s.server = v.server;
            s.open = v.open;
            return s;
        }

        public Value Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.state = state;
            v.player = player;
            v.ping = ping;
            v.server = server;
            v.open = open;
            return v;
        }

        public unsafe void PutLocal(byte* into, global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            *(global::PurrNet.Cheetah.Game.SessionState*)(into + 0) = this.state;
            *(uint*)(into + 4) = this.player;
            *(int*)(into + 8) = this.ping;
            *(bool*)(into + 12) = this.server;
            *(bool*)(into + 13) = this.open;
        }

        public unsafe Value PutLocal(global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            var v = new Value();
            PutLocal((byte*)&v, writer);
            return v;
        }

        // Purr's struct Session, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("Session")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 16)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public global::PurrNet.Cheetah.Game.SessionState state;
            [global::System.Runtime.InteropServices.FieldOffset(4)] public uint player;
            [global::System.Runtime.InteropServices.FieldOffset(8)] public int ping;
            [global::System.Runtime.InteropServices.FieldOffset(12)] public bool server;
            [global::System.Runtime.InteropServices.FieldOffset(13)] public bool open;
        }
    }
}
namespace PurrNet.Cheetah.Authoring.SceneLoads
{
    // Purr's singleton SceneLoads.Scenes, as Purr's views see it this frame: PurrRunner.Get (PurrSingleton)
    public sealed partial class Scenes : global::PurrNet.Cheetah.Unity.PurrSingleton
    {
        public int current;
        public float loadedAt;
        public global::System.Collections.Generic.Dictionary<int, global::UnityEngine.GameObject> loaded;
        public uint starter;
        public bool started;

        public override string PurrName => "SceneLoads.Scenes";

        protected override unsafe void ReadLive(byte* values, byte* locals, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner)
        {
            var v = *(Value*)values;
            this.current = v.current;
            this.loadedAt = v.loadedAt;
            this.loaded = global::PurrNet.Cheetah.Unity.PurrRead.Map<int, global::PurrNet.Cheetah.Unity.PurrEntityId, int, global::UnityEngine.GameObject>(packet, runner, v.loaded.handle, (k0, p0, r0) => k0, (e0, p0, r0) => r0.GameObjectOf(e0), this.loaded);
            this.starter = v.starter;
            this.started = v.started;
        }

        // Purr's singleton SceneLoads.Scenes, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("SceneLoads.Scenes")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 48)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public int current;
            [global::System.Runtime.InteropServices.FieldOffset(4)] public float loadedAt;
            [global::System.Runtime.InteropServices.FieldOffset(8)] public global::PurrNet.Cheetah.Unity.PurrMap loaded;
            [global::System.Runtime.InteropServices.FieldOffset(40)] public uint starter;
            [global::System.Runtime.InteropServices.FieldOffset(44)] public bool started;
        }
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's singleton PurrEmbedPlayers, as Purr's views see it this frame: PurrRunner.Get (PurrSingleton)
    public sealed partial class PurrEmbedPlayers : global::PurrNet.Cheetah.Unity.PurrSingleton
    {
        public global::System.Collections.Generic.Dictionary<uint, int> numbers;
        public global::PurrNet.Cheetah.Unity.PurrSet<uint> present;

        public override string PurrName => "PurrEmbedPlayers";

        protected override unsafe void ReadLive(byte* values, byte* locals, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner)
        {
            var v = *(Value*)values;
            this.numbers = global::PurrNet.Cheetah.Unity.PurrRead.Map<uint, int, uint, int>(packet, runner, v.numbers.handle, (k0, p0, r0) => k0, (e0, p0, r0) => e0, this.numbers);
            this.present = global::PurrNet.Cheetah.Unity.PurrRead.Set<uint, uint>(packet, runner, v.present.handle, (e0, p0, r0) => e0, this.present);
        }

        // Purr's singleton PurrEmbedPlayers, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("PurrEmbedPlayers")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 64)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public global::PurrNet.Cheetah.Unity.PurrMap numbers;
            [global::System.Runtime.InteropServices.FieldOffset(32)] public global::PurrNet.Cheetah.Unity.PurrMap present;
        }
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's struct PurrCameraNow, as Unity code has it
    [global::System.Serializable]
    public unsafe partial struct PurrCameraNow
    {
        public global::PurrNet.Cheetah.Authoring.PurrCameraSent camera;

        public static PurrCameraNow From(Value v, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner, PurrCameraNow had = default)
        {
            var s = had;
            s.camera = global::PurrNet.Cheetah.Authoring.PurrCameraSent.From(v.camera, packet, runner, s.camera);
            return s;
        }

        public Value Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.camera = camera.Pack(writer);
            return v;
        }

        public unsafe void PutLocal(byte* into, global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            this.camera.PutLocal((into + 0), writer);
        }

        public unsafe Value PutLocal(global::PurrNet.Cheetah.Unity.PurrLocalWriter writer)
        {
            var v = new Value();
            PutLocal((byte*)&v, writer);
            return v;
        }

        // Purr's struct PurrCameraNow, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("PurrCameraNow")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 48)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public global::PurrNet.Cheetah.Authoring.PurrCameraSent.Value camera;
        }
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's singleton purr_command_state
    [global::PurrNet.Cheetah.Unity.PurrType("purr_command_state")]
    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 12)]
    public unsafe partial struct purr_command_state
    {
        [global::System.Runtime.InteropServices.FieldOffset(0)] public int seq0;
        [global::System.Runtime.InteropServices.FieldOffset(4)] public int seq1;
        [global::System.Runtime.InteropServices.FieldOffset(8)] public int seq2;
    }
}
namespace PurrNet.Cheetah.Authoring
{
    // Purr's struct purr_devices_input
    [global::PurrNet.Cheetah.Unity.PurrType("purr_devices_input")]
    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 48)]
    public unsafe partial struct purr_devices_input
    {
        [global::System.Runtime.InteropServices.FieldOffset(0)] public global::PurrNet.Cheetah.Authoring.PurrCameraSent.Value purrCamera;
    }
}
namespace PurrNet.Cheetah.Authoring.UnityEngine
{
    // Purr's command UnityEngine.OpenScene: PurrRunner.Send sends it, as local code's Send does (PurrCommand)
    public sealed partial class OpenScene : global::PurrNet.Cheetah.Unity.PurrCommand
    {
        public int asset = 0;
        public bool only = false;

        public override string PurrName => "UnityEngine.OpenScene";

        protected override void Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.asset = this.asset;
            v.only = this.only;
            writer.Value(v);
        }

        // Purr's command UnityEngine.OpenScene, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("UnityEngine.OpenScene")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 8)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public int asset;
            [global::System.Runtime.InteropServices.FieldOffset(4)] public bool only;
        }
    }
}
namespace PurrNet.Cheetah.Authoring.UnityEngine
{
    // Purr's command UnityEngine.CloseScene: PurrRunner.Send sends it, as local code's Send does (PurrCommand)
    public sealed partial class CloseScene : global::PurrNet.Cheetah.Unity.PurrCommand
    {
        public int asset = 0;

        public override string PurrName => "UnityEngine.CloseScene";

        protected override void Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.asset = this.asset;
            writer.Value(v);
        }

        // Purr's command UnityEngine.CloseScene, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("UnityEngine.CloseScene")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 4)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public int asset;
        }
    }
}
namespace PurrNet.Cheetah.Authoring.Alpenglow
{
    // Purr's command Alpenglow.SkiMatch_Reserve: PurrRunner.Send sends it, as local code's Send does (PurrCommand)
    public sealed partial class SkiMatch_Reserve : global::PurrNet.Cheetah.Unity.PurrCommand
    {
        public int seat = 0;

        public override string PurrName => "Alpenglow.SkiMatch_Reserve";

        protected override void Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.seat = this.seat;
            writer.Value(v);
        }

        // Purr's command Alpenglow.SkiMatch_Reserve, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("Alpenglow.SkiMatch_Reserve")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 4)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public int seat;
        }
    }
}
namespace PurrNet.Cheetah.Authoring.Alpenglow
{
    // Purr's command Alpenglow.SkiMatch_Depart: PurrRunner.Send sends it, as local code's Send does (PurrCommand)
    public sealed partial class SkiMatch_Depart : global::PurrNet.Cheetah.Unity.PurrCommand
    {

        public override string PurrName => "Alpenglow.SkiMatch_Depart";

        protected override void Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            writer.Value(v);
        }

        // Purr's command Alpenglow.SkiMatch_Depart, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("Alpenglow.SkiMatch_Depart")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 1)]
        public unsafe partial struct Value
        {
        }
    }
}
namespace PurrNet.Cheetah.Authoring.Alpenglow
{
    // Purr's command Alpenglow.SkiMatch_Steer: PurrRunner.Send sends it, as local code's Send does (PurrCommand)
    public sealed partial class SkiMatch_Steer : global::PurrNet.Cheetah.Unity.PurrCommand
    {
        public int packed = 0;

        public override string PurrName => "Alpenglow.SkiMatch_Steer";

        protected override void Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.packed = this.packed;
            writer.Value(v);
        }

        // Purr's command Alpenglow.SkiMatch_Steer, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("Alpenglow.SkiMatch_Steer")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 4)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public int packed;
        }
    }
}
namespace PurrNet.Cheetah.Authoring.Alpenglow
{
    // Purr's command Alpenglow.SkiMatch_CompareRun: PurrRunner.Send sends it, as local code's Send does (PurrCommand)
    public sealed partial class SkiMatch_CompareRun : global::PurrNet.Cheetah.Unity.PurrCommand
    {
        public int step = 0;
        public int hash = 0;

        public override string PurrName => "Alpenglow.SkiMatch_CompareRun";

        protected override void Pack(global::PurrNet.Cheetah.Unity.PurrCommandWriter writer)
        {
            var v = new Value();
            v.step = this.step;
            v.hash = this.hash;
            writer.Value(v);
        }

        // Purr's command Alpenglow.SkiMatch_CompareRun, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("Alpenglow.SkiMatch_CompareRun")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 8)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public int step;
            [global::System.Runtime.InteropServices.FieldOffset(4)] public int hash;
        }
    }
}
namespace PurrNet.Cheetah.Authoring.Alpenglow
{
    // Purr's event Alpenglow.SkiInputs, as this machine's local handlers hear it: PurrRunner.On, OnVerified (PurrEvent)
    public sealed partial class SkiInputs : global::PurrNet.Cheetah.Unity.PurrEvent
    {
        public int tick;
        public int mask;
        public int a;
        public int b;
        public int c;
        public uint josh;
        public uint paul;
        public uint burkhard;

        public override string PurrName => "Alpenglow.SkiInputs";

        protected override unsafe void ReadLive(byte* values, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner)
        {
            var v = *(Value*)values;
            this.tick = v.tick;
            this.mask = v.mask;
            this.a = v.a;
            this.b = v.b;
            this.c = v.c;
            this.josh = v.josh;
            this.paul = v.paul;
            this.burkhard = v.burkhard;
        }

        // Purr's event Alpenglow.SkiInputs, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("Alpenglow.SkiInputs")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 32)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public int tick;
            [global::System.Runtime.InteropServices.FieldOffset(4)] public int mask;
            [global::System.Runtime.InteropServices.FieldOffset(8)] public int a;
            [global::System.Runtime.InteropServices.FieldOffset(12)] public int b;
            [global::System.Runtime.InteropServices.FieldOffset(16)] public int c;
            [global::System.Runtime.InteropServices.FieldOffset(20)] public uint josh;
            [global::System.Runtime.InteropServices.FieldOffset(24)] public uint paul;
            [global::System.Runtime.InteropServices.FieldOffset(28)] public uint burkhard;
        }
    }
}
namespace PurrNet.Cheetah.Authoring.Alpenglow
{
    // Purr's event Alpenglow.SkiCheck, as this machine's local handlers hear it: PurrRunner.On, OnVerified (PurrEvent)
    public sealed partial class SkiCheck : global::PurrNet.Cheetah.Unity.PurrEvent
    {
        public int tick;
        public int digest;

        public override string PurrName => "Alpenglow.SkiCheck";

        protected override unsafe void ReadLive(byte* values, global::PurrNet.Cheetah.Unity.PurrPacket packet, global::PurrNet.Cheetah.Unity.PurrRunner runner)
        {
            var v = *(Value*)values;
            this.tick = v.tick;
            this.digest = v.digest;
        }

        // Purr's event Alpenglow.SkiCheck, as the game's C lays it out
        [global::PurrNet.Cheetah.Unity.PurrType("Alpenglow.SkiCheck")]
        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 8)]
        public unsafe partial struct Value
        {
            [global::System.Runtime.InteropServices.FieldOffset(0)] public int tick;
            [global::System.Runtime.InteropServices.FieldOffset(4)] public int digest;
        }
    }
}
