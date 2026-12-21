using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK.Graphics.OpenGL4;

namespace UnitySceneExporter;

internal sealed partial class SceneView
{
    internal int SceneTextures=>textures.Count;
    internal double TextureMiB
    {
        get
        {
            long pixels=0;
            foreach(var image in textures.Keys)
            {
                int w=image.PixelWidth,h=image.PixelHeight;
                while(true)
                {
                    pixels+=(long)w*h;
                    if(w==1 && h==1) break;
                    w=Math.Max(1,w/2);
                    h=Math.Max(1,h/2);
                }
            }
            return pixels*4.0/(1024*1024);
        }
    }

    internal void RemoveLevel(SceneData remaining,Node root)
    {
        MakeCurrent();
        EndMotion();
        var removed=root.Walk().ToHashSet();
        foreach(var n in removed)
        {
            bounds.Remove(n);
            skinRanges.Remove(n);
        }
        hidden.ExceptWith(removed);
        forced.ExceptWith(removed);
        isolated?.ExceptWith(removed);
        if(isolated?.Count==0) isolated=null;
        PreviewNode=Selection=null;
        picked.Clear();
        sorted.Clear();
        solid.RemoveAll(p=>removed.Contains(p.Owner));
        alpha.RemoveAll(p=>removed.Contains(p.Owner));
        if(buffers.Remove(root,out var b))
        {
            GL.DeleteVertexArray(b.vao);
            GL.DeleteBuffer(b.vbo);
            GL.DeleteBuffer(b.ebo);
            (vao,vbo,ebo)=buffers.Values.LastOrDefault();
        }
        var lamps=Lamp.Collect(remaining);
        ActiveLights=lamps.Length;
        var used=new HashSet<int>();
        foreach(var part in solid.Concat(alpha))
        {
            part.Lights=Lamp.SelectFor(lamps,part.Center,part.Radius);
            used.Add(part.Texture);
            used.Add(part.BakedId);
            if(part.Material!=null) used.UnionWith(part.Material.Textures);
        }
        foreach(var (image,id) in textures)
        {
            if(used.Contains(id)) continue;
            GL.DeleteTexture(id);
            textures.Remove(image);
        }
        Invalidate();
    }
}

public partial class MainWindow
{
    readonly Dictionary<Node,(string File,int Meshes,int Errors,string Error)> levelInfo=new();

    void UnloadLevel(Node root)
    {
        if(scene==null || busy || !Scenes.IsEnabled || !levelInfo.Remove(root,out var info)) return;
        StopMotion();
        player.Close();
        selected=null;
        Actions.IsEnabled=false;
        Details.Children.Clear();
        loaded.Remove(info.File);
        if(Scenes.SelectedItem is Level level && level.File==info.File) Scenes.SelectedIndex=-1;
        scene.Roots.Remove(root);
        if(scene.Roots.Count==0)
        {
            View.Selection=null;
            ClearViewport();
        }
        else
        {
            View.RemoveLevel(scene,root);
            sceneCache.Retain(scene.Roots);
            scene.Meshes-=info.Meshes;
            scene.MeshErrors-=info.Errors;
            scene.FirstMeshError=levelInfo.Values.FirstOrDefault(x=>x.Errors>0).Error??"";
            foreach(var node in root.Walk()) parents.Remove(node);
            currentAsset=null;
            Assets.ItemsSource=Instances.ItemsSource=null;
            IndexAssets();
            Filter(this,null);
            RefreshMarks();
        }
        UseBaked.IsEnabled=parents.Keys.Any(n=>n.Baked!=null);
        Status.Text=Ui.English
            ? $"Unloaded {info.File} · Levels: {levelInfo.Count} · Meshes: {scene?.Meshes??0:N0} · GPU textures: {View.SceneTextures}"
            : $"Выгружен {info.File} · Уровней: {levelInfo.Count} · Мешей: {scene?.Meshes??0:N0} · Текстур на GPU: {View.SceneTextures}";
    }
}
