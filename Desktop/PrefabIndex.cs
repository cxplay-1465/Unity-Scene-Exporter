using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace UnitySceneExporter;

// Player builds store prefab trees as GameObject/Transform pairs without an editor Prefab asset.
internal sealed class PrefabIndex
{
    internal sealed record Item(long Id,string Name,long Parent,bool Skinned,long Renderer,long Transform);
    readonly Dictionary<long,Item> items=new();
    readonly Dictionary<long,List<long>> children=new();
    public IEnumerable<Item> Roots=>items.Values.Where(n=>n.Parent==0 || !items.ContainsKey(n.Parent));
    public IEnumerable<Item> Skins=>items.Values.Where(n=>n.Skinned);

    public PrefabIndex(AssetFile file,CancellationToken token=default)
    {
        foreach(var (id,entry) in file.Entries)
        {
            if(entry.Type!=1) continue;
            token.ThrowIfCancellationRequested();
            using var obj=file.Object(entry);
            int count=AssetFile.Count(obj,10000);
            bool skin=false;
            long transform=0,renderer=0;
            for(int i=0;i<count;i++)
            {
                var ptr=AssetFile.Pointer(obj);
                if(ptr.File!=0 || !file.Entries.TryGetValue(ptr.Id,out var component)) continue;
                if(component.Type==137) skin=true;
                if(component.Type is 137 or 33) renderer=ptr.Id;
                if(component.Type is 4 or 224) transform=ptr.Id;
            }
            if(transform==0) continue;
            obj.ReadInt32();
            var name=AssetFile.String(obj);
            using var r=file.Object(file.Entries[transform]);
            r.BaseStream.Position=52;
            AssetFile.SkipArray(r,12);
            var parent=AssetFile.Pointer(r);
            long pid=parent.File==0?parent.Id:0;
            items[transform]=new(id,name,pid,skin,renderer,transform);
            if(!children.TryGetValue(pid,out var list)) children[pid]=list=[];
            list.Add(transform);
        }
    }

    public long RootOf(long gameObject)
    {
        var item=items.Values.FirstOrDefault(n=>n.Id==gameObject);
        if(item==null) return 0;
        var seen=new HashSet<long>();
        while(items.TryGetValue(item.Parent,out var parent))
        {
            if(!seen.Add(item.Transform)) return 0;
            item=parent;
        }
        return item.Id;
    }

    public long FirstRenderer(Item root)
    {
        var queue=new Queue<long>();
        if(root.Renderer!=0) return root.Renderer;
        if(children.TryGetValue(root.Transform,out var own)) foreach(var child in own) queue.Enqueue(child);
        while(queue.TryDequeue(out var t))
        {
            if(items[t].Renderer!=0) return items[t].Renderer;
            if(children.TryGetValue(t,out var list)) foreach(var child in list) queue.Enqueue(child);
        }
        return 0;
    }

    public HashSet<long> Tree(long id)
    {
        long root=items.First(p=>p.Value.Id==id).Key;
        var seen=new HashSet<long>();
        while(items.ContainsKey(items[root].Parent))
        {
            if(!seen.Add(root)) throw new InvalidDataException("Cyclic prefab hierarchy");
            root=items[root].Parent;
        }
        var pending=new Stack<long>();
        pending.Push(root);
        var result=new HashSet<long>();
        while(pending.TryPop(out long t))
        {
            if(!result.Add(items[t].Id)) continue;
            if(children.TryGetValue(t,out var list)) foreach(long child in list) pending.Push(child);
        }
        return result;
    }
}
