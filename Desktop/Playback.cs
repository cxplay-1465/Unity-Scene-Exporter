using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using OpenTK.Graphics.OpenGL4;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace UnitySceneExporter;

internal sealed partial class SceneView
{
    readonly Dictionary<Node,(int Buffer,int First)> skinRanges=new();
    sealed record SkinPreview(MotionClip.Pose Pose,int[] Indices,float[] Original,float[] Current);
    readonly Dictionary<Node,SkinPreview> animated=new();
    int lineArray,lineBuffer;
    public bool ShowBones;
    HashSet<Node>? soloParts;
    public void SoloMotion(bool enabled,Node? selected)
    {
        soloParts=null;
        if(enabled && HasMotion)
        {
            var candidates=animated.Keys.Where(n=>!IsHidden(n)).ToArray();
            var active=candidates.Where(n=>n.ActiveInHierarchy && !n.ShadowsOnly).ToHashSet();
            if(active.Count==0) active=candidates.Where(n=>!n.ShadowsOnly).ToHashSet();
            if(active.Count==0) active=candidates.ToHashSet();
            if(selected!=null && animated.ContainsKey(selected) && !selected.ShadowsOnly)
                active.Add(selected);
            soloParts=active;
        }
        Invalidate();
    }
    bool OutsideMotion(Node n)=>soloParts!=null && !soloParts.Contains(n);

    public void BeginMotion(Node owner,MotionClip.Pose pose)
    {
        if(!skinRanges.TryGetValue(owner,out var range)) return;
        MakeCurrent();
        var indices=Exporter.Parts(owner).SelectMany(i=>owner.Geometry!.Parts[i].Distinct()).ToArray();
        var data=new float[indices.Length*12];
        GL.BindBuffer(BufferTarget.ArrayBuffer,range.Buffer);
        GL.GetBufferSubData(BufferTarget.ArrayBuffer,(IntPtr)(48*range.First),data.Length*4,data);
        animated.Add(owner,new(pose,indices,data,(float[])data.Clone()));
    }

    public bool HasMotion=>animated.Count!=0;
    public bool IsAnimating(Node owner)=>animated.ContainsKey(owner);
    public void Seek(float t)
    {
        MakeCurrent();
        foreach(var (owner,preview) in animated)
        {
            if(OutsideMotion(owner)) continue;
            preview.Pose.Update(t);
            var vertices=preview.Current;
            for(int i=0;i<preview.Indices.Length;i++)
            {
                var p=preview.Pose.Positions[preview.Indices[i]];
                vertices[i*12]=p.X;
                vertices[i*12+1]=p.Y;
                vertices[i*12+2]=p.Z;
                if(preview.Pose.Normals.Length==0) continue;
                var normal=preview.Pose.Normals[preview.Indices[i]];
                vertices[i*12+9]=normal.X;
                vertices[i*12+10]=normal.Y;
                vertices[i*12+11]=normal.Z;
            }
            UploadMotion(owner,vertices);
        }
        Invalidate();
    }

    void UploadMotion(Node n,float[] data)
    {
        var range=skinRanges[n];
        GL.BindBuffer(BufferTarget.ArrayBuffer,range.Buffer);
        GL.BufferSubData(BufferTarget.ArrayBuffer,(IntPtr)(48*range.First),data.Length*4,data);
    }

    public void EndMotion()
    {
        if(!HasMotion) return;
        MakeCurrent();
        foreach(var (n,p) in animated) UploadMotion(n,p.Original);
        animated.Clear();
        soloParts=null;
        Invalidate();
    }

    void DrawBones()
    {
        if(lineArray==0)
        {
            lineArray=GL.GenVertexArray();
            lineBuffer=GL.GenBuffer();
            GL.BindVertexArray(lineArray);
            GL.BindBuffer(BufferTarget.ArrayBuffer,lineBuffer);
            GL.VertexAttribPointer(0,3,VertexAttribPointerType.Float,false,12,0);
            GL.EnableVertexAttribArray(0);
        }
        GL.BindVertexArray(lineArray);
        GL.BindBuffer(BufferTarget.ArrayBuffer,lineBuffer);
        GL.Disable(EnableCap.DepthTest);
        GL.Uniform1(pickLocation,-2);
        foreach(var (n,p) in animated)
        {
            if(OutsideMotion(n) || IsHidden(n) || p.Pose.Lines.Length==0) continue;
            var lines=p.Pose.Lines;
            GL.BufferData(BufferTarget.ArrayBuffer,lines.Length*12,lines,BufferUsageHint.StreamDraw);
            GL.DrawArrays(PrimitiveType.Lines,0,lines.Length);
        }
        GL.Enable(EnableCap.DepthTest);
        GL.Uniform1(pickLocation,0);
    }
}

public partial class MainWindow
{
    readonly System.Diagnostics.Stopwatch playback=new();
    int motionRequest;
    double startTime;
    MotionClip? motion;

    async void PreviewMotion(object sender,RoutedEventArgs e)
    {
        if(Results.SelectedItem is not Hit {Kind:"AnimationClip"} hit || selected==null) return;
        StopMotion();
        int request=motionRequest;
        var owner=selected;
        try
        {
            var source=CurrentSource(hit);
            var clip=await System.Threading.Tasks.Task.Run(()=>new MotionClip(source));
            if(request!=motionRequest || selected!=owner || !ReferenceEquals(Results.SelectedItem,hit) || page!="Global") return;
            var group=Character();
            if(group==null) return;
            if(source.ShapesOnly && group.ShapeMatches(hit)==0)
                throw new InvalidOperationException(Ui.English?"No matching shape channels":"Нет совпадений Blend Shapes");
            clip.ChooseOrder(RigPaths(group.Parts));
            int shapeCount=0;
            foreach(var n in group.Parts.Where(n=>n.BindGeometry!=null))
            {
                var paths=RigPaths(n);
                var pose=new MotionClip.Pose(clip,n,paths);
                View.BeginMotion(n,pose);
                if(View.IsAnimating(n)) shapeCount+=pose.ShapeCount;
            }
            if(source.ShapesOnly && shapeCount==0)
                throw new InvalidOperationException(Ui.English?"The matching mesh is not available in the viewport.":"Меш с подходящими формами недоступен в окне просмотра.");
            if(!View.HasMotion) throw new InvalidOperationException(Ui.English?"No compatible visible mesh":"Нет совместимого меша для просмотра");
            View.SoloMotion(SoloToggle.IsChecked==true,owner);
            motion=clip;
            Go("Scene");
            Timeline.Visibility=Visibility.Visible;
            MotionTitle.Text=hit.Name+(source.ShapesOnly?$" · Blend Shapes ({shapeCount})":source.RotationsOnly?" · ↻":"");
            MotionTitle.ToolTip=MotionTitle.Text;
            SeekBar.Maximum=clip.Duration;
            SeekBar.Value=0;
            View.ShowBones=BonesToggle.IsChecked==true;
            ShowTime(0);
            TogglePlay(this,new());
        }
        catch(Exception ex)
        {
            StopMotion();
            Status.Text=(Ui.English?"Clip preview: ":"Просмотр клипа: ")+ex.Message;
        }
    }

    void PauseMotion()
    {
        CompositionTarget.Rendering-=PlaybackFrame;
        playback.Reset();
        PlayPause.Content="▶";
    }
    void StopMotion()
    {
        motionRequest++;
        PauseMotion();
        motion=null;
        Timeline.Visibility=Visibility.Collapsed;
        View.EndMotion();
    }
    void CloseMotion(object sender,RoutedEventArgs e)=>StopMotion();
    void TogglePlay(object sender,RoutedEventArgs e)
    {
        if(playback.IsRunning) { PauseMotion(); return; }
        if(motion==null) return;
        startTime=SeekBar.Value;
        playback.Restart();
        PlayPause.Content="Ⅱ";
        CompositionTarget.Rendering+=PlaybackFrame;
    }
    void PlaybackFrame(object? sender,EventArgs e)
    {
        if(motion==null) return;
        double rate=PlayRate.SelectedIndex switch {0=>.25,1=>.5,3=>2,_=>1};
        SeekBar.Value=(startTime+playback.Elapsed.TotalSeconds*rate)%motion.Duration;
    }
    void ChangeRate(object sender,SelectionChangedEventArgs e)
    {
        if(!playback.IsRunning) return;
        startTime=SeekBar.Value;
        playback.Restart();
    }
    void StepBack(object sender,RoutedEventArgs e)=>StepFrame(-1);
    void StepForward(object sender,RoutedEventArgs e)=>StepFrame(1);
    void StepFrame(int delta)
    {
        if(motion==null) return;
        PauseMotion();
        SeekBar.Value=Math.Clamp((Math.Round(SeekBar.Value*motion.Rate)+delta)/motion.Rate,0,SeekBar.Maximum);
    }
    void ShowTime(double time)
    {
        if(motion==null) return;
        try
        {
            View.Seek((float)time);
            TimeLabel.Text=$"{time:F2} / {motion.Duration:F2} s";
        }
        catch(Exception ex) { StopMotion(); Status.Text=ex.Message; }
    }
    void Scrub(object sender,RoutedPropertyChangedEventArgs<double> e)=>ShowTime(e.NewValue);
    void ToggleSolo(object sender,RoutedEventArgs e)
    {
        View.SoloMotion(SoloToggle.IsChecked==true,selected);
        if(motion!=null) ShowTime(SeekBar.Value);
    }
    void ToggleBones(object sender,RoutedEventArgs e)
    {
        View.ShowBones=BonesToggle.IsChecked==true;
        View.Invalidate();
    }
}
