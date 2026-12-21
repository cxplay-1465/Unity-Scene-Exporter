using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Imaging;

namespace UnitySceneExporter;

// One cache per open set of levels. Only the loader writes while adding a level.
// Unity's file indices are local to the referencing file, so resolve them first.
internal sealed class SceneCache(int limit=1024)
{
    public readonly int Limit=limit is 256 or 512 ? limit : 1024;
    public readonly Dictionary<(string File,long Id),Geometry> Meshes=new();
    public readonly Dictionary<(string File,long Id),Surface> Materials=new();
    public readonly Dictionary<(string Path,long Start,int Size,int Width,int Height,int Format),BitmapSource> Images=new();
    public readonly Dictionary<(int Width,int Height,string Digest),BitmapSource> Pixels=new();
    public readonly Dictionary<BitmapSource,byte> Alpha=new();

    // Drop the last cache reference on unload or rollback. Queued exports retain
    // their own nodes and can still use their original full-resolution map paths.
    public void Retain(IEnumerable<Node> roots)
    {
        var meshes=new HashSet<Geometry>();
        var surfaces=new HashSet<Surface>();
        var images=new HashSet<BitmapSource>();
        foreach(var n in roots.SelectMany(r=>r.Walk()))
        {
            if((n.BindGeometry??n.Geometry) is Geometry g) meshes.Add(g);
            if(n.Baked!=null) images.Add(n.Baked);
            foreach(var m in n.Materials)
            {
                if(!surfaces.Add(m)) continue;
                if(m.Preview!=null) images.Add(m.Preview);
                images.UnionWith(m.Details.Values);
            }
        }
        Prune(Meshes,meshes);
        Prune(Materials,surfaces);
        Prune(Images,images);
        Prune(Pixels,images);
        foreach(var image in Alpha.Keys.ToArray()) if(!images.Contains(image)) Alpha.Remove(image);
    }

    static void Prune<K,V>(Dictionary<K,V> cache,HashSet<V> keep) where K:notnull
    {
        foreach(var pair in cache)
            if(!keep.Contains(pair.Value)) cache.Remove(pair.Key);
    }
}
