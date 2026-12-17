using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        // Retain original FBX axes. A placement transform handles world orientation;
        // named sockets are read again whenever the visible level changes.
        sealed class Fixture
        {
            readonly MotionLibrary.Entry asset;
            readonly GameObject[] pieces;
            readonly Transform holder;
            readonly Dictionary<string,Transform> anchors=new();
            readonly bool moving;
            int current=-1;
            Renderer[] materials;
            AlpenglowFixtures mechanism;
            bool lit;
            public Transform Node(string name) => anchors[name];
            public void Hide() { if(holder.gameObject.activeSelf) holder.gameObject.SetActive(false); }

            public Fixture(AlpineWorld world,string id,bool animate=false)
            {
                asset=world.motion.Find(id);
                pieces=new GameObject[asset.levels.Length];
                holder=new GameObject(id+" mount").transform;
                holder.SetParent(world.root,false);
                moving=animate;
            }
            public int Set(Vector3 at,Quaternion rotation,float range,float fraction=0,bool light=true)
            {
                holder.SetPositionAndRotation(at,rotation);
                if(!holder.gameObject.activeSelf) holder.gameObject.SetActive(true);
                int level=range<1?0:range<2.8f?1:2;
                if(level!=current)
                {
                    if(current>=0) pieces[current].SetActive(false);
                    if(!pieces[level]) pieces[level]=Object.Instantiate(asset.levels[level],holder,false);
                    var part=pieces[level];
                    part.SetActive(true);
                    anchors.Clear();
                    string prefix=asset.id+"_";
                    foreach(var node in part.GetComponentsInChildren<Transform>())
                        if(node.name.StartsWith(prefix,System.StringComparison.Ordinal)) anchors[node.name.Substring(prefix.Length)]=node;
                    mechanism=moving?new AlpenglowFixtures(part.transform):null;
                    materials=part.GetComponentsInChildren<Renderer>();
                    lit=!light;
                    current=level;
                }
                mechanism?.Set(fraction);
                if(lit!=light)
                {
                    lit=light;
                    MaterialPropertyBlock block=null;
                    if(!lit)
                    {
                        block=new MaterialPropertyBlock();
                        block.SetColor("_EmissionColor",Color.black);
                    }
                    foreach(var renderer in materials) renderer.SetPropertyBlock(block);
                }
                return current;
            }
            public void Anchor(string name,Vector3 position)
                => holder.position+=position-Node(name).position;
        }

        readonly Dictionary<string,List<Fixture>> props=new();
        readonly Dictionary<string,int> used=new();
        Fixture Prop(string id,Vector3 at,Quaternion rotation,float range,string socket=null)
        {
            if(!props.TryGetValue(id,out var list)) props[id]=list=new List<Fixture>();
            int i=used.GetValueOrDefault(id);
            if(i==list.Count) list.Add(new Fixture(this,id));
            used[id]=i+1;
            var prop=list[i];
            int level=prop.Set(at,rotation,range);
            if(socket!=null) prop.Anchor(socket,at);
#if UNITY_EDITOR
            models.Report?.Invoke(id,level);
#endif
            return prop;
        }

        void StowProps()
        {
            foreach(var pair in props)
                for(int i=used.GetValueOrDefault(pair.Key);i<pair.Value.Count;i++)
                    pair.Value[i].Hide();
            used.Clear();
        }
    }
}
